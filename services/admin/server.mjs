#!/usr/bin/env node
/**
 * 红极客栈 · 内容工作台（W6）
 *
 * 只绑 127.0.0.1，免登录；提供 CB-12 粘贴入口、生成、闸 1、人工终审三动作。
 * 没有跳过终审 / 批量通过 / 直接发布入口（CB-7/CB-8）：/api/publish 固定 403。
 *
 * 用法：
 *   set DEEPSEEK_API_KEY=sk-...        （真实生成；不设置则只能看健康状态）
 *   node services/admin/server.mjs
 *   浏览器打开 http://127.0.0.1:8080/admin
 *
 * 测试替身（只用于自动化验证，界面会明确标注）：
 *   HONGJI_LLM_FIXTURE=1 HONGJI_ALLOW_FIXTURE=1 HONGJI_FETCH_FIXTURE=fixtures/source.json
 *   node services/admin/server.mjs
 */

import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

import {
  approveDraft, draftStats, getDraft, getLevel, HttpError, laterDraft,
  listDrafts, listLevels, openDatabase, rejectDraft, resolveDbPath, REJECT_TAGS,
} from './lib/db.mjs';
import { createDraft } from './lib/pipeline.mjs';
import { fetchSource } from './lib/fetch-source.mjs';
import { judgeEnvironment } from './lib/gate.mjs';
import { llmConfig } from './lib/llm.mjs';

const moduleDir = path.dirname(fileURLToPath(import.meta.url));
const publicDir = path.join(moduleDir, 'public');
const HOST = '127.0.0.1';

const MIME = {
  '.html': 'text/html; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.json': 'application/json; charset=utf-8',
};

function sendJson(res, status, payload) {
  const body = JSON.stringify(payload);
  res.writeHead(status, {
    'Content-Type': 'application/json; charset=utf-8',
    'Cache-Control': 'no-store',
    'X-Content-Type-Options': 'nosniff',
  });
  res.end(body);
}

function sendText(res, status, text, type = 'text/plain; charset=utf-8') {
  res.writeHead(status, { 'Content-Type': type, 'Cache-Control': 'no-store' });
  res.end(text);
}

async function readJson(req) {
  const chunks = [];
  let size = 0;
  for await (const chunk of req) {
    size += chunk.length;
    if (size > 1024 * 1024) throw new HttpError(413, 'BODY_TOO_LARGE', '请求体超过 1 MB');
    chunks.push(chunk);
  }
  if (chunks.length === 0) return {};
  try {
    return JSON.parse(Buffer.concat(chunks).toString('utf8'));
  } catch {
    throw new HttpError(400, 'BAD_JSON', '请求体不是合法 JSON');
  }
}

function serveStatic(res, fileName) {
  const safeName = path.basename(fileName);
  const full = path.join(publicDir, safeName);
  if (!full.startsWith(publicDir) || !fs.existsSync(full)) {
    sendText(res, 404, 'not found');
    return;
  }
  const ext = path.extname(full).toLowerCase();
  sendText(res, 200, fs.readFileSync(full), MIME[ext] || 'application/octet-stream');
}

async function healthPayload(db, dbPath, port) {
  const config = llmConfig();
  const gate = await judgeEnvironment();
  return {
    ok: true,
    service: '红极客栈内容工作台',
    version: 'w6',
    host: HOST,
    port,
    dbPath,
    llm: {
      provider: config.provider,
      configured: config.configured,
      model: config.model,
      baseUrl: config.baseUrl,
      fixture: config.fixtureMode,
    },
    fetch: {
      fixture: Boolean(process.env.HONGJI_FETCH_FIXTURE),
      note: process.env.HONGJI_FETCH_FIXTURE ? '测试 fixture（未访问网络）' : '真实抓取（robots + 1 req/s）',
    },
    gate: {
      mode: gate.mode,
      note: gate.note,
      docker: gate.dockerOk,
      image: gate.imageOk,
      gcc: gate.gccVersion,
    },
    stats: draftStats(db),
    rejectTags: REJECT_TAGS,
  };
}

function createHandler(db, dbPath) {
  return async (req, res) => {
    const url = new URL(req.url || '/', `http://${HOST}`);
    const pathname = url.pathname;
    const method = req.method || 'GET';

    try {
      // ---- 静态页面 ----
      if (method === 'GET' && (pathname === '/' || pathname === '/admin' || pathname === '/admin/')) {
        serveStatic(res, 'index.html');
        return;
      }
      if (method === 'GET' && ['/app.css', '/app.js', '/favicon.svg'].includes(pathname)) {
        serveStatic(res, pathname.slice(1));
        return;
      }

      // ---- 读取类 ----
      if (method === 'GET' && pathname === '/api/health') {
        const address = req.socket.localPort;
        sendJson(res, 200, await healthPayload(db, dbPath, address));
        return;
      }
      if (method === 'GET' && pathname === '/api/levels') {
        sendJson(res, 200, { levels: listLevels(db) });
        return;
      }
      if (method === 'GET' && pathname === '/api/drafts') {
        sendJson(res, 200, { drafts: listDrafts(db) });
        return;
      }
      const draftMatch = pathname.match(/^\/api\/drafts\/(\d+)$/);
      if (method === 'GET' && draftMatch) {
        const draft = getDraft(db, Number(draftMatch[1]));
        if (!draft) throw new HttpError(404, 'DRAFT_NOT_FOUND', `草稿 #${draftMatch[1]} 不存在`);
        sendJson(res, 200, { draft });
        return;
      }

      // ---- CB-12 抓标题/摘要 ----
      if (method === 'POST' && pathname === '/api/fetch') {
        const body = await readJson(req);
        const source = await fetchSource(String(body.url || ''));
        sendJson(res, 200, { source });
        return;
      }

      // ---- 生成 + 闸 1 ----
      if (method === 'POST' && pathname === '/api/generate') {
        const body = await readJson(req);
        const result = await createDraft(db, {
          targetLevelId: String(body.targetLevelId || ''),
          source: body.source,
          points: body.points,
          fixtureName: body.fixtureName,
        });
        sendJson(res, 200, result);
        return;
      }

      // ---- 三动作：通过 / 退回 / 稍后 ----
      const actionMatch = pathname.match(/^\/api\/drafts\/(\d+)\/(approve|reject|later)$/);
      if (method === 'POST' && actionMatch) {
        const id = Number(actionMatch[1]);
        const action = actionMatch[2];
        const body = await readJson(req);
        if (action === 'approve') {
          sendJson(res, 200, { ok: true, ...approveDraft(db, id, body) });
        } else if (action === 'reject') {
          sendJson(res, 200, { ok: true, draft: rejectDraft(db, id, body) });
        } else {
          sendJson(res, 200, laterDraft(db, id));
        }
        return;
      }

      // ---- 无后门：跳步 / 批量 / 直接发布一律拒绝 ----
      if (pathname === '/api/publish' || pathname === '/api/skip' || pathname === '/api/batch-approve'
        || pathname.startsWith('/api/publish/')
        || /^\/api\/drafts\/\d+\/(skip|publish|force|auto-approve)$/.test(pathname)) {
        throw new HttpError(403, 'FORBIDDEN',
          '没有直接发布 / 跳过终审 / 批量通过的入口：内容必须经过闸 1 + 人工终审');
      }

      // ---- 其他 ----
      if (pathname.startsWith('/api/')) {
        throw new HttpError(404, 'NOT_FOUND', `没有这个接口：${method} ${pathname}`);
      }
      sendText(res, 404, 'not found');
    } catch (error) {
      if (error instanceof HttpError) {
        sendJson(res, error.status, {
          error: error.code,
          message: error.message,
          detail: error.detail,
        });
        return;
      }
      console.error(`[admin] ${method} ${pathname} 失败:`, error);
      sendJson(res, 500, {
        error: 'INTERNAL_ERROR',
        message: '工作台内部错误，看启动窗口的日志',
        detail: String(error?.message || error).slice(0, 500),
      });
    }
  };
}

export function createAdminServer({ dbPath } = {}) {
  const resolved = resolveDbPath(dbPath);
  const db = openDatabase(resolved);
  const server = http.createServer(createHandler(db, resolved));
  server.on('close', () => {
    try { db.close(); } catch { /* 已关闭 */ }
  });
  return { server, db, dbPath: resolved, host: HOST };
}

async function main() {
  const port = Number(process.env.HONGJI_ADMIN_PORT || 8080);
  const { server, dbPath } = createAdminServer();
  const config = llmConfig();
  const gate = await judgeEnvironment();

  server.listen(port, HOST, () => {
    const actual = server.address().port;
    console.log('红极客栈 · 内容工作台（W6）');
    console.log(`地址: http://${HOST}:${actual}/admin （仅本机回环，免登录）`);
    console.log(`数据库: ${dbPath}`);
    console.log(config.fixtureMode
      ? '模型: fixture（测试替身，非 AI 生成；HONGJI_LLM_FIXTURE 已开启）'
      : config.configured
        ? `模型: ${config.model} @ ${config.baseUrl}`
        : '模型: 未配置（设置 DEEPSEEK_API_KEY 后重启才可生成）');
    console.log(`闸 1: ${gate.note}`);
    console.log('按 Ctrl+C 停止。');
  });

  server.on('error', (error) => {
    if (error.code === 'EADDRINUSE') {
      console.error(`端口 ${port} 被占用：设置 HONGJI_ADMIN_PORT 换一个，或先停掉占用进程。`);
    } else {
      console.error('工作台启动失败:', error.message);
    }
    process.exitCode = 1;
  });

  const shutdown = () => {
    console.log('\n正在关闭工作台…');
    server.close(() => process.exit(0));
  };
  process.on('SIGINT', shutdown);
  process.on('SIGTERM', shutdown);
}

const isMain = process.argv[1]
  && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href;
if (isMain) main();
