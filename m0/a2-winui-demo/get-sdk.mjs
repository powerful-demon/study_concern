// A2 环境准备 1/2：用 Node 下载 .NET 8 SDK（系统的 schannel TLS 不可用，PowerShell/curl 下不动）
import fs from 'node:fs/promises';

const META = 'https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/8.0/releases.json';
const meta = await (await fetch(META)).json();
const latest = meta['latest-sdk'];
const rel = meta.releases.find((r) => r.sdk.version === latest) || meta.releases[0];
const sdk = rel.sdk;
const file = sdk.files.find((f) => f.rid === 'win-x64' && f.name.endsWith('.zip'));
console.log(`最新 SDK: ${sdk.version} (${rel.releaseVersion})`);
console.log(`下载: ${file.url} (${(file.size / 1e6).toFixed(0)} MB)`);

const res = await fetch(file.url);
if (!res.ok) throw new Error(`HTTP ${res.status}`);
const buf = Buffer.from(await res.arrayBuffer());
await fs.mkdir('../../.tools', { recursive: true });
await fs.writeFile('../../.tools/dotnet-sdk.zip', buf);
console.log(`已保存 .tools/dotnet-sdk.zip，${(buf.length / 1e6).toFixed(0)} MB`);
