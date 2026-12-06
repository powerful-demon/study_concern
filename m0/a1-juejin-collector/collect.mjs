#!/usr/bin/env node
/**
 * 红极客栈 M0/A1 · 掘金内容可得性采集器
 *
 * 合规设计（每一项都对应实测结论，见 docs/需求文档-v0.6.md 11.7）：
 *  1. 先读 robots.txt，本脚本只访问其中未 Disallow 的路径：/sitemap/ 与 /post/；
 *  2. 只走普通网页（官方 sitemap 发现 + 文章页 HTML），不调 any 内部/非官方接口；
 *  3. 不携带 Cookie、不登录、不伪造 token、不绕验证码；
 *  4. UA 固定为 HongJiInn/0.1，单线程，请求间隔 >= 1000ms；
 *  5. 只存「标题 / 官方摘要 / 结构要点 / 代码块数量」用于质量评估，不落全文。
 *
 * 用法：
 *   node collect.mjs --scan 120 --target 20 --keyword C语言,指针,数组,结构体,内存
 *   node collect.mjs --urls seeds.txt --target 20
 */

import fs from 'node:fs/promises';

const UA = 'HongJiInn/0.1';
const ORIGIN = 'https://juejin.cn';
const GAP_MS = 1000;                 // 限速：<= 1 req/s
const args = Object.fromEntries(process.argv.slice(2).reduce((acc, cur, i, arr) => {
  if (cur.startsWith('--')) acc.push([cur.slice(2), arr[i + 1] && !arr[i + 1].startsWith('--') ? arr[i + 1] : true]);
  return acc;
}, []));

const SCAN_MAX = Number(args.scan || 120);
const SKIP = Number(args.skip || 0);
const TARGET = Number(args.target || 20);
const OUT = String(args.out || 'articles');
const KEYWORDS = String(args.keyword || 'C语言,C 语言,指针,数组,结构体,链表,内存,malloc').split(',');
// 反例词：命中这些说明是别的语言/领域，关键词预筛精度低时必须靠它兜住
const EXCLUDE = String(args.exclude || '').split(',').map((s) => s.trim()).filter(Boolean);
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let reqCount = 0;
const t0 = Date.now();

/** 单次 GET：统一 UA、计数、限速由调用方保证 */
async function get(path) {
  const url = path.startsWith('http') ? path : ORIGIN + path;
  reqCount += 1;
  const res = await fetch(url, {
    headers: { 'User-Agent': UA, 'Accept-Language': 'zh-CN,zh;q=0.9' },
    redirect: 'follow',
  });
  const body = await res.text();
  if (reqCount > 1) await sleep(GAP_MS);
  return { url, status: res.status, body };
}

/** 读 robots.txt，确认本脚本要用的路径没有被禁（不替代对用户协议的人工判断） */
async function checkRobots() {
  const { status, body } = await get('/robots.txt');
  const disallow = body.split('\n').map((l) => l.trim())
    .filter((l) => /^Disallow:/i.test(l)).map((l) => l.split(':')[1].trim()).filter(Boolean);
  const blocked = ['/post/', '/sitemap/'].filter((p) => disallow.some((d) => d !== '/' && p.startsWith(d)));
  console.log(`robots.txt HTTP ${status}；Disallow ${disallow.length} 条；本次要用的路径 ${blocked.length ? '被禁: ' + blocked.join(',') : '未被禁'}`);
  if (blocked.length) throw new Error('robots 禁止访问，终止');
  return disallow;
}

/** 从官方 sitemap 按「新→旧」顺序取文章 id（sitemap 是平台主动提供给爬虫的入口） */
async function discoverFromSitemap(limit) {
  const index = await get('/sitemap/posts/index.xml');
  const parts = [...index.body.matchAll(/<loc>([^<]*index\d+\.xml)<\/loc>/g)].map((m) => m[1]);
  const ids = [];
  for (const part of parts) {
    if (ids.length >= limit) break;
    const { body } = await get(part);
    for (const m of body.matchAll(/\/post\/(\d{10,})/g)) {
      ids.push(m[1]);
      if (ids.length >= limit) break;
    }
  }
  return { ids, parts: parts.length };
}

const strip = (s) => s.replace(/<script[\s\S]*?<\/script>/gi, ' ').replace(/<style[\s\S]*?<\/style>/gi, ' ')
  .replace(/<[^>]+>/g, ' ').replace(/&nbsp;/g, ' ').replace(/&amp;/g, '&').replace(/&lt;/g, '<')
  .replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/\s+/g, ' ').trim();
const unescapeJson = (s) => { try { return JSON.parse('"' + s.replace(/"/g, '\\"') + '"'); } catch { return s; } };

/** 解析一篇 /post/{id} 普通页面 */
function parseArticle(html, id) {
  const head = html.match(/<h1[^>]*>([\s\S]*?)<\/h1>/);
  const ldRaw = html.match(/application\/ld\+json[^>]*>([\s\S]*?)<\/script>/);
  let ld = null;
  try { ld = ldRaw ? JSON.parse(ldRaw[1].trim())[0] : null; } catch { /* 结构变化时降级 */ }

  const bodyStart = html.indexOf('<div class="markdown-body');
  const bodyEnd = html.indexOf('</article>', bodyStart);
  const bodyHtml = bodyStart > 0 ? html.slice(bodyStart, bodyEnd > 0 ? bodyEnd : bodyStart + 80000) : '';

  const headings = [...bodyHtml.matchAll(/<h[23][^>]*>([\s\S]*?)<\/h[23]>/g)]
    .map((m) => strip(m[1])).filter((h) => h.length >= 2 && h.length <= 80);
  const codeBlocks = (bodyHtml.match(/<pre/g) || []).length;
  const bodyText = strip(bodyHtml);

  return {
    id,
    url: `${ORIGIN}/post/${id}`,
    title: strip(head ? head[1] : (ld?.headline || '')),
    summary: (ld?.description || '').trim(),
    author: ld?.author?.name || '',
    publishedAt: ld?.datePublished || '',
    headings: [...new Set(headings)].slice(0, 12),
    codeBlocks,
    bodyChars: bodyText.length,
    excerpt: bodyText.slice(0, 240),
  };
}

/** 质量预筛：标题或正文命中 C 语言相关关键词，且像一篇技术文 */
function looksRelevant(a) {
  const hay = `${a.title} ${a.summary} ${a.excerpt} ${a.headings.join(' ')}`;
  if (EXCLUDE.some((k) => hay.includes(k))) return false;
  return KEYWORDS.some((k) => hay.includes(k.trim())) && a.bodyChars > 500 && a.title.length >= 6;
}

async function main() {
  await checkRobots();

  let ids;
  if (args.urls) {
    const text = await fs.readFile(String(args.urls), 'utf8');
    ids = [...new Set([...text.matchAll(/(?:post\/|^)(\d{10,})/gm)].map((m) => m[1]))];
    console.log(`从 seeds 读到 ${ids.length} 个文章 id`);
  } else {
    const disc = await discoverFromSitemap(SCAN_MAX + SKIP);
    ids = disc.ids.slice(SKIP);
    console.log(`sitemap 共 ${disc.parts} 个分片；跳过前 ${SKIP} 个，取 ${ids.length} 个 id`);
  }

  const picked = [];
  const rejected = [];
  for (const id of ids) {
    if (picked.length >= TARGET) break;
    const { status, body } = await get(`/post/${id}`);
    if (status !== 200) { rejected.push({ id, reason: `HTTP ${status}` }); continue; }
    const a = parseArticle(body, id);
    if (looksRelevant(a)) {
      picked.push(a);
      console.log(`  [${picked.length}/${TARGET}] ${a.title.slice(0, 40)}${a.title.length > 40 ? '…' : ''}  ${a.bodyChars} 字 / ${a.codeBlocks} 个代码块`);
    } else {
      rejected.push({ id, reason: '不相关或过短', title: a.title });
    }
  }

  const meta = {
    ua: UA, gapMs: GAP_MS, requests: reqCount, seconds: Math.round((Date.now() - t0) / 1000),
    scanned: reqCount - 1, target: TARGET, matched: picked.length, skip: SKIP,
    keywords: KEYWORDS, exclude: EXCLUDE, ranAt: new Date().toISOString(),
  };
  await fs.mkdir('out', { recursive: true });
  await fs.writeFile(`out/${OUT}.json`, JSON.stringify({ meta, articles: picked, rejected }, null, 2), 'utf8');

  const md = [
    `# A1 采集结果（${picked.length} 篇）`, '',
    `- 时间：${meta.ranAt}；请求数：${meta.requests}；耗时：${meta.seconds}s；UA：${UA}；间隔：${GAP_MS}ms`,
    `- 关键词：${KEYWORDS.join(' / ')}`,
    `- 扫描 ${meta.scanned} 篇，命中 ${picked.length} 篇`, '',
    '| # | 标题 | 作者 | 正文字数 | 代码块 | 要点数 |',
    '| --- | --- | --- | --- | --- | --- |',
    ...picked.map((a, i) => `| ${i + 1} | ${a.title.replace(/\|/g, '\\|')} | ${a.author} | ${a.bodyChars} | ${a.codeBlocks} | ${a.headings.length} |`),
    '', '## 逐篇摘要与要点', '',
    ...picked.flatMap((a, i) => [
      `### ${i + 1}. ${a.title}`,
      `- 链接：${a.url}`,
      `- 摘要：${a.summary || '（页面未提供摘要）'}`,
      `- 结构要点：${a.headings.length ? a.headings.join(' / ') : '（无小标题）'}`,
      `- 开头：${a.excerpt.slice(0, 120)}…`, '',
    ]),
  ].join('\n');
  await fs.writeFile('out/review.md', md, 'utf8');

  console.log(`\n完成：扫描 ${meta.scanned} 篇，命中 ${picked.length}/${TARGET}，请求 ${reqCount} 次，用时 ${meta.seconds}s`);
  console.log('输出：out/articles.json、out/review.md');
}

main().catch((e) => { console.error('失败:', e.message); process.exitCode = 1; });
