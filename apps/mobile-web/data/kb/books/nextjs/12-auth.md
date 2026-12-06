「加个登录」在 Next.js 里比在纯 React 里复杂一点，因为你要决定：**会话存在哪、在哪些地方校验、如何避免每次渲染都查一次库**。这一章给两条可选路线，以及它们各自的边界。

先明确一条原则：

::: danger 认证校验必须在服务端
任何「只在客户端判断是否登录」的写法都是装饰。用户可以直接改 `localStorage`、调接口。真正的权限校验必须在 Server Component、Server Action 或 Route Handler 里做。
:::

## 路线选择

| 路线 | 适合 | 优点 | 代价 |
| --- | --- | --- | --- |
| Auth.js | 需要多种登录方式（OAuth、邮箱、企业 SSO） | 生态成熟，接入快 | 配置较多，调试链路长 |
| 自建会话 | 只有账号密码、或已有用户系统 | 完全可控，逻辑简单 | 密码哈希、限流、CSRF 都要自己考虑 |
| 托管服务（Clerk 等） | 小团队想尽快上线 | 免运维、组件齐全 | 成本、数据在外 |

下面重点讲第二条，因为理解了自建会话，用任何库都不会懵。

## 自建会话：Cookie + 签名

核心思路：登录成功后，服务端签发一个**只有服务端能验证的 Cookie**，里面放会话 ID（或加密后的会话数据）。之后每个请求带着它，服务端解出来就知道是谁。

```ts title="lib/session.ts"
import { cookies } from 'next/headers';
import { SignJWT, jwtVerify } from 'jose';

const secret = new TextEncoder().encode(process.env.SESSION_SECRET);
const COOKIE = 'session';

export type SessionPayload = { userId: string; role: string };

export async function createSession(payload: SessionPayload) {
  const token = await new SignJWT(payload)
    .setProtectedHeader({ alg: 'HS256' })
    .setIssuedAt()
    .setExpirationTime('7d')
    .sign(secret);

  const store = await cookies();
  store.set(COOKIE, token, {
    httpOnly: true,        // JS 读不到
    secure: process.env.NODE_ENV === 'production',
    sameSite: 'lax',       // 防 CSRF
    path: '/',
    maxAge: 60 * 60 * 24 * 7,
  });
}

export async function getSession(): Promise<SessionPayload | null> {
  const token = (await cookies()).get(COOKIE)?.value;
  if (!token) return null;

  try {
    const { payload } = await jwtVerify(token, secret);
    return { userId: String(payload.userId), role: String(payload.role) };
  } catch {
    return null;
  }
}

export async function destroySession() {
  (await cookies()).delete(COOKIE);
}
```

用 `jose` 而不是 `jsonwebtoken`，因为前者在 Edge 运行时也能用。

### 登录用 Server Action

```ts title="app/(auth)/login/actions.ts"
'use server';

import { redirect } from 'next/navigation';
import bcrypt from 'bcryptjs';
import { z } from 'zod';
import { db } from '@/lib/db';
import { createSession } from '@/lib/session';

const schema = z.object({
  email: z.string().email(),
  password: z.string().min(8),
});

export async function login(prev: { error?: string }, formData: FormData) {
  const parsed = schema.safeParse({
    email: formData.get('email'),
    password: formData.get('password'),
  });

  if (!parsed.success) return { error: '邮箱或密码格式不正确' };

  const user = await db.user.findUnique({ where: { email: parsed.data.email } });

  // 用户不存在与密码错误返回同一个提示，避免账号枚举
  if (!user || !(await bcrypt.compare(parsed.data.password, user.hash))) {
    return { error: '邮箱或密码错误' };
  }

  await createSession({ userId: user.id, role: user.role });
  redirect('/dashboard');
}
```

```tsx title="app/(auth)/login/page.tsx"
'use client';

import { useActionState } from 'react';
import { login } from './actions';

export default function LoginPage() {
  const [state, formAction, pending] = useActionState(login, {});

  return (
    <form action={formAction}>
      <input name="email" type="email" required />
      <input name="password" type="password" required />
      {state.error && <p role="alert">{state.error}</p>}
      <button disabled={pending}>{pending ? '登录中…' : '登录'}</button>
    </form>
  );
}
```

### 在服务端保护页面

```tsx title="app/dashboard/layout.tsx"
import { redirect } from 'next/navigation';
import { getSession } from '@/lib/session';

export default async function DashboardLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  const session = await getSession();
  if (!session) redirect('/login');

  return <>{children}</>;
}
```

放在布局里，整组页面都受保护。注意：布局在导航时不会重新执行，所以**页面里涉及敏感数据仍然要再校验一次**（比如校验资源归属）。

## proxy 做第一道跳转

```ts title="proxy.ts"
import { NextResponse, type NextRequest } from 'next/server';

export function proxy(request: NextRequest) {
  const hasSession = request.cookies.has('session');
  const isProtected = request.nextUrl.pathname.startsWith('/dashboard');

  if (isProtected && !hasSession) {
    const url = new URL('/login', request.url);
    url.searchParams.set('next', request.nextUrl.pathname);
    return NextResponse.redirect(url);
  }
  return NextResponse.next();
}

export const config = {
  matcher: ['/dashboard/:path*'],
};
```

proxy 里只检查「Cookie 存不存在」，不验签（验签要读密钥、慢一点）。**它只负责「没登录就别进这个页面」，真正的身份以服务端 `getSession()` 为准。**

::: warn proxy 不是权限系统
proxy 可以在用户没 Cookie 时跳走，但攻击者可以伪造一个名为 `session` 的任意字符串。所以涉及数据的页面、Server Action、Route Handler 都必须自己校验身份与归属。
:::

## 越权校验

在 Next.js 里最常见的越权是「按 ID 取资源」：

```tsx title="错误：只按 id 查"
const order = await db.order.findUnique({ where: { id } });
```

```tsx title="正确：把归属写进查询条件"
const session = await getSession();
if (!session) redirect('/login');

const order = await db.order.findFirst({
  where: { id, userId: session.userId },
});

if (!order) notFound();   // 越权也返回 404，不暴露资源是否存在
```

Server Action 同样适用：Action 就是公开的 HTTP 端点，任何人可以带任意参数调用，**里面必须重新校验登录态和归属**。

## 使用 Auth.js

Auth.js（原 NextAuth）适合需要 OAuth 的场景。核心文件是 `auth.ts`：

```ts title="auth.ts"
import NextAuth from 'next-auth';
import GitHub from 'next-auth/providers/github';
import { db } from '@/lib/db';

export const { handlers, auth, signIn, signOut } = NextAuth({
  providers: [GitHub],
  session: { strategy: 'jwt' },
  callbacks: {
    async signIn({ user }) {
      const existing = await db.user.findUnique({
        where: { email: user.email ?? '' },
      });
      return Boolean(existing);
    },
    async session({ session, token }) {
      session.user.id = token.sub ?? '';
      return session;
    },
  },
});
```

```ts title="app/api/auth/[...nextauth]/route.ts"
import { handlers } from '@/auth';

export const { GET, POST } = handlers;
```

```tsx title="服务端读取会话"
import { auth } from '@/auth';
import { redirect } from 'next/navigation';

export default async function ProfilePage() {
  const session = await auth();
  if (!session) redirect('/login');

  return <p>{session.user?.name}</p>;
}
```

Auth.js 的 `auth()` 可以直接在 Server Component 里调用，这是它和 App Router 配合最顺的地方。

## 几个安全问题

| 问题 | 防护 |
| --- | --- |
| Token 存在 `localStorage` | 改用 `httpOnly` Cookie，JS 读不到 |
| 会话永不过期 | 设置 `maxAge`，重要操作二次验证 |
| 账号枚举 | 用户不存在与密码错误返回同一提示 |
| CSRF | `sameSite: 'lax'` + 对写操作校验来源 |
| 越权 | 所有查询带 `userId` 条件 |
| 暴力破解 | 登录接口限流、失败次数锁定 |
| 明文密码 | 用 bcrypt / argon2 哈希 |
| 日志泄露 | 不打印密码与 Cookie |

```ts title="登录限流（简单示例）"
const attempts = new Map<string, { count: number; at: number }>();

export function allowLogin(ip: string) {
  const now = Date.now();
  const rec = attempts.get(ip) ?? { count: 0, at: now };

  if (now - rec.at > 60_000) {
    rec.count = 0;
    rec.at = now;
  }

  rec.count += 1;
  attempts.set(ip, rec);
  return rec.count <= 10;   // 每分钟最多 10 次
}
```

多实例部署时，进程内的限流计数不共享，要换成 Redis。

## 小结

- 认证校验必须在服务端，客户端判断只影响体验；
- 自建会话用签名 JWT + `httpOnly` Cookie，`jose` 在 Edge 也能用；
- 登录用 Server Action，失败返回统一提示，避免账号枚举；
- 布局里做登录拦截，页面和 Action 里再做归属校验；
- proxy 负责「没登录跳走」，但不能替代身份校验；
- 越权时返回 404，不返回 403；
- Auth.js 适合 OAuth 场景，`auth()` 可在服务端组件直接调用。

下一章讲数据库：连接、ORM、迁移与 Edge 的限制。
