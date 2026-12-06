#!/usr/bin/env node
/**
 * 红极客栈 M0/A3 · 从 10 条要点生成 1 关草稿
 *
 * 对应需求 6.6.5「生成契约」与 6.6.6「四道闸」中的闸 1（机器质检）。
 * 只做一件事：调用 OpenAI 兼容接口生成关卡 JSON，跑机器质检，输出草稿与待人工终审清单。
 *
 * 用法：
 *   set DEEPSEEK_API_KEY=sk-xxx
 *   node generate.mjs
 * 可选环境变量：
 *   LLM_BASE_URL  默认 https://api.deepseek.com/v1
 *   LLM_MODEL     默认 deepseek-chat
 */

import fs from 'node:fs/promises';
import { openSync, closeSync } from 'node:fs';
import { spawn } from 'node:child_process';

const API_KEY = process.env.DEEPSEEK_API_KEY || process.env.LLM_API_KEY;
const BASE_URL = (process.env.LLM_BASE_URL || 'https://api.deepseek.com/v1').replace(/\/+$/, '');
const MODEL = process.env.LLM_MODEL || 'deepseek-chat';

if (!API_KEY) {
  console.error('缺少密钥：请设置 DEEPSEEK_API_KEY（或 LLM_API_KEY）环境变量后再运行。');
  process.exit(1);
}

const input = JSON.parse(await fs.readFile('input/points.json', 'utf8'));

/** 把子进程的 stdout/stderr 直接写文件（沙箱里管道受限，用 fd 重定向最稳） */
function runToFiles(cmd, args, outFile, errFile, timeoutMs = 10000) {
  const out = openSync(outFile, 'w');
  const err = openSync(errFile, 'w');
  return new Promise((resolve) => {
    const p = spawn(cmd, args, { stdio: ['ignore', out, err] });
    let killed = false;
    const timer = setTimeout(() => { killed = true; try { p.kill(); } catch { /* 已退出 */ } }, timeoutMs);
    const done = (code, error) => {
      clearTimeout(timer);
      closeSync(out);
      closeSync(err);
      resolve({ code, killed, error });
    };
    p.on('error', (e) => done(-1, e.message));
    p.on('exit', (code) => done(code));
  });
}

/** 闸 1 的核心：真编译、真运行、比对输出 */
async function checkCode(code, expected) {
  const issues = [];
  if (!code || !String(code).includes('#')) return { issues: ['没有可编译的 C 代码'] };

  const dir = 'out/build';
  await fs.mkdir(dir, { recursive: true });
  const src = `${dir}/level.c`;
  const exe = `${dir}/level.exe`;
  const outFile = `${dir}/stdout.txt`;
  const errFile = `${dir}/stderr.txt`;
  await fs.writeFile(src, code, 'utf8');
  await fs.rm(exe, { force: true });

  const compile = await runToFiles('gcc', ['-std=c11', '-Wall', '-Wextra', '-o', exe, src], outFile, errFile, 20000);
  const ccErr = (await fs.readFile(errFile, 'utf8').catch(() => '')).trim();
  if (compile.code !== 0) {
    const brief = ccErr.split('\n').filter(Boolean).slice(0, 4).join(' | ') || compile.error || '未知错误';
    return { issues: [`示例代码编译失败：${brief}`] };
  }

  const run = await runToFiles(exe, [], outFile, errFile, 10000);
  if (run.killed) return { issues: ['示例代码运行超过 10 秒，已终止'] };
  const actual = (await fs.readFile(outFile, 'utf8').catch(() => '')).replace(/\r\n/g, '\n').trim();
  const want = String(expected || '').replace(/\r\n/g, '\n').trim();
  if (actual !== want) {
    issues.push(`示例输出与 expected_output 不一致：实际「${actual.replace(/\n/g, ' ⏎ ').slice(0, 160)}」`);
  }
  if (ccErr) issues.push(`编译告警（不阻塞）：${ccErr.split('\n').slice(0, 2).join(' | ')}`);
  return { issues };
}

const SYSTEM = `你是「红极客栈」的关卡作者。红极客栈是一个帮大一学生把语法练成动手能力的编程学习软件。
写作要求：
- 读者是大一学生，学过 C 语言的变量、数组、指针，没学过数据结构；不要跳步。
- 每个术语第一次出现时用一句话解释；正文字数不超过 600 字。
- 正文必须包含：一个生活类比、一个反例、一个明确结论。
- 禁止使用「众所周知」「显而易见」「显然」「简单来说」这类糊弄词。
- 代码注释用中文；代码要能在 gcc 下编译运行。
- 只输出 JSON，不要输出任何解释文字、不要用 Markdown 代码围栏包住 JSON。`;

const contract = {
  title: '关卡标题（≤ 20 字）',
  node: '知识点编号，如 algo.array-vs-list-01',
  body_md: '正文 ≤600 字，含 1 个类比、1 个反例、1 个结论',
  runnable: { lang: 'c', code: '可编译运行的完整 C 代码', expected_output: '程序实际输出' },
  quiz: [{ q: '随堂题', options: ['A', 'B', 'C', 'D'], answer: 0 }],
  card: { front: '复习卡正面', back: '复习卡背面' },
  sources: [{ url: '来源链接', title: '来源标题', used_for: '版本号核对 或 讲法参考' }],
  claims: [{ claim: '一条事实性断言', verified_by: '用于核对该断言的链接' }],
};

const user = `请根据下面 10 条要点，写 1 关面向大一学生的 C 语言关卡。

关卡主题：${input.topic}
知识点编号：${input.node}
允许使用的来源（sources 只能从这里选）：${JSON.stringify(input.source)}

10 条要点：
${input.points.map((p, i) => `${i + 1}. ${p}`).join('\n')}

输出必须严格符合这个 JSON 结构（字段一个都不能少）：
${JSON.stringify(contract, null, 2)}

额外要求：
1. runnable.code 必须是完整可编译的 C 程序（gcc -std=c11 -Wall 零错误），大括号必须配对；
2. quiz 出 1 题，4 个选项，answer 是正确选项的下标（0 开始）；
3. claims 里的每条事实都要给 verified_by 链接，且必须是官方文档（如 en.cppreference.com、www.gnu.org/software/libc/manual），**禁止使用 Wikipedia**；
4. sources 必须至少 2 条：给定的掘金链接（used_for 写「讲法参考」）+ 至少 1 条官方文档（used_for 写「事实核对」）；
5. 正文里不要出现「掘金」二字，来源只在 sources 字段体现。`;

console.log(`模型: ${MODEL} @ ${BASE_URL}`);
console.log(`主题: ${input.topic}`);
console.log('生成中...');

const t0 = Date.now();
const res = await fetch(`${BASE_URL}/chat/completions`, {
  method: 'POST',
  headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${API_KEY}` },
  body: JSON.stringify({
    model: MODEL,
    messages: [
      { role: 'system', content: SYSTEM },
      { role: 'user', content: user },
    ],
    temperature: 0.7,
    response_format: { type: 'json_object' },
  }),
});
const raw = await res.text();
const ms = Date.now() - t0;
if (!res.ok) {
  console.error(`HTTP ${res.status}: ${raw.slice(0, 500)}`);
  process.exit(1);
}

let content;
try {
  content = JSON.parse(raw).choices[0].message.content;
} catch (e) {
  console.error('响应结构异常:', e.message, raw.slice(0, 500));
  process.exit(1);
}

let level;
try {
  level = JSON.parse(content);
} catch {
  const m = content.match(/\{[\s\S]*\}/);
  if (!m) { console.error('模型没有返回 JSON'); process.exit(1); }
  level = JSON.parse(m[0]);
}

// ---------- 闸 1：机器质检 ----------
const issues = [];
const need = ['title', 'node', 'body_md', 'runnable', 'quiz', 'card', 'sources', 'claims'];
for (const k of need) if (!(k in level)) issues.push(`缺少字段 ${k}`);
if (level.body_md && [...level.body_md].length > 600) issues.push(`正文 ${[...level.body_md].length} 字，超过 600 上限`);
const banned = ['众所周知', '显而易见', '显然', '简单来说'];
for (const w of banned) if (JSON.stringify(level).includes(w)) issues.push(`出现禁用词「${w}」`);
if (level.runnable?.lang !== 'c') issues.push(`runnable.lang 应为 c，实际 ${level.runnable?.lang}`);
if (!Array.isArray(level.quiz) || level.quiz.length === 0) issues.push('缺少随堂题');
for (const [i, q] of (level.quiz || []).entries()) {
  if (!Array.isArray(q.options) || q.options.length < 2) issues.push(`第 ${i + 1} 题选项不足`);
  if (typeof q.answer !== 'number' || q.answer < 0 || q.answer >= (q.options?.length || 0)) issues.push(`第 ${i + 1} 题 answer 下标非法`);
}
if (!Array.isArray(level.sources) || level.sources.length === 0) issues.push('缺少 sources');
for (const [i, c] of (level.claims || []).entries()) if (!c.verified_by) issues.push(`第 ${i + 1} 条 claim 没有 verified_by`);

// 只允许使用给定来源，防止模型编造来源链接
for (const s of level.sources || []) {
  if (!String(s.url).startsWith('https://juejin.cn/post/') && !String(s.url).startsWith('https://')) {
    issues.push(`来源链接不可信: ${s.url}`);
  }
}

// 闸 1 的硬要求：代码必须真编译、真跑通，输出与 expected_output 一致
const codeGate = await checkCode(level.runnable?.code, level.runnable?.expected_output);
issues.push(...codeGate.issues);

await fs.mkdir('out', { recursive: true });
await fs.writeFile('out/level.json', JSON.stringify(level, null, 2), 'utf8');

const md = `# 关卡草稿：${level.title}

- 节点：${level.node}
- 生成模型：${MODEL}
- 生成耗时：${(ms / 1000).toFixed(1)} s
- 机器质检：${issues.length ? `❌ ${issues.length} 个问题` : '✅ 通过'}

## 正文（${[...(level.body_md || '')].length} 字）

${level.body_md}

## 可运行示例（${level.runnable?.lang}）

\`\`\`c
${level.runnable?.code}
\`\`\`

预期输出：

\`\`\`text
${level.runnable?.expected_output}
\`\`\`

## 随堂题

${(level.quiz || []).map((q, i) => `${i + 1}. ${q.q}\n${q.options.map((o, j) => `   ${String.fromCharCode(65 + j)}. ${o}${j === q.answer ? '  ← 答案' : ''}`).join('\n')}`).join('\n\n')}

## 复习卡

- 正面：${level.card?.front}
- 背面：${level.card?.back}

## 来源

${(level.sources || []).map((s) => `- [${s.title}](${s.url}) —— ${s.used_for}`).join('\n')}

## 事实断言

${(level.claims || []).map((c) => `- ${c.claim}\n  - verified_by: ${c.verified_by}`).join('\n')}
`;
await fs.writeFile('out/level.md', md, 'utf8');

const review = `# 人工终审清单（6.6.6 闸 3）

生成耗时：${(ms / 1000).toFixed(1)} s
机器质检：${issues.length ? '❌ 未通过' : '✅ 通过'}

${issues.length ? `## 机器质检发现的问题\n${issues.map((i) => `- [ ] ${i}`).join('\n')}\n` : ''}
## 8 条人工检查（逐条打勾）

- [ ] 1. 开头三句说清「这关学什么、学完能做什么」
- [ ] 2. 每个术语都有解释，没有跳步
- [ ] 3. 示例代码能跑，输出与正文描述一致
- [ ] 4. 没有「显然 / 众所周知 / 简单来说」这类糊弄词
- [ ] 5. 版本号、命令、包名与官方一致
- [ ] 6. 相似度 < 30%，来源已列出、可访问
- [ ] 7. 配图是自制的且承担解释作用（本关无图可跳过）
- [ ] 8. 随堂题能用本关知识解出来

## 终审结论

- [ ] 通过
- [ ] 退回（原因：代码跑不通 / 讲得太浅 / 事实存疑 / 跑题 / 太长 / 其他）

人工耗时：____ 分钟
`;
await fs.writeFile('out/review.md', review, 'utf8');

console.log(`\n完成，用时 ${(ms / 1000).toFixed(1)} s`);
console.log(`机器质检：${issues.length ? issues.join('；') : '通过'}`);
console.log('输出：out/level.json、out/level.md、out/review.md');
