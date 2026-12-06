// 离线 NuGet 源：用 Node 的 TLS 下载 nupkg（.NET 的 schannel 在本机沙箱里不可用），
// 生成 .tools/feed 本地文件夹源，.NET 只从本地还原，不联网。
import fs from 'node:fs/promises';
import path from 'node:path';

const FEED = '../../.tools/feed';
const FLAT = 'https://api.nuget.org/v3-flatcontainer';
const verCache = new Map();
const done = new Set();

async function versionsOf(id) {
  const key = id.toLowerCase();
  if (!verCache.has(key)) {
    const r = await fetch(`${FLAT}/${key}/index.json`);
    if (!r.ok) throw new Error(`${id}: HTTP ${r.status}`);
    verCache.set(key, (await r.json()).versions);
  }
  return verCache.get(key);
}

/** 把 nuspec 的版本写法解析成「最小可接受版本」；[1.2.3] 为精确版本 */
function parseMin(range) {
  const s = range.trim();
  const exact = s.match(/^\[([^,\]]+)\]$/);
  if (exact) return { min: exact[1], exact: true };
  const m = s.replace(/[\[\]()]/g, '').split(',')[0].trim();
  return { min: m || '0.0.0', exact: false };
}

const cmp = (a, b) => {
  const pa = a.split(/[.-]/), pb = b.split(/[.-]/);
  for (let i = 0; i < Math.max(pa.length, pb.length); i++) {
    const x = pa[i] ?? '0', y = pb[i] ?? '0';
    const nx = Number(x), ny = Number(y);
    const d = Number.isFinite(nx) && Number.isFinite(ny) ? nx - ny : String(x).localeCompare(String(y));
    if (d) return d;
  }
  return 0;
};

async function resolveVersion(id, range) {
  const { min, exact } = parseMin(range);
  const vs = await versionsOf(id);
  if (exact) {
    if (!vs.some((v) => v.toLowerCase() === min.toLowerCase())) throw new Error(`${id} 没有版本 ${min}`);
    return vs.find((v) => v.toLowerCase() === min.toLowerCase());
  }
  const ok = vs.filter((v) => !v.includes('-') && cmp(v, min) >= 0).sort(cmp);
  if (!ok.length) throw new Error(`${id} 找不到 >= ${min} 的稳定版`);
  return ok[0];
}

/** 选依赖组：优先 net8.0-windows / net8.0 / net6.0-windows / netstandard2.0 */
function pickDeps(xml) {
  const groups = [...xml.matchAll(/<group targetFramework="([^"]+)"[^>]*>([\s\S]*?)<\/group>/g)];
  if (!groups.length) return [...xml.matchAll(/<dependency id="([^"]+)" version="([^"]+)"/g)].map((m) => [m[1], m[2]]);

  const pref = ['net8.0-windows', 'net8.0', 'net7.0-windows', 'net6.0-windows', 'netstandard2.0'];
  for (const p of pref) {
    const g = groups.find(([, tfm]) => tfm.toLowerCase().startsWith(p));
    if (g) return [...g[2].matchAll(/<dependency id="([^"]+)" version="([^"]+)"/g)].map((m) => [m[1], m[2]]);
  }
  return [...groups[0][2].matchAll(/<dependency id="([^"]+)" version="([^"]+)"/g)].map((m) => [m[1], m[2]]);
}

async function ensure(id, version) {
  const key = `${id.toLowerCase()}@${version}`.toLowerCase();
  if (done.has(key)) return;
  done.add(key);

  const lower = id.toLowerCase();
  const nuspecUrl = `${FLAT}/${lower}/${version}/${lower}.nuspec`;
  const res = await fetch(nuspecUrl);
  if (!res.ok) throw new Error(`${id} ${version} nuspec HTTP ${res.status}`);
  const xml = await res.text();

  const nupkgUrl = `${FLAT}/${lower}/${version}/${lower}.${version}.nupkg`;
  const out = path.join(FEED, `${lower}.${version}.nupkg`);
  await fs.mkdir(FEED, { recursive: true });
  try {
    await fs.access(out);
  } catch {
    const r = await fetch(nupkgUrl);
    if (!r.ok) throw new Error(`${id} ${version} nupkg HTTP ${r.status}`);
    const buf = Buffer.from(await r.arrayBuffer());
    await fs.writeFile(out, buf);
    console.log(`  ↓ ${id} ${version} (${(buf.length / 1e6).toFixed(1)} MB)`);
  }

  for (const [depId, depRange] of pickDeps(xml)) {
    const v = await resolveVersion(depId, depRange);
    await ensure(depId, v);
  }
}

const roots = process.argv.slice(2);
if (!roots.length) {
  console.error('用法: node fetch-nuget.mjs microsoft.windowsappsdk@1.7.260224002 ...');
  process.exit(1);
}
for (const root of roots) {
  let [id, ver] = root.split('@');
  if (!ver || ver === 'latest') {
    const vs = (await versionsOf(id)).filter((v) => !v.includes('-'));
    ver = vs[vs.length - 1];
  }
  console.log(`解析 ${id} ${ver}`);
  await ensure(id, ver);
}
console.log(`\n本地源就绪：${FEED}（${done.size} 个包）`);
