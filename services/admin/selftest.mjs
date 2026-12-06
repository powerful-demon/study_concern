#!/usr/bin/env node
/**
 * W6 内容管线自检（不依赖网络 / 不依赖模型密钥 / 不写正式数据库）。
 *
 * 覆盖：
 *  - 工作台只绑 127.0.0.1；
 *  - fixture 来源抓取、fixture 生成、闸 1 真编译/真运行；
 *  - /api/publish 403、无跳过/批量接口；
 *  - 未勾选 claims / 8 条清单时通过被拒；
 *  - 通过后 level 变 approved、来源/随堂题写入；
 *  - 坏代码草稿闸 1 不通过且不能通过终审；
 *  - 退回必须用固定 6 标签之一；稍后不改状态。
 *
 * 运行：node services/admin/selftest.mjs
 */

import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';

import { createAdminServer } from './server.mjs';
import { repoRoot, REJECT_TAGS, resolveDbPath } from './lib/db.mjs';

const adminDir = path.join(repoRoot, 'services', 'admin');
const workDir = path.join(repoRoot, '.dsh', 'w6-selftest');
const tempDb = path.join(workDir, 'hongji.db');

process.env.HONGJI_LLM_FIXTURE = '1';
process.env.HONGJI_ALLOW_FIXTURE = '1';
process.env.HONGJI_FETCH_FIXTURE = path.join(adminDir, 'fixtures', 'source.json');

let failures = 0;
let checks = 0;

function ok(name, condition, detail = '') {
  checks++;
  if (condition) {
    console.log(`  ✓ ${name}${detail ? ` — ${detail}` : ''}`);
  } else {
    failures++;
    console.log(`  ✗ ${name}${detail ? ` — ${detail}` : ''}`);
  }
}

function assert(condition, message) {
  if (!condition) throw new Error(message);
}

async function request(base, method, pathname, body, expectedStatus = 200) {
  const response = await fetch(`${base}${pathname}`, {
    method,
    headers: body ? { 'Content-Type': 'application/json' } : undefined,
    body: body ? JSON.stringify(body) : undefined,
  });
  let data = null;
  try { data = await response.json(); } catch { /* 静态页 / 空响应 */ }
  assert(response.status === expectedStatus,
    `${method} ${pathname} 期望 HTTP ${expectedStatus}，实际 ${response.status}：${JSON.stringify(data).slice(0, 300)}`);
  return { status: response.status, data };
}

async function main() {
  console.log('W6 内容管线自检');
  console.log(`源数据库: ${resolveDbPath()}`);

  fs.mkdirSync(workDir, { recursive: true });
  fs.copyFileSync(resolveDbPath(), tempDb);
  console.log(`临时数据库: ${tempDb}`);

  const { server, db } = createAdminServer({ dbPath: tempDb });
  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
  const port = server.address().port;
  const base = `http://127.0.0.1:${port}`;
  let mockLlm = null;
  console.log(`工作台: ${base}/admin\n`);

  try {
    // 1. 绑定与页面
    ok('只绑 127.0.0.1', server.address().address === '127.0.0.1', server.address().address);
    const page = await fetch(`${base}/admin`);
    ok('GET /admin 返回 200', page.status === 200);
    const html = await page.text();
    ok('页面含「内容工作台」', html.includes('内容工作台'));
    const health = (await request(base, 'GET', '/api/health')).data;
    ok('health 显示 fixture 模式', health.llm.fixture === true, health.llm.provider);
    ok('health 显示闸 1 模式', health.gate.mode === 'local' || health.gate.mode === 'docker', health.gate.mode);
    ok('health 记录可退回标签 6 个', health.rejectTags.length === 6);

    const levels = (await request(base, 'GET', '/api/levels')).data.levels;
    ok('题库 30 关槽位齐全', levels.length === 30, `${levels.length} 关`);

    // 2. 无后门
    const publish = await request(base, 'POST', '/api/publish', { draftId: 1 }, 403);
    ok('直接发布接口 403', publish.data.error === 'FORBIDDEN');
    const skip = await request(base, 'POST', '/api/drafts/1/skip', {}, 403);
    ok('跳过终审接口 403', skip.data.error === 'FORBIDDEN');
    const batch = await request(base, 'POST', '/api/batch-approve', {}, 403);
    ok('批量通过接口 403', batch.data.error === 'FORBIDDEN');

    // 3. fixture 抓取
    const fetched = (await request(base, 'POST', '/api/fetch', {
      url: 'https://en.cppreference.com/w/c/language/scope',
    })).data.source;
    ok('fixture 抓取返回标题/摘要', Boolean(fetched.title) && Boolean(fetched.summary), fetched.title);
    ok('fixture 抓取明确标注未访问网络', String(fetched.note || '').includes('fixture'));

    // 4. 生成有效草稿 + 闸 1
    const generated = (await request(base, 'POST', '/api/generate', {
      targetLevelId: 'c.var-02',
      source: fetched,
      points: [
        '块作用域从声明处开始，到代码块结束',
        '内层同名变量会遮蔽外层变量',
        '自动变量随代码块进出而创建和销毁',
      ],
      fixtureName: 'scope.json',
    })).data;
    const draft = generated.draft;
    ok('草稿已落库', Number.isInteger(draft.id) && draft.status === 'draft', `#${draft.id}`);
    ok('生成来源标注为 fixture', generated.generation.provider === 'fixture', generated.generation.model);
    ok('闸 1 通过', draft.gate.ok === true, draft.gate.summary);
    ok('闸 1 真的跑过编译与运行', draft.gate.items.some((item) => item.key === 'compile' && item.ok)
      && draft.gate.items.some((item) => item.key === 'runtime' && item.ok));
    ok('相似度 < 30%', draft.gate.similarity < 30, `${draft.gate.similarity}%`);

    // 5. 未完成人工核对不能通过
    const noChecks = await request(base, 'POST', `/api/drafts/${draft.id}/approve`, {}, 422);
    ok('未勾 claims / 清单时通过被拒', noChecks.data.error === 'CLAIMS_NOT_VERIFIED');
    const partial = await request(base, 'POST', `/api/drafts/${draft.id}/approve`, {
      checkedClaims: draft.payload.claims.map(() => true),
      checkedSources: draft.payload.sources.map(() => false),
      checklist: { opening: true },
    }, 422);
    ok('来源未确认时通过被拒', partial.data.error === 'SOURCES_NOT_VERIFIED');

    // 6. 完整核对后通过
    const allTrue = draft.payload.claims.map(() => true);
    const allSources = draft.payload.sources.map(() => true);
    const checklist = {
      opening: true, terms: true, code: true, banned: true,
      facts: true, similarity: true, images: true, quiz: true,
    };
    const approved = (await request(base, 'POST', `/api/drafts/${draft.id}/approve`, {
      checkedClaims: allTrue,
      checkedSources: allSources,
      checklist,
    })).data;
    ok('通过后 draft 状态 approved', approved.draft.status === 'approved');
    ok('通过后 level 状态 approved', approved.level.status === 'approved', `version ${approved.level.version}`);

    const levelRow = db.prepare('SELECT status, body_md, runnable_json FROM level WHERE id = ?').get('c.var-02');
    ok('level 正文已替换', String(levelRow.body_md).includes('生命周期') || String(levelRow.body_md).includes('门牌'),
      `${[...levelRow.body_md].length} 字`);
    const runnable = JSON.parse(levelRow.runnable_json);
    ok('level 可运行示例已替换', runnable.lang === 'c' && runnable.code.includes('int main'));
    const sourceCount = db.prepare('SELECT COUNT(*) AS n FROM level_source WHERE level_id = ?').get('c.var-02').n;
    ok('来源写入 2 条', Number(sourceCount) === 2, `${sourceCount} 条`);
    const quizCount = db.prepare('SELECT COUNT(*) AS n FROM level_quiz WHERE level_id = ?').get('c.var-02').n;
    ok('随堂题写入 1 道', Number(quizCount) === 1, `${quizCount} 道`);
    const approveReview = db.prepare(`
      SELECT action FROM content_review WHERE target_type = 'level' AND target_id = 'c.var-02' ORDER BY id DESC LIMIT 1
    `).get();
    ok('content_review 记录 approve', approveReview?.action === 'approve');

    // 7. 坏代码草稿：闸 1 拦截，不能通过
    const badDraft = (await request(base, 'POST', '/api/generate', {
      targetLevelId: 'c.var-02',
      source: fetched,
      points: ['坏的示例代码', '闸 1 必须拦下', '不能靠人工点通过绕过'],
      fixtureName: 'scope-bad-code.json',
    })).data.draft;
    ok('坏代码草稿闸 1 不通过', badDraft.gate.ok === false, badDraft.gate.summary);
    ok('坏代码草稿编译项为 ✗', badDraft.gate.items.some((item) => item.key === 'compile' && !item.ok));
    const badApprove = await request(base, 'POST', `/api/drafts/${badDraft.id}/approve`, {
      checkedClaims: badDraft.payload.claims.map(() => true),
      checkedSources: badDraft.payload.sources.map(() => true),
      checklist,
    }, 409);
    ok('坏代码草稿不能通过终审', badApprove.data.error === 'GATE_NOT_PASSED');

    // 8. 稍后 / 退回
    const later = (await request(base, 'POST', `/api/drafts/${badDraft.id}/later`, {})).data;
    ok('稍后动作不改变草稿状态', later.ok === true && later.status === 'draft');
    const badTag = await request(base, 'POST', `/api/drafts/${badDraft.id}/reject`, { tag: '随便写的理由' }, 400);
    ok('退回原因必须在固定 6 标签内', badTag.data.error === 'BAD_REJECT_TAG');
    const rejected = (await request(base, 'POST', `/api/drafts/${badDraft.id}/reject`, {
      tag: REJECT_TAGS[0],
      note: '自检：代码编译不过',
    })).data.draft;
    ok('退回成功且记录标签', rejected.status === 'rejected');
    const rejectReview = db.prepare(`
      SELECT action, reject_tag FROM content_review WHERE target_id = 'c.var-02' ORDER BY id DESC LIMIT 1
    `).get();
    ok('content_review 记录 reject + 标签', rejectReview?.action === 'reject' && rejectReview?.reject_tag === REJECT_TAGS[0]);
    const levelAfterReject = db.prepare('SELECT body_md FROM level WHERE id = ?').get('c.var-02');
    ok('退回不改动已通过的 level', levelAfterReject.body_md === levelRow.body_md);

    // 9. 真实 OpenAI 兼容客户端路径：本地 mock 端点，验证鉴权头/请求体/响应解析（不联网、不需要真 key）
    const fixturePayload = JSON.parse(fs.readFileSync(path.join(adminDir, 'fixtures', 'scope.json'), 'utf8'));
    let mockRequest = null;
    mockLlm = http.createServer((req, res) => {
      const chunks = [];
      req.on('data', (chunk) => chunks.push(chunk));
      req.on('end', () => {
        mockRequest = {
          authorization: req.headers.authorization,
          body: JSON.parse(Buffer.concat(chunks).toString('utf8')),
        };
        res.writeHead(200, { 'Content-Type': 'application/json' });
        res.end(JSON.stringify({
          choices: [{ message: { content: JSON.stringify(fixturePayload) } }],
        }));
      });
    });
    await new Promise((resolve) => mockLlm.listen(0, '127.0.0.1', resolve));

    const savedEnv = {
      fixture: process.env.HONGJI_LLM_FIXTURE,
      allow: process.env.HONGJI_ALLOW_FIXTURE,
      key: process.env.DEEPSEEK_API_KEY,
      baseUrl: process.env.LLM_BASE_URL,
      model: process.env.LLM_MODEL,
    };
    delete process.env.HONGJI_LLM_FIXTURE;
    delete process.env.HONGJI_ALLOW_FIXTURE;
    delete process.env.DEEPSEEK_API_KEY;
    process.env.LLM_BASE_URL = `http://127.0.0.1:${mockLlm.address().port}/v1`;
    process.env.LLM_MODEL = 'mock-model';

    const noKey = await request(base, 'POST', '/api/generate', {
      targetLevelId: 'c.var-02',
      source: fetched,
      points: ['无 key 必须明确报错', '不能伪造内容', '界面显示未配置'],
    }, 400);
    ok('没有密钥时明确拒绝生成', noKey.data.error === 'NO_LLM_KEY');

    process.env.DEEPSEEK_API_KEY = 'test-key';
    const realPath = (await request(base, 'POST', '/api/generate', {
      targetLevelId: 'c.var-02',
      source: fetched,
      points: ['走 OpenAI 兼容协议', '鉴权头必须带 Bearer', '响应 JSON 要能解析'],
    })).data;
    ok('OpenAI 兼容客户端路径可生成', realPath.generation.provider === 'deepseek' && realPath.generation.model === 'mock-model');
    ok('请求带 Bearer 鉴权头', mockRequest?.authorization === 'Bearer test-key');
    ok('请求使用 JSON 模式与目标 node',
      mockRequest?.body?.response_format?.type === 'json_object'
      && mockRequest?.body?.messages?.some((message) => String(message.content).includes('c.var-02')));
    ok('mock 响应经闸 1 通过', realPath.draft.gate.ok === true, realPath.draft.gate.summary);

    if (savedEnv.fixture !== undefined) process.env.HONGJI_LLM_FIXTURE = savedEnv.fixture;
    if (savedEnv.allow !== undefined) process.env.HONGJI_ALLOW_FIXTURE = savedEnv.allow;
    if (savedEnv.key !== undefined) process.env.DEEPSEEK_API_KEY = savedEnv.key; else delete process.env.DEEPSEEK_API_KEY;
    if (savedEnv.baseUrl !== undefined) process.env.LLM_BASE_URL = savedEnv.baseUrl; else delete process.env.LLM_BASE_URL;
    if (savedEnv.model !== undefined) process.env.LLM_MODEL = savedEnv.model; else delete process.env.LLM_MODEL;

    // 10. 队列与 404
    const drafts = (await request(base, 'GET', '/api/drafts')).data.drafts;
    ok('终审队列能看到两份草稿', drafts.length >= 2, `${drafts.length} 份`);
    await request(base, 'GET', '/api/drafts/99999', null, 404);
    ok('不存在的草稿返回 404', true);

    console.log(`\n结果: ${checks - failures}/${checks} 项通过`);
    console.log(`W6 SELFTEST ${failures === 0 ? 'PASS' : 'FAIL'}`);
    if (failures !== 0) process.exitCode = 1;
    console.log(`留存的临时数据库（供桌面端 smoke 验证 approved 可见）:\n${tempDb}`);
  } finally {
    if (mockLlm) await new Promise((resolve) => mockLlm.close(resolve));
    await new Promise((resolve) => server.close(resolve));
  }
}

main().catch((error) => {
  console.error('\nW6 SELFTEST FAIL:', error.message);
  console.error(error.stack);
  process.exitCode = 1;
});
