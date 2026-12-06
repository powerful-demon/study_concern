const $ = (id) => document.getElementById(id);

const CHECKLIST = [
  { key: 'opening', label: '1. 开头三句说清「这关学什么、学完能做什么」' },
  { key: 'terms', label: '2. 每个术语都有解释，没有跳步' },
  { key: 'code', label: '3. 示例代码能跑，输出与正文描述一致' },
  { key: 'banned', label: '4. 没有「显然 / 众所周知 / 简单来说」这类糊弄词' },
  { key: 'facts', label: '5. 版本号、命令、包名与官方一致' },
  { key: 'similarity', label: '6. 相似度 < 30%，来源已列出、可访问' },
  { key: 'images', label: '7. 配图是自制的且承担解释作用（本关无图可跳过）' },
  { key: 'quiz', label: '8. 随堂题能用本关知识解出来（自己做一遍）' },
];

const state = {
  health: null,
  levels: [],
  drafts: [],
  current: null,
  checkedClaims: new Set(),
  checkedSources: new Set(),
  checklist: new Set(),
  sourceSite: '',
};

const STATUS_LABEL = {
  draft: '草稿 · 待终审',
  approved: '已通过',
  rejected: '已退回',
  published: '已发布',
};

async function api(path, { method = 'GET', body } = {}) {
  const response = await fetch(path, {
    method,
    headers: body ? { 'Content-Type': 'application/json' } : undefined,
    body: body ? JSON.stringify(body) : undefined,
  });
  let data = null;
  try { data = await response.json(); } catch { /* 非 JSON 错误页 */ }
  if (!response.ok) {
    const error = new Error(data?.message || `HTTP ${response.status}`);
    error.detail = data?.detail;
    error.status = response.status;
    throw error;
  }
  return data;
}

function setStatus(id, text, kind = '') {
  const el = $(id);
  if (!el) return;
  el.textContent = text || '';
  el.className = `status ${kind}`.trim();
}

function showError(id, error) {
  const detail = error?.detail ? `\n${String(error.detail).slice(0, 600)}` : '';
  setStatus(id, `${error?.message || error}${detail}`, 'error');
}

function chip(text, kind = '') {
  const span = document.createElement('span');
  span.className = `chip ${kind}`.trim();
  const dot = document.createElement('span');
  dot.className = 'dot';
  span.append(dot, document.createTextNode(text));
  return span;
}

function el(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function safeHref(url) {
  try {
    const parsed = new URL(url);
    return ['http:', 'https:'].includes(parsed.protocol) ? parsed.href : '#';
  } catch {
    return '#';
  }
}

function renderEnv() {
  const host = $('env-chips');
  host.replaceChildren();
  const health = state.health;
  if (!health) return;

  const llm = health.llm;
  host.append(llm.fixture
    ? chip('LLM · fixture 测试', 'warn')
    : llm.configured
      ? chip(`LLM · ${llm.model}`, 'ok')
      : chip('LLM · 未配置密钥', 'bad'));

  const gate = health.gate;
  host.append(gate.mode === 'docker'
    ? chip('闸 1 · Docker', 'ok')
    : gate.mode === 'local'
      ? chip('闸 1 · 本机 gcc', 'warn')
      : chip('闸 1 · 不可用', 'bad'));

  host.append(health.fetch.fixture
    ? chip('抓取 · fixture', 'warn')
    : chip('抓取 · 真网络', ''));

  host.append(chip(`已终审关卡 ${health.stats.approvedLevels}`, health.stats.approvedLevels > 0 ? 'ok' : ''));
  $('footer-db').textContent = `DB ${health.dbPath} · ${health.host}:${health.port}`;
}

function renderLevels() {
  const select = $('target-level');
  select.replaceChildren();
  for (const level of state.levels) {
    const option = document.createElement('option');
    option.value = level.id;
    option.textContent = `${level.id} · ${level.title} · ${STATUS_LABEL[level.status] || level.status}`;
    select.append(option);
  }
  if (state.levels.some((level) => level.id === 'c.var-02')) select.value = 'c.var-02';
}

function renderDrafts() {
  const host = $('draft-list');
  host.replaceChildren();
  $('queue-count').textContent = state.drafts.length ? `${state.drafts.length} 份` : '空';
  if (state.drafts.length === 0) {
    host.append(el('p', 'fine', '还没有草稿。生成后会出现在这里。'));
    return;
  }

  for (const draft of state.drafts) {
    const button = el('button', 'draft-item');
    button.type = 'button';
    if (state.current?.id === draft.id) button.classList.add('active');
    button.append(
      el('span', 'id', `#${draft.id}`),
      (() => {
        const wrap = el('span', 'name', draft.title || `目标 ${draft.targetLevelId}`);
        const sub = el('span', 'sub', `${draft.targetLevelId} · ${draft.provider === 'fixture' ? 'fixture 测试' : draft.provider} · ${draft.similarity.toFixed(1)}%`);
        wrap.append(sub);
        return wrap;
      })(),
      (() => {
        const badge = el('span', `badge ${draft.status}`, STATUS_LABEL[draft.status] || draft.status);
        return badge;
      })(),
    );
    button.onclick = () => loadDraft(draft.id).catch((error) => showError('approve-status', error));
    host.append(button);
  }
}

async function loadDraft(id) {
  const { draft } = await api(`/api/drafts/${id}`);
  state.current = draft;
  state.checkedClaims = new Set();
  state.checkedSources = new Set();
  state.checklist = new Set();
  renderDrafts();
  renderDraft();
}

function renderDraft() {
  const draft = state.current;
  $('empty').classList.add('hidden');
  $('draft-view').classList.remove('hidden');
  if (!draft) return;

  const payload = draft.payload || {};
  const gate = draft.gate || {};
  const sources = Array.isArray(payload.sources) ? payload.sources : [];
  const claims = Array.isArray(payload.claims) ? payload.claims : [];

  $('draft-title').textContent = payload.title || '(无标题)';
  $('draft-node').textContent = `node ${payload.node || '?'} · 目标关卡 ${draft.targetLevelId}`;
  $('draft-meta').textContent = `#${draft.id} · ${draft.provider === 'fixture' ? 'fixture（测试替身，非 AI）' : draft.provider} · ${draft.model} · ${new Date(draft.updatedAt).toLocaleString('zh-CN')}`;

  const badge = $('draft-status');
  badge.textContent = STATUS_LABEL[draft.status] || draft.status;
  badge.className = `badge ${draft.status}`;

  const summary = $('gate-summary');
  summary.className = `gate-summary ${gate.ok ? 'ok' : 'bad'}`;
  summary.replaceChildren(
    el('strong', '', gate.ok ? '闸 1 通过' : '闸 1 未通过'),
    el('span', '', gate.summary || ''),
    el('span', 'meta', `${gate.mode === 'docker' ? 'Docker' : '本机 gcc'} · 相似度 ${Number(gate.similarity || 0).toFixed(1)}% · ${gate.durationMs || 0} ms`),
  );

  $('draft-body').textContent = payload.body_md || '(无正文)';
  $('draft-code').textContent = payload.runnable?.code || '(无代码)';
  $('draft-expected').textContent = payload.runnable?.expected_output || '(无期望输出)';

  const quizHost = $('draft-quiz');
  quizHost.replaceChildren();
  for (const question of (payload.quiz || [])) {
    quizHost.append(el('div', 'q', question.q));
    (question.options || []).forEach((option, index) => {
      quizHost.append(el('div', `opt ${index === question.answer ? 'correct' : ''}`,
        `${String.fromCharCode(65 + index)}. ${option}${index === question.answer ? '  ← 答案' : ''}`));
    });
  }
  if (!(payload.quiz || []).length) quizHost.append(el('p', 'fine', '没有随堂题'));

  const cardHost = $('draft-card');
  cardHost.replaceChildren(
    el('div', 'front', payload.card?.front || '(无正面)'),
    el('div', 'back', payload.card?.back || '(无背面)'),
  );

  const sourceHost = $('source-checks');
  sourceHost.replaceChildren();
  for (const [index, source] of sources.entries()) {
    const row = el('label', 'check-row');
    const checkbox = document.createElement('input');
    checkbox.type = 'checkbox';
    checkbox.checked = state.checkedSources.has(index);
    checkbox.onchange = () => {
      if (checkbox.checked) state.checkedSources.add(index); else state.checkedSources.delete(index);
      updateApproveState();
    };
    const body = el('div', 'body');
    const link = el('a', '', source.title || source.url);
    link.href = safeHref(source.url);
    link.target = '_blank';
    link.rel = 'noopener noreferrer';
    body.append(link, el('div', 'meta', `${source.used_for || ''} · ${source.url}`));
    row.append(checkbox, body);
    sourceHost.append(row);
  }
  if (!sources.length) sourceHost.append(el('p', 'fine', '没有来源'));

  const claimHost = $('claim-checks');
  claimHost.replaceChildren();
  for (const [index, claim] of claims.entries()) {
    const row = el('label', 'check-row');
    const checkbox = document.createElement('input');
    checkbox.type = 'checkbox';
    checkbox.checked = state.checkedClaims.has(index);
    checkbox.onchange = () => {
      if (checkbox.checked) state.checkedClaims.add(index); else state.checkedClaims.delete(index);
      updateApproveState();
    };
    const body = el('div', 'body');
    const link = el('a', '', claim.verified_by || '');
    link.href = safeHref(claim.verified_by || '');
    link.target = '_blank';
    link.rel = 'noopener noreferrer';
    body.append(el('div', '', claim.claim), link);
    row.append(checkbox, body);
    claimHost.append(row);
  }
  if (!claims.length) claimHost.append(el('p', 'fine', '没有事实断言'));

  const gateHost = $('gate-items');
  gateHost.replaceChildren();
  for (const item of (gate.items || [])) {
    const row = el('div', `gate-item ${item.ok ? 'ok' : 'bad'}`);
    row.append(
      el('span', 'mark', item.ok ? '✓' : '✗'),
      (() => {
        const wrap = el('div');
        wrap.append(el('div', 'label', item.label));
        if (item.detail) wrap.append(el('div', 'detail', item.detail));
        return wrap;
      })(),
    );
    gateHost.append(row);
  }

  const gateLog = $('gate-log');
  const run = gate.run || {};
  const log = [
    gate.note ? `环境：${gate.note}` : '',
    run.compileOutput ? `编译输出：\n${run.compileOutput}` : '',
    `退出码：${run.exitCode ?? '?'}${run.timedOut ? '（超时）' : ''}`,
    run.stdout ? `stdout：\n${run.stdout}` : '',
    run.stderr ? `stderr：\n${run.stderr}` : '',
  ].filter(Boolean).join('\n\n');
  gateLog.querySelector('pre').textContent = log || '(无额外输出)';

  const checklistHost = $('checklist');
  checklistHost.replaceChildren();
  for (const item of CHECKLIST) {
    const row = el('label', 'check-row');
    const checkbox = document.createElement('input');
    checkbox.type = 'checkbox';
    checkbox.checked = state.checklist.has(item.key);
    checkbox.onchange = () => {
      if (checkbox.checked) state.checklist.add(item.key); else state.checklist.delete(item.key);
      updateApproveState();
    };
    row.append(checkbox, el('div', 'body', item.label));
    checklistHost.append(row);
  }

  const rejectTag = $('reject-tag');
  if (rejectTag.options.length === 0) {
    for (const tag of (state.health?.rejectTags || [])) {
      const option = document.createElement('option');
      option.value = tag;
      option.textContent = tag;
      rejectTag.append(option);
    }
  }

  const editable = draft.status === 'draft';
  $('reject-btn').disabled = !editable;
  $('later-btn').disabled = !editable;
  $('approve-btn').disabled = true;
  $('approve-status').textContent = editable
    ? '勾选来源、claims 与 8 条清单后，「通过终审」才会启用。'
    : `这份草稿状态是「${STATUS_LABEL[draft.status] || draft.status}」，不能再操作。`;
  $('approve-status').className = 'status';
  updateApproveState();
}

function updateApproveState() {
  const draft = state.current;
  if (!draft) return;
  const sources = Array.isArray(draft.payload?.sources) ? draft.payload.sources : [];
  const claims = Array.isArray(draft.payload?.claims) ? draft.payload.claims : [];
  const allSources = sources.length > 0 && sources.every((_, index) => state.checkedSources.has(index));
  const allClaims = claims.length > 0 && claims.every((_, index) => state.checkedClaims.has(index));
  const allChecklist = CHECKLIST.every((item) => state.checklist.has(item.key));
  const editable = draft.status === 'draft';
  const canApprove = editable && Boolean(draft.gate?.ok) && allSources && allClaims && allChecklist;
  $('approve-btn').disabled = !canApprove;

  if (!editable) return;
  const missing = [];
  if (!draft.gate?.ok) missing.push('闸 1 未通过');
  if (!allSources) missing.push(`来源未全部确认（${state.checkedSources.size}/${sources.length}）`);
  if (!allClaims) missing.push(`claims 未全部确认（${state.checkedClaims.size}/${claims.length}）`);
  if (!allChecklist) missing.push(`终审清单未全勾（${state.checklist.size}/8）`);
  if (missing.length) {
    $('approve-status').textContent = `还差：${missing.join(' · ')}`;
    $('approve-status').className = 'status warn';
  } else {
    $('approve-status').textContent = '可以点「通过终审」：服务端会再校验一遍并写入 level 表（approved）。';
    $('approve-status').className = 'status ok';
  }
}

async function fetchSourceAction() {
  const url = $('url').value.trim();
  if (!url) { setStatus('fetch-status', '先粘贴一个 https 链接', 'error'); return; }
  const button = $('fetch-btn');
  button.disabled = true;
  setStatus('fetch-status', '抓取中（robots + 限速 1 req/s）…', 'warn');
  try {
    const { source } = await api('/api/fetch', { method: 'POST', body: { url } });
    $('source-title').value = source.title || '';
    $('source-summary').value = source.summary || '';
    state.sourceSite = source.site || '';
    setStatus('fetch-status', `抓到：${source.title} · ${source.site || ''}${source.note ? ` · ${source.note}` : ''}`, 'ok');
  } catch (error) {
    showError('fetch-status', error);
    setStatus('fetch-status', `${error.message}\n抓取失败不影响手动填写：标题和摘要可以直接手输。`, 'warn');
  } finally {
    button.disabled = false;
  }
}

async function generateAction() {
  const targetLevelId = $('target-level').value;
  const url = $('url').value.trim();
  const title = $('source-title').value.trim();
  const summary = $('source-summary').value.trim();
  const points = [...document.querySelectorAll('.point')].map((input) => input.value.trim());
  if (!targetLevelId) { setStatus('generate-status', '先选目标关卡', 'error'); return; }
  if (!url || !title) { setStatus('generate-status', '来源链接和标题不能为空（抓不到就手填）', 'error'); return; }
  if (points.filter(Boolean).length !== 3) { setStatus('generate-status', 'CB-12 要求 3 条要点都填', 'error'); return; }

  const button = $('generate-btn');
  button.disabled = true;
  setStatus('generate-status', '生成中，随后跑闸 1（真编译 + 真运行）…', 'warn');
  try {
    const result = await api('/api/generate', {
      method: 'POST',
      body: { targetLevelId, source: { url, title, summary, site: state.sourceSite }, points },
    });
    state.current = result.draft;
    state.checkedClaims = new Set();
    state.checkedSources = new Set();
    state.checklist = new Set();
    await refreshQueue();
    renderDraft();
    setStatus('generate-status',
      `草稿 #${result.draft.id} 已生成（${result.generation.provider}）· 闸 1 ${result.draft.gate.ok ? '通过' : '未通过'}：${result.draft.gate.summary}`,
      result.draft.gate.ok ? 'ok' : 'error');
  } catch (error) {
    showError('generate-status', error);
  } finally {
    button.disabled = false;
  }
}

async function approveAction() {
  const draft = state.current;
  if (!draft) return;
  const button = $('approve-btn');
  button.disabled = true;
  setStatus('approve-status', '提交终审…', 'warn');
  try {
    const result = await api(`/api/drafts/${draft.id}/approve`, {
      method: 'POST',
      body: {
        checkedClaims: draft.payload.claims.map((_, index) => state.checkedClaims.has(index)),
        checkedSources: draft.payload.sources.map((_, index) => state.checkedSources.has(index)),
        checklist: Object.fromEntries(CHECKLIST.map((item) => [item.key, state.checklist.has(item.key)])),
      },
    });
    state.current = result.draft;
    await refreshAll();
    renderDraft();
    setStatus('approve-status',
      `已通过终审：level ${result.level.id} → ${result.level.status}（version ${result.level.version}）。学习路径刷新后可见。`,
      'ok');
  } catch (error) {
    showError('approve-status', error);
  } finally {
    updateApproveState();
  }
}

async function rejectAction() {
  const draft = state.current;
  if (!draft) return;
  const tag = $('reject-tag').value;
  const note = $('reject-note').value.trim();
  setStatus('approve-status', '提交退回…', 'warn');
  try {
    await api(`/api/drafts/${draft.id}/reject`, { method: 'POST', body: { tag, note } });
    await refreshAll();
    state.current = (await api(`/api/drafts/${draft.id}`)).draft;
    renderDraft();
    setStatus('approve-status', `已退回（${tag}）。level 未改动，重新生成后再审。`, 'warn');
  } catch (error) {
    showError('approve-status', error);
  }
}

async function laterAction() {
  const draft = state.current;
  if (!draft) return;
  try {
    await api(`/api/drafts/${draft.id}/later`, { method: 'POST', body: {} });
    await refreshQueue();
    setStatus('approve-status', '已放到稍后，草稿状态不变；可以从队列里再打开。', '');
  } catch (error) {
    showError('approve-status', error);
  }
}

async function refreshQueue() {
  const { drafts } = await api('/api/drafts');
  state.drafts = drafts;
  renderDrafts();
}

async function refreshAll() {
  const [health, levels, drafts] = await Promise.all([
    api('/api/health'), api('/api/levels'), api('/api/drafts'),
  ]);
  state.health = health;
  state.levels = levels.levels;
  state.drafts = drafts.drafts;
  renderEnv();
  renderLevels();
  renderDrafts();
}

function bind() {
  $('fetch-btn').onclick = fetchSourceAction;
  $('generate-btn').onclick = generateAction;
  $('approve-btn').onclick = approveAction;
  $('reject-btn').onclick = rejectAction;
  $('later-btn').onclick = laterAction;

  document.addEventListener('keydown', (event) => {
    if (['INPUT', 'TEXTAREA', 'SELECT'].includes(document.activeElement?.tagName || '')) return;
    if (event.key !== 'j' && event.key !== 'k') return;
    if (state.drafts.length === 0) return;
    const index = state.drafts.findIndex((draft) => draft.id === state.current?.id);
    const next = event.key === 'j'
      ? (index + 1 + state.drafts.length) % state.drafts.length
      : (index - 1 + state.drafts.length) % state.drafts.length;
    loadDraft(state.drafts[next].id).catch((error) => showError('approve-status', error));
  });
}

async function boot() {
  bind();
  try {
    await refreshAll();
    const health = state.health;
    if (health.fetch.fixture) setStatus('fetch-status', '测试模式：抓取使用 fixture，不访问网络', 'warn');
    if (health.llm.fixture) {
      setStatus('generate-status', '测试模式：生成使用 fixture（手写测试替身，不是 AI 生成；来源与草稿会明确标注）', 'warn');
    } else if (!health.llm.configured) {
      setStatus('generate-status', '未配置 DEEPSEEK_API_KEY：生成会被拒绝。设置后重启工作台。', 'warn');
    }
    const hashDraft = Number(location.hash.replace(/^#\/?/, ''));
    if (Number.isInteger(hashDraft) && hashDraft > 0) {
      await loadDraft(hashDraft);
    } else if (state.drafts.length > 0) {
      await loadDraft(state.drafts[0].id);
    }
  } catch (error) {
    showError('fetch-status', error);
    setStatus('generate-status', `工作台加载失败：${error.message}`, 'error');
  }
}

boot();
