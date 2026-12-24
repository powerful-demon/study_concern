/* 红极客栈 · 手机版本机静态服务器
   零依赖：只用 Node 内置模块。监听 0.0.0.0，手机连同一个 Wi-Fi 即可打开。
   用法：node server.mjs [--port 4173]   或双击 start.cmd */
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { fileURLToPath } from 'node:url';

const ROOT = path.dirname(fileURLToPath(import.meta.url));

const MIME = {
  '.html': 'text/html; charset=utf-8',
  '.htm': 'text/html; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.mjs': 'text/javascript; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.webmanifest': 'application/manifest+json; charset=utf-8',
  '.md': 'text/markdown; charset=utf-8',
  '.txt': 'text/plain; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.webp': 'image/webp',
  '.ico': 'image/x-icon',
  '.woff2': 'font/woff2',
  '.woff': 'font/woff'
};

function parsePort() {
  const args = process.argv.slice(2);
  let port = Number(process.env.PORT || 4173);
  for (let i = 0; i < args.length; i++) {
    if (args[i] === '--port' || args[i] === '-p') {
      port = Number(args[i + 1]);
      i++;
    } else if (args[i].startsWith('--port=')) {
      port = Number(args[i].slice('--port='.length));
    }
  }
  return Number.isInteger(port) && port > 0 && port < 65536 ? port : 4173;
}

function lanAddresses() {
  const out = [];
  const nets = os.networkInterfaces();
  for (const name of Object.keys(nets)) {
    for (const net of nets[name] || []) {
      if (net.family === 'IPv4' && !net.internal) out.push(net.address);
    }
  }
  return out;
}

const server = http.createServer((req, res) => {
  if (req.method !== 'GET' && req.method !== 'HEAD') {
    res.writeHead(405, { Allow: 'GET, HEAD', 'Content-Type': 'text/plain; charset=utf-8' });
    res.end('405 Method Not Allowed');
    return;
  }

  let pathname;
  try {
    pathname = decodeURIComponent(new URL(req.url, 'http://localhost').pathname);
  } catch {
    res.writeHead(400, { 'Content-Type': 'text/plain; charset=utf-8' });
    res.end('400 Bad Request');
    return;
  }
  if (pathname.endsWith('/')) pathname += 'index.html';

  const filePath = path.normalize(path.join(ROOT, pathname));
  const rootPrefix = ROOT.toLowerCase().endsWith(path.sep) ? ROOT.toLowerCase() : ROOT.toLowerCase() + path.sep;
  if (!filePath.toLowerCase().startsWith(rootPrefix)) {
    res.writeHead(403, { 'Content-Type': 'text/plain; charset=utf-8' });
    res.end('403 Forbidden');
    return;
  }

  fs.stat(filePath, (err, stat) => {
    if (err || !stat.isFile()) {
      res.writeHead(404, { 'Content-Type': 'text/plain; charset=utf-8' });
      res.end('404 Not Found');
      return;
    }
    const ext = path.extname(filePath).toLowerCase();
    const type = MIME[ext] || 'application/octet-stream';
    const headers = {
      'Content-Type': type,
      'Content-Length': stat.size,
      'Cache-Control': 'no-cache',
      'X-Content-Type-Options': 'nosniff',
      'Referrer-Policy': 'no-referrer'
    };
    res.writeHead(200, headers);
    if (req.method === 'HEAD') {
      res.end();
      return;
    }
    const stream = fs.createReadStream(filePath);
    stream.on('error', () => {
      if (!res.headersSent) res.writeHead(500);
      res.end();
    });
    stream.pipe(res);
  });
});

const port = parsePort();

server.on('error', (err) => {
  if (err && err.code === 'EADDRINUSE') {
    console.error(`\n端口 ${port} 已被占用。换个端口试试：node server.mjs --port ${port + 1}\n`);
  } else {
    console.error('\n服务器启动失败：', err);
  }
  process.exitCode = 1;
});

server.listen(port, '0.0.0.0', () => {
  const lines = [];
  lines.push('');
  lines.push('  红极客栈 · 手机版');
  lines.push('  离线阅读：学习路径 16 章 316 关 · 知识库 17 本 324 章 · 60 道题集');
  lines.push('');
  lines.push('  本机：  http://localhost:' + port + '/');
  const lan = lanAddresses();
  if (lan.length) {
    for (const ip of lan) lines.push('  手机：  http://' + ip + ':' + port + '/   （同一 Wi-Fi 下打开）');
  } else {
    lines.push('  手机：  未发现局域网地址，请确认电脑已连接 Wi-Fi 或网线');
  }
  lines.push('');
  lines.push('  进度只存在手机浏览器本地；按 Ctrl+C 停止服务器。');
  lines.push('');
  console.log(lines.join('\n'));
});

process.on('SIGINT', () => {
  console.log('\n已停止。');
  server.close(() => process.exit(0));
});
