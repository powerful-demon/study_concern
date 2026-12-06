import { getDraft, getLevel, insertDraft, HttpError } from './db.mjs';
import { generateDraft } from './llm.mjs';
import { runGate } from './gate.mjs';

function validHttpsUrl(url) {
  try { return new URL(url).protocol === 'https:'; } catch { return false; }
}

/**
 * CB-12 粘贴框 → 生成草稿 → 闸 1 → 落库（草稿只在工作台可见）。
 * 生成失败或闸 1 不通过都保留草稿与质检结果，方便人看问题；不自动通过。
 */
export async function createDraft(db, { targetLevelId, source, points, fixtureName }) {
  if (!targetLevelId) throw new HttpError(400, 'NO_TARGET', '先选择题库里的目标关卡');
  const level = getLevel(db, targetLevelId);
  if (!level) throw new HttpError(404, 'LEVEL_NOT_FOUND', `目标关卡 ${targetLevelId} 不存在`);

  if (!source || !validHttpsUrl(source.url)) {
    throw new HttpError(400, 'BAD_SOURCE', '来源链接必须是 https URL');
  }
  if (!source.title || !String(source.title).trim()) {
    throw new HttpError(400, 'BAD_SOURCE', '来源标题不能为空（抓不到就手动填）');
  }

  const cleanedPoints = (Array.isArray(points) ? points : [])
    .map((point) => String(point || '').trim())
    .filter(Boolean);
  if (cleanedPoints.length !== 3) {
    throw new HttpError(400, 'BAD_POINTS', 'CB-12 要求填 3 条要点（不能多也不能少）');
  }

  const generated = await generateDraft({
    targetLevel: { id: level.id, title: level.title },
    source,
    points: cleanedPoints,
    fixtureName,
  });

  const gate = await runGate({
    payload: generated.payload,
    targetLevel: level,
    source,
  });

  const id = insertDraft(db, {
    targetLevelId: level.id,
    status: 'draft',
    provider: generated.provider,
    model: generated.model,
    payload: generated.payload,
    gate,
    similarity: gate.similarity,
  });

  return {
    draft: getDraft(db, id),
    generation: {
      provider: generated.provider,
      model: generated.model,
      ms: generated.ms,
    },
  };
}
