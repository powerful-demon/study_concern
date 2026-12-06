// M0/A1 探针 2：标签页首屏数据是否内嵌在 HTML 里（决定「按标签发现文章」能否只靠普通页面完成）
const UA = 'HongJiInn/0.1';
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function raw(url) {
  const res = await fetch(url, { headers: { 'User-Agent': UA, 'Accept-Language': 'zh-CN,zh;q=0.9' } });
  const body = await res.text();
  console.log(`=== ${url}\nHTTP ${res.status} | ${body.length} chars`);
  return body;
}

const zh = (s) => encodeURIComponent(s);
const tagUrl = `https://juejin.cn/tag/${zh('C语言')}?sort=newest`;
const html = await raw(tagUrl);
await sleep(1000);

const probes = {
  'article_info': /article_info/.test(html),
  'item_id': /item_id/.test(html),
  '__NUXT__': /__NUXT__/.test(html),
  'window.__': /window\.__/.test(html),
  'api.juejin.cn': /api\.juejin\.cn/.test(html),
  '自执行 JSON (application/json)': /type="application\/json"/.test(html),
  'post 链接': /\/post\/\d{10,}/.test(html),
};
console.log('\n信号:');
for (const [k, v] of Object.entries(probes)) console.log(`  ${v ? 'YES' : 'no '}  ${k}`);

const postIds = [...new Set([...html.matchAll(/\/post\/(\d{10,})/g)].map((m) => m[1]))];
console.log(`\nHTML 里出现的 post id 数量: ${postIds.length}`);
console.log(postIds.slice(0, 10).join('\n'));

// 把标签页存下来，人工看首屏到底有什么
const fs = await import('node:fs/promises');
await fs.mkdir('out', { recursive: true });
await fs.writeFile('out/tag-c-language.html', html, 'utf8');
console.log('\n已存 out/tag-c-language.html');
