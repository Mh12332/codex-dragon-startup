// node tools/sidebar46/render.cjs jelly [proof]
// A scene exports draw(context, phase) where phase is radians and the viewport
// is 480 x 1440. Set FFMPEG or use ffmpeg and ffprobe together on PATH.
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const {spawn, execFileSync} = require('node:child_process');
const {createCanvas} = require('@napi-rs/canvas');
const id = process.argv[2];
assert(/^[a-z][a-z0-9-]*$/.test(id || ''), 'Expected a scene name');
const draw = require('./' + id + '.cjs');
const root = path.resolve(__dirname, '../..');
const qa = path.join(root, 'bin', ['jelly','mist','halo','tide'].includes(id)?'art46':'art48', id);
fs.mkdirSync(qa, {recursive: true});
const file = path.join(qa, 'side-' + id + '.mp4');
const poster = path.join(qa, 'cover.jpg');
const ff = process.env.FFMPEG || 'ffmpeg';
const probe = path.join(path.dirname(ff), 'ffprobe' + path.extname(ff));
const W=480, H=1440, fps=24, N=fps*12, aa=2;
const surface=createCanvas(W*aa,H*aa), c=surface.getContext('2d');
const pic=createCanvas(W,H), g=pic.getContext('2d');
const run=(cmd,args)=>execFileSync(cmd,args,{windowsHide:true,maxBuffer:16*1024*1024});
function render(f) {
  c.clearRect(0,0,W*aa,H*aa);
  c.save();
  c.scale(aa,aa);
  draw(c,2*Math.PI*f/N);
  c.restore();
}
function image() {
  g.imageSmoothingQuality='high';
  g.drawImage(surface,0,0,W,H);
  return pic.toBuffer('image/png');
}
function inspect() {
  const bytes=fs.readFileSync(file);
  assert(bytes.length<12*1024*1024,'MP4 exceeds 12 MiB');
  // The editor seeks only within moov and decodes the JPEG in covr > data.
  assert.equal(bytes.toString('ascii',4,8),'ftyp');
  const moov=bytes.indexOf('moov')-4, mdat=bytes.indexOf('mdat')-4;
  const p=bytes.indexOf('covr',moov)-4, size=bytes.readUInt32BE(p+8);
  assert(moov>0 && mdat>moov && p>moov && p+8+size<=moov+bytes.readUInt32BE(moov));
  assert.equal(bytes.toString('ascii',p+12,p+16),'data');
  assert(size>18 && size<2*1024*1024);
  const jpg=bytes.subarray(p+24,p+8+size);
  assert.equal(jpg.readUInt16BE(0),0xffd8);
  assert.equal(jpg.readUInt16BE(jpg.length-2),0xffd9);
  assert(jpg.equals(fs.readFileSync(poster)),'cover changed during mux');
  const {streams}=JSON.parse(run(probe,['-v','error','-of','json','-show_streams',file]));
  const [movie,cover]=streams;
  assert.equal(streams.length,2);
  assert.equal(movie.codec_name,'h264');
  assert.equal(movie.pix_fmt,'yuv420p');
  assert.equal(movie.avg_frame_rate,fps+'/1');
  assert.equal(+movie.duration,12);
  assert.equal(+movie.nb_frames,N);
  assert.equal(cover.codec_name,'mjpeg');
  assert.equal(cover.disposition.attached_pic,1);
  for(const stream of streams)assert(stream.width===W && stream.height===H);
  const luma=run(ff,['-v','error','-xerror','-i',file,'-map','0:v:0','-vf','scale=120:360',
    '-f','rawvideo','-pix_fmt','gray','-']);
  const pixels=120*360;
  assert.equal(luma.length,pixels*N);
  const diffs=[];
  for(let f=0;f<N;f++){
    let d=0;
    for(let k=0;k<pixels;k++)d+=Math.abs(luma[f*pixels+k]-luma[((f+1)%N)*pixels+k]);
    diffs.push(d/pixels);
  }
  const seam=diffs[N-1], max=Math.max(...diffs.slice(0,-1));
  assert(max>0.01,'No detectable movement in scene');
  assert(seam<max*1.25+.02,'Unexpected frame jump at seam');
  const report={name:id,frames:N,width:W,height:H,fps,seconds:12,bytes:bytes.length,coverBytes:jpg.length,
    minStep:Math.min(...diffs),maxStep:max,seam,format:'H.264 4:2:0, JPEG cover, moov first, silent'};
  fs.writeFileSync(path.join(qa,'report.json'),JSON.stringify(report,null,2));
  console.log(report);
}
async function main() {
  const sheet=createCanvas(4*260,780), s=sheet.getContext('2d');
  s.imageSmoothingQuality='high';
  for(let i=0;i<4;i++){
    render(i*N/4);
    s.drawImage(surface,i*260,0,260,780);
    if(i===0) {
      fs.writeFileSync(path.join(qa,'still.png'),image());
      fs.writeFileSync(poster,pic.toBuffer('image/jpeg',95));
    }
  }
  fs.writeFileSync(path.join(qa,'phases.png'),sheet.toBuffer('image/png'));
  render(N);
  assert(image().equals(fs.readFileSync(path.join(qa,'still.png'))),'phase 2π differs from phase zero');
  if(process.argv[3]==='proof')return;
  const encoder=spawn(ff,['-nostdin','-hide_banner','-loglevel','error','-y',
    '-f','rawvideo','-pix_fmt','rgba','-s',W*aa+'x'+H*aa,'-framerate',String(fps),'-i','pipe:0',
    '-i',poster,'-an','-map','0:v:0','-map','1:v:0',
    '-filter:v:0','scale='+W+':'+H+':flags=lanczos+accurate_rnd:out_color_matrix=bt709:out_range=tv,format=yuv420p',
    '-colorspace:v:0','bt709','-color_primaries:v:0','bt709','-color_trc:v:0','bt709',
    '-c:v:0','libx264','-preset','medium','-threads:v:0','4','-crf','14','-maxrate','3M','-bufsize','4M',
    '-g','48','-c:v:1','copy','-disposition:v:1','attached_pic','-movflags','+faststart',file],
    {stdio:['pipe','ignore','inherit'],windowsHide:true});
  const finished=new Promise((resolve,reject)=>{
    encoder.once('error',reject);
    encoder.once('close',n=>n===0?resolve():reject(new Error('FFmpeg exit '+n)));
  });
  encoder.stdin.on('error',()=>{}); // Report the failing write via its callback.
  try {
    for(let i=0;i<N;i++){
      render(i);
      await new Promise((resolve,reject)=>encoder.stdin.write(surface.data(),err=>err?reject(err):resolve()));
      if((i+1)%48===0)console.log(id,i+1,'/',N);
    }
  } finally {
    encoder.stdin.end();
    await finished;
  }
  inspect();
  fs.copyFileSync(file,path.join(root,'assets',path.basename(file)));
}
main().catch(e=>{console.error(e);process.exitCode=1;});
