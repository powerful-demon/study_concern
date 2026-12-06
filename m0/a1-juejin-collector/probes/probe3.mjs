// M0/A1 探针 3：文章页（robots 允许的 /post/ 普通页面）里能稳定读出什么
const UA = 'HongJiInn/0.1';
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function raw(url) {
  const res = await fetch(url, { headers: { 'User-Agent': UA, 'Accept-Language': 'zh-CN,zh;q=0.9' } });
  const body = await res.text();
  console.log(`=== ${url}\nHTTP ${res.status} | ${body.length} chars`);
  return body;
}

// 从官方 sitemap 取一篇，确认「sitemap → 文章页」这条链是通的
const sm = await raw('https://juejin.cn/sitemap/posts/index1.xml');
await sleep(1000);
const ids = [...sm.matchAll(/\/post\/(\d{10,})/g)].map((m) => m[1]);
console.log(`sitemap 里的文章数: ${ids.length}，抽样 id: ${ids[0]}`);

const html = await raw(`https://juejin.cn/post/${ids[0]}`);
await sleep(1000);

const checks = {
  '标题 <h1>': /<h1[^>]*>[\s\S]{2,200}?<\/h1>/.test(html),
  'markdown-body 正文容器': /markdown-body/.test(html),
  '标签链接 /tag/': /\/tag\//.test(html),
  '作者 /user/': /\/user\/\d+/.test(html),
  '阅读时长': /分钟/.test(html),
  '代码块 <pre': /<pre/.test(html),
  'JSON-LD': /application\/ld\+json/.test(html),
  'og:description': /og:description/.test(html),
};

console.log('\n结构信号:');
for (const [k, v] of Object.entries(checks)) console.log(`  ${v ? 'YES' : 'no '}  ${k}`);

const pick = (re) => (html.match(re) || [])[1] || null;
console.log('\n--- 抽样 ---');
console.log('title      :', pick(/<title>([\s\S]*?)<\/title>/));
console.log('og:desc    :', (pick(/og:description"\s+content="([^"]*)"/) || '').slice(0, 120));
console.log('h1         :', (pick(/<h1[^>]*>([\s\S]*?)<\/h1>/) || '').slice(0, 120));

const tagHrefs = [...new Set([...html.matchAll(/href="(\/tag\/[^"]+)"/g)].map((m) => decodeURIComponent(m[1])))];
console.log('页面标签链接:', tagHrefs.slice(0, 12).join(' | ') || '(无)');

// 正文文本粗估：去掉 script/style 后统计 <p> 文本长度
const noScript = html.replace(/<script[\s\S]*?<\/script>/gi, '').replace(/<style[\s\S]*?<\/style>/gi, '');
const paras = [...noScript.matchAll(/<p[^>]*>([\s\S]*?)<\/p>/g)].map((m) => m[1].replace(/<[^>]+>/g, '').trim()).filter(Boolean);
const totalChars = paras.reduce((n, p) => n + p.length, 0);
console.log(`\n<p> 段落数: ${paras.length}，正文合计约 ${totalChars} 字`);
console.log('首段:', (paras.find((p) => p.length > 40) || '').slice(0, 160));

const fs = await import('node:fs/promises');
await fs.mkdir('out', { recursive: true });
await fs.writeFile(`out/post-${ids[0]}.html`, html, 'utf8');
console.log(`\n已存 out/post-${ids[0]}.html`);
