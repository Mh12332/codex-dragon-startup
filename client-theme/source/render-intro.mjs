import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { mkdtemp } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { RendererPipe } from './renderer-pipe.mjs';

const [browser, ffmpeg, preview, output, mode] = process.argv.slice(2);
if (!output) throw new Error('Usage: node render-intro.mjs <chrome> <ffmpeg> <preview.html> <output.mp4> [--plate]');
const plateOnly = mode === '--plate';

const profile = await mkdtemp(join(tmpdir(), 'dragon-intro-render-'));
const pipe = new RendererPipe(browser, [
  '--headless=new', '--no-first-run', '--no-default-browser-check',
  '--disable-background-networking', '--disable-sync', '--disable-extensions',
  `--user-data-dir=${profile}`, 'about:blank',
]);
let encoder;
try {
  const { targetInfos } = await pipe.call('Target.getTargets');
  const page = targetInfos.find((target) => target.type === 'page' && target.url === 'about:blank');
  if (!page) throw new Error('The offline render page did not open.');
  const { sessionId } = await pipe.call('Target.attachToTarget', { targetId: page.targetId, flatten: true });
  const send = (method, params) => pipe.call(method, params, sessionId);
  const evaluate = async (expression) => {
    const result = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true });
    if (result.exceptionDetails) {
      throw new Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
    }
    return result.result.value;
  };

  await send('Emulation.setDeviceMetricsOverride', { width: 1280, height: 720, deviceScaleFactor: 2, mobile: false });
  const navigation = await send('Page.navigate', { url: pathToFileURL(resolve(preview)).href });
  if (navigation.errorText) throw new Error(navigation.errorText);
  for (let attempts = 0; !await evaluate('typeof paintIntroEffects === "function"'); attempts++) {
    if (attempts === 60) throw new Error('The animation source did not load.');
    await new Promise((done) => setTimeout(done, 50));
  }
  const duration = await evaluate(`(async () => {
    manualControl = true;
    showStill();
    await Promise.all([plate.decode(), portrait.decode()]);
    const style = document.createElement('style');
    style.textContent = \`
      body { padding: 0; width: 1280px; height: 720px; display: block; }
      main { width: 1280px; }
      header, .hint { display: none !important; }
      .screen { width: 1280px; height: 720px; border: 0; border-radius: 0; }
      ${plateOnly ? '.lines, .preview-lens, .transition-trail, .waiting-light, .crystal-tile { display: none !important; } .camera, .plate { animation: none !important; }' : ''}
    \`;
    document.head.append(style);
    screen.classList.remove('finished');
    screen.classList.add('playing');
    void screen.offsetWidth;
    hairLayer.width = portrait.naturalWidth;
    hairLayer.height = portrait.naturalHeight;
    hairLayer.hidden = scattering.hidden = false;
    window.renderAnimations = screen.getAnimations({ subtree: true });
    if (!window.renderAnimations.length) throw new Error('Missing timeline animations.');
    window.renderAnimations.forEach((animation) => animation.pause());
    await document.fonts.ready;
    ${plateOnly ? `
    window.renderAnimations.forEach((animation) => { animation.currentTime = effectsDuration + 100; });
    const memory = screen.querySelector('.memory');
    const facets = [...screen.querySelectorAll('.crystal-tile')];
    if (getComputedStyle(memory).opacity !== '1' || facets.some(tile => getComputedStyle(tile).display !== 'none')) {
      throw new Error('The waiting plate must end on the clean portrait before live refraction.');
    }
    ` : ''}
    return ${plateOnly ? 'effectsDuration + 100' : 'introDuration'};
  })()`);

  encoder = spawn(ffmpeg, ['-hide_banner', '-loglevel', 'error', '-n',
    '-f', 'image2pipe', '-framerate', '60', '-vcodec', 'png', '-i', 'pipe:0', '-an',
    '-vf', 'scale=out_color_matrix=bt709:out_range=tv,format=yuv420p',
    '-c:v', 'libx264', '-profile:v', 'high', '-level:v', '5.1', '-preset', 'fast', '-crf', '17',
    '-g', '60', '-maxrate', '22M', '-bufsize', '36M', '-movflags', '+faststart',
    '-color_range', 'tv', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-colorspace', 'bt709',
    resolve(output),
  ], { stdio: ['pipe', 'inherit', 'inherit'], windowsHide: true });
  const encoded = once(encoder, 'exit');
  encoder.stdin.on('error', (error) => console.error(error.message));

  const frameCount = Math.round(duration * 60 / 1000);
  for (let frame = 0; frame < frameCount; frame++) {
    await evaluate(`(async () => {
      const time = ${frame * 1000 / 60};
      window.renderAnimations.forEach((animation) => { animation.currentTime = time; });
      paintIntroEffects(time);
      await new Promise((done) => requestAnimationFrame(done));
    })()`);
    const { data } = await send('Page.captureScreenshot', { format: 'png' });
    const png = Buffer.from(data, 'base64');
    if (png.readUInt32BE(16) !== 2560 || png.readUInt32BE(20) !== 1440) {
      throw new Error('Unexpected frame size.');
    }
    await new Promise((done, reject) => encoder.stdin.write(png, (error) => error ? reject(error) : done()));
    if ((frame + 1) % 48 === 0) console.log(`Rendered ${frame + 1}/${frameCount} frames`);
  }
  encoder.stdin.end();
  const [result] = await encoded;
  if (result !== 0) throw new Error(`Video encoder exited with status ${result}.`);
} finally {
  if (encoder && encoder.exitCode === null) encoder.kill();
  await pipe.call('Browser.close').catch(() => pipe.child.kill());
}
