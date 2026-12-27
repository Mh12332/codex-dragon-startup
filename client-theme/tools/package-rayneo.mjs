// Package only the desktop bridge and its runtime dependencies.
import {cpSync, mkdirSync, readFileSync} from 'node:fs';
import {execFileSync} from 'node:child_process';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';

const source = fileURLToPath(new URL('../rayneo/', import.meta.url));
const target = process.argv[2];
mkdirSync(target);
const node = dirname(process.execPath);
cpSync(process.execPath, join(target, 'node.exe'));
cpSync(join(node, 'LICENSE'), join(target, 'NODE-LICENSE.txt'));
for (const file of [
  'README.md', 'LICENSE', 'package.json', 'brief.mjs', 'live.mjs', 'progress.json',
  'sessions.mjs', 'tasks.mjs', 'progress-bridge.mjs',
  'verify-sessions.mjs', 'verify-progress.mjs', 'verify-turn.mjs', 'verify-privacy.mjs',
  'gateway/deck.mjs', 'gateway/server.mjs', 'gateway/voice.mjs',
  'src/layout.ts', 'src/protocol.ts', 'reader.ps1', 'verify.mjs', 'verify-brief.mjs'
]) cpSync(join(source, file), join(target, file));

const json = name => JSON.parse(readFileSync(join(source, name), 'utf8'));
const lock = json('package-lock.json').packages;
const copied = new Set();
function copyPackage(name) {
  if (copied.has(name)) return;
  const path = 'node_modules/' + name;
  const pkg = json(path + '/package.json');
  if (pkg.version !== lock[path]?.version) throw Error('Run npm ci in rayneo first: ' + name);
  copied.add(name);
  cpSync(join(source, path), join(target, path), {recursive: true});
  for (const dependency of Object.keys(pkg.dependencies ?? {})) copyPackage(dependency);
}
for (const name of ['qrcode', 'selfsigned', 'ws']) copyPackage(name);
// With stdin closed the bridge loads its modules and layout, then exits before pairing.
execFileSync(join(target, 'node.exe'), ['live.mjs'], {
  cwd: target, stdio: ['ignore', 'ignore', 'inherit'], windowsHide: true, timeout: 60000
});
console.log('RayNeo runtime packages:', copied.size);
