前端代码能跑起来，不等于数据是安全的。Cookie 怎么带、跨域为什么被拦、令牌存哪里、XSS 怎么防——这些问题一旦搞错，就是线上事故。这一章把存储与网络通信讲透。

## 存储方案对比

| 方案 | 容量 | 生命周期 | 同步 | 会随请求发送 |
| --- | --- | --- | --- | --- |
| Cookie | 4KB | 可设过期 | 是 | 是（同源请求自动带） |
| localStorage | 5–10MB | 永久，手动清除 | 是 | 否 |
| sessionStorage | 5–10MB | 标签页关闭即清 | 是 | 否 |
| IndexedDB | 几百 MB+ | 永久 | 否（异步） | 否 |
| Cache API | 按配额 | 由代码管理 | 否 | 否 |

```js title="localStorage 的正确用法"
// 只存字符串，对象要先序列化
const KEY = "cart:v1";

function saveCart(cart) {
  try {
    localStorage.setItem(KEY, JSON.stringify(cart));
  } catch (e) {
    // 配额超限或隐私模式禁用
    console.warn("保存失败", e.name);
  }
}

function loadCart() {
  try {
    const raw = localStorage.getItem(KEY);
    return raw ? JSON.parse(raw) : [];
  } catch {
    return [];
  }
}

// 跨标签页同步
window.addEventListener("storage", (e) => {
  if (e.key === KEY) render(JSON.parse(e.newValue));
});
```

::: warn localStorage 是同步阻塞的
`localStorage` 读写会阻塞主线程，读写大 JSON 时页面会卡。存储超过 100KB 的数据应该用 IndexedDB。另外它**不加密**，任何 XSS 都能读走，绝不能存令牌。
:::

## IndexedDB

```js title="打开数据库"
function openDb() {
  return new Promise((resolve, reject) => {
    const req = indexedDB.open("shop", 1);

    req.onupgradeneeded = () => {
      const db = req.result;
      if (!db.objectStoreNames.contains("orders")) {
        const store = db.createObjectStore("orders", {
          keyPath: "id",
        });
        store.createIndex("byDate", "createdAt");
      }
    };

    req.onsuccess = () => resolve(req.result);
    req.onerror = () => reject(req.error);
  });
}
```

```js title="增查改"
async function addOrder(order) {
  const db = await openDb();
  return new Promise((resolve, reject) => {
    const tx = db.transaction("orders", "readwrite");
    tx.objectStore("orders").put(order);
    tx.oncomplete = () => resolve(order.id);
    tx.onerror = () => reject(tx.error);
  });
}

async function ordersSince(date) {
  const db = await openDb();
  return new Promise((resolve, reject) => {
    const range = IDBKeyRange.lowerBound(date);
    const idx = db
      .transaction("orders")
      .objectStore("orders")
      .index("byDate");
    const req = idx.getAll(range);
    req.onsuccess = () => resolve(req.result);
    req.onerror = () => reject(req.error);
  });
}
```

::: tip 用 idb 库省掉样板代码
原生 IndexedDB 是回调式的，样板很长。`idb` 这个库把请求包成 Promise，体积只有几 KB，几乎是这类需求的默认选择。
:::

## Cookie 与同源策略

```js title="读写在浏览器端"
document.cookie = "theme=dark; path=/; max-age=86400; SameSite=Lax";

// 读取
const getCookie = (name) =>
  document.cookie
    .split("; ")
    .find((row) => row.startsWith(`${name}=`))
    ?.split("=")[1];
```

| 属性 | 作用 |
| --- | --- |
| `Path` | 哪些路径的请求会带上 |
| `Domain` | 哪些域名共享 |
| `Max-Age` / `Expires` | 过期时间 |
| `Secure` | 只在 HTTPS 下发送 |
| `HttpOnly` | JS 读不到（防 XSS 窃取，服务端设置） |
| `SameSite=Lax` | 跨站请求默认不带（CSRF 首道防线） |

::: note 同源的定义
协议、域名、端口三者完全相同才算同源。`https://a.com` 与 `http://a.com` 不同源，`https://a.com:8080` 与 `https://a.com` 也不同源。同源策略限制的是**读取**，跨域请求本身能发出去，只是响应被浏览器拦住。
:::

## CORS

CORS 是服务端「白名单」声明，告诉浏览器哪些来源可以读响应。

```js title="简单请求与预检"
// 简单请求：GET/POST + 安全首部 + 简单 content-type
// —— 直接发送，浏览器检查响应头

// 预检请求：会先发 OPTIONS
fetch("https://api.example.com/data", {
  method: "PUT",
  headers: {
    "Content-Type": "application/json",
    "X-Token": "abc",
  },
  body: JSON.stringify({ a: 1 }),
});
```

```text title="服务端必须返回"
Access-Control-Allow-Origin: https://app.example.com
Access-Control-Allow-Methods: GET, POST, PUT
Access-Control-Allow-Headers: Content-Type, X-Token
Access-Control-Allow-Credentials: true
Access-Control-Max-Age: 600
```

::: danger 两个最常见的 CORS 误解
一，`Access-Control-Allow-Origin: *` 与 `Allow-Credentials: true` **不能同时用**。二，带 cookie 的跨域请求，服务端必须回具体来源，不能回 `*`。遇到 CORS 报错应该改服务端配置或用同域代理，而不是关浏览器安全策略。
:::

## WebSocket

HTTP 是「请求-响应」，服务端没法主动推送。WebSocket 是全双工长连接。

```js title="带重连的 WebSocket 封装"
export function connect(url, { onMessage, onOpen } = {}) {
  let ws;
  let retry = 0;
  let closedByUser = false;

  const open = () => {
    ws = new WebSocket(url);

    ws.addEventListener("open", () => {
      retry = 0;
      onOpen?.();
    });

    ws.addEventListener("message", (e) => {
      onMessage?.(JSON.parse(e.data));
    });

    ws.addEventListener("close", () => {
      if (closedByUser) return;
      // 指数退避，最多 30 秒
      const wait = Math.min(1000 * 2 ** retry++, 30000);
      setTimeout(open, wait);
    });
  };

  open();

  return {
    send: (data) => ws.send(JSON.stringify(data)),
    close: () => {
      closedByUser = true;
      ws.close();
    },
  };
}
```

| 方案 | 方向 | 适用 |
| --- | --- | --- |
| HTTP 轮询 | 客户端拉 | 简单、低频 |
| 长轮询 | 客户端拉 | 兼容性最好 |
| SSE | 服务端推 | 单向通知、进度 |
| WebSocket | 双向 | 聊天、协同编辑、行情 |

## SSE

```js title="服务端推送事件"
const es = new EventSource("/api/notifications");

es.onmessage = (e) => {
  const data = JSON.parse(e.data);
  console.log("通知", data.title);
};

es.addEventListener("order", (e) => {
  console.log("订单更新", e.data);
});

es.onerror = () => {
  // EventSource 会自动重连，无需手动处理
};

// 关闭
// es.close();
```

::: tip SSE 比 WebSocket 简单得多
只需要服务端单向推数据（进度、通知、流式文本）时用 SSE：基于普通 HTTP、自动重连、不用额外协议。代价是只能服务端到客户端，且浏览器对同域并发连接数有限制。
:::

## 鉴权方案

```js title="JWT 存哪里"
// 方案 A：HttpOnly Cookie（推荐）
// 服务端 Set-Cookie: token=...; HttpOnly; Secure; SameSite=Lax
fetch("/api/me", { credentials: "include" });

// 方案 B：内存 + 刷新令牌（SPA 常见）
let accessToken = null;

async function login(username, password) {
  const res = await fetch("/api/login", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ username, password }),
  });
  const data = await res.json();
  accessToken = data.accessToken;   // 只在内存里
}

function authFetch(url, options = {}) {
  return fetch(url, {
    ...options,
    headers: {
      ...options.headers,
      Authorization: `Bearer ${accessToken}`,
    },
  });
}
```

| 方案 | XSS 风险 | CSRF 风险 | 说明 |
| --- | --- | --- | --- |
| localStorage 存 token | 高 | 低 | XSS 可直接读取，不推荐 |
| 内存变量存 token | 中 | 低 | 刷新页面丢失，需配合刷新令牌 |
| HttpOnly Cookie | 低 | 中 | 配 `SameSite` 与 CSRF token |

::: danger 绝对不要把令牌放 localStorage
这是最常见的安全事故来源：任何一个 XSS 都能拿到完整令牌并长期使用。`HttpOnly` Cookie 加 `SameSite=Lax` 是当前更稳妥的默认方案。
:::

## XSS 与 CSRF 防护

```js title="XSS 的正确防御"
// 1. 插入文本用 textContent，不要 innerHTML
el.textContent = userInput;

// 2. 富文本用成熟库清洗
import DOMPurify from "dompurify";
el.innerHTML = DOMPurify.sanitize(html);

// 3. 避免把不可信数据拼进 URL 或内联脚本
const url = `/search?q=${encodeURIComponent(q)}`;
```

```js title="CSRF token"
// 服务端下发，前端读 Cookie 后放进请求头
const csrf = getCookie("csrf_token");

fetch("/api/transfer", {
  method: "POST",
  credentials: "include",
  headers: {
    "X-CSRF-Token": csrf,
    "Content-Type": "application/json",
  },
  body: JSON.stringify({ to: "bob", amount: 100 }),
});
```

| 攻击 | 原理 | 防御 |
| --- | --- | --- |
| XSS | 注入脚本在页面执行 | 转义、`textContent`、CSP |
| CSRF | 借用用户已登录状态伪造请求 | `SameSite`、CSRF token、校验 `Origin` |
| 点击劫持 | 透明 iframe 覆盖 | `X-Frame-Options` / CSP `frame-ancestors` |
| 中间人 | 明文传输被截 | 全站 HTTPS、HSTS |

::: key 安全响应头写几行就能挡一大片
`Content-Security-Policy` 限制脚本来源、`X-Content-Type-Options: nosniff`、`Referrer-Policy: strict-origin-when-cross-origin`、`Strict-Transport-Security`。这些通常在网关或服务端统一配置。
:::

## 小结

- Cookie 会随请求自动发送且容量只有 4KB，localStorage 同步阻塞且不加密，大结构化数据用 IndexedDB。
- localStorage 存不了令牌，`HttpOnly` + `SameSite` 的 Cookie 是更安全的默认。
- 同源策略限制的是读响应，CORS 是服务端白名单；改服务端或走同域代理，别关浏览器安全策略。
- 通配来源不能带凭证。
- WebSocket 适合双向实时，SSE 适合单向推送且更简单，轮询适合低频场景。
- 长连接必须做指数退避重连和主动关闭标记。
- 防 XSS 靠 `textContent` 与成熟清洗库，防 CSRF 靠 `SameSite` 与 token 校验。
- 安全响应头（CSP、HSTS、nosniff）成本极低、收益很大，应该在网关统一加上。
