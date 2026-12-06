import fs from 'node:fs';
import path from 'node:path';
import { fixturesDir, HttpError } from './db.mjs';

export function llmConfig() {
  const apiKey = process.env.DEEPSEEK_API_KEY || process.env.LLM_API_KEY || '';
  const baseUrl = (process.env.LLM_BASE_URL || 'https://api.deepseek.com/v1').replace(/\/+$/, '');
  const model = process.env.LLM_MODEL || 'deepseek-chat';
  const fixtureMode = Boolean(process.env.HONGJI_LLM_FIXTURE);
  return {
    apiKey,
    baseUrl,
    model,
    fixtureMode,
    configured: Boolean(apiKey),
    provider: fixtureMode ? 'fixture' : apiKey ? 'deepseek' : 'missing',
  };
}

/** 只在测试模式（HONGJI_ALLOW_FIXTURE=1）下允许指定 fixture 文件名，避免生产路径读任意文件。 */
export function resolveFixture(name) {
  if (process.env.HONGJI_ALLOW_FIXTURE !== '1') {
    throw new HttpError(400, 'FIXTURE_NOT_ALLOWED', '当前不是测试模式，不能使用 fixture');
  }
  const file = path.basename(String(name || 'scope.json'));
  const full = path.join(fixturesDir, file);
  if (!full.startsWith(fixturesDir) || !fs.existsSync(full)) {
    throw new HttpError(404, 'FIXTURE_NOT_FOUND', `找不到 fixture：${file}`);
  }
  return JSON.parse(fs.readFileSync(full, 'utf8'));
}

const SYSTEM = `你是「红极客栈」的关卡作者。红极客栈是一个帮大一学生把语法练成动手能力的编程学习软件。
写作要求：
- 读者是大一学生，学过 C 语言的变量、数组、指针，没学过数据结构；不要跳步。
- 每个术语第一次出现时用一句话解释；正文字数不超过 600 字。
- 正文必须包含：一个生活类比、一个反例、一个明确结论。
- 禁止使用「众所周知」「显而易见」「显然」「简单来说」这类糊弄词。
- 代码注释用中文；代码要能在 gcc -std=c11 下编译运行，程序输出必须与 expected_output 逐字一致。
- 只输出 JSON，不要输出任何解释文字、不要用 Markdown 代码围栏包住 JSON。`;

export function buildPrompt({ targetLevel, source, points }) {
  const contract = {
    title: '关卡标题（4–40 字）',
    node: '必须是目标关卡 id',
    body_md: '正文 ≤600 字，含 1 个类比、1 个反例、1 个结论',
    runnable: { lang: 'c', code: '可编译运行的完整 C 代码', expected_output: '程序实际输出' },
    quiz: [{ q: '随堂题', options: ['A', 'B', 'C', 'D'], answer: 0 }],
    card: { front: '复习卡正面', back: '复习卡背面' },
    sources: [{ url: '来源链接', title: '来源标题', used_for: '讲法参考 或 事实核对' }],
    claims: [{ claim: '一条事实性断言', verified_by: '官方文档链接' }],
  };

  return `请根据下面的来源摘要与 3 条要点，写 1 关面向大一学生的 C 语言关卡。

目标关卡：
- 知识点编号（node，必须原样使用）：${targetLevel.id}
- 关卡标题（可改写，但主题不能变）：${targetLevel.title}

来源（只作为讲法参考，不要照抄原文）：
- URL：${source.url}
- 标题：${source.title}
- 站点：${source.site || new URL(source.url).hostname}
- 摘要：${source.summary || '（没有摘要）'}

3 条要点：
${(points || []).map((point, index) => `${index + 1}. ${point}`).join('\n')}

输出必须严格符合这个 JSON 结构（字段一个都不能少）：
${JSON.stringify(contract, null, 2)}

额外硬要求：
1. node 必须是 ${targetLevel.id}，不能编造别的编号；
2. body_md 用 Markdown，但要控制在 600 字以内，并明确出现「类比」「反例」「结论」三个词（作为小标题或句子都行）；
3. runnable.code 必须是完整可编译的 C 程序（gcc -std=c11 -Wall 零错误），大括号必须配对；
4. expected_output 必须与程序真实输出逐字一致；
5. quiz 出 1 道题，4 个选项，answer 是正确选项的下标（0 开始）；
6. sources 至少 2 条：上面给的来源 URL（used_for 写「讲法参考」）+ 至少 1 条官方文档（cppreference.com / gnu.org / man7.org，used_for 写「事实核对」）；
7. claims 至少 1 条，每条 verified_by 必须是官方文档链接，**禁止使用 Wikipedia**；
8. 正文里不要出现「掘金」二字，来源只放在 sources 字段。`;
}

function stripJsonFence(text) {
  const trimmed = String(text || '').trim();
  const fenced = trimmed.match(/```(?:json)?\s*([\s\S]*?)```/i);
  const candidate = fenced ? fenced[1].trim() : trimmed;
  try {
    return JSON.parse(candidate);
  } catch {
    const match = candidate.match(/\{[\s\S]*\}/);
    if (!match) throw new Error('模型没有返回 JSON');
    return JSON.parse(match[0]);
  }
}

/**
 * 生成 1 关草稿。默认走 OpenAI 兼容接口（DeepSeek）；
 * HONGJI_LLM_FIXTURE=1 时改用本地 fixture（测试替身，界面与日志会明确标注，不冒充 AI 生成）。
 */
export async function generateDraft({ targetLevel, source, points, fixtureName }) {
  const config = llmConfig();
  const startedAt = Date.now();

  if (config.fixtureMode) {
    const payload = resolveFixture(fixtureName || 'scope.json');
    return {
      payload,
      provider: 'fixture',
      model: 'fixture（测试替身，非 AI 生成）',
      ms: Date.now() - startedAt,
    };
  }

  if (!config.apiKey) {
    throw new HttpError(
      400,
      'NO_LLM_KEY',
      '没有配置模型密钥：设置 DEEPSEEK_API_KEY（或 LLM_API_KEY）后重启工作台。',
      `默认端点 ${config.baseUrl}，模型 ${config.model}`);
  }

  const response = await fetch(`${config.baseUrl}/chat/completions`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${config.apiKey}`,
    },
    body: JSON.stringify({
      model: config.model,
      messages: [
        { role: 'system', content: SYSTEM },
        { role: 'user', content: buildPrompt({ targetLevel, source, points }) },
      ],
      temperature: 0.6,
      response_format: { type: 'json_object' },
    }),
    signal: AbortSignal.timeout(90_000),
  });

  const raw = await response.text();
  if (!response.ok) {
    throw new HttpError(502, 'LLM_HTTP_ERROR', `模型接口返回 HTTP ${response.status}`,
      raw.slice(0, 500));
  }

  let content;
  try {
    content = JSON.parse(raw).choices[0].message.content;
  } catch {
    throw new HttpError(502, 'LLM_BAD_RESPONSE', '模型响应结构异常', raw.slice(0, 500));
  }

  let payload;
  try {
    payload = stripJsonFence(content);
  } catch (error) {
    throw new HttpError(502, 'LLM_BAD_JSON', `模型没有返回合法 JSON：${error.message}`, String(content).slice(0, 800));
  }

  return {
    payload,
    provider: 'deepseek',
    model: config.model,
    ms: Date.now() - startedAt,
  };
}
