// M0/A1 探针 4：文章页里到底有没有「标签」信号（决定能否按标签过滤）
import fs from 'node:fs/promises';

const file = (await fs.readdir('out')).find((f) => f.startsWith('post-'));
const html = await fs.readFile(`out/${file}`, 'utf8');
console.log('文件:', file, html.length, 'chars');

// 1) JSON-LD 全文
const lds = [...html.matchAll(/<script[^>]*application\/ld\+json[^>]*>([\s\S]*?)<\/script>/g)].map((m) => m[1].trim());
console.log(`\nJSON-LD 块数: ${lds.length}`);
lds.forEach((ld, i) => console.log(`--- ld[${i}] ---\n${ld.slice(0, 700)}`));

// 2) 所有含 tag/topic/category 的属性名
const keys = [...new Set([...html.matchAll(/"([a-zA-Z_]*(?:tag|Tag|topic|Topic|category|Category)[a-zA-Z_]*)"\s*:/g)].map((m) => m[1]))];
console.log('\n可能相关的 JSON 字段名:', keys.join(', ') || '(无)');

// 3) 关键词是否出现在正文里（人工发布的标签通常也会以文字出现）
for (const kw of ['C语言', '后端', '前端', '算法', '数据结构']) {
  console.log(`正文含「${kw}」: ${html.includes(kw)}`);
}

// 4) 文章正文范围：markdown-body 到结束标签的粗定位
const start = html.indexOf('markdown-body');
console.log('\nmarkdown-body 位置:', start);
if (start > 0) {
  const seg = html.slice(start, start + 100000);
  const endIdx = seg.indexOf('</article>') > 0 ? seg.indexOf('</article>') : seg.search(/<div[^>]*class="[^"]*(?:author|comment|footer)[^"]*"/);
  console.log('正文区疑似长度:', endIdx > 0 ? endIdx : '(未找到结束边界)');
  console.log('正文区开头:', seg.slice(0, 200).replace(/\s+/g, ' '));
}

// 5) 页面里有没有「文章标签」这种人可见的段落（找 "标签" 二字附近）
const idx = html.indexOf('标签');
console.log('\n首次出现「标签」二字位置:', idx, idx > 0 ? html.slice(idx - 80, idx + 120).replace(/\s+/g, ' ') : '');
