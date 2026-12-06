/* 把 apps/mobile-web 的离线资源同步到 APK assets，并注入壳模式标记与 shell.css。
   运行：node tools/sync-assets.mjs（在 apps/mobile-android-apk 下） */
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const project = path.resolve(here, '..');
const source = path.resolve(project, '..', 'mobile-web');
const assets = path.join(project, 'app', 'src', 'main', 'assets');
const www = path.join(assets, 'www');

if (!fs.existsSync(path.join(source, 'index.html'))) {
  throw new Error('找不到 apps/mobile-web/index.html：' + source);
}
fs.rmSync(www, { recursive: true, force: true });
fs.mkdirSync(www, { recursive: true });

const files = ['index.html', 'tokens.css', 'app.css', 'app.js', 'markdown.js'];
for (const file of files) {
  fs.copyFileSync(path.join(source, file), path.join(www, file));
}
for (const dir of ['data', 'course', 'icons']) {
  fs.cpSync(path.join(source, dir), path.join(www, dir), { recursive: true });
}
fs.copyFileSync(path.join(project, 'shell', 'shell.css'), path.join(www, 'shell.css'));

const indexPath = path.join(www, 'index.html');
let html = fs.readFileSync(indexPath, 'utf8');
html = html.replace(/\s*<link rel="manifest"[^>]*>/, '');
html = html.replace(
  /(<link rel="stylesheet" href="app\.css[^>]*>)/,
  '$1\n  <link rel="stylesheet" href="shell.css">'
);
if (!html.includes('__HJ_SHELL__')) {
  html = html.replace(
    '<script src="markdown.js',
    '<script>window.__HJ_SHELL__ = true;</script>\n  <script src="markdown.js'
  );
}
fs.writeFileSync(indexPath, html, 'utf8');

function sizeOf(dir) {
  let total = 0;
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) total += sizeOf(full);
    else total += fs.statSync(full).size;
  }
  return total;
}

let count = 0;
function countFiles(dir) {
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) countFiles(full);
    else count++;
  }
}
countFiles(www);
console.log('assets synced:', www);
console.log('files:', count, 'size:', (sizeOf(www) / 1048576).toFixed(2) + ' MB');
console.log('shell flag:', html.includes('__HJ_SHELL__'), 'shell css:', html.includes('shell.css'));
