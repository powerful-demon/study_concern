连接池、事务、参数化查询、ORM 选型，这四件事决定了数据层的下限。Node.js 本身不提供数据库访问，靠的是驱动和 ORM，理解它们背后的连接模型，比背 API 重要。

## 连接模型：为什么必须有连接池

HTTP 请求可以随时建立，数据库连接不行：每次建连都要握手、鉴权、分配服务端内存，MySQL 一次建连几十毫秒，PostgreSQL 更高。所以驱动都内置了连接池。

```text title="连接池的内存模型"
Node 进程
  ├── 连接 1 ──▶ 数据库
  ├── 连接 2 ──▶ 数据库
  ├── 连接 3 ──▶ 数据库
  └── ...（上限由 pool 配置决定）
```

关键约束：**一个进程最多开 pool 个连接**。如果开了 4 个容器副本、每个 pool 20，数据库就看到 80 个连接。MySQL 默认 `max_connections` 只有 151，PostgreSQL 默认 100，很容易被打满。

| 计算 | 公式 |
| --- | --- |
| 数据库总连接 | 副本数 × 每进程 pool 上限 |
| 单进程可并发查询 | ≤ pool 上限（超出的排队） |
| 安全上限 | 总连接 ≤ 数据库 max_connections × 0.7 |

::: warn 池子配太大不是好事
pool 配成 100，看着「能并发」，实际每个连接在数据库端都有内存开销，查询一多上下文切换反而更慢。经验值：单进程 10–20，靠多副本扩容。
:::

## mysql2：异步 MySQL 驱动

`mysql2` 是 `mysql` 包的现代替代，原生支持 Promise 和预编译语句。

```bash title="安装"
npm install mysql2
```

```js title="db/mysql.mjs"
import mysql from 'mysql2/promise';

export const pool = mysql.createPool({
  host: process.env.DB_HOST ?? '127.0.0.1',
  port: Number(process.env.DB_PORT ?? 3306),
  user: process.env.DB_USER,
  password: process.env.DB_PASSWORD,
  database: process.env.DB_NAME,
  connectionLimit: 10,
  waitForConnections: true,
  queueLimit: 0,
  timezone: 'Z',
  enableKeepAlive: true,
});

export async function ping() {
  const [rows] = await pool.query('SELECT 1 AS ok');
  return rows[0].ok === 1;
}
```

**参数化查询**是硬性要求，拼接 SQL 就是注入漏洞：

```js title="正确与错误"
// ✗ 字符串拼接：SQL 注入
await pool.query(`SELECT * FROM users WHERE email = '${email}'`);

// ✓ 占位符：值永远不当 SQL 解析
const [users] = await pool.query(
  'SELECT id, email FROM users WHERE email = ? AND status = ?',
  [email, 'active'],
);
```

`execute()` 会走预编译语句（服务端），`query()` 是普通查询。参数较少、执行频繁的 SQL 用 `execute` 性能更好。

## 事务：必须手动管理

一次业务操作涉及多张表时，要么全成功，要么全回滚。用专门的连接：

```js title="services/transfer.mjs"
export async function transfer(fromId, toId, amount) {
  const conn = await pool.getConnection();
  try {
    await conn.beginTransaction();

    const [rows] = await conn.query(
      'SELECT balance FROM accounts WHERE id = ? FOR UPDATE',
      [fromId],
    );
    if (!rows.length || rows[0].balance < amount) {
      throw new Error('余额不足');
    }

    await conn.query(
      'UPDATE accounts SET balance = balance - ? WHERE id = ?',
      [amount, fromId],
    );
    await conn.query(
      'UPDATE accounts SET balance = balance + ? WHERE id = ?',
      [amount, toId],
    );
    await conn.query(
      'INSERT INTO transfers (from_id, to_id, amount) VALUES (?, ?, ?)',
      [fromId, toId, amount],
    );

    await conn.commit();
  } catch (err) {
    await conn.rollback();
    throw err;
  } finally {
    conn.release();          // 漏掉这行，连接池几轮后就耗尽
  }
}
```

三个要点：

1. `getConnection` 拿到的连接**用完必须 `release`**，否则池子会永久少一个；
2. 事务内所有语句都走同一个连接（`conn.query`），不能混用 `pool.query`；
3. 行级锁用 `FOR UPDATE`，同一秒的并发转账才会按顺序处理。

## PostgreSQL：pg 驱动

```js title="db/pg.mjs"
import pg from 'pg';

export const pool = new pg.Pool({
  connectionString: process.env.DATABASE_URL,
  max: 10,
  idleTimeoutMillis: 30_000,
  connectionTimeoutMillis: 5_000,
});

export async function query(text, params) {
  const res = await pool.query(text, params);
  return res.rows;
}
```

PostgreSQL 的占位符是 `$1, $2`，不是 `?`：

```js title="Postgres 参数化"
await query('SELECT id FROM users WHERE email = $1', [email]);
```

## ORM 怎么选

| 方案 | 类型 | 学习成本 | 适合 | 主要缺点 |
| --- | --- | --- | --- | --- |
| 原生驱动（mysql2/pg） | SQL 字符串 | 低 | 小服务、复杂 SQL 多 | 手写映射，易注入 |
| Prisma | Schema 优先 | 中 | 新项目、需要类型安全 | 生成 client，冷启动较慢 |
| TypeORM | 装饰器实体 | 中高 | NestJS 项目 | 行为不直观，坑较多 |
| Drizzle | TS 优先的查询构造器 | 中 | 想要 SQL 感 + 类型安全 | 生态较新 |
| Knex | 查询构造器 | 中 | 过渡方案、复杂 SQL | 不带类型推断 |

### Prisma 最小示例

```bash title="安装与初始化"
npm install -D prisma
npm install @prisma/client
npx prisma init --datasource-provider postgresql
```

```prisma title="prisma/schema.prisma"
generator client {
  provider = "prisma-client-js"
}

datasource db {
  provider = "postgresql"
  url      = env("DATABASE_URL")
}

model User {
  id        Int      @id @default(autoincrement())
  email     String   @unique
  name      String
  createdAt DateTime @default(now())
  orders    Order[]
}

model Order {
  id      Int    @id @default(autoincrement())
  userId  Int
  amount  Int
  user    User   @relation(fields: [userId], references: [id])
}
```

```js title="使用 Prisma"
import { PrismaClient } from '@prisma/client';

export const prisma = new PrismaClient();

// 关联查询用 include，避免 N+1
const users = await prisma.user.findMany({
  where: { email: { contains: '@example.com' } },
  include: { orders: { take: 5, orderBy: { id: 'desc' } } },
  take: 20,
});

// 事务
await prisma.$transaction([
  prisma.order.create({ data: { userId: 1, amount: 100 } }),
  prisma.user.update({ where: { id: 1 }, data: { name: 'Ada' } }),
]);
```

Prisma 的优势是 schema 即文档，`npx prisma migrate dev` 直接生成迁移；缺点是每个查询都是一次网络往返，关联查询写不好会产生 N+1。

```sql title="migrations/20261201_init/migration.sql（示意）"
CREATE TABLE "User" (
  "id" SERIAL PRIMARY KEY,
  "email" TEXT NOT NULL UNIQUE,
  "name" TEXT NOT NULL,
  "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP
);
```

::: tip ORM 也不是免死金牌
ORM 依然会 N+1、依然会全表扫描、依然会锁表。学会用 `EXPLAIN` 看执行计划，比换十个 ORM 都有用。
:::

## 分页：offset 与 cursor

| 方式 | SQL | 优点 | 缺点 |
| --- | --- | --- | --- |
| offset 分页 | `LIMIT 20 OFFSET 4000` | 能跳页 | 深页越翻越慢 |
| cursor 分页 | `WHERE id > 100 LIMIT 20` | 深页也快 | 不能跳页 |

后台管理、导出这种能跳页的场景用 offset；信息流、消息、时间线用 cursor。两种都统一写成一个函数，别每个接口各写一套。

## 连接池的常见事故

**连接泄漏。** 拿了连接不还，几天后池子耗尽，服务卡死。排查方法：打印 `pool.getConnection` 和 `release` 的次数，看是否成对。

**长事务。** 事务里调用了外部 HTTP 接口或 `await sleep`，连接一直占着。事务里只做数据库操作。

**慢查询占满池。** 一条没索引的 `SELECT` 跑 30 秒，10 个连接全被占住，后面的请求全部超时。给查询设置超时，给数据库加索引。

**混合框架。** 同一进程里 Prisma 和 mysql2 各开一个池，连接数翻倍。统一用一种。

## 健康检查要查数据库

`/healthz` 只返回 `ok` 是不够的，数据库断了它还是返回 200。至少要 `SELECT 1`：

```js title="routes/health.mjs"
import { pool } from '../db/mysql.mjs';

export async function healthz(req, res) {
  try {
    const conn = await pool.getConnection();
    try {
      await conn.query('SELECT 1');
    } finally {
      conn.release();
    }
    res.json({ ok: true, db: 'up' });
  } catch (err) {
    res.status(503).json({ ok: false, db: 'down', error: err.code });
  }
}
```

## 小结

- 每个进程一个连接池，总数 = 副本数 × 池上限，别超过数据库上限的 70%；
- 一律参数化查询，`?`（MySQL）或 `$1`（Postgres）；
- 事务用 `getConnection` + `beginTransaction` + `try/catch/finally` + `release`；
- ORM 选型看团队：新项目 Prisma、NestJS 项目 TypeORM、要 SQL 感用 Drizzle；
- 关联查询注意 N+1，该 `include` 就 `include`；
- 深分页用 cursor，别用大 offset；
- 健康检查要真正查一次数据库。

下一章讲 TypeScript，把整个项目的类型安全补上。
