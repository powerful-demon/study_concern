// M0/A1 探针：只读，不写业务数据。目的：确认「按标签发现文章」的合规路径。
// 规则：UA 标识 HongJiInn/0.1，单线程，每次请求间隔 >= 1000ms。
const UA = 'HongJiInn/0.1';
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function get(url) {
  const t0 = Date.now();
  const res = await fetch(url, {
    headers: { 'User-Agent': UA, 'Accept-Language': 'zh-CN,zh;q=0.9' },
    redirect: 'follow',
  });
  const body = await res.text();
  console.log(`\n=== ${url}`);
  console.log(`HTTP ${res.status} | ${body.length} chars | ${Date.now() - t0} ms | ct=${res.headers.get('content-type')}`);
  return { status: res.status, body, headers: res.headers };
}

const tagSm = await get('https://juejin.cn/sitemap/tag/index1.xml');
await sleep(1000);

// 标签 sitemap 里到底是标签页还是文章？
const locs = [...tagSm.body.matchAll(/<loc>(.*?)<\/loc>/g)].map((m) => m[1]);
console.log(`\n<loc> 数量: ${locs.length}`);
console.log('前 10 条:');
locs.slice(0, 10).forEach((u) => console.log('  ' + u));

// 看标签 sitemap 有没有 lastmod/priority 之外的字段（判断是否包含标签名）
console.log('\n是否含 /tag/:', tagSm.body.includes('/tag/'));
console.log('是否含 /post/:', tagSm.body.includes('/post/'));
console.log('\n原始前 600 字符:\n' + tagSm.body.slice(0, 600));
