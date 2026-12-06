import { DatabaseSync } from 'node:sqlite';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const moduleDir = path.dirname(fileURLToPath(import.meta.url));

/** services/admin/lib -> 仓库根 */
export const repoRoot = path.resolve(moduleDir, '..', '..', '..');
export const adminDir = path.resolve(moduleDir, '..');
export const fixturesDir = path.join(adminDir, 'fixtures');

export const REJECT_TAGS = ['代码跑不通', '讲得太浅', '事实存疑', '跑题', '太长', '其他'];

/** 与桌面端 Database.ResolvePath 一致的候选顺序；HONGJI_DB_PATH 优先。 */
export function resolveDbPath(explicitPath) {
  if (explicitPath) return path.resolve(explicitPath);
  if (process.env.HONGJI_DB_PATH) return path.resolve(process.env.HONGJI_DB_PATH);

  const candidates = [];
  if (process.env.LOCALAPPDATA) {
    candidates.push(path.join(process.env.LOCALAPPDATA, 'HongJiInn', 'hongji.db'));
  }
  candidates.push(
    path.join(repoRoot, 'apps', 'desktop-win', 'bin', 'Release',
      'net8.0-windows10.0.19041.0', 'win-x64', 'publish', 'data', 'hongji.db'),
    path.join(repoRoot, 'apps', 'desktop-win', 'bin', 'Release',
      'net8.0-windows10.0.19041.0', 'win-x64', 'data', 'hongji.db'),
    path.join(repoRoot, 'apps', 'desktop-win', 'data', 'hongji.db'));

  for (const candidate of candidates) {
    if (fs.existsSync(candidate)) return candidate;
  }
  throw new Error(
    `找不到 hongji.db。先启动一次桌面端生成数据库，或用 HONGJI_DB_PATH 指定路径。\n候选：\n${candidates.join('\n')}`);
}

export function openDatabase(dbPath) {
  if (!fs.existsSync(dbPath)) throw new Error(`数据库不存在：${dbPath}`);
  const db = new DatabaseSync(dbPath);
  db.exec('PRAGMA foreign_keys = ON;');
  db.exec('PRAGMA busy_timeout = 5000;');
  ensureSchema(db);
  return db;
}

/** W6 新增的草稿表（v0.6 第 8 章 content_draft 的 SQLite 落地）。 */
export function ensureSchema(db) {
  db.exec(`
    CREATE TABLE IF NOT EXISTS content_draft (
      id              INTEGER PRIMARY KEY AUTOINCREMENT,
      target_level_id TEXT NOT NULL REFERENCES level(id),
      status          TEXT NOT NULL DEFAULT 'draft',
      provider        TEXT NOT NULL DEFAULT '',
      model           TEXT NOT NULL DEFAULT '',
      payload_json    TEXT NOT NULL,
      gate_json       TEXT NOT NULL,
      similarity      REAL NOT NULL DEFAULT 0,
      created_at      TEXT NOT NULL,
      updated_at      TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_content_draft_status ON content_draft(status, updated_at DESC);
  `);
}

export function listLevels(db) {
  return db.prepare(`
    SELECT l.id, l.node, l.title, l.status, c.title AS chapter
    FROM level l JOIN chapter c ON c.id = l.chapter_id
    ORDER BY c.sort_order, l.sort_order
  `).all();
}

export function getLevel(db, id) {
  return db.prepare('SELECT * FROM level WHERE id = ?').get(id);
}

export function listDrafts(db, limit = 30) {
  const rows = db.prepare(`
    SELECT id, target_level_id, status, provider, model, similarity, payload_json, created_at, updated_at
    FROM content_draft ORDER BY updated_at DESC, id DESC LIMIT ?
  `).all(limit);

  return rows.map((row) => {
    let title = '';
    try { title = JSON.parse(row.payload_json).title || ''; } catch { /* 坏草稿仍可列出 */ }
    return {
      id: Number(row.id),
      targetLevelId: row.target_level_id,
      status: row.status,
      provider: row.provider,
      model: row.model,
      similarity: row.similarity,
      title,
      createdAt: row.created_at,
      updatedAt: row.updated_at,
    };
  });
}

export function getDraft(db, id) {
  const row = db.prepare('SELECT * FROM content_draft WHERE id = ?').get(Number(id));
  if (!row) return null;
  return {
    id: Number(row.id),
    targetLevelId: row.target_level_id,
    status: row.status,
    provider: row.provider,
    model: row.model,
    payload: JSON.parse(row.payload_json),
    gate: JSON.parse(row.gate_json),
    similarity: row.similarity,
    createdAt: row.created_at,
    updatedAt: row.updated_at,
  };
}

export function insertDraft(db, { targetLevelId, status, provider, model, payload, gate, similarity }) {
  const now = new Date().toISOString();
  const info = db.prepare(`
    INSERT INTO content_draft
      (target_level_id, status, provider, model, payload_json, gate_json, similarity, created_at, updated_at)
    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
  `).run(
    targetLevelId, status, provider, model,
    JSON.stringify(payload), JSON.stringify(gate), similarity, now, now);
  return Number(info.lastInsertRowid);
}

export function rejectDraft(db, id, { tag, note = '' }) {
  if (!REJECT_TAGS.includes(tag)) {
    throw new HttpError(400, 'BAD_REJECT_TAG', `退回原因必须是固定 6 个标签之一：${REJECT_TAGS.join(' / ')}`);
  }

  const draft = getDraft(db, id);
  if (!draft) throw new HttpError(404, 'DRAFT_NOT_FOUND', `草稿 #${id} 不存在`);
  if (draft.status === 'approved') {
    throw new HttpError(409, 'ALREADY_APPROVED', '已通过的草稿不能再退回；需要修改请重新生成');
  }

  const now = new Date().toISOString();
  db.exec('BEGIN IMMEDIATE');
  try {
    db.prepare(`
      INSERT INTO content_review (target_type, target_id, action, reject_tag, reviewer, note, created_at)
      VALUES ('level', ?, 'reject', ?, 'local', ?, ?)
    `).run(draft.targetLevelId, tag, JSON.stringify({ draftId: draft.id, note }), now);
    db.prepare("UPDATE content_draft SET status = 'rejected', updated_at = ? WHERE id = ?").run(now, draft.id);
    db.exec('COMMIT');
  } catch (error) {
    db.exec('ROLLBACK');
    throw error;
  }
  return getDraft(db, id);
}

export function laterDraft(db, id) {
  const draft = getDraft(db, id);
  if (!draft) throw new HttpError(404, 'DRAFT_NOT_FOUND', `草稿 #${id} 不存在`);
  const now = new Date().toISOString();
  db.prepare('UPDATE content_draft SET updated_at = ? WHERE id = ?').run(now, id);
  return { ok: true, draftId: draft.id, status: draft.status, message: '已放到稍后，不改变草稿状态' };
}

/**
 * 终审通过（CB-6/CB-8）。硬性检查都在服务端做：
 * 闸 1 必须通过、每条 claim 必须人工点开确认、8 条终审清单必须全勾；
 * 不提供跳过、批量通过或直接发布接口。
 */
export function approveDraft(db, id, review) {
  const draft = getDraft(db, id);
  if (!draft) throw new HttpError(404, 'DRAFT_NOT_FOUND', `草稿 #${id} 不存在`);
  if (draft.status === 'approved') throw new HttpError(409, 'ALREADY_APPROVED', '这份草稿已经通过终审');
  if (draft.status === 'rejected') throw new HttpError(409, 'ALREADY_REJECTED', '已退回的草稿不能直接通过，请重新生成');
  if (!draft.gate?.ok) throw new HttpError(409, 'GATE_NOT_PASSED', '闸 1 未通过，不能进入终审通过');

  const payload = draft.payload;
  const claims = Array.isArray(payload.claims) ? payload.claims : [];
  const sources = Array.isArray(payload.sources) ? payload.sources : [];
  const checkedClaims = Array.isArray(review?.checkedClaims) ? review.checkedClaims : [];
  const checkedSources = Array.isArray(review?.checkedSources) ? review.checkedSources : [];
  const checklist = review?.checklist ?? {};

  if (checkedClaims.length !== claims.length || !checkedClaims.every(Boolean)) {
    throw new HttpError(422, 'CLAIMS_NOT_VERIFIED', '每条事实断言都要人工点开 verified_by 并勾选确认');
  }
  if (checkedSources.length !== sources.length || !checkedSources.every(Boolean)) {
    throw new HttpError(422, 'SOURCES_NOT_VERIFIED', '每条来源都要点开确认可访问');
  }
  const checklistKeys = ['opening', 'terms', 'code', 'banned', 'facts', 'similarity', 'images', 'quiz'];
  if (!checklistKeys.every((key) => checklist[key] === true)) {
    throw new HttpError(422, 'CHECKLIST_INCOMPLETE', '人工终审 8 条清单必须全部勾选');
  }

  const level = getLevel(db, draft.targetLevelId);
  if (!level) throw new HttpError(404, 'LEVEL_NOT_FOUND', `目标关卡 ${draft.targetLevelId} 不存在`);

  const now = new Date().toISOString();
  const runnableJson = JSON.stringify({
    lang: payload.runnable?.lang || 'c',
    code: payload.runnable?.code || '',
    expected_output: payload.runnable?.expected_output || '',
  });

  db.exec('BEGIN IMMEDIATE');
  try {
    db.prepare(`
      UPDATE level SET
        title = ?, body_md = ?, runnable_json = ?, card_front = ?, card_back = ?,
        status = 'approved', version = version + 1, published_at = ?, updated_at = ?
      WHERE id = ?
    `).run(
      payload.title, payload.body_md, runnableJson,
      payload.card?.front || '', payload.card?.back || '',
      now, now, draft.targetLevelId);

    db.prepare('DELETE FROM level_source WHERE level_id = ?').run(draft.targetLevelId);
    const insertSource = db.prepare(`
      INSERT INTO level_source (level_id, url, title, used_for, sort_order) VALUES (?, ?, ?, ?, ?)
    `);
    sources.forEach((source, index) => {
      insertSource.run(draft.targetLevelId, source.url, source.title, source.used_for || '事实核对', index + 1);
    });

    db.prepare('DELETE FROM level_quiz WHERE level_id = ?').run(draft.targetLevelId);
    const insertQuiz = db.prepare(`
      INSERT INTO level_quiz (level_id, question, options_json, answer, sort_order) VALUES (?, ?, ?, ?, ?)
    `);
    (Array.isArray(payload.quiz) ? payload.quiz : []).forEach((quiz, index) => {
      insertQuiz.run(draft.targetLevelId, quiz.q, JSON.stringify(quiz.options), quiz.answer, index + 1);
    });

    db.prepare(`
      INSERT INTO content_review (target_type, target_id, action, reject_tag, reviewer, note, created_at)
      VALUES ('level', ?, 'approve', NULL, 'local', ?, ?)
    `).run(draft.targetLevelId, JSON.stringify({
      draftId: draft.id,
      provider: draft.provider,
      model: draft.model,
      checks: { claims: checkedClaims.length, sources: checkedSources.length, checklist: checklistKeys.length },
    }), now);

    db.prepare("UPDATE content_draft SET status = 'approved', updated_at = ? WHERE id = ?").run(now, draft.id);
    db.exec('COMMIT');
  } catch (error) {
    db.exec('ROLLBACK');
    throw error;
  }

  return { draft: getDraft(db, id), level: getLevel(db, draft.targetLevelId) };
}

export class HttpError extends Error {
  constructor(status, code, message, detail = null) {
    super(message);
    this.status = status;
    this.code = code;
    this.detail = detail;
  }
}

export function draftStats(db) {
  const draftCount = Number(db.prepare("SELECT COUNT(*) AS n FROM content_draft WHERE status = 'draft'").get().n);
  const approvedCount = Number(db.prepare("SELECT COUNT(*) AS n FROM content_draft WHERE status = 'approved'").get().n);
  const rejectedCount = Number(db.prepare("SELECT COUNT(*) AS n FROM content_draft WHERE status = 'rejected'").get().n);
  const approvedLevels = Number(db.prepare("SELECT COUNT(*) AS n FROM level WHERE status = 'approved'").get().n);
  return { draftCount, approvedCount, rejectedCount, approvedLevels };
}
