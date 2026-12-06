`route.ts` 用来在 App Router 里写 HTTP 接口，它和 `page.tsx` 是同一个层级的东西：一个处理 HTML 请求，一个处理任意 HTTP 请求。

`proxy.ts`（Next.js 16 里由 `middleware.ts` 改名而来）则是请求进入路由之前的一道薄拦截层。两者经常被混用，这一章把边界讲清楚。

## Route Handler 基础

在 `app/api/.../route.ts` 里导出 HTTP 方法函数：

```ts title="app/api/todos/route.ts"
import { NextResponse } from 'next/server';
import { db } from '@/lib/db';

export async function GET() {
  const todos = await db.todo.findMany();
  return NextResponse.json(todos);
}

export async function POST(request: Request) {
  const body = await request.json();
  const todo = await db.todo.create({ data: { title: body.title } });
  return NextResponse.json(todo, { status: 201 });
}
```

文件位置决定路径：`app/api/todos/route.ts` → `/api/todos`。动态参数和页面一样：

```ts title="app/api/todos/[id]/route.ts"
import { NextResponse } from 'next/server';

export async function GET(
  _request: Request,
  { params }: { params: Promise<{ id: string }> },
) {
  const { id } = await params;
  const todo = await db.todo.findUnique({ where: { id } });

  if (!todo) {
    return NextResponse.json({ error: 'not found' }, { status: 404 });
  }
  return NextResponse.json(todo);
}

export async function DELETE(
  _request: Request,
  { params }: { params: Promise<{ id: string }> },
) {
  const { id } = await params;
  await db.todo.delete({ where: { id } });
  return new Response(null, { status: 204 });
}
```

支持的导出：`GET`、`POST`、`PUT`、`PATCH`、`DELETE`、`HEAD`、`OPTIONS`。同一个路由文件里不能同时有 `route.ts` 和 `page.tsx`。

::: warn Route Handler 默认不缓存
和页面不同，`GET` 的 Route Handler 在 Next.js 16 里默认是动态的，每次请求都会执行。要缓存就在函数内用 `"use cache"`（第 7 章）或自己加 `Cache-Control`。
:::

## 读取请求

```ts title="读取查询参数与请求体"
export async function GET(request: Request) {
  const { searchParams } = new URL(request.url);
  const page = Number(searchParams.get('page') ?? '1');
  const q = searchParams.get('q') ?? '';

  return NextResponse.json({ page, q });
}

export async function POST(request: Request) {
  // 表单文件
  const form = await request.formData();
  const file = form.get('file') as File | null;

  // 或者 JSON
  const json = await request.json();

  return NextResponse.json({ ok: true, hasFile: Boolean(file), json });
}
```

Body 只能读一次。需要多处读取时，先 `await request.text()` 存成变量，再解析。

## 返回响应

```ts title="常用返回形态"
// JSON（自动设置 content-type）
return NextResponse.json({ ok: true }, { status: 200 });

// 纯文本
return new Response('hello', {
  headers: { 'content-type': 'text/plain; charset=utf-8' },
});

// 重定向（307 保持方法，303 转成 GET）
return NextResponse.redirect(new URL('/login', request.url), 303);

// 设置 Cookie
const res = NextResponse.json({ ok: true });
res.cookies.set('theme', 'dark', { httpOnly: true, sameSite: 'lax' });
return res;
```

`NextResponse` 比原生 `Response` 多了 `cookies`、`redirect`、`next()`（最后这个只给 proxy 用）。

## 流式响应

```ts title="app/api/stream/route.ts"
export async function GET() {
  const encoder = new TextEncoder();

  const stream = new ReadableStream({
    async start(controller) {
      for (let i = 0; i < 5; i += 1) {
        controller.enqueue(encoder.encode(`data: ${i}\n\n`));
        await new Promise((r) => setTimeout(r, 500));
      }
      controller.close();
    },
  });

  return new Response(stream, {
    headers: {
      'content-type': 'text/event-stream',
      'cache-control': 'no-cache',
    },
  });
}
```

SSE（Server-Sent Events）就是这么实现的，适合进度条、AI 流式输出、日志实时推送。

## Webhook：必须验签

接收第三方 webhook 时，**先验签再处理**，并且要拿原始 body 验签，不能用解析后的 JSON：

```ts title="app/api/webhooks/github/route.ts"
import { createHmac, timingSafeEqual } from 'node:crypto';

export async function POST(request: Request) {
  const raw = await request.text();
  const signature = request.headers.get('x-hub-signature-256') ?? '';

  const expected =
    'sha256=' +
    createHmac('sha256', process.env.GITHUB_WEBHOOK_SECRET!)
      .update(raw)
      .digest('hex');

  const a = Buffer.from(signature);
  const b = Buffer.from(expected);
  if (a.length !== b.length || !timingSafeEqual(a, b)) {
    return new Response('invalid signature', { status: 401 });
  }

  const event = JSON.parse(raw);
  await handleEvent(event);
  return Response.json({ ok: true });
}
```

## CORS

```ts title="跨域"
const CORS_HEADERS = {
  'Access-Control-Allow-Origin': 'https://app.example.com',
  'Access-Control-Allow-Methods': 'GET,POST,OPTIONS',
  'Access-Control-Allow-Headers': 'Content-Type, Authorization',
};

export async function OPTIONS() {
  return new Response(null, { status: 204, headers: CORS_HEADERS });
}

export async function GET() {
  return Response.json({ ok: true }, { headers: CORS_HEADERS });
}
```

`Allow-Origin: *` 与携带 Cookie 不能共存，浏览器会直接拒绝。生产环境不要用通配。

## Route Handler 与 Server Action 怎么选

| 场景 | 选择 |
| --- | --- |
| 页面里的表单提交、按钮操作 | Server Action |
| 要给移动端 / 第三方调用的 API | Route Handler |
| Webhook 接收 | Route Handler |
| 文件下载、流式接口 | Route Handler |
| 需要标准 REST 语义 | Route Handler |
| 只是「改完数据刷新页面」 | Server Action |

Server Actions 的细节在第 9 章，这里记住一句：**Action 是给页面用的，Route Handler 是给外部用的**。

## proxy.ts：请求前的薄拦截层

Next.js 16 把 `middleware.ts` 改名为 `proxy.ts`，导出的函数名也从 `middleware` 改成 `proxy`。改名的原因很实在：它做的是「网络边界的请求转发与拦截」，而不是应用内中间件。

```ts title="proxy.ts"
import { NextResponse, type NextRequest } from 'next/server';

export function proxy(request: NextRequest) {
  // 1. 认证拦截
  const session = request.cookies.get('session')?.value;
  if (!session && request.nextUrl.pathname.startsWith('/dashboard')) {
    const url = new URL('/login', request.url);
    url.searchParams.set('next', request.nextUrl.pathname);
    return NextResponse.redirect(url);
  }

  // 2. 重写（对外友好 URL 映射到内部路由）
  if (request.nextUrl.pathname.startsWith('/old-blog')) {
    return NextResponse.rewrite(
      new URL(request.nextUrl.pathname.replace('/old-blog', '/blog'), request.url),
    );
  }

  // 3. 加请求头
  const headers = new Headers(request.headers);
  headers.set('x-request-id', crypto.randomUUID());

  const response = NextResponse.next({ request: { headers } });
  response.headers.set('x-powered-by', 'my-app');
  return response;
}

export const config = {
  matcher: ['/dashboard/:path*', '/old-blog/:path*'],
};
```

```text title="配置项"
next.config.ts 的 cacheComponents：不影响 proxy
matcher 支持：
/           → 根路径
/about/:path*  → /about 及以下
/items/:id  → /items/1
/((?!api|_next).*)  → 排除内部路径
```

### proxy 的限制

| 限制 | 说明 |
| --- | --- |
| 运行环境 | 默认 Edge 运行时，不能用 Node 专有的模块 |
| 性能 | 每个匹配的请求都会执行，**不要在里面做慢查询或串行请求** |
| 能力 | 不能读请求体、不能做重活，适合鉴权跳转、A/B、重写、加头 |
| 时机 | 在页面渲染之前，不能拿到页面的渲染结果 |

::: warn 不要在 proxy 里查数据库
proxy 的设计目标是「轻量」。里面一旦发起网络请求，冷启动和每个请求的延迟都会叠加。要查库、要读 Redis 的鉴权判断，放到页面或 Route Handler 里（Layout、`getSession()`）。
:::

## 小结

- `route.ts` 导出 HTTP 方法，路径由文件位置决定；
- `params` 同样是 Promise，`searchParams` 从 `new URL(request.url)` 拿；
- Route Handler 默认动态，缓存要显式声明；
- 流式响应用 `ReadableStream`，SSE 就是 `text/event-stream`；
- Webhook 必须用原始 body 验签，并用 `timingSafeEqual` 比较；
- 给页面用的用 Server Action，给外部用的用 Route Handler；
- `proxy.ts` 是改名后的 middleware，只做轻量的跳转、重写、加头，不要查库。

下一章讲认证：会话、Cookie 保护与路由守卫。
