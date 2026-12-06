import fs from 'node:fs';
import path from 'node:path';
import { HttpError } from './db.mjs';

const UA = 'HongJiInn/0.1 (+personal study)';
const MAX_HTML_BYTES = 512 * 1024;
const rateLimit = new Map();

function decodeEntities(text) {
  return String(text || '')
    .replace(/&nbsp;/g, ' ')
    .replace(/&amp;/g, '&')
    .replace(/&lt;/g, '<')
    .replace(/&gt;/g, '>')
    .replace(/&quot;/g, '"')
    .replace(/&#39;|&apos;/g, "'")
    .replace(/&#(\d+);/g, (_, code) => String.fromCodePoint(Number(code)))
    .replace(/&#x([0-9a-f]+);/gi, (_, code) => String.fromCodePoint(parseInt(code, 16)));
}

function stripTags(html) {
  return decodeEntities(String(html || '')
    .replace(/<script[\s\S]*?<\/script>/gi, ' ')
    .replace(/<style[\s\S]*?<\/style>/gi, ' ')
    .replace(/<[^>]+>/g, ' '))
    .replace(/\s+/g, ' ')
    .trim();
}

function assertPublicUrl(url) {
  let parsed;
  try {
    parsed = new URL(url);
  } catch {
    throw new HttpError(400, 'BAD_URL', '链接格式不对，需要 http(s) URL');
  }
  if (!['http:', 'https:'].includes(parsed.protocol)) {
    throw new HttpError(400, 'BAD_URL', '只支持 http / https 链接');
  }
  if (parsed.username || parsed.password) {
    throw new HttpError(400, 'BAD_URL', '链接里不能带账号密码');
  }
  const host = parsed.hostname.toLowerCase();
  if (host === 'localhost' || host.endsWith('.local') || host === '::1') {
    throw new HttpError(400, 'BAD_URL', '只抓公网链接，不抓本机 / 内网地址');
  }
  // IPv4 私网与回环（SSRF 防护）；域名不做 DNS 解析，够首版单人自用。
  const ipv4 = host.match(/^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})$/);
  if (ipv4) {
    const [a, b] = [Number(ipv4[1]), Number(ipv4[2])];
    if (a === 10 || a === 127 || a === 0 || (a === 169 && b === 254)
      || (a === 172 && b >= 16 && b <= 31) || (a === 192 && b === 168)) {
      throw new HttpError(400, 'BAD_URL', '只抓公网链接，不抓本机 / 内网地址');
    }
  }
  return parsed;
}

/** robots.txt：只做最简 User-Agent 分组解析；读不到时按通行做法放行并记录。 */
async function robotsAllows(origin, pathname) {
  try {
    await waitForDomain(origin);
    const response = await fetch(`${origin}/robots.txt`, {
      headers: { 'User-Agent': UA },
      signal: AbortSignal.timeout(5000),
    });
    if (!response.ok) return { allowed: true, note: `robots.txt HTTP ${response.status}，按放行处理` };
    const text = await response.text();
    const groups = [];
    let current = null;
    for (const raw of text.split(/\r?\n/)) {
      const line = raw.split('#')[0].trim();
      if (!line) continue;
      const [rawKey, ...rest] = line.split(':');
      const key = rawKey.trim().toLowerCase();
      const value = rest.join(':').trim();
      if (key === 'user-agent') {
        current = { agents: [value.toLowerCase()], disallow: [] };
        groups.push(current);
      } else if (key === 'disallow' && current) {
        if (value) current.disallow.push(value);
      }
    }

    const rules = groups
      .filter((group) => group.agents.some((agent) => agent === '*' || agent.includes('hongjiinn')))
      .flatMap((group) => group.disallow);
    const blocked = rules.some((rule) => rule !== '' && pathname.startsWith(rule));
    return { allowed: !blocked, note: blocked ? `robots.txt 禁止 ${pathname}` : 'robots.txt 允许' };
  } catch (error) {
    return { allowed: true, note: `robots.txt 读取失败（${error.message}），按放行处理` };
  }
}

async function waitForDomain(origin) {
  const last = rateLimit.get(origin) || 0;
  const wait = Math.max(0, 1000 - (Date.now() - last));
  if (wait > 0) await new Promise((resolve) => setTimeout(resolve, wait));
  rateLimit.set(origin, Date.now());
}

function pickMeta(html, patterns) {
  for (const pattern of patterns) {
    const match = html.match(pattern);
    if (match && match[1]) {
      const text = stripTags(match[1]);
      if (text) return text;
    }
  }
  return '';
}

/**
 * CB-12 / CB-2：抓标题、摘要、站点，不落全文、不存原图。
 * 单域名 ≤1 req/s、UA 标明身份、先读 robots.txt、遇登录墙/验证码直接放弃。
 */
export async function fetchSource(url, { useFixture = null } = {}) {
  const fixturePath = useFixture || process.env.HONGJI_FETCH_FIXTURE;
  if (fixturePath) {
    const fixture = JSON.parse(fs.readFileSync(fixturePath, 'utf8'));
    return {
      ...fixture,
      url,
      fetchedAt: new Date().toISOString(),
      note: '测试 fixture（未访问网络）',
    };
  }

  const parsed = assertPublicUrl(url);
  const origin = parsed.origin;
  const robots = await robotsAllows(origin, parsed.pathname);
  if (!robots.allowed) {
    throw new HttpError(403, 'ROBOTS_DENIED', `robots.txt 不允许抓取该路径：${parsed.pathname}`, robots.note);
  }

  await waitForDomain(origin);
  const response = await fetch(parsed.href, {
    redirect: 'follow',
    headers: {
      'User-Agent': UA,
      'Accept-Language': 'zh-CN,zh;q=0.9,en;q=0.8',
      Accept: 'text/html,application/xhtml+xml',
    },
    signal: AbortSignal.timeout(10_000),
  });

  if (response.status === 401 || response.status === 403 || response.status === 429) {
    throw new HttpError(451, 'FETCH_BLOCKED',
      `来源拒绝抓取（HTTP ${response.status}），不绕过登录墙 / 验证码；请手动填写标题和摘要`);
  }
  if (!response.ok) {
    throw new HttpError(502, 'FETCH_FAILED', `抓取失败：HTTP ${response.status}；请手动填写标题和摘要`);
  }

  const finalUrl = response.url || parsed.href;
  assertPublicUrl(finalUrl);
  const contentType = response.headers.get('content-type') || '';
  if (contentType && !contentType.includes('html')) {
    throw new HttpError(415, 'NOT_HTML', `链接不是 HTML 页面（${contentType}）；请手动填写标题和摘要`);
  }

  const buffer = Buffer.from(await response.arrayBuffer());
  const html = buffer.subarray(0, MAX_HTML_BYTES).toString('utf8');
  const title = pickMeta(html, [
    /<meta[^>]+property=["']og:title["'][^>]+content=["']([^"']*)["']/i,
    /<meta[^>]+content=["']([^"']*)["'][^>]+property=["']og:title["']/i,
    /<title[^>]*>([\s\S]*?)<\/title>/i,
  ]) || new URL(finalUrl).hostname;

  const summary = pickMeta(html, [
    /<meta[^>]+name=["']description["'][^>]+content=["']([^"']*)["']/i,
    /<meta[^>]+content=["']([^"']*)["'][^>]+name=["']description["']/i,
    /<meta[^>]+property=["']og:description["'][^>]+content=["']([^"']*)["']/i,
    /<meta[^>]+name=["']twitter:description["'][^>]+content=["']([^"']*)["']/i,
  ]).slice(0, 280);

  const site = pickMeta(html, [
    /<meta[^>]+property=["']og:site_name["'][^>]+content=["']([^"']*)["']/i,
  ]) || new URL(finalUrl).hostname;

  return {
    url,
    finalUrl,
    title: title.slice(0, 120),
    summary,
    site: site.slice(0, 80),
    fetchedAt: new Date().toISOString(),
    note: robots.note,
  };
}
