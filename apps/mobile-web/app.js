/* 红极客栈 · 手机版
   离线优先的单页应用：hash 路由 + 本地数据 + localStorage 进度。
   只做阅读：不运行代码、不判题；可运行关卡只展示代码与预期输出。 */
(function () {
  'use strict';

  /* ---------- 旧版 Android WebView 兼容垫片 ----------
     minSdk 23 的 Android 6 初始 WebView 是 Chrome 44：没有 Array#find /
     findIndex / includes，也没有 URLSearchParams。CSS 变量要求 Chrome 49，
     低于 49 由 APK 原生层提示更新 Android System WebView；这里先把 44–48 的
     JS 补上，保证数据加载与路由不会在启动时抛错。 */
  if (!Array.prototype.find) {
    Array.prototype.find = function (predicate, thisArg) {
      if (this == null) throw new TypeError('Array.prototype.find called on null or undefined');
      if (typeof predicate !== 'function') throw new TypeError('predicate must be a function');
      var list = Object(this);
      var length = list.length >>> 0;
      for (var i = 0; i < length; i++) {
        if (i in list && predicate.call(thisArg, list[i], i, list)) return list[i];
      }
      return undefined;
    };
  }
  if (!Array.prototype.findIndex) {
    Array.prototype.findIndex = function (predicate, thisArg) {
      if (this == null) throw new TypeError('Array.prototype.findIndex called on null or undefined');
      if (typeof predicate !== 'function') throw new TypeError('predicate must be a function');
      var list = Object(this);
      var length = list.length >>> 0;
      for (var i = 0; i < length; i++) {
        if (i in list && predicate.call(thisArg, list[i], i, list)) return i;
      }
      return -1;
    };
  }
  if (!Array.prototype.includes) {
    Array.prototype.includes = function (search, fromIndex) {
      if (this == null) throw new TypeError('Array.prototype.includes called on null or undefined');
      var list = Object(this);
      var length = list.length >>> 0;
      if (!length) return false;
      var start = fromIndex | 0;
      if (start < 0) start = Math.max(length + start, 0);
      for (var i = start; i < length; i++) {
        var value = list[i];
        if (value === search || (value !== value && search !== search)) return true;
      }
      return false;
    };
  }
  if (!String.prototype.includes) {
    String.prototype.includes = function (search, start) {
      if (search instanceof RegExp) throw new TypeError('first argument must not be a RegExp');
      return String(this).indexOf(String(search), start || 0) !== -1;
    };
  }
  if (!Element.prototype.closest) {
    Element.prototype.closest = function (selector) {
      var node = this;
      while (node && node.nodeType === 1) {
        var matches = node.matches || node.msMatchesSelector || node.webkitMatchesSelector;
        if (matches && matches.call(node, selector)) return node;
        node = node.parentNode;
      }
      return null;
    };
  }

  // URLSearchParams 从 Chrome 49 起才有；这里只需要读 ?state=xx，手写解析即可。
  function queryParam(name) {
    var search = window.location.search || '';
    if (search.charAt(0) === '?') search = search.slice(1);
    if (!search) return null;
    var pairs = search.split('&');
    for (var i = 0; i < pairs.length; i++) {
      var pair = pairs[i];
      if (!pair) continue;
      var eq = pair.indexOf('=');
      var key = eq < 0 ? pair : pair.slice(0, eq);
      var value = eq < 0 ? '' : pair.slice(eq + 1);
      try { key = decodeURIComponent(key.replace(/\+/g, ' ')); } catch (e1) { /* 保留原文 */ }
      try { value = decodeURIComponent(value.replace(/\+/g, ' ')); } catch (e2) { /* 保留原文 */ }
      if (key === name) return value;
    }
    return null;
  }

  var MD = window.HJMarkdown;
  var SHELL = !!window.__HJ_SHELL__; // APK WebView 壳：资源已内置，关闭 SW / 安装 / 离线下载

  /* ---------- 小工具 ---------- */

  function $(sel, root) { return (root || document).querySelector(sel); }
  function $$(sel, root) { return Array.prototype.slice.call((root || document).querySelectorAll(sel)); }
  function pad2(n) { return n < 10 ? '0' + n : String(n); }
  function esc(value) { return MD.escape(value == null ? '' : value); }
  function attr(value) { return esc(value); }
  function nowIso() { return new Date().toISOString(); }
  function dayKey(d) {
    d = d || new Date();
    return d.getFullYear() + '-' + pad2(d.getMonth() + 1) + '-' + pad2(d.getDate());
  }
  function fmtDay(d) {
    return d.getFullYear() + '.' + pad2(d.getMonth() + 1) + '.' + pad2(d.getDate());
  }
  function weekday(d) { return '日一二三四五六'.charAt(d.getDay()); }
  function fmtShortDate(iso) {
    if (!iso) return '';
    var d = new Date(iso);
    if (isNaN(d.getTime())) return '';
    return pad2(d.getMonth() + 1) + '-' + pad2(d.getDate()) + ' ' + pad2(d.getHours()) + ':' + pad2(d.getMinutes());
  }
  function minsText(mins) { return mins ? '约 ' + mins + ' 分钟' : ''; }
  function langLabel(lang) {
    var map = {
      c: 'C', python: 'Python', javascript: 'JavaScript', html: 'HTML', nodejs: 'Node.js',
      react: 'React', vue: 'Vue', nextjs: 'Next.js', fastapi: 'FastAPI', docker: 'Docker',
      linux: 'Linux', flutter: 'Flutter'
    };
    return map[lang] || (lang ? lang.toUpperCase() : '');
  }
  function diffLabel(diff) { return { easy: '简单', medium: '中等', hard: '困难' }[diff] || diff; }
  function kindLabel(kind) { return kind === 'solution' ? '解法题' : '算法题'; }
  function pct(part, total) { return total > 0 ? Math.min(100, Math.round((part / total) * 100)) : 0; }

  function icon(name, cls) {
    // 旧 WebView（Chrome < 50）只认 xlink:href；新内核两个都认，保留 href 即可。
    return '<svg class="i' + (cls ? ' ' + cls : '') + '" aria-hidden="true"><use href="#i-' + name +
      '" xlink:href="#i-' + name + '"></use></svg>';
  }

  /* ---------- 本地进度 ---------- */

  var STORE_KEY = 'hongji.mobile.v1';
  var OFFLINE_CACHE = 'hongji-mobile-v1.5.0'; // 与 sw.js 的 VERSION 保持一致
  var OFFLINE = { manifest: null, total: 0, cached: 0, busy: false };
  var memoryStore = null;
  var storageOk = true;

  function freshStore() {
    return { v: 2, levels: {}, kb: {}, quizzes: {}, days: {}, createdAt: nowIso(), updatedAt: nowIso() };
  }

  function normalizeStore(raw) {
    var s = raw && typeof raw === 'object' ? raw : {};
    function dict(v) { return v && typeof v === 'object' && !Array.isArray(v) ? v : {}; }
    var levels = {};
    Object.keys(dict(s.levels)).forEach(function (id) {
      var rec = s.levels[id];
      levels[id] = typeof rec === 'string' ? { s: rec, t: null } : rec;
    });
    var kb = {};
    Object.keys(dict(s.kb)).forEach(function (id) {
      var rec = s.kb[id];
      kb[id] = typeof rec === 'string' ? { s: 'done', t: rec } : rec;
    });
    var quizzes = {};
    Object.keys(dict(s.quizzes)).forEach(function (id) {
      var q = s.quizzes[id];
      if (q && typeof q === 'object' && !Array.isArray(q)) quizzes[id] = q;
    });
    return {
      v: 2,
      levels: levels,
      kb: kb,
      quizzes: quizzes,
      days: dict(s.days),
      createdAt: s.createdAt || nowIso(),
      updatedAt: s.updatedAt || nowIso()
    };
  }

  var store = loadStore();

  function loadStore() {
    try {
      var raw = window.localStorage.getItem(STORE_KEY);
      return normalizeStore(raw ? JSON.parse(raw) : null);
    } catch (err) {
      storageOk = false;
      return memoryStore || freshStore();
    }
  }

  function saveStore() {
    store.updatedAt = nowIso();
    try {
      window.localStorage.setItem(STORE_KEY, JSON.stringify(store));
      storageOk = true;
    } catch (err) {
      storageOk = false;
      memoryStore = store;
      console.warn('本地进度保存失败，本次仅在内存中保留', err);
    }
  }

  function touchDay() {
    var k = dayKey();
    if (!store.days[k]) {
      store.days[k] = nowIso();
      saveStore();
    }
  }

  function levelState(id) {
    var rec = store.levels[id];
    return rec ? rec.s : '';
  }

  function setLevelState(id, next) {
    if (!next) {
      delete store.levels[id];
    } else {
      store.levels[id] = { s: next, t: nowIso() };
    }
    touchDay();
    saveStore();
  }

  /* 阅读关自测：至少答对 2 题才通过；通过的记录保留最好成绩，重做失败不会抹掉已通过状态。 */
  function quizRecord(id) {
    var rec = store.quizzes[id];
    return rec && typeof rec === 'object' ? rec : null;
  }

  function quizPassed(id) {
    var rec = quizRecord(id);
    return !!(rec && rec.passed);
  }

  function setQuizResult(id, correct, total) {
    var prev = quizRecord(id) || {};
    var rec = {
      passed: !!(prev.passed || correct >= 2),
      bestCorrect: Math.max(Number(prev.bestCorrect) || 0, correct),
      lastCorrect: correct,
      total: total,
      updatedAt: nowIso()
    };
    store.quizzes[id] = rec;
    touchDay();
    saveStore();
    return rec;
  }

  function kbState(key) {
    var rec = store.kb[key];
    return rec ? (rec.s || 'done') : '';
  }

  function setKbState(key, next) {
    if (!next) delete store.kb[key];
    else store.kb[key] = { s: 'done', t: nowIso() };
    touchDay();
    saveStore();
  }

  function countDone() {
    if (allLevels.length) {
      return allLevels.filter(function (lv) { return levelState(lv.id) === 'done'; }).length;
    }
    return Object.keys(store.levels).filter(function (id) { return store.levels[id].s === 'done'; }).length;
  }
  function countReading() {
    if (allLevels.length) {
      return allLevels.filter(function (lv) { return levelState(lv.id) === 'reading'; }).length;
    }
    return Object.keys(store.levels).filter(function (id) { return store.levels[id].s === 'reading'; }).length;
  }
  function countKbRead() {
    return Object.keys(store.kb).length;
  }

  function streakDays() {
    var d = new Date();
    var n = 0;
    if (!store.days[dayKey(d)]) d.setDate(d.getDate() - 1);
    while (store.days[dayKey(d)]) {
      n++;
      d.setDate(d.getDate() - 1);
    }
    return n;
  }

  /* ---------- 数据 ---------- */

  var DATA = { meta: null, path: null, kb: null, problems: null };
  var allLevels = [];
  var levelIndex = {};
  var bookIndex = {};
  var kbChapters = [];
  var problemIndex = {};
  var levelCache = {};
  var kbCache = {};
  var ready = false;

  function fetchJSON(url) {
    return fetch(url, { cache: 'no-cache' }).then(function (res) {
      if (!res.ok) throw new Error(url + ' → HTTP ' + res.status);
      return res.json();
    });
  }

  function loadData() {
    return Promise.all([
      fetchJSON('./data/meta.json'),
      fetchJSON('./data/path.json'),
      fetchJSON('./data/kb.json'),
      fetchJSON('./data/problems.json')
    ]).then(function (list) {
      DATA.meta = list[0];
      DATA.path = list[1];
      DATA.kb = list[2];
      DATA.problems = list[3];

      DATA.path.chapters.forEach(function (ch) {
        ch.levels.forEach(function (lv, i) {
          var item = {
            id: lv.id, title: lv.title, kind: lv.kind, lang: lv.lang, mins: lv.mins,
            chars: lv.chars, chapterId: ch.id, chapterTitle: ch.title,
            chapterIndex: ch.index, order: i
          };
          allLevels.push(item);
          levelIndex[lv.id] = item;
        });
      });

      DATA.kb.books.forEach(function (book) {
        bookIndex[book.id] = book;
        book.chapters.forEach(function (ch) {
          kbChapters.push({ book: book, chapter: ch, key: book.id + '/' + ch.file });
        });
      });

      DATA.problems.problems.forEach(function (p) { problemIndex[p.id] = p; });
      ready = true;
    });
  }

  function firstUnfinished() {
    for (var i = 0; i < allLevels.length; i++) {
      if (levelState(allLevels[i].id) !== 'done') return allLevels[i];
    }
    return allLevels.length ? allLevels[allLevels.length - 1] : null;
  }

  function allDone() {
    return allLevels.length > 0 && countDone() >= allLevels.length;
  }

  function levelHref(id) { return '#/level/' + encodeURIComponent(id); }

  function kbHref(bookId, file, sec) {
    var url = '#/kb-read/' + encodeURIComponent(bookId) + '/' + encodeURIComponent(file);
    return sec ? url + '?sec=' + encodeURIComponent(sec) : url;
  }

  /* ---------- 外壳 ---------- */

  var backBtn = $('#back-btn');
  var eyebrowEl = $('#eyebrow');
  var titleEl = $('#page-title');
  var topMetaEl = $('#topbar-meta');
  var readbarEl = $('#readbar');
  var readbarFill = $('#readbar-fill');
  var viewEl = $('#view');
  var tabbar = $('#tabbar');
  var toastEl = $('#toast');
  var sheetEl = $('#sheet');
  var sheetTitleEl = $('#sheet-title');
  var sheetTextEl = $('#sheet-text');
  var sheetActionsEl = $('#sheet-actions');
  var actionsBar = $('#actions-bar');

  var TAB_OF_ROUTE = {
    today: 'today', learn: 'learn', level: 'learn', kb: 'kb', 'kb-read': 'kb',
    problems: 'today', problem: 'today', me: 'me', about: 'me'
  };

  var TAB_TITLES = { today: '今日', learn: '学习', kb: '知识库', me: '我的' };

  function setTopbar(opts) {
    opts = opts || {};
    backBtn.hidden = !opts.back;
    eyebrowEl.textContent = opts.eyebrow || '红极客栈 · 手机版';
    titleEl.textContent = opts.title || '今日';
    topMetaEl.textContent = opts.meta || '';
    readbarEl.hidden = !opts.readbar;
    if (!opts.readbar) readbarFill.style.width = '0%';
    var reader = !!opts.back;
    document.body.dataset.chrome = reader ? 'reader' : 'tabs';
    actionsBar.hidden = !opts.actions;
    actionsBar.innerHTML = opts.actions || '';
    var active = TAB_OF_ROUTE[opts.tab] || opts.tab || '';
    $$('.tab', tabbar).forEach(function (tab) {
      if (tab.getAttribute('data-tab') === active) tab.setAttribute('aria-current', 'page');
      else tab.removeAttribute('aria-current');
    });
  }

  var STATE_OF_ROUTE = {
    today: 'today', learn: 'learn', kb: 'kb', me: 'me', level: 'level',
    'kb-read': 'kbchapter', problems: 'problems', problem: 'problem', about: 'me'
  };

  var toastTimer = null;
  var toastHideTimer = null;
  function toast(message) {
    toastEl.textContent = message;
    toastEl.hidden = false;
    window.requestAnimationFrame(function () { toastEl.classList.add('show'); });
    window.clearTimeout(toastTimer);
    window.clearTimeout(toastHideTimer);
    toastTimer = window.setTimeout(function () {
      toastEl.classList.remove('show');
      toastHideTimer = window.setTimeout(function () { toastEl.hidden = true; }, 220);
    }, 2200);
  }

  var lastFocus = null;
  function openSheet(opts) {
    lastFocus = document.activeElement;
    sheetTitleEl.textContent = opts.title || '确认';
    sheetTextEl.innerHTML = opts.html || '';
    sheetActionsEl.innerHTML = (opts.actions || []).map(function (a) {
      return '<button class="btn ' + (a.cls || 'btn-ghost') + '" type="button" data-action="' +
        attr(a.action) + '">' + esc(a.label) + '</button>';
    }).join('');
    sheetEl.hidden = false;
    window.requestAnimationFrame(function () { sheetEl.classList.add('open'); });
  }

  function closeSheet() {
    if (sheetEl.hidden) return;
    sheetEl.classList.remove('open');
    window.setTimeout(function () { sheetEl.hidden = true; }, 200);
    if (lastFocus && lastFocus.focus) lastFocus.focus();
  }

  /* ---------- 路由 ---------- */

  var currentRoute = null;
  var renderToken = 0;
  var lastTab = '#/today';
  var lastAppliedState = null;

  function parseRoute() {
    var hash = window.location.hash || '#/today';
    var body = hash.replace(/^#/, '');
    var qIndex = body.indexOf('?');
    var query = {};
    if (qIndex >= 0) {
      body.slice(qIndex + 1).split('&').forEach(function (pair) {
        if (!pair) return;
        var kv = pair.split('=');
        query[decodeURIComponent(kv[0])] = decodeURIComponent(kv.slice(1).join('=') || '');
      });
      body = body.slice(0, qIndex);
    }
    var parts = body.split('/').filter(Boolean).map(function (p) {
      try { return decodeURIComponent(p); } catch (e) { return p; }
    });
    var name = parts[0] || 'today';
    var route = { name: name, parts: parts, query: query };
    if (name === 'level') route.id = parts[1] || '';
    else if (name === 'kb-read') { route.bookId = parts[1] || ''; route.file = parts[2] || ''; }
    else if (name === 'problem') route.id = parts[1] || '';
    return route;
  }

  function underTab(name) {
    return ['today', 'learn', 'kb', 'me'].indexOf(name) >= 0;
  }

  function renderRoute() {
    if (!ready) return;
    var route = parseRoute();
    if (underTab(route.name)) lastTab = '#/' + route.name;
    currentRoute = route;
    lastAppliedState = STATE_OF_ROUTE[route.name] || 'today';
    document.documentElement.setAttribute('data-state', lastAppliedState);
    renderToken++;
    var token = renderToken;
    window.scrollTo(0, 0);
    updateReadbar();

    if (route.name === 'today') renderToday();
    else if (route.name === 'learn') renderLearn();
    else if (route.name === 'kb') renderKB();
    else if (route.name === 'me') renderMe();
    else if (route.name === 'level') renderLevel(route, token);
    else if (route.name === 'kb-read') renderKbChapter(route, token);
    else if (route.name === 'problems') renderProblems();
    else if (route.name === 'problem') renderProblem(route);
    else if (route.name === 'about') renderAbout();
    else { window.location.replace('#/today'); }
  }

  function stateRoute(state) {
    if (!ready) return null;
    if (state === 'level') {
      var lv = firstUnfinished();
      return lv ? levelHref(lv.id) : '#/learn';
    }
    if (state === 'kbchapter') {
      var book = DATA.kb.books[0];
      var ch = book && book.chapters[0];
      return ch ? kbHref(book.id, ch.file) : '#/kb';
    }
    if (state === 'problem') {
      var p = DATA.problems.problems[0];
      return p ? '#/problem/' + encodeURIComponent(p.id) : '#/problems';
    }
    if (state === 'problems') return '#/problems';
    if (state === 'today' || state === 'learn' || state === 'kb' || state === 'me') return '#/' + state;
    return null;
  }

  /* ---------- 今日 ---------- */

  function greeting() {
    var h = new Date().getHours();
    if (h < 5) return '夜深了';
    if (h < 11) return '早上好';
    if (h < 14) return '中午好';
    if (h < 18) return '下午好';
    return '晚上好';
  }

  function renderToday() {
    var total = DATA.meta.counts.levels;
    var done = countDone();
    var kbRead = countKbRead();
    var rec = firstUnfinished();
    var finished = allDone();
    var wrong = (DATA.meta.desktopActivity.recentWrong || [])[0] || null;
    var d = new Date();
    var streak = streakDays();

    setTopbar({
      tab: 'today',
      eyebrow: fmtDay(d) + ' · 周' + weekday(d),
      title: '今日',
      meta: '连续 ' + streak + ' 天'
    });

    var hero;
    if (finished && rec) {
      hero =
        '<article class="hero">' +
          '<p class="hero-label"><span>学习路径</span><span class="num">' + total + ' / ' + total + '</span></p>' +
          '<h2 class="hero-title">' + total + ' 关已全部读完</h2>' +
          '<p class="hero-meta"><span>随时回来复习</span><span>·</span><span>知识库还有 ' +
            (DATA.meta.counts.kbChapters - kbRead) + ' 章待读</span></p>' +
          '<div class="hero-progress"><div class="progress-line"><span style="width:100%"></span></div>' +
            '<div class="progress-meta"><span>学习路径 · 全部完成</span><span class="num">100%</span></div></div>' +
          '<div class="hero-actions">' +
            '<a class="btn btn-primary" href="' + levelHref(rec.id) + '">复习最后一关</a>' +
            '<a class="btn-text" href="#/kb">去知识库' + icon('chevron') + '</a>' +
          '</div>' +
        '</article>';
    } else if (rec) {
      var st = levelState(rec.id);
      var label = st === 'reading' ? '继续阅读' : (done === 0 ? '从这里开始' : '继续学习');
      var kind = rec.kind === 'runnable' ? '可运行' : '阅读课';
      hero =
        '<article class="hero">' +
          '<p class="hero-label"><span>' + label + '</span><span class="num">第 ' +
            pad2(rec.chapterIndex) + ' 章</span></p>' +
          '<h2 class="hero-title">' + esc(rec.title) + '</h2>' +
          '<p class="hero-meta"><span>' + esc(rec.chapterTitle) + '</span><span>·</span><span>' +
            esc(kind) + '</span><span>·</span><span>' + minsText(rec.mins) + '</span></p>' +
          '<div class="hero-progress"><div class="progress-line"><span style="width:' + pct(done, total) +
            '%"></span></div><div class="progress-meta"><span>总进度 ' + done + ' / ' + total +
            '</span><span class="num">' + pct(done, total) + '%</span></div></div>' +
          '<div class="hero-actions">' +
            '<a class="btn btn-primary" href="' + levelHref(rec.id) + '">' +
            (st === 'reading' ? '继续阅读' : '开始学习') + '</a>' +
            '<a class="btn-text" href="#/learn">学习路径' + icon('chevron') + '</a>' +
          '</div>' +
        '</article>';
    } else {
      hero = '<div class="empty"><p class="empty-title">还没有学习路径</p>' +
        '<p class="empty-text">导出数据里没有找到关卡，请重新生成手机端数据。</p></div>';
    }

    var wrongHTML = wrong
      ? '<a class="row" href="#/problem/' + encodeURIComponent(wrong.problemId) + '">' +
          '<span class="wrong-mark">' + icon('alert') + '</span>' +
          '<span class="row-main"><span class="row-title">' + esc(wrong.title) + '</span>' +
          '<span class="row-sub"><span>' + esc(langLabel(wrong.lang)) + '</span><span>' +
            wrong.attempts + ' 次尝试</span><span>' + esc(fmtShortDate(wrong.lastAt)) +
            '</span><span>桌面端记录 · 只读</span></span></span>' +
          '<span class="row-chevron">' + icon('chevron') + '</span></a>'
      : '<div class="empty"><p class="empty-title">还没有错题记录</p>' +
        '<p class="empty-text">桌面端判题失败的题目会出现在这里，手机上只能看题面与提示。</p></div>';

    viewEl.innerHTML =
      '<section class="today-head">' +
        '<h2 class="greet">' + greeting() + '，客官</h2>' +
        '<p class="greet-sub">今天读几页？已完成 <span class="num">' + done + '</span> / ' + total +
          ' 关，知识库读过 <span class="num">' + kbRead + '</span> 章。</p>' +
      '</section>' +
      hero +
      '<div class="stats">' +
        '<div class="stat"><div class="stat-value">' + streak + '</div><div class="stat-label">连续天数</div></div>' +
        '<div class="stat"><div class="stat-value">' + done + '</div><div class="stat-label">已完成关</div></div>' +
        '<div class="stat"><div class="stat-value">' + kbRead + '</div><div class="stat-label">知识库已读</div></div>' +
      '</div>' +
      '<section class="section wrong">' +
        '<div class="section-head"><h2 class="section-title">最近错题</h2>' +
          '<a class="section-link" href="#/problems">题集 · 只读' + icon('chevron') + '</a></div>' +
        wrongHTML +
      '</section>' +
      '<div class="path-note"><span>学习路径 ' + DATA.meta.counts.chapters + ' 章 · ' +
        DATA.meta.counts.levels + ' 关</span><span>内容 ' + esc(DATA.meta.desktopVersion) +
        ' · W' + DATA.meta.seedContentVersion + '</span></div>';

    afterRender();
  }

  /* ---------- 学习 ---------- */

  var openChapters = {};
  var chapterInitialised = false;

  function chapterDoneCount(ch) {
    return ch.levels.filter(function (lv) { return levelState(lv.id) === 'done'; }).length;
  }

  function renderLearn() {
    var total = DATA.meta.counts.levels;
    var done = countDone();
    var reading = countReading();
    var rec = firstUnfinished();
    if (!chapterInitialised && rec) {
      openChapters[rec.chapterId] = true;
      chapterInitialised = true;
    }

    setTopbar({
      tab: 'learn',
      eyebrow: '学习路径 · 本地',
      title: '学习',
      meta: done + ' / ' + total
    });

    var summary =
      '<section class="summary">' +
        '<div class="summary-top"><div><span class="summary-value">' + done +
          '<small> / ' + total + '</small></span><div class="summary-label">已完成关卡</div></div>' +
          '<div class="summary-label">连续 ' + streakDays() + ' 天</div></div>' +
        '<div class="progress-line"><span style="width:' + pct(done, total) + '%"></span></div>' +
        '<div class="summary-chips"><span class="chip chip-ok">已完成 ' + done + '</span>' +
          '<span class="chip chip-accent">可运行 ' + DATA.meta.counts.runnable + '</span>' +
          '<span class="chip">阅读 ' + DATA.meta.counts.reading + '</span>' +
          (reading ? '<span class="chip chip-warn">阅读中 ' + reading + '</span>' : '') +
        '</div>' +
      '</section>' +
      '<p class="note">手机端只读：可运行关卡会显示代码与预期输出，运行与判题请用桌面端；' +
        '这里的「已读」只记在这台设备。</p>';

    var chapters = DATA.path.chapters.map(function (ch) {
      var chDone = chapterDoneCount(ch);
      var open = !!openChapters[ch.id];
      var levels = ch.levels.map(function (lv) {
        var st = levelState(lv.id);
        var tag = lv.kind === 'runnable'
          ? '<span class="level-tag run">可运行</span>'
          : '<span class="level-tag">阅读</span>';
        return '<a class="level-row ' + st + '" href="' + levelHref(lv.id) + '">' +
          '<span class="level-status" aria-hidden="true"></span>' +
          '<span class="level-title">' + esc(lv.title) + '</span>' + tag + '</a>';
      }).join('');
      return '<section class="chapter' + (open ? ' is-open' : '') + '" data-chapter="' + attr(ch.id) + '">' +
        '<button class="chapter-head" type="button" data-action="toggle-chapter" data-id="' + attr(ch.id) +
          '" aria-expanded="' + open + '">' +
          '<span class="chapter-no">' + pad2(ch.index) + '</span>' +
          '<span class="chapter-main"><span class="chapter-title">' + esc(ch.title) + '</span>' +
          '<span class="chapter-sub"><span>' + ch.levels.length + ' 关</span><span>·</span><span>可运行 ' +
            ch.runnable + '</span><span>·</span><span>已完成 ' + chDone + '</span></span></span>' +
          '<span class="chapter-chevron">' + icon('chevron') + '</span>' +
        '</button>' +
        '<div class="acc"><div class="acc-inner"><div class="chapter-levels">' + levels + '</div></div></div>' +
      '</section>';
    }).join('');

    viewEl.innerHTML = summary + '<div>' + chapters + '</div>';
    afterRender();
  }

  /* ---------- 知识库 ---------- */

  var kbCat = 'all';
  var kbQuery = '';
  var openBooks = {};
  var openH2 = {};
  var booksInitialised = false;

  function visibleBooks() {
    if (kbCat === 'all') return DATA.kb.books;
    return DATA.kb.books.filter(function (b) { return b.category === kbCat; });
  }

  function bookReadCount(book) {
    return book.chapters.filter(function (ch) { return kbState(book.id + '/' + ch.file); }).length;
  }

  function h2TargetId(book, ch) {
    return 'h2-' + (book.id + '-' + ch.file).replace(/[^a-zA-Z0-9_-]/g, '_');
  }

  function kbSearchResults(query) {
    var q = query.trim().toLowerCase();
    if (!q) return [];
    var out = [];
    DATA.kb.books.forEach(function (book) {
      book.chapters.forEach(function (ch) {
        var hay = [book.title, ch.title, ch.desc, (ch.tags || []).join(' '),
          (ch.h2 || []).map(function (x) { return x.text; }).join(' ')].join(' ').toLowerCase();
        if (hay.indexOf(q) >= 0) out.push({ book: book, ch: ch });
      });
    });
    return out;
  }

  function kbChapterRow(book, ch) {
    var key = book.id + '/' + ch.file;
    var read = !!kbState(key);
    var h2 = ch.h2 || [];
    var id = h2TargetId(book, ch);
    var open = !!openH2[key];
    return '<div class="kb-ch">' +
      '<div class="kb-ch-head">' +
        '<a class="kb-ch-link" href="' + kbHref(book.id, ch.file) + '">' +
          '<span class="kb-ch-title">' + esc(ch.title) + '</span>' +
          '<span class="kb-ch-meta">' + (ch.minutes || 0) + ' 分钟 · ' + esc(ch.level || '') +
            (read ? ' · 已读' : '') + '</span>' +
        '</a>' +
        (h2.length ? '<button class="kb-ch-toggle" type="button" data-action="toggle-h2" data-key="' +
          attr(key) + '" data-target="' + attr(id) + '" aria-expanded="' + open + '">' +
          h2.length + ' 节' + icon('chevron-down') + '</button>' : '') +
      '</div>' +
      (h2.length ? '<div class="kb-h2-list' + (open ? ' open' : '') + '" id="' + attr(id) + '"><div>' +
        h2.map(function (sec, i) {
          return '<a href="' + kbHref(book.id, ch.file, sec.id) + '">' +
            '<span class="idx">' + pad2(i + 1) + '</span><span>' + esc(sec.text) + '</span></a>';
        }).join('') + '</div></div>' : '') +
    '</div>';
  }

  function kbBookBlock(book) {
    var open = !!openBooks[book.id];
    var read = bookReadCount(book);
    var groups = (book.groups && book.groups.length ? book.groups : [{ name: '', ids: book.chapters.map(function (c) { return c.id; }) }]);
    var used = {};
    var groupHTML = groups.map(function (g) {
      var chapters = book.chapters.filter(function (ch) { return g.ids.indexOf(ch.id) >= 0; });
      if (!chapters.length) return '';
      chapters.forEach(function (ch) { used[ch.id] = true; });
      return '<div class="kb-group">' + (g.name ? '<div class="kb-group-name">' + esc(g.name) + '</div>' : '') +
        chapters.map(function (ch) { return kbChapterRow(book, ch); }).join('') + '</div>';
    }).join('');
    var rest = book.chapters.filter(function (ch) { return !used[ch.id]; });
    if (rest.length) {
      groupHTML += '<div class="kb-group">' + rest.map(function (ch) { return kbChapterRow(book, ch); }).join('') + '</div>';
    }
    return '<section class="book' + (open ? ' is-open' : '') + '" data-book="' + attr(book.id) + '">' +
      '<button class="book-head" type="button" data-action="toggle-book" data-id="' + attr(book.id) +
        '" aria-expanded="' + open + '">' +
        '<span class="book-mark">' + esc(book.mark || book.id.slice(0, 2)) + '</span>' +
        '<span class="book-main"><span class="book-title">' + esc(book.title) + '</span>' +
        '<span class="book-sub">' + esc(book.categoryTitle) + ' · ' + book.chapters.length + ' 章 · 已读 ' +
          read + '</span></span>' +
        '<span class="book-progress">' + read + '/' + book.chapters.length + '</span>' +
        '<span class="chapter-chevron">' + icon('chevron') + '</span>' +
      '</button>' +
      '<div class="acc"><div class="acc-inner"><div class="book-body">' + groupHTML + '</div></div></div>' +
    '</section>';
  }

  function kbListHTML() {
    if (kbQuery.trim()) {
      var results = kbSearchResults(kbQuery);
      if (!results.length) {
        return '<div class="empty"><p class="empty-title">没有找到「' + esc(kbQuery.trim()) + '」</p>' +
          '<p class="empty-text">换个关键词试试，可以搜书名、章节标题、描述或小节。</p></div>';
      }
      return '<p class="note" style="margin-top:0">找到 ' + results.length + ' 章，点开即读。</p>' +
        '<div class="search-results">' + results.slice(0, 80).map(function (r) {
          var ch = r.ch;
          return '<a class="row" href="' + kbHref(r.book.id, ch.file) + '">' +
            '<span class="row-main"><span class="row-title">' + esc(ch.title) + '</span>' +
            '<span class="row-sub"><span>' + esc(r.book.title) + '</span><span>' + (ch.minutes || 0) +
              ' 分钟</span><span>' + (ch.h2 || []).length + ' 节</span></span></span>' +
            '<span class="row-chevron">' + icon('chevron') + '</span></a>';
        }).join('') + '</div>';
    }
    return visibleBooks().map(kbBookBlock).join('');
  }

  function renderKB() {
    var total = DATA.meta.counts.kbChapters;
    var read = countKbRead();
    if (!booksInitialised && DATA.kb.books.length) {
      openBooks[DATA.kb.books[0].id] = true;
      booksInitialised = true;
    }
    var cats = [{ id: 'all', name: '全部' }];
    DATA.kb.books.forEach(function (b) {
      if (!cats.some(function (c) { return c.id === b.category; })) {
        cats.push({ id: b.category, name: b.categoryTitle });
      }
    });

    setTopbar({
      tab: 'kb',
      eyebrow: '知识库 · 离线',
      title: '知识库',
      meta: read + ' / ' + total + ' 章'
    });

    viewEl.innerHTML =
      '<div class="search">' + icon('search') +
        '<input id="kb-search" type="search" inputmode="search" autocomplete="off" ' +
          'placeholder="搜索书名、章节、小节" aria-label="搜索知识库" value="' + attr(kbQuery) + '">' +
      '</div>' +
      '<div class="cats" role="group" aria-label="按分类筛选">' +
        cats.map(function (c) {
          return '<button class="cat" type="button" data-action="kb-cat" data-cat="' + attr(c.id) +
            '" aria-pressed="' + (kbCat === c.id) + '">' + esc(c.name) + '</button>';
        }).join('') +
      '</div>' +
      '<div id="kb-list">' + kbListHTML() + '</div>';
    afterRender();
  }

  /* ---------- 阅读器：关卡 ---------- */

  var currentLevel = null;
  var quizSession = null;

  function levelGateRequired(id) {
    var level = levelCache[id];
    if (level) return level.kind === 'reading' && (level.quizzes || []).length > 0;
    var meta = levelIndex[id];
    return !!(meta && meta.kind === 'reading');
  }

  function quizHTML(level) {
    var qs = level.quizzes || [];
    if (!levelGateRequired(level.id) || !qs.length || !quizSession || quizSession.levelId !== level.id) return '';
    var session = quizSession;
    var submitted = !!session.submitted;
    var rec = quizRecord(level.id);
    var passedNow = submitted && session.correct >= 2;
    var banner;
    if (submitted) {
      banner = '<div class="quiz-banner ' + (passedNow ? 'passed' : 'failed') + '" role="status">' +
        '<strong>' + (passedNow ? '本次自测通过' : '还差一点') + '</strong>' +
        '<span>答对 ' + session.correct + ' / ' + qs.length + ' 题' +
        (passedNow ? '，现在可以标记已读。' : '。至少答对 2 题才能标记已读，可以看解析后重做。') + '</span></div>';
    } else if (rec && rec.passed) {
      banner = '<div class="quiz-banner passed" role="status"><strong>自测已通过</strong>' +
        '<span>历史最好成绩 ' + rec.bestCorrect + ' / ' + qs.length + '，可以标记已读；也可以重做巩固。</span></div>';
    } else {
      banner = '<div class="quiz-banner" role="status"><strong>读完后自测一下</strong>' +
        '<span>共 ' + qs.length + ' 题，至少答对 2 题才能标记已读。提交后会显示答案与解析。</span></div>';
    }
    var cards = qs.map(function (q, qi) {
      var picked = session.selected[qi];
      var options = (q.options || []).map(function (opt, oi) {
        var cls = 'quiz-option';
        var mark = '';
        if (submitted) {
          if (oi === q.answer) { cls += ' correct'; mark = '<span class="quiz-mark" aria-label="正确答案">✓</span>'; }
          else if (oi === picked) { cls += ' wrong'; mark = '<span class="quiz-mark" aria-label="你的选择，错误">✕</span>'; }
        } else if (oi === picked) {
          cls += ' selected';
        }
        return '<button class="' + cls + '" type="button" role="radio" aria-checked="' + (oi === picked) +
          '" data-action="quiz-choose" data-q="' + qi + '" data-o="' + oi + '"' +
          (submitted ? ' disabled' : '') + '>' +
          '<span class="quiz-letter">' + String.fromCharCode(65 + oi) + '</span>' +
          '<span class="quiz-option-text">' + esc(opt) + '</span>' + mark + '</button>';
      }).join('');
      return '<article class="quiz-card' + (submitted ? (picked === q.answer ? ' is-correct' : ' is-wrong') : '') +
        '" data-quiz="' + qi + '">' +
        '<p class="quiz-question"><span class="quiz-no">' + (qi + 1) + '</span><span>' + esc(q.question) + '</span></p>' +
        '<div class="quiz-options" role="radiogroup" aria-label="第 ' + (qi + 1) + ' 题">' + options + '</div>' +
        (submitted ? '<div class="quiz-why"><strong>解析</strong><span>' + esc(q.why || '暂无解析') + '</span></div>' : '') +
        '</article>';
    }).join('');
    var footer = submitted
      ? '<button class="btn btn-ghost quiz-submit" type="button" data-action="quiz-retry">重做自测</button>'
      : '<button class="btn btn-primary quiz-submit" type="button" data-action="quiz-submit">提交自测</button>';
    return '<div class="quiz-head"><div><p class="section-title">读完自测</p>' +
      '<p class="quiz-rule">单选 · ' + qs.length + ' 题 · 答对 2 题通过</p></div>' +
      (rec && rec.passed ? '<span class="chip chip-ok">已通过</span>' : '<span class="chip">未通过</span>') + '</div>' +
      banner + cards + '<div class="quiz-actions">' + footer + '</div>';
  }

  function updateQuizPanel(level) {
    var panel = document.getElementById('quiz-panel');
    if (panel && level) panel.innerHTML = quizHTML(level);
    if (level) refreshLevelMark(level.id);
  }

  function markActionBar(kind, id, isDone) {
    var locked = kind === 'level' && !isDone && levelGateRequired(id);
    var label = isDone ? '✓ 已标记已读 · 点按取消' : '标记已读';
    if (locked) label = '先完成自测（答对 2 题）';
    var cls = (isDone || locked) ? 'btn-ghost' : 'btn-primary';
    var action = kind === 'level' ? 'mark-level' : 'mark-kb';
    return '<button class="btn btn-block ' + cls + '" type="button" data-action="' + action +
      '" data-id="' + attr(id) + '"' + (locked ? ' disabled aria-disabled="true"' : '') + '>' + label + '</button>';
  }

  function levelSkeleton() {
    return '<div class="reader-head"><p class="reader-eyebrow">正在载入</p>' +
      '<h2 class="reader-title">读取关卡正文…</h2></div>' +
      '<div class="skel-row" style="height:160px"></div>' +
      '<div class="skel-row" style="height:96px;margin-top:12px"></div>' +
      '<div class="skel-row" style="height:220px;margin-top:12px"></div>';
  }

  function renderLevel(route, token) {
    var meta = levelIndex[route.id];
    if (!meta) {
      setTopbar({ back: true, tab: 'learn', eyebrow: '学习路径', title: '关卡', meta: '' });
      viewEl.innerHTML = '<div class="empty"><p class="empty-title">没有找到这一关</p>' +
        '<p class="empty-text">链接可能过期了，回学习路径重新选择。</p>' +
        '<p style="margin-top:16px"><a class="btn btn-ghost" href="#/learn">回学习路径</a></p></div>';
      afterRender();
      return;
    }
    var st = levelState(meta.id);
    if (!st) {
      setLevelState(meta.id, 'reading');
      st = 'reading';
    }
    setTopbar({
      back: true, tab: 'learn', eyebrow: meta.chapterTitle, title: meta.title,
      meta: st === 'done' ? '已读' : (quizPassed(meta.id) ? '自测已通过' : '阅读中'), readbar: true,
      actions: markActionBar('level', meta.id, st === 'done')
    });
    viewEl.innerHTML = levelSkeleton();

    fetchLevel(meta.id).then(function (level) {
      if (token !== renderToken || !currentRoute || currentRoute.name !== 'level' || currentRoute.id !== meta.id) return;
      var inlineMeta = allLevels.findIndex(function (l) { return l.id === meta.id; });
      var prev = inlineMeta > 0 ? allLevels[inlineMeta - 1] : null;
      var next = inlineMeta >= 0 && inlineMeta < allLevels.length - 1 ? allLevels[inlineMeta + 1] : null;
      var isDone = levelState(level.id) === 'done';
      var runnable = level.runnable;
      currentLevel = level;
      quizSession = {
        levelId: level.id,
        selected: (level.quizzes || []).map(function () { return -1; }),
        submitted: false,
        correct: 0
      };

      var note = level.kind === 'runnable'
        ? '<div class="read-note"><p class="read-note-title">' + icon('terminal') +
          '手机端暂不支持运行</p><p>这一关需要在本机运行代码并对照预期输出，请用桌面端完成。' +
          '手机端可以阅读正文与示例代码，已读进度只记在这台设备。</p>' +
          (runnable ? '<details class="code-details"><summary>' + icon('code') +
            '本关示例代码（只读）<span class="chev">' + icon('chevron') + '</span></summary>' +
            '<div class="code-details-body"><div class="code-block"><div class="code-lang"><span class="name">' +
              esc((runnable.lang || 'code').toUpperCase()) + '</span></div><pre><code>' +
              esc(runnable.code) + '</code></pre></div>' +
            (runnable.expected_output ? '<div class="exp-output"><strong>预期输出</strong>\n' +
              esc(runnable.expected_output) + '</div>' : '') +
            '</div></details>' : '') +
          '</div>'
        : '';

      viewEl.innerHTML =
        '<header class="reader-head">' +
          '<p class="reader-eyebrow">第 ' + pad2(meta.chapterIndex) + ' 章 · ' + esc(meta.chapterTitle) + '</p>' +
          '<h2 class="reader-title">' + esc(level.title) + '</h2>' +
          '<div class="reader-meta"><span class="chip ' + (level.kind === 'runnable' ? 'chip-accent' : '') + '">' +
            (level.kind === 'runnable' ? '可运行 · ' + esc(langLabel(level.lang)) : '阅读课') + '</span>' +
            '<span class="chip">' + minsText(level.mins) + '</span>' +
            '<span class="chip">' + (level.chars || (levelIndex[level.id] && levelIndex[level.id].chars) || 0) + ' 字</span>' +
            (!isDone && quizPassed(level.id) ? '<span class="chip chip-ok chip-quiz">自测已通过</span>' : '') +
            (isDone ? '<span class="chip chip-ok chip-read">已读</span>' : '') +
          '</div>' +
        '</header>' +
        (level.lead_md ? '<section class="level-lead"><p class="lead-label">导读</p>' +
          MD.render(level.lead_md) + '</section>' : '') +
        note +
        MD.render(level.body_md) +
        '<section class="quiz-section" id="quiz-panel" aria-label="读完自测">' + quizHTML(level) + '</section>' +
        navPair(prev, next);
      afterRender();
      refreshLevelMark(level.id);
    }).catch(function (err) {
      if (token !== renderToken) return;
      console.error(err);
      viewEl.innerHTML = '<div class="empty"><p class="empty-title">正文没有载入</p>' +
        '<p class="empty-text">检查 data/levels 是否完整，或稍后重试。</p>' +
        '<p style="margin-top:16px"><button class="btn btn-ghost" type="button" data-action="retry">重试</button></p></div>';
      afterRender();
    });
  }

  function fetchLevel(id) {
    if (levelCache[id]) return Promise.resolve(levelCache[id]);
    return fetchJSON('./data/levels/' + encodeURIComponent(id) + '.json').then(function (level) {
      levelCache[id] = level;
      return level;
    });
  }

  function navPair(prev, next) {
    function slot(item, dir) {
      if (!item) return '<span class="empty-slot" aria-hidden="true"></span>';
      return '<a class="' + dir + '" href="' + levelHref(item.id) + '">' +
        '<span class="lbl">' + (dir === 'prev' ? '上一关' : '下一关') + '</span>' +
        '<span class="ttl">' + esc(item.title) + '</span></a>';
    }
    return '<nav class="navpair" aria-label="相邻关卡">' + slot(prev, 'prev') + slot(next, 'next') + '</nav>';
  }

  /* ---------- 阅读器：知识库章节 ---------- */

  function renderKbChapter(route, token) {
    var book = bookIndex[route.bookId];
    var chapter = book && book.chapters.filter(function (c) { return c.file === route.file; })[0];
    if (!book || !chapter) {
      setTopbar({ back: true, tab: 'kb', eyebrow: '知识库', title: '章节', meta: '' });
      viewEl.innerHTML = '<div class="empty"><p class="empty-title">没有找到这一章</p>' +
        '<p class="empty-text">链接可能过期了，回知识库重新选择。</p>' +
        '<p style="margin-top:16px"><a class="btn btn-ghost" href="#/kb">回知识库</a></p></div>';
      afterRender();
      return;
    }
    var key = book.id + '/' + chapter.file;
    var isDone = !!kbState(key);
    var idx = book.chapters.indexOf(chapter);
    var prev = idx > 0 ? book.chapters[idx - 1] : null;
    var next = idx < book.chapters.length - 1 ? book.chapters[idx + 1] : null;
    var outline = chapter.h2 || [];

    setTopbar({
      back: true, tab: 'kb', eyebrow: book.title, title: chapter.title,
      meta: isDone ? '已读' : '第 ' + (idx + 1), readbar: true,
      actions: markActionBar('kb', key, isDone)
    });
    viewEl.innerHTML = levelSkeleton();

    fetchKbChapter(book.id, chapter.file).then(function (md) {
      if (token !== renderToken || !currentRoute || currentRoute.name !== 'kb-read' ||
          currentRoute.bookId !== book.id || currentRoute.file !== chapter.file) return;
      viewEl.innerHTML =
        '<header class="reader-head">' +
          '<p class="reader-eyebrow">' + esc(book.title) + ' · 第 ' + (idx + 1) + ' / ' +
            book.chapters.length + ' 章</p>' +
          '<h2 class="reader-title">' + esc(chapter.title) + '</h2>' +
          '<div class="reader-meta"><span class="chip">' + (chapter.minutes || 0) + ' 分钟</span>' +
            (chapter.level ? '<span class="chip">' + esc(chapter.level) + '</span>' : '') +
            (chapter.tags || []).slice(0, 2).map(function (t) {
              return '<span class="chip">' + esc(t) + '</span>';
            }).join('') +
            (isDone ? '<span class="chip chip-ok">已读</span>' : '') +
          '</div>' +
        '</header>' +
        (outline.length ? '<section class="outline' + (route.query.sec ? ' open' : '') + '">' +
          '<button class="outline-head" type="button" data-action="toggle-outline" aria-expanded="' +
            (route.query.sec ? 'true' : 'false') + '">' + icon('list', '') +
            '<span>本章目录</span><span class="count">' + outline.length + ' 节</span>' +
            '<span class="chev">' + icon('chevron-down') + '</span></button>' +
          '<div class="outline-list">' + outline.map(function (sec, i) {
            return '<a href="#sec-' + (i + 1) + '" data-action="jump-sec" data-sec="' + attr(sec.id) + '">' +
              '<span class="idx">' + pad2(i + 1) + '</span><span>' + esc(sec.text) + '</span></a>';
          }).join('') + '</div></section>' : '') +
        MD.render(md) +
        '<nav class="navpair" aria-label="相邻章节">' +
          (prev ? '<a class="prev" href="' + kbHref(book.id, prev.file) + '"><span class="lbl">上一章</span>' +
            '<span class="ttl">' + esc(prev.title) + '</span></a>' : '<span class="empty-slot"></span>') +
          (next ? '<a class="next" href="' + kbHref(book.id, next.file) + '"><span class="lbl">下一章</span>' +
            '<span class="ttl">' + esc(next.title) + '</span></a>' : '<span class="empty-slot"></span>') +
        '</nav>';
      afterRender();
      if (route.query.sec) {
        window.setTimeout(function () { scrollToSec(route.query.sec); }, 60);
      }
    }).catch(function (err) {
      if (token !== renderToken) return;
      console.error(err);
      viewEl.innerHTML = '<div class="empty"><p class="empty-title">章节没有载入</p>' +
        '<p class="empty-text">检查 data/kb/books 是否完整，或稍后重试。</p>' +
        '<p style="margin-top:16px"><button class="btn btn-ghost" type="button" data-action="retry">重试</button></p></div>';
      afterRender();
    });
  }

  function fetchKbChapter(bookId, file) {
    var key = bookId + '/' + file;
    if (kbCache[key]) return Promise.resolve(kbCache[key]);
    return fetch('./data/kb/books/' + encodeURIComponent(bookId) + '/' + encodeURIComponent(file), { cache: 'no-cache' })
      .then(function (res) {
        if (!res.ok) throw new Error('HTTP ' + res.status);
        return res.text();
      })
      .then(function (md) {
        kbCache[key] = md;
        return md;
      });
  }

  /* ---------- 题集（只读） ---------- */

  var problemLang = 'all';
  var problemKind = 'all';
  var problemVariantLang = {};

  function renderProblems() {
    setTopbar({ back: true, tab: 'today', eyebrow: '题集 · 只读', title: '题集', meta: DATA.meta.counts.problems + ' 题' });
    var kinds = [
      ['all', '全部', DATA.meta.counts.problems],
      ['algorithm', '算法题', DATA.meta.counts.algorithmProblems],
      ['solution', '解法题', DATA.meta.counts.solutionProblems]
    ];
    viewEl.innerHTML =
      '<p class="note" style="margin:0 0 16px">手机端不运行代码、不判题、不提供参考代码。可以按题型筛选，' +
        '查看题面、难度以及各语言变体的起手代码与逐级提示；练习与提交请用桌面端。</p>' +
      '<div class="filter-group"><span class="filter-label">题型</span>' +
        '<div class="cats" role="group" aria-label="按题型筛选" data-filter="kind">' +
        kinds.map(function (item) {
          return '<button class="cat" type="button" data-action="problem-kind" data-kind="' + item[0] +
            '" aria-pressed="' + (problemKind === item[0]) + '">' + item[1] +
            '<span class="cat-count">' + item[2] + '</span></button>';
        }).join('') + '</div></div>' +
      '<div class="filter-group"><span class="filter-label">语言</span>' +
        '<div class="cats" role="group" aria-label="按语言筛选" data-filter="lang">' +
        [['all', '全部'], ['c', 'C'], ['python', 'Python'], ['javascript', 'JavaScript']].map(function (item) {
          return '<button class="cat" type="button" data-action="problem-lang" data-lang="' + item[0] +
            '" aria-pressed="' + (problemLang === item[0]) + '">' + item[1] + '</button>';
        }).join('') +
      '</div></div>' +
      '<div id="problem-list">' + problemListHTML() + '</div>';
    afterRender();
  }

  function problemListHTML() {
    var list = DATA.problems.problems.filter(function (p) {
      var kindOk = problemKind === 'all' || (p.kind || 'algorithm') === problemKind;
      var variants = p.variants && p.variants.length ? p.variants : [{ lang: p.lang }];
      var langOk = problemLang === 'all' || variants.some(function (v) { return v.lang === problemLang; });
      return kindOk && langOk;
    });
    var order = { easy: 0, medium: 1, hard: 2 };
    list = list.slice().sort(function (a, b) {
      var d = (order[a.difficulty] || 9) - (order[b.difficulty] || 9);
      return d !== 0 ? d : a.title.localeCompare(b.title, 'zh-CN');
    });
    if (!list.length) return '<div class="empty"><p class="empty-title">当前筛选下还没有题目</p>' +
      '<p class="empty-text">换一个题型或语言试试。</p></div>';
    return list.map(function (p) {
      var variants = p.variants && p.variants.length ? p.variants : [{ lang: p.lang, hints: p.hints || [] }];
      var langs = variants.map(function (v) { return langLabel(v.lang); }).join(' / ');
      var hintCount = variants.reduce(function (max, v) {
        return Math.max(max, (v.hints || []).length);
      }, 0);
      return '<a class="problem-row" href="#/problem/' + encodeURIComponent(p.id) + '">' +
        '<span class="diff ' + attr(p.difficulty) + '">' + diffLabel(p.difficulty) + '</span>' +
        '<span class="problem-main"><span class="problem-title">' + esc(p.title) + '</span>' +
        '<span class="problem-meta"><span class="kind-tag">' + kindLabel(p.kind) + '</span>' +
          '<span>' + esc(langs) + '</span>' +
          (p.topics || []).slice(0, 2).map(function (t) { return '<span>#' + esc(t) + '</span>'; }).join('') +
          '<span>' + hintCount + ' 级提示</span></span></span>' +
        '<span class="row-chevron">' + icon('chevron') + '</span></a>';
    }).join('');
  }

  function problemVariant(p) {
    var variants = p.variants && p.variants.length ? p.variants :
      [{ lang: p.lang, starter: p.starter_code || p.starter || '', hints: p.hints || [] }];
    var wanted = problemVariantLang[p.id] || p.lang;
    var chosen = variants.filter(function (v) { return v.lang === wanted; })[0] || variants[0];
    return { variants: variants, chosen: chosen };
  }

  function variantPanelHTML(p) {
    var state = problemVariant(p);
    var variants = state.variants;
    var v = state.chosen;
    var hints = (v.hints || []).map(function (h) {
      return typeof h === 'string' ? { text: h } : h;
    });
    return '<div class="variant-tabs" role="group" aria-label="选择语言变体">' +
        variants.map(function (item) {
          var active = item.lang === v.lang;
          return '<button class="variant-tab" type="button" data-action="problem-variant" data-lang="' +
            attr(item.lang) + '" aria-pressed="' + active + '">' + esc(langLabel(item.lang)) + '</button>';
        }).join('') +
      '</div>' +
      '<div class="variant-label">' + esc(langLabel(v.lang)) + ' · 起手代码（只读）</div>' +
      ((v.starter || '').trim()
        ? '<div class="code-block"><div class="code-lang"><span class="name">' +
          esc(langLabel(v.lang)) + '</span></div><pre><code>' + esc(v.starter) + '</code></pre></div>'
        : '<p class="note">这一个语言变体没有提供起手代码，仍可查看下面的提示。</p>') +
      '<div class="variant-label">' + esc(langLabel(v.lang)) + ' · 逐级提示</div>' +
      '<div class="hints variant-hints">' +
        (hints.length ? hints.map(function (h, i) {
          return '<details class="hint"><summary><span class="lvl">LV ' + (h.level || i + 1) +
            '</span>提示 ' + (i + 1) + '<span class="chev" style="margin-left:auto">' +
            icon('chevron') + '</span></summary><p>' + esc(h.text) + '</p></details>';
        }).join('') : '<p class="note">这个语言变体暂时没有提示。</p>') +
      '</div>';
  }

  function renderProblem(route) {
    var p = problemIndex[route.id];
    if (!p) {
      setTopbar({ back: true, tab: 'today', eyebrow: '题集 · 只读', title: '题目', meta: '' });
      viewEl.innerHTML = '<div class="empty"><p class="empty-title">没有找到这道题</p>' +
        '<p class="empty-text">回题集列表重新选择。</p>' +
        '<p style="margin-top:16px"><a class="btn btn-ghost" href="#/problems">回题集</a></p></div>';
      afterRender();
      return;
    }
    setTopbar({
      back: true, tab: 'today', eyebrow: '题集 · 只读 · ' + kindLabel(p.kind),
      title: p.title, meta: kindLabel(p.kind) + ' · ' + diffLabel(p.difficulty)
    });
    var pstate = problemVariant(p);
    viewEl.innerHTML =
      '<header class="reader-head">' +
        '<p class="reader-eyebrow">' + kindLabel(p.kind) + ' · ' + diffLabel(p.difficulty) + '</p>' +
        '<h2 class="reader-title">' + esc(p.title) + '</h2>' +
        '<div class="reader-meta"><span class="chip chip-accent">' + kindLabel(p.kind) + '</span>' +
          '<span class="chip">' + pstate.variants.length + ' 个语言变体</span>' +
          (p.topics || []).map(function (t) {
          return '<span class="chip">#' + esc(t) + '</span>';
        }).join('') +
        (p.sourceType === 'adapted' ? '<span class="chip">改编题</span>' : '') + '</div>' +
      '</header>' +
      '<div class="read-note"><p class="read-note-title">' + icon('alert') +
        '手机端只读</p><p>这道题需要编译器与判题环境，手机端不提供运行、判题与提交，' +
        '也不会展示参考代码或错误题解。可以看题面、起手代码和逐级提示，动手请回桌面端。</p></div>' +
      MD.render(p.statement_md) +
      (p.originUrl && /^https?:\/\//.test(p.originUrl)
        ? '<p class="note">原题来源：<a href="' + attr(p.originUrl) +
          '" target="_blank" rel="noopener noreferrer">' + esc(p.originUrl) + '</a>' +
          (p.originNote ? ' · ' + esc(p.originNote) : '') + '</p>'
        : '') +
      '<section class="variant-section"><div class="section-head"><div><h2 class="section-title">语言变体 · 起手代码与提示</h2>' +
        '<p class="section-sub">选择一个变体查看只读起手代码与逐级提示；不展示参考答案。</p></div></div>' +
        '<div id="variant-panel">' + variantPanelHTML(p) + '</div></section>' +
      '<p class="note">回到 <a href="#/problems">题集列表</a> 看其他题。</p>';
    afterRender();
  }

  /* ---------- 我的 ---------- */

  function swStatusText() {
    if (SHELL) return 'APK 内置离线';
    if (location.protocol === 'file:') return '不可用（本地文件打开）';
    if (!('serviceWorker' in navigator)) return '浏览器不支持';
    if (swState === 'ready') return '已启用 · 可离线';
    if (swState === 'error') return '注册失败';
    return '正在启用…';
  }

  function cacheSupported() {
    return !SHELL && typeof window.caches !== 'undefined' && !!window.isSecureContext;
  }

  function loadOfflineManifest() {
    if (OFFLINE.manifest) return Promise.resolve(OFFLINE.manifest);
    return fetch('./data/offline-manifest.json', { cache: 'no-cache' })
      .then(function (res) {
        if (!res.ok) throw new Error('HTTP ' + res.status);
        return res.json();
      })
      .then(function (manifest) {
        OFFLINE.manifest = manifest;
        OFFLINE.total = (manifest.files || []).length;
        return manifest;
      })
      .catch(function (err) {
        console.warn('离线清单载入失败', err);
        return null;
      });
  }

  function offlineCountText() {
    if (SHELL) return '已内置';
    if (!OFFLINE.total) return '查看';
    if (OFFLINE.cached >= OFFLINE.total) return '已缓存';
    return OFFLINE.cached + ' / ' + OFFLINE.total;
  }

  function updateOfflineRow() {
    var el = document.getElementById('offline-cached');
    if (el) el.textContent = offlineCountText();
  }

  function refreshOfflineStatus() {
    if (SHELL) return Promise.resolve();
    return loadOfflineManifest().then(function (manifest) {
      if (!manifest || !cacheSupported()) return null;
      return window.caches.open(OFFLINE_CACHE).then(function (cache) {
        return cache.keys();
      }).then(function (keys) {
        var have = {};
        keys.forEach(function (req) {
          try { have[new URL(req.url).pathname] = true; } catch (err) { /* 忽略坏 key */ }
        });
        var count = 0;
        manifest.files.forEach(function (file) {
          if (have[new URL(file, document.baseURI).pathname]) count++;
        });
        OFFLINE.cached = count;
        updateOfflineRow();
      });
    }).catch(function () { /* 无缓存 API 或读取失败时保持原值 */ });
  }

  function updateOfflineProgress(done, total) {
    var bar = document.getElementById('offline-bar');
    var text = document.getElementById('offline-progress-text');
    if (bar && total) bar.style.width = Math.round((done / total) * 100) + '%';
    if (text) text.textContent = '正在缓存 ' + done + ' / ' + total;
  }

  function openOfflineSheet() {
    if (SHELL) {
      var c = DATA.meta.counts;
      openSheet({
        title: '离线内容',
        html: '<p>全部内容已经随 APK 打包：' + c.levels + ' 关正文（含 ' + c.quizzes + ' 道自测题）、' +
          c.kbChapters + ' 章知识库、' + c.courseImages + ' 幅课程图和 ' + c.problems + ' 道题（' +
          c.variants + ' 个语言变体提示），断网也能读，不需要再下载。</p>' +
          '<p style="margin-top:8px">阅读进度仍只保存在这台设备的应用数据里，不会上传。</p>',
        actions: [{ label: '知道了', cls: 'btn-ghost', action: 'close-sheet' }]
      });
      return;
    }
    loadOfflineManifest().then(function (manifest) {
      if (!manifest) {
        toast('离线清单没有载入');
        return;
      }
      refreshOfflineStatus().then(function () {
        var supported = cacheSupported();
        var all = OFFLINE.total > 0 && OFFLINE.cached >= OFFLINE.total;
        var actions = [{ label: '关闭', cls: 'btn-ghost', action: 'close-sheet' }];
        if (supported && !all) {
          actions.push({ label: '下载全部离线内容', cls: 'btn-primary', action: 'offline-download' });
        }
        openSheet({
          title: '离线内容',
          html: '<p>手机版会自动缓存读过的关卡和章节；也可以一次把全部 ' + OFFLINE.total +
            ' 个文件（约 14 MB）存到本机，之后断网整站可读。</p>' +
            '<div style="margin-top:16px"><div class="progress-line"><span id="offline-bar" style="width:' +
            Math.round((OFFLINE.cached / OFFLINE.total) * 100) + '%"></span></div>' +
            '<div class="progress-meta"><span id="offline-progress-text">已缓存 ' + OFFLINE.cached + ' / ' +
            OFFLINE.total + '</span><span>约 14 MB</span></div></div>' +
            (supported ? '' : '<p class="note" style="margin-top:14px">当前页面不是安全上下文：浏览器只在 ' +
              '<strong>localhost</strong> 或 HTTPS 下提供离线缓存。局域网 HTTP 可以阅读和记进度，但不能下载离线包。</p>'),
          actions: actions
        });
      });
    });
  }

  function finishOffline() {
    OFFLINE.busy = false;
    updateOfflineRow();
    var all = OFFLINE.total > 0 && OFFLINE.cached >= OFFLINE.total;
    var bar = document.getElementById('offline-bar');
    var text = document.getElementById('offline-progress-text');
    if (bar && OFFLINE.total) {
      bar.style.width = Math.round((OFFLINE.cached / OFFLINE.total) * 100) + '%';
    }
    if (text) text.textContent = '已缓存 ' + OFFLINE.cached + ' / ' + OFFLINE.total;
    var btn = $('[data-action="offline-download"]', sheetActionsEl);
    if (btn) {
      if (all) {
        btn.disabled = true;
        btn.className = 'btn btn-quiet';
        btn.textContent = '已全部缓存';
      } else {
        btn.disabled = false;
        btn.className = 'btn btn-primary';
        btn.textContent = '继续下载';
      }
    }
    if (all) toast('离线内容已缓存：' + OFFLINE.total + ' 个文件');
    else toast('已缓存 ' + OFFLINE.cached + ' / ' + OFFLINE.total + '，可再次点击补齐');
  }

  function downloadOffline() {
    if (OFFLINE.busy) return;
    if (!cacheSupported()) {
      toast('当前页面不支持离线缓存');
      return;
    }
    if (!OFFLINE.manifest) {
      toast('离线清单还没有载入');
      return;
    }
    OFFLINE.busy = true;
    var startBtn = $('[data-action="offline-download"]', sheetActionsEl);
    if (startBtn) {
      startBtn.disabled = true;
      startBtn.textContent = '下载中…';
    }
    var cacheRef = null;
    window.caches.open(OFFLINE_CACHE).then(function (cache) {
      cacheRef = cache;
      return cache.keys();
    }).then(function (keys) {
      var have = {};
      keys.forEach(function (req) {
        try { have[new URL(req.url).pathname] = true; } catch (err) { /* 忽略 */ }
      });
      var files = OFFLINE.manifest.files.filter(function (file) {
        return !have[new URL(file, document.baseURI).pathname];
      });
      var total = files.length;
      if (!total) return null;
      var index = 0;
      var done = 0;
      function worker() {
        if (index >= files.length) return Promise.resolve();
        var file = files[index++];
        return fetch(file, { cache: 'no-cache' }).then(function (res) {
          if (res && res.ok) return cacheRef.put(new URL(file, document.baseURI).href, res);
        }).catch(function () { /* 单文件失败，后面重试补齐 */ }).then(function () {
          done++;
          if (done % 10 === 0 || done === total) {
            updateOfflineProgress(Math.min(OFFLINE.total, OFFLINE.cached + done), OFFLINE.total);
          }
          return worker();
        });
      }
      return Promise.all([worker(), worker(), worker(), worker(), worker()]);
    }).then(function () {
      return refreshOfflineStatus();
    }).then(function () {
      finishOffline();
    }).catch(function (err) {
      console.error('离线下载失败', err);
      OFFLINE.busy = false;
      toast('下载中断，可以稍后重试');
      var btn = $('[data-action="offline-download"]', sheetActionsEl);
      if (btn) {
        btn.disabled = false;
        btn.textContent = '继续下载';
      }
    });
  }

  function renderMe() {
    var total = DATA.meta.counts.levels;
    var done = countDone();
    var reading = countReading();
    var kbRead = countKbRead();
    var streak = streakDays();
    var wrongCount = (DATA.meta.desktopActivity.recentWrong || []).length;
    var offline = navigator.onLine === false;

    setTopbar({ tab: 'me', eyebrow: '本地档案 · 手机版', title: '我的', meta: 'v' + DATA.meta.appVersion });

    viewEl.innerHTML =
      '<section class="identity">' +
        '<div class="seal">红</div>' +
        '<div><p class="identity-name">客官</p>' +
          '<p class="identity-sub">进度只存在这台设备 · ' + (storageOk ? '本地保存正常' : '本地保存受限') + '</p></div>' +
      '</section>' +
      '<div class="stat-grid">' +
        '<div class="stat-cell"><div class="stat-value">' + done + '<small class="stat-label" style="display:inline;margin-left:4px">/' + total + '</small></div>' +
          '<div class="stat-label">已完成关卡</div></div>' +
        '<div class="stat-cell"><div class="stat-value">' + reading + '</div><div class="stat-label">阅读中</div></div>' +
        '<div class="stat-cell"><div class="stat-value">' + kbRead + '<small class="stat-label" style="display:inline;margin-left:4px">/' + DATA.meta.counts.kbChapters + '</small></div>' +
          '<div class="stat-label">知识库已读</div></div>' +
        '<div class="stat-cell"><div class="stat-value">' + streak + '<small class="stat-label" style="display:inline;margin-left:4px">天</small></div>' +
          '<div class="stat-label">连续学习</div></div>' +
      '</div>' +

      '<section class="list-group"><div class="list-group-title">学习</div>' +
        '<a class="list-item" href="#/problems">' + icon('terminal') +
          '<span class="list-item-main">题集（只读）<span class="list-item-sub">' +
            DATA.meta.counts.problems + ' 题 · 桌面端判题</span></span>' +
          '<span class="list-item-value">查看</span></a>' +
        '<a class="list-item" href="#/learn">' + icon('book') +
          '<span class="list-item-main">学习路径<span class="list-item-sub">' +
            DATA.meta.counts.chapters + ' 章 · ' + total + ' 关</span></span>' +
          '<span class="list-item-value">' + pct(done, total) + '%</span></a>' +
        '<a class="list-item" href="#/kb">' + icon('library') +
          '<span class="list-item-main">知识库<span class="list-item-sub">' +
            DATA.meta.counts.books + ' 本 · ' + DATA.meta.counts.kbChapters + ' 章</span></span>' +
          '<span class="list-item-value">' + pct(kbRead, DATA.meta.counts.kbChapters) + '%</span></a>' +
        (wrongCount ? '<a class="list-item" href="#/problems">' + icon('alert') +
          '<span class="list-item-main">最近错题<span class="list-item-sub">桌面端同步记录 · 只读</span></span>' +
          '<span class="list-item-value">' + wrongCount + '</span></a>' : '') +
      '</section>' +

      '<section class="list-group"><div class="list-group-title">应用</div>' +
        '<button class="list-item" type="button" data-action="install-help">' + icon('download') +
          '<span class="list-item-main">离线与安装<span class="list-item-sub">' + esc(swStatusText()) +
            '</span></span><span class="list-item-value">' + (SHELL ? '说明' : (deferredPrompt ? '可安装' : '说明')) + '</span></button>' +
        '<button class="list-item" type="button" data-action="offline-content">' + icon('offline') +
          '<span class="list-item-main">离线内容<span class="list-item-sub">' +
            (SHELL ? '全部内容随 APK 打包，无需下载' : (cacheSupported() ? '缓存读过的内容，或一次下载全部' : '需 localhost 或 HTTPS')) +
          '</span></span><span class="list-item-value" id="offline-cached">' + offlineCountText() + '</span></button>' +
        (deferredPrompt && !SHELL ? '<button class="list-item" type="button" data-action="install-app">' + icon('seal') +
          '<span class="list-item-main">添加到主屏<span class="list-item-sub">像 App 一样打开，离线可用</span></span>' +
          '<span class="list-item-value">安装</span></button>' : '') +
        '<a class="list-item" href="#/about">' + icon('info') +
          '<span class="list-item-main">关于红极客栈<span class="list-item-sub">版本与内容来源</span></span>' +
          '<span class="list-item-value">v' + DATA.meta.appVersion + '</span></a>' +
      '</section>' +

      '<section class="list-group"><div class="list-group-title">数据</div>' +
        '<button class="list-item danger" type="button" data-action="reset-progress">' + icon('trash') +
          '<span class="list-item-main">清空学习进度<span class="list-item-sub">只清进度，不删课程内容</span></span>' +
          '<span class="list-item-value">清空</span></button>' +
      '</section>' +

      '<p class="note">' + (offline ? icon('offline') + '当前处于离线状态，' : '') +
        '进度保存在浏览器 localStorage 里；换浏览器或清站点数据会丢失，不会上传到服务器。</p>';
    afterRender();
    refreshOfflineStatus();
  }

  function renderAbout() {
    var m = DATA.meta;
    setTopbar({ back: true, tab: 'me', eyebrow: '关于', title: '关于红极客栈', meta: 'v' + m.appVersion });
    viewEl.innerHTML =
      '<div class="identity"><div class="seal">红</div>' +
        '<div><p class="identity-name">红极客栈 · 手机版</p>' +
        '<p class="identity-sub">离线阅读 · 阶段版本 v' + esc(m.appVersion) + '</p></div></div>' +
      '<div class="list-group"><div class="list-group-title">版本</div>' +
        aboutRow('手机版', 'v' + m.appVersion) +
        aboutRow('桌面端基线', m.desktopVersion) +
        aboutRow('内容版本', 'SeedContent ' + m.seedContentVersion) +
        aboutRow('题库版本', 'SeedProblem ' + m.seedProblemVersion) +
        aboutRow('数据生成', m.generatedAt.slice(0, 10)) +
      '</div>' +
      '<div class="list-group"><div class="list-group-title">内容</div>' +
        aboutRow('学习路径', m.counts.chapters + ' 章 / ' + m.counts.levels + ' 关') +
        aboutRow('可运行 / 阅读', m.counts.runnable + ' / ' + m.counts.reading) +
        aboutRow('阅读关自测', m.counts.quizzes + ' 题 · 答对 2 题通过') +
        aboutRow('知识库', m.counts.books + ' 本 / ' + m.counts.kbChapters + ' 章') +
        aboutRow('题集', m.counts.problems + ' 题（算法 ' + m.counts.algorithmProblems +
          ' / 解法 ' + m.counts.solutionProblems + '）') +
        aboutRow('语言变体', m.counts.variants + ' 个 · 只读起手代码与提示') +
        aboutRow('课程插图', m.counts.courseImages + ' 幅') +
      '</div>' +
      '<div class="list-group"><div class="list-group-title">说明</div>' +
        '<div class="about-row"><span>手机端定位</span><span class="v">只读 · 阅读与进度</span></div>' +
        '<div class="about-row"><span>不支持</span><span class="v">运行代码 / 判题 / 参考代码</span></div>' +
        '<div class="about-row"><span>运行形态</span><span class="v">' +
          (SHELL ? 'APK · 资源内置' : '本机静态服务器') + '</span></div>' +
        '<div class="about-row"><span>网络</span><span class="v">' + (navigator.onLine ? '在线' : '离线') + '</span></div>' +
      '</div>' +
      '<p class="note">内容来自桌面端发布包：学习路径、知识库与题集均为只读导出；桌面端课程内容没有被修改。' +
        '手机端不收集数据、不上传进度。</p>';
    afterRender();
  }

  function aboutRow(label, value) {
    return '<div class="about-row"><span>' + esc(label) + '</span><span class="v">' + esc(value) + '</span></div>';
  }

  /* ---------- 渲染后处理 ---------- */

  var scrollTicking = false;

  function afterRender() {
    $$('.md img', viewEl).forEach(function (img) {
      img.addEventListener('error', function () {
        var fig = img.closest('figure');
        var p = document.createElement('p');
        p.className = 'img-missing';
        p.textContent = '[图片未加载] ' + (img.getAttribute('alt') || '');
        if (fig) fig.replaceWith(p);
        else img.hidden = true;
      }, { once: true });
    });
    updateReadbar();
  }

  function scrollToSec(secId) {
    var el = document.getElementById(secId);
    if (!el) return;
    el.scrollIntoView({ block: 'start', behavior: 'auto' });
  }

  function updateReadbar() {
    if (!currentRoute) return;
    var isReader = currentRoute.name === 'level' || currentRoute.name === 'kb-read';
    if (!isReader) return;
    var max = document.documentElement.scrollHeight - window.innerHeight;
    var value = max > 0 ? Math.min(100, Math.max(0, (window.scrollY / max) * 100)) : 0;
    if (readbarFill) readbarFill.style.width = value.toFixed(1) + '%';
  }

  window.addEventListener('scroll', function () {
    if (scrollTicking) return;
    scrollTicking = true;
    window.requestAnimationFrame(function () {
      scrollTicking = false;
      updateReadbar();
    });
  }, { passive: true });

  /* ---------- 交互 ---------- */

  function refreshLevelMark(id) {
    var done = levelState(id) === 'done';
    var passed = quizPassed(id);
    var locked = !done && !passed && levelGateRequired(id);
    var btn = $('[data-action="mark-level"]', actionsBar);
    if (btn) {
      btn.className = 'btn btn-block ' + ((done || locked) ? 'btn-ghost' : 'btn-primary');
      btn.disabled = locked;
      btn.setAttribute('aria-disabled', String(locked));
      btn.textContent = done ? '✓ 已标记已读 · 点按取消' : (locked ? '先完成自测（答对 2 题）' : '标记已读');
    }
    topMetaEl.textContent = done ? '已读' : (passed ? '自测已通过' : '阅读中');
    $$('.reader-meta .chip-read, .reader-meta .chip-quiz', viewEl).forEach(function (chip) { chip.remove(); });
    var meta = $('.reader-meta', viewEl);
    if (!meta) return;
    if (done) meta.insertAdjacentHTML('beforeend', '<span class="chip chip-ok chip-read">已读</span>');
    else if (passed) meta.insertAdjacentHTML('beforeend', '<span class="chip chip-ok chip-quiz">自测已通过</span>');
  }

  function refreshKbMark(key) {
    var done = !!kbState(key);
    var btn = $('[data-action="mark-kb"]', actionsBar);
    if (btn) {
      btn.className = 'btn btn-block ' + (done ? 'btn-ghost' : 'btn-primary');
      btn.textContent = done ? '✓ 已标记已读 · 点按取消' : '标记已读';
    }
    topMetaEl.textContent = done ? '已读' : '阅读中';
    $$('.reader-meta .chip-ok', viewEl).forEach(function (chip) { chip.remove(); });
    if (done) {
      var meta = $('.reader-meta', viewEl);
      if (meta) meta.insertAdjacentHTML('beforeend', '<span class="chip chip-ok">已读</span>');
    }
  }

  function toggleEl(selector, className, on) {
    var el = $(selector);
    if (!el) return;
    el.classList.toggle(className, on);
  }

  document.addEventListener('click', function (event) {
    var closeBtn = event.target.closest('[data-sheet-close]');
    if (closeBtn) {
      event.preventDefault();
      closeSheet();
      return;
    }

    var btn = event.target.closest('[data-action]');
    if (!btn) {
      return;
    }
    var action = btn.getAttribute('data-action');

    if (action === 'toggle-chapter') {
      var id = btn.getAttribute('data-id');
      var chapter = btn.closest('.chapter');
      var isOpen = !!openChapters[id];
      openChapters[id] = !isOpen;
      chapter.classList.toggle('is-open', !isOpen);
      btn.setAttribute('aria-expanded', String(!isOpen));
      return;
    }

    if (action === 'toggle-book') {
      var bookId = btn.getAttribute('data-id');
      var book = btn.closest('.book');
      var bookOpen = !!openBooks[bookId];
      openBooks[bookId] = !bookOpen;
      book.classList.toggle('is-open', !bookOpen);
      btn.setAttribute('aria-expanded', String(!bookOpen));
      return;
    }

    if (action === 'toggle-h2') {
      var key = btn.getAttribute('data-key');
      var targetId = btn.getAttribute('data-target');
      var target = document.getElementById(targetId);
      var h2Open = !openH2[key];
      openH2[key] = h2Open;
      if (target) target.classList.toggle('open', h2Open);
      btn.setAttribute('aria-expanded', String(h2Open));
      return;
    }

    if (action === 'toggle-outline') {
      var outline = btn.closest('.outline');
      var outlineOpen = outline.classList.toggle('open');
      btn.setAttribute('aria-expanded', String(outlineOpen));
      return;
    }

    if (action === 'jump-sec') {
      event.preventDefault();
      var sec = btn.getAttribute('data-sec');
      var outlineEl = btn.closest('.outline');
      if (outlineEl) outlineEl.classList.remove('open');
      var head = $('.outline-head', outlineEl || document);
      if (head) head.setAttribute('aria-expanded', 'false');
      scrollToSec(sec);
      return;
    }

    if (action === 'kb-cat') {
      kbCat = btn.getAttribute('data-cat') || 'all';
      $$('.cat', viewEl).forEach(function (c) {
        c.setAttribute('aria-pressed', String(c.getAttribute('data-cat') === kbCat));
      });
      var visible = visibleBooks();
      if (visible.length && !visible.some(function (b) { return openBooks[b.id]; })) {
        openBooks[visible[0].id] = true;
      }
      var listEl = $('#kb-list');
      if (listEl) listEl.innerHTML = kbListHTML();
      return;
    }

    if (action === 'problem-kind') {
      problemKind = btn.getAttribute('data-kind') || 'all';
      $$('.cats[data-filter="kind"] .cat', viewEl).forEach(function (c) {
        c.setAttribute('aria-pressed', String(c.getAttribute('data-kind') === problemKind));
      });
      var klist = $('#problem-list');
      if (klist) klist.innerHTML = problemListHTML();
      return;
    }

    if (action === 'problem-lang') {
      problemLang = btn.getAttribute('data-lang') || 'all';
      $$('.cats[data-filter="lang"] .cat', viewEl).forEach(function (c) {
        c.setAttribute('aria-pressed', String(c.getAttribute('data-lang') === problemLang));
      });
      var plist = $('#problem-list');
      if (plist) plist.innerHTML = problemListHTML();
      return;
    }

    if (action === 'problem-variant') {
      if (!currentRoute || currentRoute.name !== 'problem') return;
      var p = problemIndex[currentRoute.id];
      var panel = $('#variant-panel');
      var lang = btn.getAttribute('data-lang');
      if (!p || !panel || !lang) return;
      problemVariantLang[p.id] = lang;
      panel.innerHTML = variantPanelHTML(p);
      return;
    }

    if (action === 'quiz-choose') {
      if (!currentLevel || !quizSession || quizSession.submitted) return;
      var qIndex = Number(btn.getAttribute('data-q'));
      var oIndex = Number(btn.getAttribute('data-o'));
      if (!quizSession.selected || qIndex < 0 || qIndex >= quizSession.selected.length) return;
      quizSession.selected[qIndex] = oIndex;
      updateQuizPanel(currentLevel);
      return;
    }

    if (action === 'quiz-submit') {
      if (!currentLevel || !quizSession || quizSession.submitted) return;
      var questions = currentLevel.quizzes || [];
      if (quizSession.selected.some(function (v) { return v < 0; })) {
        toast('还有题目没有作答，每题选一个答案再提交');
        return;
      }
      var correct = questions.reduce(function (sum, q, i) {
        return sum + (quizSession.selected[i] === q.answer ? 1 : 0);
      }, 0);
      quizSession.submitted = true;
      quizSession.correct = correct;
      setQuizResult(currentLevel.id, correct, questions.length);
      updateQuizPanel(currentLevel);
      toast(correct >= 2 ? '自测通过（答对 ' + correct + ' / ' + questions.length + '），现在可以标记已读了' :
        '这次答对 ' + correct + ' / ' + questions.length + '，至少答对 2 题才能标记已读');
      return;
    }

    if (action === 'quiz-retry') {
      if (!currentLevel || !quizSession) return;
      quizSession.selected = (currentLevel.quizzes || []).map(function () { return -1; });
      quizSession.submitted = false;
      quizSession.correct = 0;
      updateQuizPanel(currentLevel);
      return;
    }

    if (action === 'mark-level') {
      var levelId = btn.getAttribute('data-id');
      var wasDone = levelState(levelId) === 'done';
      if (!wasDone && levelGateRequired(levelId) && !quizPassed(levelId)) {
        toast('先完成本关自测并至少答对 2 题，再标记已读');
        return;
      }
      setLevelState(levelId, wasDone ? 'reading' : 'done');
      refreshLevelMark(levelId);
      toast(wasDone ? '已取消已读' : '已标记已读，进度存在本机');
      return;
    }

    if (action === 'mark-kb') {
      var kbKey = btn.getAttribute('data-id');
      var kbDone = !!kbState(kbKey);
      setKbState(kbKey, kbDone ? '' : 'done');
      refreshKbMark(kbKey);
      toast(kbDone ? '已取消已读' : '已标记已读，进度存在本机');
      return;
    }

    if (action === 'reset-progress') {
      var done = countDone();
      var kbDoneCount = countKbRead();
      openSheet({
        title: '清空学习进度？',
        html: '会清掉这台设备上的 <strong>' + done + '</strong> 关阅读记录和 <strong>' +
          kbDoneCount + '</strong> 章知识库已读标记，以及全部阅读关自测记录。课程内容、下载的离线数据都不受影响。',
        actions: [
          { label: '取消', cls: 'btn-ghost', action: 'close-sheet' },
          { label: '清空进度', cls: 'btn-danger', action: 'confirm-reset' }
        ]
      });
      return;
    }

    if (action === 'close-sheet') {
      closeSheet();
      return;
    }

    if (action === 'confirm-reset') {
      var created = store.createdAt;
      store = freshStore();
      store.createdAt = created;
      saveStore();
      closeSheet();
      toast('进度已清空');
      renderRoute();
      return;
    }

    if (action === 'retry') {
      window.location.reload();
      return;
    }

    if (action === 'install-app') {
      closeSheet();
      promptInstall();
      return;
    }

    if (action === 'offline-content') {
      openOfflineSheet();
      return;
    }

    if (action === 'offline-download') {
      downloadOffline();
      return;
    }

    if (action === 'install-help') {
      openSheet({
        title: '离线与安装',
        html: SHELL
          ? '<p>当前是 <strong>APK 离线版</strong>：内容随安装包内置，不需要电脑服务器，也不需要浏览器安装。</p>' +
            '<p style="margin-top:8px">更新内容需要安装新版本 APK；只要使用同一个签名，可直接覆盖安装并保留阅读进度。</p>'
          : '<p>手机版是离线优先的网页应用，不需要服务器后台：</p>' +
            '<p style="margin-top:8px">1. 在电脑上双击 <strong>start.cmd</strong> 启动本机静态服务器；<br>' +
            '2. 手机连同一个 Wi-Fi，打开命令行里显示的局域网地址；<br>' +
            '3. 用浏览器菜单里的「添加到主屏幕」，之后可以像 App 一样离线打开。</p>' +
            '<p style="margin-top:8px">当前缓存状态：<strong>' + esc(swStatusText()) +
            '</strong>。直接双击 index.html 也能打开界面，但浏览器会禁止读取离线数据。</p>',
        actions: [{ label: '知道了', cls: 'btn-ghost', action: 'close-sheet' }]
      });
      return;
    }
  });

  document.addEventListener('input', function (event) {
    if (event.target && event.target.id === 'kb-search') {
      kbQuery = event.target.value;
      window.clearTimeout(kbSearchTimer);
      kbSearchTimer = window.setTimeout(function () {
        var listEl = $('#kb-list');
        if (listEl) listEl.innerHTML = kbListHTML();
        else if (currentRoute && currentRoute.name === 'kb') renderKB();
      }, 120);
    }
  });
  var kbSearchTimer = null;

  backBtn.addEventListener('click', function () {
    if (lastTab) window.location.hash = lastTab;
    else window.location.hash = '#/today';
  });

  window.addEventListener('hashchange', function () {
    closeSheet();
    renderRoute();
  });

  document.addEventListener('keydown', function (event) {
    if (event.key === 'Escape' && !sheetEl.hidden) closeSheet();
  });

  window.addEventListener('online', function () { toast('已恢复网络'); });
  window.addEventListener('offline', function () { toast('已离线，已缓存的内容仍可阅读'); });

  /* ---------- PWA ---------- */

  var swState = 'idle';
  var deferredPrompt = null;

  if (!SHELL && 'serviceWorker' in navigator && location.protocol !== 'file:') {
    window.addEventListener('load', function () {
      navigator.serviceWorker.register('./sw.js', { scope: './' }).then(function (reg) {
        swState = 'ready';
        if (currentRoute && currentRoute.name === 'me') renderMe();
        if (reg.waiting) toast('新版本已就绪，重新打开后生效');
        reg.addEventListener('updatefound', function () {
          var worker = reg.installing;
          if (!worker) return;
          worker.addEventListener('statechange', function () {
            if (worker.state === 'installed' && navigator.serviceWorker.controller) {
              toast('新版本已缓存，下次打开生效');
            }
          });
        });
      }).catch(function (err) {
        swState = 'error';
        console.warn('Service Worker 注册失败', err);
        if (currentRoute && currentRoute.name === 'me') renderMe();
      });
    });
  } else {
    swState = SHELL ? 'shell' : (location.protocol === 'file:' ? 'file' : 'unsupported');
  }

  window.addEventListener('beforeinstallprompt', function (event) {
    event.preventDefault();
    deferredPrompt = event;
    if (currentRoute && currentRoute.name === 'me') renderMe();
  });

  window.addEventListener('appinstalled', function () {
    deferredPrompt = null;
    toast('已安装到主屏');
    if (currentRoute && currentRoute.name === 'me') renderMe();
  });

  function promptInstall() {
    if (!deferredPrompt) {
      toast('这个浏览器没有安装入口，可用菜单「添加到主屏幕」');
      return;
    }
    deferredPrompt.prompt();
    deferredPrompt.userChoice.then(function (choice) {
      if (choice && choice.outcome === 'accepted') toast('正在安装…');
      deferredPrompt = null;
      if (currentRoute && currentRoute.name === 'me') renderMe();
    });
  }

  /* ---------- 启动 ---------- */

  function showBootError(err) {
    console.error(err);
    var isFile = location.protocol === 'file:';
    viewEl.innerHTML =
      '<div class="empty" style="margin-top:48px">' +
        '<p class="empty-title">离线数据没有载入</p>' +
        '<p class="empty-text">' + (isFile
          ? '浏览器不允许直接双击打开的页面读取本地数据。请回到项目目录双击 <strong>start.cmd</strong>，' +
            '再用它打印的地址打开。'
          : '检查 apps/mobile-web/data 是否完整，然后重试。') + '</p>' +
        '<p style="margin-top:20px"><button class="btn btn-ghost" type="button" data-action="retry">重新载入</button></p>' +
        '<p class="empty-text" style="margin-top:16px;font-family:var(--font-mono);font-size:11px">' +
          esc(String(err && err.message ? err.message : err)) + '</p>' +
      '</div>';
    setTopbar({ eyebrow: '红极客栈 · 手机版', title: '载入失败', meta: '', back: false });
    afterRender();
  }

  function prefetchFirstContent() {
    var tasks = [];
    var rec = firstUnfinished();
    if (rec) {
      tasks.push(fetchLevel(rec.id).catch(function () { return null; }));
    }
    var book = DATA.kb.books[0];
    var chapter = book && book.chapters[0];
    if (chapter) {
      tasks.push(fetchKbChapter(book.id, chapter.file).catch(function () { return null; }));
    }
    return Promise.all(tasks);
  }

  function boot() {
    touchDay();
    loadData().then(function () {
      ready = true;
      var state = queryParam('state');
      if (!window.location.hash) {
        var target = state ? stateRoute(state) : null;
        if (target) {
          // 设计工作台用 ?state= 切屏：直接换 hash，不触发一次额外的 hashchange 导航
          history.replaceState(null, '', window.location.pathname + window.location.search + target);
          renderRoute();
        } else {
          window.location.hash = '#/today';
        }
      } else {
        renderRoute();
      }
      // 供设计工作台切换状态：外部改 html[data-state] 时跟随跳转
      var applying = false;
      var observer = new MutationObserver(function () {
        if (applying) return;
        var s = document.documentElement.getAttribute('data-state');
        if (s === lastAppliedState) return;
        var stateTarget = stateRoute(s);
        if (!stateTarget) return;
        if (stateTarget !== window.location.hash) {
          applying = true;
          window.location.hash = stateTarget;
          window.setTimeout(function () { applying = false; }, 0);
        }
      });
      observer.observe(document.documentElement, { attributes: true, attributeFilter: ['data-state'] });
      refreshOfflineStatus();
      // 首屏渲染后空闲时再预取「继续学习」的正文，避免拖慢第一次绘制
      window.setTimeout(prefetchFirstContent, 400);
    }).catch(showBootError);
  }

  boot();
})();
