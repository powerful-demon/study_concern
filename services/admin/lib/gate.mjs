import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const DOCKER_IMAGE = 'gcc:13';
const OUTPUT_LIMIT = 64 * 1024;
const COMMAND_TIMEOUT = 20_000;

const OFFICIAL_DOMAINS = [
  'cppreference.com',
  'en.cppreference.com',
  'zh.cppreference.com',
  'gnu.org',
  'gcc.gnu.org',
  'man7.org',
  'kernel.org',
  'learn.microsoft.com',
  'developer.mozilla.org',
  'docs.python.org',
  'go.dev',
  'doc.rust-lang.org',
  'nodejs.org',
  'docs.docker.com',
];

const BANNED_WORDS = ['众所周知', '显而易见', '显然', '简单来说'];
const REQUIRED_FIELDS = ['title', 'node', 'body_md', 'runnable', 'quiz', 'card', 'sources', 'claims'];

export function findExecutable(name, extra = []) {
  const pathEntries = (process.env.PATH || '').split(path.delimiter).filter(Boolean);
  const names = process.platform === 'win32' && !name.toLowerCase().endsWith('.exe')
    ? [`${name}.exe`, name]
    : [name];
  for (const dir of pathEntries) {
    for (const candidateName of names) {
      const candidate = path.join(dir.replace(/^"|"$/g, ''), candidateName);
      try { if (fs.existsSync(candidate)) return candidate; } catch { /* 跳过非法 PATH 项 */ }
    }
  }
  for (const candidate of extra) {
    try { if (candidate && fs.existsSync(candidate)) return candidate; } catch { /* 跳过 */ }
  }
  return null;
}

function findGcc() {
  const local = process.env.LOCALAPPDATA || '';
  return findExecutable('gcc', [
    'C:\\msys64\\ucrt64\\bin\\gcc.exe',
    'C:\\msys64\\mingw64\\bin\\gcc.exe',
    'C:\\mingw64\\bin\\gcc.exe',
    path.join(local, 'Programs', 'mingw64', 'bin', 'gcc.exe'),
  ]);
}

function findDocker() {
  const local = process.env.LOCALAPPDATA || '';
  const programFiles = process.env.ProgramFiles || 'C:\\Program Files';
  return findExecutable('docker', [
    path.join(local, 'Programs', 'DockerDesktop', 'resources', 'bin', 'docker.exe'),
    path.join(local, 'Docker', 'Docker', 'resources', 'bin', 'docker.exe'),
    path.join(programFiles, 'Docker', 'Docker', 'resources', 'bin', 'docker.exe'),
  ]);
}

function truncate(text, limit = OUTPUT_LIMIT) {
  const value = String(text ?? '');
  if (value.length <= limit) return value;
  return `${value.slice(0, limit)}\n[输出已截断 64KB]`;
}

function normalize(text) {
  return String(text ?? '').replace(/\r\n/g, '\n').replace(/\r/g, '\n').trimEnd();
}

/** 沙箱里 Node 的子进程管道受限，统一用 fd 重定向到文件（A3 踩坑）。 */
export function runToFiles(command, args, { cwd, timeoutMs = COMMAND_TIMEOUT, stdinFile = null } = {}) {
  return new Promise((resolve) => {
    const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'hongji-run-'));
    const outPath = path.join(dir, 'stdout.txt');
    const errPath = path.join(dir, 'stderr.txt');
    const outFd = fs.openSync(outPath, 'w');
    const errFd = fs.openSync(errPath, 'w');
    const stdinFd = stdinFile ? fs.openSync(stdinFile, 'r') : 'ignore';
    let settled = false;
    let timedOut = false;
    let timer = null;

    const finish = (code, extraError = '') => {
      if (settled) return;
      settled = true;
      if (timer) clearTimeout(timer);
      try { fs.closeSync(outFd); } catch { /* 已关闭 */ }
      try { fs.closeSync(errFd); } catch { /* 已关闭 */ }
      if (stdinFd !== 'ignore') { try { fs.closeSync(stdinFd); } catch { /* 已关闭 */ } }
      const stdout = fs.existsSync(outPath) ? fs.readFileSync(outPath, 'utf8') : '';
      const stderr = fs.existsSync(errPath) ? fs.readFileSync(errPath, 'utf8') : '';
      try { fs.rmSync(dir, { recursive: true, force: true }); } catch { /* 清理失败不影响结果 */ }
      resolve({
        code: code ?? -1,
        timedOut,
        stdout: truncate(stdout),
        stderr: truncate(extraError ? `${stderr}\n${extraError}` : stderr),
      });
    };

    let child;
    try {
      child = spawn(command, args, { cwd, windowsHide: true, stdio: [stdinFd, outFd, errFd] });
    } catch (error) {
      finish(-1, `进程启动失败：${error.message}`);
      return;
    }

    const timerId = setTimeout(() => {
      timedOut = true;
      try { child.kill('SIGKILL'); } catch { /* 已退出 */ }
    }, timeoutMs);
    timer = timerId;

    child.on('error', (error) => finish(-1, `进程启动失败：${error.message}`));
    child.on('exit', (code) => finish(code));
  });
}

let environmentPromise = null;

/** 闸 1 的运行环境：优先 Docker（LB-4 参数），不可用显式降级本机 gcc。 */
export function judgeEnvironment(force = false) {
  if (environmentPromise && !force) return environmentPromise;
  environmentPromise = (async () => {
    const dockerExe = findDocker();
    const gccExe = findGcc();
    let dockerOk = false;
    let dockerDetail = '未安装 Docker';
    let imageOk = false;
    let imageDetail = '未检测';

    if (dockerExe) {
      const info = await runToFiles(dockerExe, ['info', '--format', '{{.ServerVersion}}'], { timeoutMs: 5000 });
      dockerOk = info.code === 0 && info.stdout.trim().length > 0;
      dockerDetail = dockerOk
        ? `守护进程 ${info.stdout.trim()}`
        : (info.stderr + info.stdout).trim().split('\n')[0] || 'docker info 失败';
      if (dockerOk) {
        const inspect = await runToFiles(dockerExe, ['image', 'inspect', DOCKER_IMAGE, '--format', '{{.Id}}'], { timeoutMs: 5000 });
        imageOk = inspect.code === 0 && inspect.stdout.trim().length > 0;
        imageDetail = imageOk ? `${DOCKER_IMAGE} 已就绪` : '镜像未拉取（docker pull gcc:13）';
      }
    }

    let gccVersion = '';
    if (gccExe) {
      const version = await runToFiles(gccExe, ['--version'], { timeoutMs: 5000 });
      gccVersion = version.stdout.split('\n')[0].trim();
    }

    const mode = dockerOk && imageOk ? 'docker' : gccExe ? 'local' : 'none';
    return {
      mode,
      dockerExe,
      gccExe,
      dockerOk,
      dockerDetail,
      imageOk,
      imageDetail,
      gccVersion,
      note: mode === 'docker'
        ? `Docker 就绪 · ${DOCKER_IMAGE}`
        : mode === 'local'
          ? `Docker 不可用（${dockerOk ? imageDetail : dockerDetail}）· 已降级本机 gcc`
          : `Docker 与本机 gcc 都不可用（${dockerDetail}）`,
    };
  })();
  return environmentPromise;
}

function isInfrastructureFailure(code, text) {
  if ([125, 126, 127].includes(code)) return true;
  const lower = String(text).toLowerCase();
  return [
    'permission denied while trying to connect',
    'cannot connect to the docker daemon',
    'error during connect',
    'no such image',
    'pull access denied',
    'docker: error response from daemon',
    'is not recognized as an internal or external command',
  ].some((marker) => lower.includes(marker));
}

async function runInDocker(env, code, dir) {
  const source = path.join(dir, 'main.c');
  fs.writeFileSync(source, code, 'utf8');

  const script = [
    'mkdir -p /work/tmp',
    'export TMPDIR=/work/tmp',
    'timeout -k 1s 10s gcc -std=c11 -O2 -Wall -fdiagnostics-color=never /work/main.c -o /work/main 2>/work/compile.err',
    'echo $? > /work/compile.code',
    'if [ "$(cat /work/compile.code)" != "0" ]; then exit 0; fi',
    'timeout -k 1s 5s /work/main',
  ].join('\n');

  const args = [
    'run', '--rm', '--network', 'none',
    '--user', '65534:65534', '--read-only',
    '--memory', '256m', '--cpus', '1', '--pids-limit', '64',
    '-v', `${dir}:/work`,
    DOCKER_IMAGE, 'sh', '-c', script,
  ];
  const run = await runToFiles(env.dockerExe, args, { timeoutMs: 20_000 });
  const combined = `${run.stdout}\n${run.stderr}`;
  if (run.timedOut || isInfrastructureFailure(run.code, combined)) {
    return { infraFailure: true, reason: run.timedOut ? 'Docker 运行超时 20s' : (run.stderr || run.stdout).trim().split('\n')[0] };
  }

  const compileCodePath = path.join(dir, 'compile.code');
  if (!fs.existsSync(compileCodePath)) {
    return { infraFailure: true, reason: (run.stderr || run.stdout).trim().split('\n')[0] || '容器没有产出 compile.code' };
  }
  const compileCode = Number(fs.readFileSync(compileCodePath, 'utf8').trim());
  const compileErr = fs.existsSync(path.join(dir, 'compile.err'))
    ? fs.readFileSync(path.join(dir, 'compile.err'), 'utf8')
    : '';
  if (compileCode !== 0) {
    // --read-only + --user 65534 在个别桌面环境写不进挂载卷：这是基础设施问题，不是用户代码错
    if (/permission denied/i.test(compileErr)) {
      return { infraFailure: true, reason: '容器内无法写入挂载目录（Permission denied）' };
    }
    return {
      infraFailure: false,
      compileOk: false,
      compileOutput: truncate(compileErr || combined),
      runOk: false,
      exitCode: compileCode,
      stdout: '',
      stderr: '',
      timedOut: false,
    };
  }

  return {
    infraFailure: false,
    compileOk: true,
    compileOutput: compileErr.trim(),
    runOk: run.code === 0,
    exitCode: run.code,
    stdout: run.stdout,
    stderr: run.stderr,
    timedOut: run.code === 124,
  };
}

async function runLocally(env, code, dir) {
  const source = path.join(dir, 'main.c');
  const exe = path.join(dir, 'main.exe');
  fs.writeFileSync(source, code, 'utf8');
  fs.rmSync(exe, { force: true });

  const compile = await runToFiles(env.gccExe, [
    '-std=c11', '-O2', '-Wall', '-fdiagnostics-color=never', source, '-o', exe,
  ], { timeoutMs: 10_000 });
  if (compile.timedOut) {
    return { compileOk: false, compileOutput: '[编译超时 10 s]', runOk: false, exitCode: 124, stdout: '', stderr: '', timedOut: true };
  }
  if (compile.code !== 0) {
    return {
      compileOk: false,
      compileOutput: truncate(compile.stderr || compile.stdout),
      runOk: false,
      exitCode: compile.code,
      stdout: '',
      stderr: '',
      timedOut: false,
    };
  }

  const run = await runToFiles(exe, [], { cwd: dir, timeoutMs: 5000 });
  return {
    compileOk: true,
    compileOutput: compile.stderr.trim(),
    runOk: !run.timedOut && run.code === 0,
    exitCode: run.code,
    stdout: run.stdout,
    stderr: run.stderr,
    timedOut: run.timedOut,
  };
}

/** 真编译 + 真运行 + 输出逐字比对（闸 1 的核心）。 */
export async function runC(code, expected) {
  const env = await judgeEnvironment();
  if (env.mode === 'none') {
    return { compileOk: false, runOk: false, mode: 'none', note: env.note, compileOutput: env.note, stdout: '', stderr: '', exitCode: -1, timedOut: false };
  }

  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'hongji-c-'));
  const startedAt = Date.now();
  try {
    let result;
    let note = env.note;
    if (env.mode === 'docker') {
      result = await runInDocker(env, code, dir);
      if (result.infraFailure) {
        note = `Docker 执行失败（${result.reason}）· 已降级本机 gcc（LB-5，不静默）`;
        result = await runLocally(env, code, dir);
        result.mode = 'local';
      } else {
        result.mode = 'docker';
      }
    } else {
      result = await runLocally(env, code, dir);
      result.mode = 'local';
    }

    const actual = normalize(result.stdout);
    const want = normalize(expected);
    const outputMatched = result.compileOk && result.runOk && actual === want;
    return {
      ...result,
      actual,
      expected: want,
      outputMatched,
      note,
      durationMs: Date.now() - startedAt,
    };
  } finally {
    try { fs.rmSync(dir, { recursive: true, force: true }); } catch { /* 清理失败不影响结果 */ }
  }
}

function shingles(text, size = 4) {
  const clean = String(text).toLowerCase().replace(/[\s\p{P}\p{S}]+/gu, '');
  const set = new Set();
  for (let i = 0; i + size <= clean.length; i++) set.add(clean.slice(i, i + size));
  return set;
}

/** 与来源标题/摘要的 4-gram 重合度，作为「相似度 < 30%」的近似检查（不是全文比对）。 */
export function similarityPercent(body, source) {
  const sourceText = `${source?.title || ''} ${source?.summary || ''}`;
  const bodySet = shingles(body);
  if (bodySet.size === 0) return 0;
  const sourceSet = shingles(sourceText);
  if (sourceSet.size === 0) return 0;
  let hit = 0;
  for (const gram of bodySet) if (sourceSet.has(gram)) hit++;
  return Math.round((hit / bodySet.size) * 1000) / 10;
}

export function isOfficialUrl(url) {
  try {
    const host = new URL(url).hostname.toLowerCase();
    return OFFICIAL_DOMAINS.some((domain) => host === domain || host.endsWith(`.${domain}`));
  } catch {
    return false;
  }
}

function validHttpsUrl(url) {
  try {
    const parsed = new URL(url);
    return parsed.protocol === 'https:';
  } catch {
    return false;
  }
}

/** 闸 1 的字段检查（不跑代码的部分）。 */
export function checkContract(payload, targetLevel, source) {
  const items = [];
  const add = (key, label, ok, detail = '') => items.push({ key, label, ok, detail });
  const value = payload && typeof payload === 'object' ? payload : {};

  const missing = REQUIRED_FIELDS.filter((field) => !(field in value));
  add('fields', '生成契约 8 个字段齐全', missing.length === 0,
    missing.length ? `缺少：${missing.join('、')}` : 'title / node / body_md / runnable / quiz / card / sources / claims');

  add('node', 'node 与目标关卡一致', value.node === targetLevel?.id,
    `目标 ${targetLevel?.id || '?'}，草稿 ${value.node || '?'}`);

  const titleLength = [...String(value.title || '')].length;
  add('title', '标题 4–40 字', titleLength >= 4 && titleLength <= 40, `${titleLength} 字`);

  const bodyLength = [...String(value.body_md || '')].length;
  add('body_length', '正文 ≤ 600 字', bodyLength > 0 && bodyLength <= 600, `${bodyLength} 字`);

  const serialized = JSON.stringify(value);
  const banned = BANNED_WORDS.filter((word) => serialized.includes(word));
  add('banned', '没有「显然 / 众所周知」等糊弄词', banned.length === 0,
    banned.length ? `出现：${banned.join('、')}` : '无');

  const analogy = String(value.body_md || '').includes('类比');
  const counter = String(value.body_md || '').includes('反例');
  const conclusion = String(value.body_md || '').includes('结论');
  add('structure', '正文含类比 / 反例 / 结论', analogy && counter && conclusion,
    `类比=${analogy} 反例=${counter} 结论=${conclusion}`);

  add('lang', 'runnable.lang = c', value.runnable?.lang === 'c', String(value.runnable?.lang || '缺'));
  const code = String(value.runnable?.code || '');
  add('code_present', '示例代码是完整程序', code.includes('#include') && code.includes('int main'),
    `${code.length} 字符`);

  const quiz = Array.isArray(value.quiz) ? value.quiz : [];
  const quizOk = quiz.length >= 1 && quiz.length <= 3 && quiz.every((question) =>
    typeof question?.q === 'string' && question.q.trim().length > 0
    && Array.isArray(question.options) && question.options.length >= 2 && question.options.length <= 6
    && Number.isInteger(question.answer) && question.answer >= 0 && question.answer < question.options.length);
  add('quiz', '随堂题 1–3 道且 answer 下标合法', quizOk, `${quiz.length} 道`);

  add('card', '复习卡正面 / 背面非空',
    Boolean(value.card?.front?.trim()) && Boolean(value.card?.back?.trim()), 'front / back');

  const sources = Array.isArray(value.sources) ? value.sources : [];
  const httpsSources = sources.filter((item) => validHttpsUrl(item?.url));
  const officialSources = sources.filter((item) => isOfficialUrl(item?.url));
  add('sources', '来源 ≥ 2 条且都是 https', sources.length >= 2 && httpsSources.length === sources.length,
    `${sources.length} 条，https ${httpsSources.length} 条`);
  add('official_sources', '至少 1 条官方文档（事实核对）', officialSources.length >= 1,
    officialSources.length ? officialSources.map((item) => new URL(item.url).hostname).join(' / ') : '没有官方文档');

  const claims = Array.isArray(value.claims) ? value.claims : [];
  const badClaims = claims.filter((claim) =>
    !validHttpsUrl(claim?.verified_by) || !isOfficialUrl(claim?.verified_by));
  add('claims', '每条 claim 都指向官方 verified_by（非 Wikipedia）', claims.length >= 1 && badClaims.length === 0,
    `${claims.length} 条，不合规 ${badClaims.length} 条`);

  const similarity = similarityPercent(value.body_md, source);
  add('similarity', '与来源摘要重合度 < 30%', similarity < 30, `${similarity.toFixed(1)}%`);

  return { items, similarity };
}

/** 闸 1 全量：字段 + 真编译 + 真运行 + 输出比对。 */
export async function runGate({ payload, targetLevel, source }) {
  const startedAt = Date.now();
  const { items, similarity } = checkContract(payload, targetLevel, source);
  const env = await judgeEnvironment();

  const runnable = payload?.runnable || {};
  const codeRun = await runC(String(runnable.code || ''), String(runnable.expected_output || ''));
  items.push({
    key: 'compile',
    label: '示例代码真编译（gcc -std=c11 -Wall）',
    ok: Boolean(codeRun.compileOk),
    detail: codeRun.compileOk
      ? (codeRun.compileOutput ? `有告警：${codeRun.compileOutput.split('\n')[0]}` : '零错误')
      : (codeRun.compileOutput || '编译失败').split('\n').slice(0, 4).join(' | '),
  });
  items.push({
    key: 'runtime',
    label: '程序真运行且输出与 expected_output 逐字一致',
    ok: Boolean(codeRun.outputMatched),
    detail: codeRun.outputMatched
      ? `实际输出 ${JSON.stringify(codeRun.actual).slice(0, 120)}`
      : codeRun.timedOut
        ? '运行超过 5 s 被终止'
        : `期望 ${JSON.stringify(codeRun.expected).slice(0, 80)}，实际 ${JSON.stringify(codeRun.actual).slice(0, 120)}`,
  });

  const ok = items.every((item) => item.ok);
  return {
    ok,
    checkedAt: new Date().toISOString(),
    mode: codeRun.mode,
    note: codeRun.note,
    durationMs: Date.now() - startedAt,
    similarity,
    run: {
      compileOutput: truncate(codeRun.compileOutput || '', 8000),
      stdout: truncate(codeRun.stdout || '', 8000),
      stderr: truncate(codeRun.stderr || '', 8000),
      exitCode: codeRun.exitCode,
      timedOut: Boolean(codeRun.timedOut),
    },
    items,
    summary: `${items.filter((item) => item.ok).length}/${items.length} 项通过${ok ? '' : '（闸 1 未通过，不能终审通过）'}`,
  };
}

export { DOCKER_IMAGE, OFFICIAL_DOMAINS, BANNED_WORDS };
