/* 构建期 APK 结构校验（无依赖）：node tools/check-apk.mjs <apk> [--require-aligned]
 *
 * Android 11+ 要求 resources.arsc 在 APK 里必须 Stored（method 0）且 4 字节对齐；
 * 否则安装会报 INSTALL_PARSE_FAILED_RESOURCES_ARSC_COMPRESSED（-124，界面文案
 * 「该安装包与您的系统不兼容」）。PowerShell 5.1 / .NET Framework 的
 * CompressionLevel.NoCompression 实际仍会用 Deflate，所以不能靠它重打包；
 * 这里在构建链里直接检查 ZIP 结构，防止再次产出装不上的包。
 */
import fs from 'node:fs';

const args = process.argv.slice(2);
const apk = args.find((arg) => !arg.startsWith('--'));
const requireAligned = args.includes('--require-aligned');
const fixNames = args.includes('--fix-names');

function fail(message) {
  console.error('APK CHECK FAILED: ' + message);
  process.exit(1);
}

if (!apk) fail('用法：node tools/check-apk.mjs <apk> [--require-aligned]');
if (!fs.existsSync(apk)) fail('找不到 APK：' + apk);

const buf = fs.readFileSync(apk);
if (buf.length < 22) fail('文件太小，不是有效 APK');

// End of central directory：从文件尾部往前找 0x06054b50（最多 64KB 注释）。
let eocd = -1;
const minEocd = Math.max(0, buf.length - 22 - 0xffff);
for (let i = buf.length - 22; i >= minEocd; i--) {
  if (buf.readUInt32LE(i) === 0x06054b50) {
    eocd = i;
    break;
  }
}
if (eocd < 0) fail('找不到 ZIP 中央目录（文件可能不完整）');

const total = buf.readUInt16LE(eocd + 10);
const cdSize = buf.readUInt32LE(eocd + 12);
const cdOffset = buf.readUInt32LE(eocd + 16);
if (total === 0xffff || cdOffset === 0xffffffff) fail('暂不支持 ZIP64');
if (cdOffset + cdSize > buf.length) fail('中央目录越界（文件可能被截断）');

let pointer = cdOffset;
let resourcesArsc = null;
let hasDex = false;
let hasManifest = false;
let assets = 0;
const seen = new Set();
const badNames = [];
const backslashEntries = [];

for (let index = 0; index < total; index++) {
  if (buf.readUInt32LE(pointer) !== 0x02014b50) fail('中央目录条目签名错误（index ' + index + '）');
  const method = buf.readUInt16LE(pointer + 10);
  const compSize = buf.readUInt32LE(pointer + 20);
  const nameLen = buf.readUInt16LE(pointer + 28);
  const extraLen = buf.readUInt16LE(pointer + 30);
  const commentLen = buf.readUInt16LE(pointer + 32);
  const localOffset = buf.readUInt32LE(pointer + 42);
  const name = buf.toString('utf8', pointer + 46, pointer + 46 + nameLen);

  if (name.indexOf('\\') >= 0) {
    badNames.push(name);
    backslashEntries.push({ name, nameLen, localOffset, centralNameOffset: pointer + 46 });
  }
  if (seen.has(name)) fail('重复条目：' + name);
  seen.add(name);

  if (name === 'resources.arsc') resourcesArsc = { name, method, compSize, localOffset };
  if (name === 'classes.dex') hasDex = true;
  if (name === 'AndroidManifest.xml') hasManifest = true;
  if (name.startsWith('assets/')) assets++;

  pointer += 46 + nameLen + extraLen + commentLen;
}

// aapt2 在本机把 assets 条目写成反斜杠（assets/www\...）。反斜杠和斜杠
// 都是 1 字节，可以原地改文件名，不动压缩数据、偏移与 CRC，因此
// resources.arsc 仍然是 Stored。不能整包重打包。
if (badNames.length && fixNames) {
  for (const entry of backslashEntries) {
    const local = entry.localOffset;
    if (buf.readUInt32LE(local) !== 0x04034b50) fail('本地文件头签名错误：' + entry.name);
    const localNameLen = buf.readUInt16LE(local + 26);
    if (localNameLen !== entry.nameLen) fail('本地/中央文件名长度不一致：' + entry.name);
    for (let i = 0; i < entry.nameLen; i++) {
      if (buf[entry.centralNameOffset + i] === 0x5c) buf[entry.centralNameOffset + i] = 0x2f;
      if (buf[local + 30 + i] === 0x5c) buf[local + 30 + i] = 0x2f;
    }
  }
  fs.writeFileSync(apk, buf);
  console.log('APK names fixed: ' + badNames.length + ' entries (\\ -> /)');
  badNames.length = 0;
}

if (badNames.length) {
  fail('条目名里还有反斜杠（' + badNames.length + ' 个），例如：' + badNames.slice(0, 3).join(' | '));
}
if (!hasManifest) fail('缺少 AndroidManifest.xml');
if (!hasDex) fail('缺少 classes.dex');
if (!resourcesArsc) fail('缺少 resources.arsc');
if (resourcesArsc.method !== 0) {
  fail('resources.arsc 被压缩了（method=' + resourcesArsc.method + '，应为 0/Stored）；' +
    'Android 11+ 会报 -124 安装失败。不要用 ZipArchive 重打包整个 APK。');
}

// 计算 resources.arsc 的数据偏移，检查 4 字节对齐。
const local = resourcesArsc.localOffset;
if (buf.readUInt32LE(local) !== 0x04034b50) fail('resources.arsc 本地文件头签名错误');
const localNameLen = buf.readUInt16LE(local + 26);
const localExtraLen = buf.readUInt16LE(local + 28);
const dataOffset = local + 30 + localNameLen + localExtraLen;
if (requireAligned && dataOffset % 4 !== 0) {
  fail('resources.arsc 数据偏移未 4 字节对齐（offset=' + dataOffset + '）；请先 zipalign -f 4');
}

console.log('APK OK: ' + apk);
console.log('  entries=' + total + ' assets=' + assets + ' dex=' + (hasDex ? 'yes' : 'no'));
console.log('  resources.arsc: method=0 (Stored) dataOffset=' + dataOffset +
  (requireAligned ? ' aligned=yes' : ''));
