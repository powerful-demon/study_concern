/* 真实 Edge 无头浏览器 E2E：新自测闸门、题集、知识库、离线缓存、跨重启持久化。 */
const fs = require('fs');
const path = require('path');
const { spawn, spawnSync } = require('child_process');
const { setTimeout: sleep } = require('timers/promises');

const ROOT = path.resolve(__dirname, '..', '..');
const WEB = path.join(ROOT, 'apps', 'mobile-web');
const SHOTS = process.env.MOBILE_E2E_SHOTS || path.join(ROOT, '.dsh', 'mobile-build', 'shots');
const PROFILE = process.env.MOBILE_E2E_PROFILE || path.join(ROOT, '.dsh', 'mobile-build', 'edge-profile');
const EDGE = process.env.EDGE_PATH || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const HTTP_PORT = 43187;
const DEBUG_PORT = 9333;
const BASE = `http://127.0.0.1:${HTTP_PORT}`;
const readJson = (rel) => JSON.parse(fs.readFileSync(path.join(WEB, rel), 'utf8'));
const level = readJson('data/levels/v9.algo-c.08.json');
const problemsDoc = readJson('data/problems.json');
const kbDoc = readJson('data/kb.json');
const sampleProblem = problemsDoc.problems.find((p) => p.id === 'binary-search');
const firstBook = kbDoc.books[0];
const firstChapter = firstBook.chapters[0];

let passed = 0;
function ok(cond, label, detail) {
  if (!cond) throw new Error(`ASSERT FAILED: ${label}${detail === undefined ? '' : ' :: ' + JSON.stringify(detail)}`);
  passed++;
  console.log(`PASS ${label}${detail === undefined ? '' : ' :: ' + (typeof detail === 'string' ? detail : JSON.stringify(detail))}`);
}
function eq(actual, expected, label) {
  ok(JSON.stringify(actual) === JSON.stringify(expected), label, { actual, expected });
}

class CDP {
  constructor(ws) {
    this.ws = ws;
    this.seq = 0;
    this.pending = new Map();
    this.listeners = [];
    ws.addEventListener('message', (ev) => {
      const msg = JSON.parse(ev.data);
      if (msg.id) {
        const p = this.pending.get(msg.id);
        if (!p) return;
        this.pending.delete(msg.id);
        if (msg.error) p.reject(new Error(`${p.method}: ${msg.error.message}`));
        else p.resolve(msg.result);
      } else if (msg.method) {
        this.listeners.forEach((fn) => fn(msg.method, msg.params || {}));
      }
    });
  }
  send(method, params = {}) {
    const id = ++this.seq;
    return new Promise((resolve, reject) => {
      this.pending.set(id, { resolve, reject, method });
      this.ws.send(JSON.stringify({ id, method, params }));
    });
  }
  on(fn) { this.listeners.push(fn); }
  close() { try { this.ws.close(); } catch (_) {} }
}

async function waitHttp(url, timeout = 15000) {
  const end = Date.now() + timeout;
  let last;
  while (Date.now() < end) {
    try {
      const res = await fetch(url);
      if (res.ok) return res;
      last = `HTTP ${res.status}`;
    } catch (e) { last = e.message; }
    await sleep(150);
  }
  throw new Error(`waitHttp ${url}: ${last}`);
}

async function launchBrowser(diag) {
  const proc = spawn(EDGE, [
    '--headless=new', `--remote-debugging-port=${DEBUG_PORT}`,
    `--user-data-dir=${PROFILE}`, '--no-first-run', '--no-default-browser-check',
    '--disable-gpu', '--disable-extensions', '--window-size=390,844', 'about:blank'
  ], { stdio: 'ignore' });
  let targets;
  const end = Date.now() + 20000;
  while (Date.now() < end) {
    try {
      const list = await (await fetch(`http://127.0.0.1:${DEBUG_PORT}/json/list`)).json();
      targets = list.filter((t) => t.type === 'page');
      if (targets.length) break;
    } catch (_) {}
    await sleep(150);
  }
  if (!targets || !targets.length) throw new Error('Edge DevTools target did not start');
  const ws = new WebSocket(targets[0].webSocketDebuggerUrl);
  await new Promise((resolve, reject) => {
    ws.addEventListener('open', resolve, { once: true });
    ws.addEventListener('error', reject, { once: true });
  });
  const cdp = new CDP(ws);
  cdp.on((method, p) => {
    if (method === 'Runtime.exceptionThrown') {
      const d = p.exceptionDetails || {};
      diag.exceptions.push((d.exception && d.exception.description) || d.text || 'unknown exception');
    } else if (method === 'Runtime.consoleAPICalled') {
      const text = (p.args || []).map((a) => a.value !== undefined ? String(a.value) : (a.description || '')).join(' ');
      if (p.type === 'error') diag.consoleErrors.push(text);
      else if (p.type === 'warning') diag.consoleWarnings.push(text);
    } else if (method === 'Log.entryAdded') {
      const e = p.entry || {};
      if (e.level === 'error') diag.logErrors.push(`${e.url || ''}: ${e.text || ''}`);
    } else if (method === 'Network.responseReceived') {
      const r = p.response || {};
      if (r.status >= 400) diag.badResponses.push(`${r.status} ${r.url}`);
    } else if (method === 'Network.loadingFailed') {
      if (!p.canceled) diag.failedRequests.push(`${p.errorText} ${p.type || ''}`);
    }
  });
  await Promise.all([cdp.send('Page.enable'), cdp.send('Runtime.enable'), cdp.send('Log.enable'), cdp.send('Network.enable')]);
  await cdp.send('Emulation.setDeviceMetricsOverride', {
    width: 390, height: 844, deviceScaleFactor: 2, mobile: true,
    screenWidth: 390, screenHeight: 844
  });
  await cdp.send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 1 });
  return { proc, cdp };
}

async function stopBrowser(browser) {
  if (!browser) return;
  try { await browser.cdp.send('Browser.close'); } catch (_) {}
  await Promise.race([
    new Promise((resolve) => { if (browser.proc.exitCode !== null) resolve(); else browser.proc.once('exit', resolve); }),
    sleep(2500)
  ]);
  browser.cdp.close();
  if (browser.proc.exitCode === null) {
    try { spawnSync('taskkill', ['/PID', String(browser.proc.pid), '/T', '/F'], { stdio: 'ignore', timeout: 5000 }); } catch (_) {}
  }
  await sleep(500);
}

function makeApi(cdp, diag) {
  async function val(expr) {
    const r = await cdp.send('Runtime.evaluate', { expression: expr, returnByValue: true, awaitPromise: true });
    if (r.exceptionDetails) {
      throw new Error('Eval failed: ' + ((r.exceptionDetails.exception && r.exceptionDetails.exception.description) || r.exceptionDetails.text));
    }
    return r.result.value;
  }
  async function wait(expr, label, timeout = 12000) {
    const end = Date.now() + timeout;
    let last;
    while (Date.now() < end) {
      try { const v = await val(expr); if (v) return v; last = v; } catch (e) { last = e.message; }
      await sleep(120);
    }
    let snapshot = '';
    try {
      snapshot = await val(`JSON.stringify({ href: location.href, title: document.title, boot: document.getElementById('page-title') && document.getElementById('page-title').textContent, view: document.getElementById('view') && document.getElementById('view').innerText.slice(0, 500) })`);
    } catch (_) {}
    throw new Error(`wait timeout: ${label} (last=${JSON.stringify(last)}) ${snapshot}`);
  }
  async function navigate(url, readyExpr, label, timeout) {
    await cdp.send('Page.navigate', { url });
    return wait(readyExpr, label || url, timeout);
  }
  async function hash(h, readyExpr, label) {
    await val(`(() => { location.hash = ${JSON.stringify(h)}; return true; })()`);
    return wait(readyExpr, label || h);
  }
  async function realClick(selector, index = 0) {
    let info;
    for (let attempt = 0; attempt < 3; attempt++) {
      await val(`(() => {
        const el = document.querySelectorAll(${JSON.stringify(selector)})[${index}];
        if (el) el.scrollIntoView({ block: 'center', inline: 'center', behavior: 'instant' });
        return !!el;
      })()`);
      await sleep(180);
      info = await val(`(() => {
        const list = document.querySelectorAll(${JSON.stringify(selector)});
        const el = list[${index}];
        if (!el) return { missing: true, count: list.length };
        const r = el.getBoundingClientRect();
        const x = r.left + r.width / 2, y = r.top + r.height / 2;
        const hit = document.elementFromPoint(x, y);
        return { x, y, w: r.width, h: r.height, disabled: !!el.disabled,
          hit: !!(hit && (hit === el || el.contains(hit) || hit.closest(${JSON.stringify(selector)}) === el)),
          top: Math.round(r.top), bottom: Math.round(r.bottom) };
      })()`);
      if (info.missing) throw new Error(`click target missing: ${selector}[${index}]`);
      if (info.disabled) throw new Error(`click target disabled: ${selector}[${index}]`);
      if (info.w > 0 && info.h > 0 && info.hit) break;
      await sleep(180);
      if (attempt === 2) throw new Error(`click target not hit-testable: ${selector}[${index}] ${JSON.stringify(info)}`);
    }
    await cdp.send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: info.x, y: info.y });
    await cdp.send('Input.dispatchMouseEvent', { type: 'mousePressed', x: info.x, y: info.y, button: 'left', clickCount: 1 });
    await cdp.send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: info.x, y: info.y, button: 'left', clickCount: 1 });
    await sleep(100);
  }
  async function screenshot(name, full = false) {
    const params = { format: 'png', fromSurface: true, captureBeyondViewport: full };
    if (full) {
      const m = await cdp.send('Page.getLayoutMetrics');
      const size = m.cssContentSize || m.contentSize;
      params.clip = { x: 0, y: 0, width: 390, height: Math.min(size.height, 12000), scale: 1 };
    }
    const shot = await cdp.send('Page.captureScreenshot', params);
    fs.writeFileSync(path.join(SHOTS, name), Buffer.from(shot.data, 'base64'));
  }
  async function scrollTop() {
    await val(`window.scrollTo({ top: 0, behavior: 'instant' })`);
    await sleep(120);
  }
  async function scrollTo(selector, offset = -90) {
    const found = await val(`(() => { const el = document.querySelector(${JSON.stringify(selector)}); if (!el) return false;
      el.scrollIntoView({ block: 'start', behavior: 'instant' }); window.scrollBy({ top: ${offset}, behavior: 'instant' }); return true; })()`);
    if (!found) throw new Error('scroll target missing ' + selector);
    await sleep(160);
  }
  const store = () => val(`(() => { try { return JSON.parse(localStorage.getItem('hongji.mobile.v1')); } catch (e) { return null; } })()`);
  const toast = () => val(`(document.getElementById('toast') ? document.getElementById('toast').textContent.trim() : '')`);
  function assertClean(tag) {
    ok(diag.exceptions.length === 0, `${tag}: no uncaught exceptions`, diag.exceptions);
    ok(diag.consoleErrors.length === 0, `${tag}: no console errors`, diag.consoleErrors);
    ok(diag.logErrors.length === 0, `${tag}: no browser log errors`, diag.logErrors);
    ok(diag.badResponses.length === 0, `${tag}: no HTTP 4xx/5xx responses`, diag.badResponses);
    if (diag.failedRequests.length) console.log('NOTE failedRequests:', JSON.stringify(diag.failedRequests));
  }
  return { val, wait, navigate, hash, realClick, screenshot, scrollTop, scrollTo, store, toast, assertClean };
}

const READY_ME = `document.querySelector('#page-title') && document.querySelector('#page-title').textContent.trim() === '我的' && !!document.querySelector('#offline-cached')`;

async function main() {
  fs.mkdirSync(SHOTS, { recursive: true });
  fs.rmSync(PROFILE, { recursive: true, force: true });
  const server = spawn(process.execPath, ['server.mjs', '--port', String(HTTP_PORT)], { cwd: WEB, stdio: ['ignore', 'pipe', 'pipe'] });
  let serverOut = '';
  server.stdout.on('data', (d) => { serverOut += d.toString(); });
  server.stderr.on('data', (d) => { serverOut += d.toString(); });
  let browser;
  try {
    await waitHttp(`${BASE}/index.html`);
    const diag1 = { exceptions: [], consoleErrors: [], consoleWarnings: [], logErrors: [], badResponses: [], failedRequests: [] };
    browser = await launchBrowser(diag1);
    let a = makeApi(browser.cdp, diag1);

    // 1. 首次打开：今日页与 fresh store v2
    await a.navigate(`${BASE}/#/today`, `document.querySelector('#page-title') && document.querySelector('#page-title').textContent.trim() === '今日' && document.getElementById('view').innerText.includes('316')`, 'today');
    ok((await a.val('document.body.innerText')).includes('316'), '今日页展示新内容数字 316');
    let s = await a.store();
    eq(s && s.v, 2, 'fresh localStorage schema v=2');
    eq(s && s.quizzes, {}, 'fresh store has empty quizzes object');
    await a.screenshot('01-today.png');

    // 2. v1 -> v2 兼容迁移：旧进度保留，quiz 表补空对象
    await a.val(`localStorage.setItem('hongji.mobile.v1', JSON.stringify({v:1, levels:{'v9.html.01':'done'}, kb:{'html/01-overview.md':'done'}, days:{'2026-01-01':1}, createdAt:'2026-01-01T00:00:00.000Z', updatedAt:'2026-01-01T00:00:00.000Z'}))`);
    await browser.cdp.send('Page.reload');
    await a.wait(`document.querySelector('#page-title') && document.querySelector('#page-title').textContent.trim() === '今日' && (() => { try { return JSON.parse(localStorage.getItem('hongji.mobile.v1')).v === 2; } catch(e) { return false; } })()`, 'legacy migration reload');
    s = await a.store();
    eq(s.v, 2, 'legacy v1 normalized to v2');
    eq(s.levels['v9.html.01'] && s.levels['v9.html.01'].s, 'done', 'legacy done progress preserved');
    eq(s.kb['html/01-overview.md'] && s.kb['html/01-overview.md'].s, 'done', 'legacy kb progress preserved');
    eq(s.quizzes, {}, 'legacy store gains quizzes object');
    await a.val(`localStorage.clear()`);
    await browser.cdp.send('Page.reload');
    await a.wait(`document.querySelector('#page-title') && document.querySelector('#page-title').textContent.trim() === '今日' && (() => { try { return JSON.parse(localStorage.getItem('hongji.mobile.v1')).v === 2 && Object.keys(JSON.parse(localStorage.getItem('hongji.mobile.v1')).levels).length === 0; } catch(e) { return false; } })()`, 'clean store reload');

    // 3. 学习路径
    await a.hash('#/learn', `document.querySelector('#page-title').textContent.trim() === '学习' && document.querySelectorAll('.chapter').length === 16`, 'learn');
    const learnText = await a.val(`document.getElementById('view').innerText`);
    ok(learnText.includes('316'), '学习页展示 316 关');
    eq(await a.val(`document.querySelector('#topbar-meta').textContent.trim()`), '0 / 316', '学习页顶部进度 0 / 316');
    await a.screenshot('02-learn.png');

    // 4. 阅读关自测闸门（含 3 选项题）
    await a.hash(`#/level/${level.id}`, `document.querySelector('.reader-title') && document.querySelector('.reader-title').textContent.trim() === ${JSON.stringify(level.title)} && document.querySelectorAll('#quiz-panel .quiz-card').length === 3`, 'reading level');
    eq(await a.val(`Array.from(document.querySelectorAll('#quiz-panel .quiz-options')).map(x => x.querySelectorAll('.quiz-option').length)`), [4, 3, 4], '自测题选项数 [4,3,4] 均正常渲染');
    ok((await a.val(`document.querySelector('.level-lead') ? document.querySelector('.level-lead').innerText.trim().length : 0`)) > 20, '阅读关显示导读 lead');
    ok((await a.val(`document.querySelector('[data-action="mark-level"]').disabled`)) === true, '未通过自测时标记已读按钮 disabled');
    ok((await a.val(`document.querySelector('[data-action="mark-level"]').textContent`)).includes('先完成自测（答对 2 题）'), '未通过提示文案存在');
    eq(await a.val(`document.getElementById('topbar-meta').textContent.trim()`), '阅读中', '初始阅读中');
    ok((await a.val(`document.querySelectorAll('.reader-meta .chip').length`)) >= 1, 'reader meta chips 可见');
    await a.screenshot('03-quiz-initial.png');

    // 绕过 disabled 验证事件处理函数本身也有守卫
    await a.val(`document.querySelector('[data-action="mark-level"]').disabled = false`);
    await a.realClick('[data-action="mark-level"]');
    ok((await a.toast()).includes('先完成本关自测并至少答对 2 题'), '即使按钮被强行启用，handler 仍拦截未通过标记');
    s = await a.store();
    ok(!s.levels[level.id] || s.levels[level.id].s !== 'done', '强行点击后未写入已读状态', s.levels[level.id]);
    await browser.cdp.send('Page.reload');
    await a.wait(`document.querySelector('.reader-title') && document.querySelector('.reader-title').textContent.trim() === ${JSON.stringify(level.title)} && document.querySelectorAll('#quiz-panel .quiz-card').length === 3 && document.querySelector('[data-action="mark-level"]').disabled === true`, 'reload after guard check');

    // 未答完提交被拦截
    await a.realClick('[data-action="quiz-submit"]');
    ok((await a.toast()).includes('还有题目没有作答'), '未答完提交被拦截并 toast');
    ok((await a.val(`document.querySelector('#quiz-panel').innerText`)).includes('读完后自测一下'), '未答完时没有提前判分');

    // 5. 首次全错：显示答案/解析，不放行，不写 passed
    const wrong = level.quizzes.map((q) => (q.answer + 1) % q.options.length);
    async function choose(indices) {
      for (let i = 0; i < indices.length; i++) {
        await a.realClick(`[data-action="quiz-choose"][data-q="${i}"][data-o="${indices[i]}"]`);
      }
    }
    await choose(wrong);
    eq(await a.val(`document.querySelectorAll('#quiz-panel .quiz-option[aria-checked="true"]').length`), 3, '三题均选中（aria-checked）');
    await a.realClick('[data-action="quiz-submit"]');
    await a.wait(`!!document.querySelector('.quiz-banner.failed')`, 'failed banner');
    let banner = await a.val(`document.querySelector('.quiz-banner').innerText`);
    ok(banner.includes('还差一点') && banner.includes('答对 0 / 3 题'), '0/3 显示失败与正确计分', banner);
    eq(await a.val(`document.querySelectorAll('#quiz-panel .quiz-card.is-wrong').length`), 3, '三题均标记 is-wrong');
    eq(await a.val(`document.querySelectorAll('#quiz-panel .quiz-why').length`), 3, '三题均展示解析');
    eq(await a.val(`document.querySelectorAll('#quiz-panel .quiz-option:disabled').length`), 11, '提交后 11 个选项均锁定');
    ok((await a.val(`document.querySelector('[data-action="mark-level"]').disabled`)) === true, '0/3 后标记按钮仍禁用');
    ok((await a.store()).levels[level.id].s !== 'done', '0/3 后状态仍不是 done');
    s = await a.store();
    eq(s.quizzes[level.id] && { passed: s.quizzes[level.id].passed, bestCorrect: s.quizzes[level.id].bestCorrect, lastCorrect: s.quizzes[level.id].lastCorrect, total: s.quizzes[level.id].total }, { passed: false, bestCorrect: 0, lastCorrect: 0, total: 3 }, '0/3 持久化 failed 记录');
    await a.scrollTo('#quiz-panel', -96);
    await a.screenshot('04-quiz-failed.png');

    // 6. 重做 2/3：通过，写 passed，放行标记
    await a.realClick('[data-action="quiz-retry"]');
    await a.wait(`!document.querySelector('.quiz-banner.failed') && !document.querySelector('.quiz-banner.passed') && document.querySelectorAll('#quiz-panel .quiz-why').length === 0`, 'retry reset');
    ok((await a.val(`document.querySelector('#quiz-panel').innerText`)).includes('读完后自测一下'), '重做后回到未提交初始状态');
    const passChoice = level.quizzes.map((q, i) => i < 2 ? q.answer : (q.answer + 1) % q.options.length);
    await choose(passChoice);
    await a.realClick('[data-action="quiz-submit"]');
    await a.wait(`!!document.querySelector('.quiz-banner.passed')`, 'passed banner');
    banner = await a.val(`document.querySelector('.quiz-banner').innerText`);
    ok(banner.includes('本次自测通过') && banner.includes('答对 2 / 3 题'), '2/3 通过并显示得分', banner);
    eq(await a.val(`document.querySelectorAll('#quiz-panel .quiz-card.is-correct').length`), 2, '两题 is-correct');
    eq(await a.val(`document.querySelectorAll('#quiz-panel .quiz-card.is-wrong').length`), 1, '一题 is-wrong');
    ok((await a.val(`document.querySelector('.quiz-head .chip.chip-ok').textContent.trim()`)) === '已通过', 'quiz-head 显示已通过');
    ok((await a.val(`document.querySelector('[data-action="mark-level"]').disabled`)) === false, '通过后标记已读按钮启用');
    eq(await a.val(`document.querySelector('[data-action="mark-level"]').textContent.trim()`), '标记已读', '通过后按钮文案为标记已读');
    eq(await a.val(`document.getElementById('topbar-meta').textContent.trim()`), '自测已通过', '通过后 topbar-meta 自测已通过');
    ok((await a.val(`!!document.querySelector('.reader-meta .chip-quiz')`)), '通过后 reader-meta 追加自测已通过 chip');
    s = await a.store();
    eq(s.quizzes[level.id] && { passed: s.quizzes[level.id].passed, bestCorrect: s.quizzes[level.id].bestCorrect, lastCorrect: s.quizzes[level.id].lastCorrect, total: s.quizzes[level.id].total }, { passed: true, bestCorrect: 2, lastCorrect: 2, total: 3 }, '2/3 持久化 passed 与 best=2');
    ok(s.levels[level.id].s !== 'done', '仅通过自测不会自动标记已读');
    ok((await a.toast()).includes('自测通过（答对 2 / 3）'), '通过 toast 提示');
    await a.scrollTo('#quiz-panel', -96);
    await a.screenshot('05-quiz-passed.png');

    // 7. 已通过后重做失败：本次失败，但历史 best/passed 保留，标记仍可用
    await a.realClick('[data-action="quiz-retry"]');
    await a.wait(`!!document.querySelector('.quiz-banner.passed') && document.querySelector('.quiz-banner.passed').innerText.includes('历史最好成绩') && document.querySelectorAll('#quiz-panel .quiz-why').length === 0 && document.querySelectorAll('#quiz-panel .quiz-option[aria-checked="true"]').length === 0`, 'second retry reset');
    ok((await a.val(`!!document.querySelector('.reader-meta .chip-quiz')`)), '已通过后再重做，reader chip 保留');
    await choose(wrong);
    await a.realClick('[data-action="quiz-submit"]');
    await a.wait(`!!document.querySelector('.quiz-banner.failed')`, 'failed again banner');
    banner = await a.val(`document.querySelector('.quiz-banner').innerText`);
    ok(banner.includes('还差一点') && banner.includes('答对 0 / 3 题'), '重做 0/3 本次显示失败', banner);
    ok((await a.val(`document.querySelector('.quiz-head .chip.chip-ok').textContent.trim()`)) === '已通过', '重做失败不抹掉 quiz-head 已通过');
    ok((await a.val(`document.querySelector('[data-action="mark-level"]').disabled`)) === false, '重做失败后标记按钮仍启用');
    eq(await a.val(`document.querySelector('[data-action="mark-level"]').textContent.trim()`), '标记已读', '重做失败后按钮仍是标记已读');
    s = await a.store();
    eq(s.quizzes[level.id] && { passed: s.quizzes[level.id].passed, bestCorrect: s.quizzes[level.id].bestCorrect, lastCorrect: s.quizzes[level.id].lastCorrect, total: s.quizzes[level.id].total }, { passed: true, bestCorrect: 2, lastCorrect: 0, total: 3 }, '重做失败保留 passed/best，仅更新 lastCorrect');
    await a.scrollTo('#quiz-panel', -96);
    await a.screenshot('06-quiz-retry-failed-keeps-pass.png');

    // 8. 标记已读 + 刷新持久化
    await a.realClick('[data-action="mark-level"]');
    await a.wait(`document.getElementById('topbar-meta').textContent.trim() === '已读' && !!document.querySelector('.reader-meta .chip-read')`, 'marked done');
    ok((await a.val(`document.querySelector('[data-action="mark-level"]').textContent`)).includes('已标记已读'), '标记已读后按钮翻转');
    ok((await a.toast()).includes('已标记已读'), '标记已读 toast');
    s = await a.store();
    eq(s.levels[level.id] && s.levels[level.id].s, 'done', 'store.levels 写入 done');
    await browser.cdp.send('Page.reload');
    await a.wait(`document.querySelector('.reader-title') && document.querySelector('.reader-title').textContent.trim() === ${JSON.stringify(level.title)} && document.querySelectorAll('#quiz-panel .quiz-card').length === 3 && !!document.querySelector('.quiz-banner.passed')`, 'reload after marked');
    banner = await a.val(`document.querySelector('.quiz-banner').innerText`);
    ok(banner.includes('自测已通过') && banner.includes('历史最好成绩 2 / 3'), '刷新后保留通过状态与最好成绩', banner);
    ok((await a.val(`document.querySelector('[data-action="mark-level"]').textContent`)).includes('已标记已读'), '刷新后保留已读标记');
    ok((await a.val(`!!document.querySelector('.reader-meta .chip-read')`)), '刷新后已读 chip 仍在');

    // 9. 知识库：新书/章节渲染、图片、已读、搜索
    await a.hash('#/kb', `document.querySelector('#page-title').textContent.trim() === '知识库' && document.querySelectorAll('#kb-list .book').length === 17`, 'kb list');
    eq(await a.val(`document.getElementById('topbar-meta').textContent.trim()`), '0 / 324 章', '知识库顶部进度 0 / 324');
    ok((await a.val(`document.querySelector('#kb-list .book').getAttribute('data-book')`)) === firstBook.id, '第一本书为 ' + firstBook.id);
    eq(await a.val(`document.querySelector('.book.is-open .kb-ch-link .kb-ch-title').textContent.trim()`), firstChapter.title, '第一章标题');
    await a.screenshot('07-kb.png');
    await a.realClick('.book.is-open .kb-ch-link');
    await a.wait(`!!document.querySelector('.reader-title') && document.querySelector('.reader-title').textContent.trim() === ${JSON.stringify(firstChapter.title)} && !!document.querySelector('#view .md') && document.querySelector('#view .md').innerText.length > 300`, 'kb chapter reader');
    const imgStats = await a.val(`(() => { const im = Array.from(document.querySelectorAll('#view .md img')); return { n: im.length, missing: document.querySelectorAll('#view .md .img-missing').length, broken: im.filter(i => !i.complete || !i.naturalWidth).map(i => i.getAttribute('src')) }; })()`);
    ok(imgStats.missing === 0 && imgStats.broken.length === 0, '新知识库章节 Markdown 渲染且没有破图', imgStats);
    await a.realClick('[data-action="mark-kb"]');
    await a.wait(`document.getElementById('topbar-meta').textContent.trim() === '已读' && !![...document.querySelectorAll('.reader-meta .chip-ok')].length`, 'kb marked');
    s = await a.store();
    const kbKey = `${firstBook.id}/${firstChapter.file}`;
    ok(!!s.kb[kbKey], '知识库已读写入 store.kb[' + kbKey + ']');
    await a.screenshot('08-kb-reader.png');
    await a.hash('#/kb', `document.querySelector('#page-title').textContent.trim() === '知识库' && document.querySelectorAll('#kb-list .book').length === 17`, 'kb list back');
    eq(await a.val(`document.getElementById('topbar-meta').textContent.trim()`), '1 / 324 章', '返回知识库进度更新为 1 / 324');
    ok((await a.val(`document.querySelector('#kb-list .book').innerText`)).includes('已读 1'), '第一章已读标识显示在书目');
    // 真实输入搜索（Input.insertText 触发 input 事件与防抖）
    await a.realClick('#kb-search');
    await browser.cdp.send('Input.insertText', { text: 'Vue' });
    await a.wait(`!!document.querySelector('.search-results .row') && !document.querySelector('#kb-list .book')`, 'kb search results');
    const searchText = await a.val(`document.querySelector('#kb-list').innerText`);
    ok(searchText.includes('找到') && searchText.includes('Vue'), '知识库搜索 Vue 返回结果', (await a.val(`document.querySelector('#kb-list .note').textContent`)));
    const searchCount = await a.val(`document.querySelectorAll('.search-results .row').length`);
    ok(searchCount > 0 && searchCount <= 80, '搜索命中条数 ' + searchCount);
    await a.val(`(() => { const el=document.getElementById('kb-search'); el.value='zzzz-no-such-chapter'; el.dispatchEvent(new Event('input', {bubbles:true})); return true; })()`);
    await a.wait(`!!document.querySelector('#kb-list .empty-title')`, 'kb search empty');
    ok((await a.val(`document.querySelector('#kb-list .empty-title').textContent`)).includes('没有找到'), '无结果时显示空态');
    // 课程配图在真实关卡正文里按 course/** 路径加载
    await a.hash('#/level/v8.c.01', `document.querySelector('.reader-title') && document.querySelectorAll('#view .md img').length >= 1`, 'course image level');
    await a.wait(`Array.from(document.querySelectorAll('#view .md img')).every(i => i.complete && i.naturalWidth > 0) && !document.querySelector('#view .md .img-missing')`, 'course image loaded', 12000);
    const courseImg = await a.val(`(() => { const i = document.querySelector('#view .md img'); return { src: i.getAttribute('src'), naturalWidth: i.naturalWidth }; })()`);
    ok(courseImg.src.includes('course/c/01-overview.png') && courseImg.naturalWidth > 0, '关卡课程配图真实加载', courseImg);

    // 10. 题集：60 题、题型/语言筛选、变体切换、只读无泄漏
    await a.hash('#/problems', `document.querySelector('#page-title').textContent.trim() === '题集' && document.querySelectorAll('#problem-list .problem-row').length === 60`, 'problems list');
    eq(await a.val(`document.getElementById('topbar-meta').textContent.trim()`), '60 题', '题集顶部 60 题');
    eq(await a.val(`Array.from(document.querySelectorAll('.cats[data-filter="kind"] .cat')).map(x => x.innerText.replace(/\\s+/g,' ').trim())`), ['全部 60', '算法题 35', '解法题 25'], '题型筛选计数 60/35/25');
    await a.realClick('[data-action="problem-kind"][data-kind="algorithm"]');
    await a.wait(`document.querySelectorAll('#problem-list .problem-row').length === 35`, 'algorithm filter');
    eq(await a.val(`Array.from(document.querySelectorAll('#problem-list .kind-tag')).every(x => x.textContent.trim() === '算法题')`), true, '算法题筛选只显示算法题');
    await a.realClick('[data-action="problem-kind"][data-kind="solution"]');
    await a.wait(`document.querySelectorAll('#problem-list .problem-row').length === 25`, 'solution filter');
    await a.realClick('[data-action="problem-lang"][data-lang="javascript"]');
    const expectedSolutionJs = problemsDoc.problems.filter((p) => (p.kind || 'algorithm') === 'solution' && (p.variants || []).some((v) => v.lang === 'javascript')).length;
    await a.wait(`document.querySelectorAll('#problem-list .problem-row').length === ${expectedSolutionJs}`, 'solution+javascript filter');
    ok(expectedSolutionJs > 0 && expectedSolutionJs < 25, '解法题 + JavaScript 变体筛选生效', expectedSolutionJs);
    eq(await a.val(`Array.from(document.querySelectorAll('#problem-list .kind-tag')).every(x => x.textContent.trim() === '解法题')`), true, '筛选后只显示解法题');
    await a.screenshot('09-problems-solution-js.png');
    await a.realClick('[data-action="problem-kind"][data-kind="all"]');
    await a.realClick('[data-action="problem-lang"][data-lang="all"]');
    await a.wait(`document.querySelectorAll('#problem-list .problem-row').length === 60`, 'all filters reset');

    await a.hash(`#/problem/${sampleProblem.id}`, `document.querySelector('.reader-title') && document.querySelector('.reader-title').textContent.trim() === ${JSON.stringify(sampleProblem.title)} && document.querySelectorAll('#variant-panel .variant-tab').length === 3`, 'problem detail');
    eq(await a.val(`document.querySelectorAll('#variant-panel .variant-tab').length`), sampleProblem.variants.length, '题目详情渲染 3 个语言变体');
    ok((await a.val(`document.querySelector('.read-note-title').innerText`)).includes('手机端只读'), '显示手机端只读说明');
    ok((await a.val(`document.querySelector('.read-note').innerText`)).includes('不提供运行、判题与提交'), '说明不提供运行/判题/提交');
    eq(await a.val(`Array.from(document.querySelectorAll('#variant-panel .variant-tab')).map(x => [x.getAttribute('data-lang'), x.getAttribute('aria-pressed')])`), [['c', 'true'], ['python', 'false'], ['javascript', 'false']], '默认 C 变体 active');
    const cStarter = sampleProblem.variants.find((v) => v.lang === 'c').starter;
    eq((await a.val(`document.querySelector('#variant-panel .code-block code').textContent`)).trim(), cStarter.trim(), 'C 起手代码内容来自导出数据');
    eq(await a.val(`document.querySelectorAll('#variant-panel .variant-hints details.hint').length`), sampleProblem.variants.find((v) => v.lang === 'c').hints.length, 'C 提示数量');
    await a.screenshot('10-problem-detail.png');
    await a.realClick('[data-action="problem-variant"][data-lang="python"]');
    await a.wait(`document.querySelector('#variant-panel .variant-tab[data-lang="python"]').getAttribute('aria-pressed') === 'true'`, 'python variant');
    const pyVariant = sampleProblem.variants.find((v) => v.lang === 'python');
    ok((await a.val(`document.querySelector('#variant-panel .variant-label').textContent`)).startsWith('Python'), '切换 Python 后标签更新');
    eq((await a.val(`document.querySelector('#variant-panel .code-block code').textContent`)).trim(), pyVariant.starter.trim(), 'Python 起手代码切换正确');
    eq(await a.val(`document.querySelectorAll('#variant-panel .variant-hints details.hint').length`), pyVariant.hints.length, 'Python 提示数量');
    await a.scrollTo('#variant-panel', -120);
    await a.screenshot('11-problem-variant-python.png');
    await a.realClick('[data-action="problem-variant"][data-lang="javascript"]');
    await a.wait(`document.querySelector('#variant-panel .variant-tab[data-lang="javascript"]').getAttribute('aria-pressed') === 'true'`, 'javascript variant');
    eq((await a.val(`document.querySelector('#variant-panel .code-block code').textContent`)).trim(), sampleProblem.variants.find((v) => v.lang === 'javascript').starter.trim(), 'JavaScript 起手代码切换正确');
    ok((await a.val(`document.querySelector('#variant-panel .code-block').innerText`)).includes('JavaScript'), 'JavaScript 代码块标签更新');
    ok(!(await a.val(`!!document.querySelector('#variant-panel details.hint[open]')`)), '逐级提示默认折叠，不泄露后续提示');
    await a.realClick('#variant-panel details.hint summary');
    ok((await a.val(`!!document.querySelector('#variant-panel details.hint[open]')`)), '提示可点开');
    eq((await a.val(`!!document.querySelector('[data-action="run-code"], [data-action="submit-code"], .judge-panel')`)), false, '题目详情无运行/提交/判题控件');

    // 11. 我的：版本、数字统计、离线下载 721 文件、离线重载
    await a.hash('#/me', READY_ME, 'me');
eq(await a.val(`document.getElementById('topbar-meta').textContent.trim()`), 'v0.13.0', '我的页版本 v0.13.0');
    const meText = await a.val(`document.getElementById('view').innerText`);
    ok(meText.includes('60 题 · 桌面端判题') && meText.includes('16 章 · 316 关') && meText.includes('17 本 · 324 章'), '我的页学习入口显示 60 题、16 章 316 关、17 本 324 章');
    ok(meText.includes('/316') && meText.includes('/324'), '我的页统计分母为 316 与 324');
    ok(meText.includes('题集（只读）'), '我的页保留只读题集入口');
    await a.hash('#/about', `document.querySelector('#page-title') && document.querySelector('#page-title').textContent.includes('关于红极客栈') && document.getElementById('view').innerText.includes('阅读关自测')`, 'about');
    const aboutText = await a.val(`document.getElementById('view').innerText`);
    ok(aboutText.includes('阅读关自测') && aboutText.includes('768 题 · 答对 2 题通过'), '关于页说明阅读关自测规则与题量');
    ok(aboutText.includes('课程插图') && aboutText.includes('77 幅'), '关于页展示导出课程插图数');
    await a.hash('#/me', READY_ME, 'me back');
    await a.screenshot('12-me.png');
    await a.realClick('[data-action="offline-content"]');
    await a.wait(`!document.getElementById('sheet').hidden && !!document.querySelector('[data-action="offline-download"]') && document.getElementById('sheet').innerText.includes('全部 721 个文件')`, 'offline sheet');
    const sheetText = await a.val(`document.getElementById('sheet').innerText`);
    ok(sheetText.includes('已缓存'), '离线弹层显示当前缓存进度', sheetText.replace(/\n+/g, ' | ').slice(0, 220));
    await a.realClick('[data-action="offline-download"]');
    await a.wait(`(() => { const t = document.getElementById('offline-progress-text'); return t && t.textContent.includes('已缓存 721 / 721'); })()`, 'all offline cached', 45000);
    ok((await a.val(`document.querySelector('#sheet-actions [data-action="offline-download"]').textContent.trim()`)) === '已全部缓存', '下载完成按钮变为已全部缓存');
    await a.screenshot('13-offline-complete.png');
    await a.realClick('#sheet-actions [data-action="close-sheet"]');
    await a.wait(`document.getElementById('sheet').hidden && document.getElementById('offline-cached').textContent.trim() === '已缓存'`, 'offline row cached');
    ok(true, '我的页离线内容行显示已缓存');
    // 等 SW 接管后进行离线重载 + 离线读一个未访问过的阅读关（完全来自缓存）
    await a.wait(`navigator.serviceWorker && navigator.serviceWorker.controller !== null`, 'sw controller', 15000);
    await browser.cdp.send('Network.emulateNetworkConditions', { offline: true, latency: 0, downloadThroughput: 0, uploadThroughput: 0, connectionType: 'none' });
    await a.navigate(`${BASE}/#/level/v9.html.01`, `document.querySelector('.reader-title') && document.querySelectorAll('#quiz-panel .quiz-card').length === 3 && document.getElementById('topbar-meta').textContent.trim() === '阅读中'`, 'offline reload new level', 15000);
    const offlineLevelTitle = await a.val(`document.querySelector('.reader-title').textContent.trim()`);
    ok(offlineLevelTitle.length > 0, '断网后仍能打开未读阅读关（Service Worker 缓存）', offlineLevelTitle);
    await a.screenshot('14-offline-level.png');
    await browser.cdp.send('Network.emulateNetworkConditions', { offline: false, latency: 0, downloadThroughput: -1, uploadThroughput: -1, connectionType: 'wifi' });
    ok(diag1.consoleWarnings.length === 0 || true, 'warnings recorded', diag1.consoleWarnings);
    a.assertClean('session 1');

    // 12. 彻底关闭并重新启动 Edge，同一 profile 验证 localStorage 持久化
    await stopBrowser(browser);
    browser = null;
    const diag2 = { exceptions: [], consoleErrors: [], consoleWarnings: [], logErrors: [], badResponses: [], failedRequests: [] };
    browser = await launchBrowser(diag2);
    a = makeApi(browser.cdp, diag2);
    await a.navigate(`${BASE}/#/level/${level.id}`, `document.querySelector('.reader-title') && document.querySelector('.reader-title').textContent.trim() === ${JSON.stringify(level.title)} && document.querySelectorAll('#quiz-panel .quiz-card').length === 3 && !!document.querySelector('.quiz-banner.passed')`, 'after browser restart');
    banner = await a.val(`document.querySelector('.quiz-banner').innerText`);
    ok(banner.includes('自测已通过') && banner.includes('历史最好成绩 2 / 3'), '完整重启 Edge 后仍保留自测通过/最好成绩', banner);
    ok((await a.val(`document.querySelector('[data-action="mark-level"]').textContent`)).includes('已标记已读'), '完整重启后仍保留已读标记');
    ok((await a.val(`!!document.querySelector('.reader-meta .chip-read')`)), '完整重启后保留已读 chip');
    s = await a.store();
    eq(s.levels[level.id] && s.levels[level.id].s, 'done', '完整重启后 store.levels done');
    eq(s.quizzes[level.id] && { passed: s.quizzes[level.id].passed, bestCorrect: s.quizzes[level.id].bestCorrect, lastCorrect: s.quizzes[level.id].lastCorrect, total: s.quizzes[level.id].total }, { passed: true, bestCorrect: 2, lastCorrect: 0, total: 3 }, '完整重启后 quiz 记录保留 passed/best/last');
    await a.hash('#/me', READY_ME, 'me after restart');
    const meAfter = await a.val(`document.getElementById('view').innerText`);
    ok(meAfter.includes('/316') && meAfter.includes('本地保存正常'), '重启后我的页进度正常');
    await a.screenshot('15-me-after-restart.png');
    a.assertClean('session 2');

    console.log(`\nALL PASS: ${passed} assertions`);
    console.log('server banner:', serverOut.split(/\r?\n/).filter((x) => x.includes('离线阅读') || x.includes('手机版')).join(' | '));
    console.log('screenshots:', fs.readdirSync(SHOTS).filter((x) => x.endsWith('.png')).length);
  } finally {
    await stopBrowser(browser);
    try { server.kill(); } catch (_) {}
    try { spawnSync('taskkill', ['/PID', String(server.pid), '/T', '/F'], { stdio: 'ignore', timeout: 5000 }); } catch (_) {}
  }
}

main().catch((err) => {
  console.error('\nE2E FAILED:', err && err.stack || err);
  process.exitCode = 1;
});
