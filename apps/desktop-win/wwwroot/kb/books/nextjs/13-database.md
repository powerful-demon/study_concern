Next.js 让「在组件里直接查数据库」变成了正常写法，但数据库连接、开发热更新、Edge 运行时、生产多实例这几件事，处理不好就会出现经典问题：连接数爆炸、构建失败、线上偶尔超时。

## 原则：只在服务端访问数据库

数据库客户端只能在以下位置使用：Server Component、Server Action、Route Handler、`proxy`（不推荐）。

```tsx title="服务端组件里直接查库"
import { db } from '@/lib/db';

export default async function ProductsPage() {
  const products = await db.product.findMany({ take: 20 });
  return <ProductList products={products} />;
}
```

如果在 `'use client'` 文件里 import 了 `db`，构建会报错或把凭据打进浏览器包。让 `db` 文件本身只导出服务端可用的东西，是最省事的防线。

## ORM 选型

| 方案 | 类型安全 | 学习成本 | 适合 | 注意 |
| --- | --- | --- | --- | --- |
| Prisma | 强，schema 生成 client | 中 | 大多数项目 | 冷启动较重，Edge 需走 Accelerate |
| Drizzle | 强，TS 即 schema | 中 | 想要 SQL 感、体积小 | 生态较新 |
| Kysely | 强，查询构造器 | 中 | 复杂 SQL + 类型 | 需自己写迁移 |
| 原生驱动（pg / mysql2） | 弱 | 低 | 小服务、性能敏感 | 手写映射与参数化 |

### Prisma 最小配置

```prisma title="prisma/schema.prisma"
generator client {
  provider = "prisma-client-js"
}

datasource db {
  provider = "postgresql"
  url      = env("DATABASE_URL")
}

model Product {
  id        String   @id @default(cuid())
  name      String
  price     Int
  createdAt DateTime @default(now())
}
```

```bash title="初始化与迁移"
npx prisma init
npx prisma migrate dev --name init   # 开发：生成迁移并执行
npx prisma migrate deploy            # 生产：只执行已有迁移
npx prisma generate                  # 生成 client（通常由 build 脚本触发）
```

### 单例连接：开发热更新必须处理

开发模式下每次热更新都会重新执行模块，如果每次都 `new PrismaClient()`，连接会瞬间爆掉。必须用全局单例：

```ts title="lib/db.ts"
import { PrismaClient } from '@prisma/client';

const globalForPrisma = globalThis as unknown as {
  prisma: PrismaClient | undefined;
};

export const db =
  globalForPrisma.prisma ??
  new PrismaClient({
    log: process.env.NODE_ENV === 'development' ? ['warn', 'error'] : ['error'],
  });

if (process.env.NODE_ENV !== 'production') {
  globalForPrisma.prisma = db;
}
```

::: danger 这是 Next.js + Prisma 最经典的坑
不加单例，开发半小时后数据库报 `too many connections`，重启 dev server 才好。生产多实例时同理：每个实例一个连接池，总数要算在数据库上限内。
:::

### Drizzle 的写法

```ts title="lib/schema.ts"
import { pgTable, serial, text, integer, timestamp } from 'drizzle-orm/pg-core';

export const products = pgTable('products', {
  id: serial('id').primaryKey(),
  name: text('name').notNull(),
  price: integer('price').notNull(),
  createdAt: timestamp('created_at').defaultNow().notNull(),
});
```

```ts title="lib/db.ts"
import { drizzle } from 'drizzle-orm/node-postgres';
import { Pool } from 'pg';
import * as schema from './schema';

const globalForDb = globalThis as unknown as { pool?: Pool };

const pool =
  globalForDb.pool ??
  new Pool({ connectionString: process.env.DATABASE_URL });
if (process.env.NODE_ENV !== 'production') globalForDb.pool = pool;

export const db = drizzle(pool, { schema });
```

## 连接池怎么配

Next.js 在生产里通常是多实例部署，连接数必须整体计算：

```text title="连接数计算"
数据库总连接 ≤ max_connections × 0.7
每个实例的 pool 大小 ≈ (数据库上限 × 0.7) / 实例数
```

| 部署形态 | 建议 |
| --- | --- |
| 单实例 Node 服务 | pool 10–20 |
| Vercel 等 Serverless | 用连接池代理（PgBouncer、Prisma Accelerate、Neon 连接池） |
| Docker 多副本 | 每实例 pool 5–10，靠副本扩容 |

Serverless 环境最大的问题是「函数实例数不可控」：一次流量高峰可能瞬间起几百个实例，每个都要连数据库，必然打满。所以 Serverless 一律走连接池代理。

```ini title=".env（带池代理的 URL）"
DATABASE_URL="postgres://user:pass@pooler.example.com:6543/app?pgbouncer=true"
```

## 查询优化：N+1 与预加载

```ts title="N+1（对每个订单查一次用户）"
const orders = await db.order.findMany();

for (const order of orders) {
  order.user = await db.user.findUnique({ where: { id: order.userId } });
}
```

```ts title="改成关联查询"
const orders = await db.order.findMany({
  take: 20,
  include: { user: true },   // Prisma 会用额外查询批量取
});
```

注意 `include` 嵌套两层以上会产生笛卡尔积，要配合 `select` 只取需要的字段。

## 事务

```ts title="Prisma 事务"
await db.$transaction(async (tx) => {
  const order = await tx.order.create({
    data: { userId, total, status: 'pending' },
  });

  await tx.inventory.update({
    where: { productId },
    data: { stock: { decrement: quantity } },
  });

  return order;
});
```

事务里只做数据库操作，不要调外部接口，也不要 `await sleep`，否则连接一直被占着。

## Edge 运行时的限制

| 限制 | 影响 |
| --- | --- |
| 不能用 TCP 直连数据库 | Prisma 需要 Accelerate / Driver Adapter，Drizzle 需要 HTTP 驱动 |
| 不能用 `fs`、原生模块 | 文件读写、图像处理都不能做 |
| 冷启动与执行时长 | 长查询容易超时 |

所以：**默认用 Node.js 运行时查库**，Edge 只用于鉴权跳转、A/B 这类轻逻辑。

## 构建时访问数据库

一个容易踩的坑：构建时 Next.js 可能预渲染部分页面，这些页面里如果直接查库，**构建机必须有数据库连接**。

```tsx title="需要动态渲染时"
export const dynamic = 'force-dynamic';

export default async function AdminPage() {
  const rows = await db.report.findMany();
  return <ReportTable rows={rows} />;
}
```

如果构建环境连不上库（比如 CI 不连生产库），要么让页面动态渲染，要么把数据读取挪到一个缓存函数里（第 7 章），要么把库放在构建时可达的地址。

## 小结

- 数据库客户端只能出现在服务端（Server Component、Action、Route Handler）；
- Prisma 开发热更新必须用全局单例，生产按实例数算连接池；
- Serverless 必须走连接池代理，否则实例数会打爆数据库；
- `include` 批量关联优于 N+1，复杂嵌套配合 `select`；
- 事务里不做外部调用；
- Edge 运行时不能直连数据库，查库默认用 Node 运行时；
- 构建可能触发数据读取，CI 要能连上库或改动态渲染。

下一章讲国际化与 SEO。
