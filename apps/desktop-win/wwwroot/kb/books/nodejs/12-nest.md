## 约定比自由更难写

Express 给你自由：目录怎么分、依赖怎么传、错误怎么处理，全靠团队自己定。十个项目有十套结构，新人接手第一周都在找「这个函数从哪来的」。NestJS 走的是另一条路：用 Decorator（装饰器）、模块和依赖注入，把结构**规定**下来。它借鉴了 Angular 的组织方式，熟悉 Spring 的人会觉得很亲切。

代价是样板代码变多、启动变慢、装饰器与 TypeScript 元数据带来一堆配置项。收益是：边界清晰、可测试、多人协作时不需要争论目录结构。这一章按「一个真实服务的骨架」把 NestJS 11 的主要概念串一遍。

:::
note 版本与模块类型
基于 NestJS 11（要求 Node.js 20+，Node 24 LTS 上推荐）。Nest 项目默认用 TypeScript + CommonJS 编译，装饰器需要 `experimentalDecorators` 与 `emitDecoratorMetadata`（`nest new` 生成的 `tsconfig.json` 已经配好）。Nest 11 已经支持 SWC 与 ESM 构建，但默认仍以 CJS 为主，遇到 `.mjs` 相关报错时回头看这一条。
:::

## 项目结构

`nest new api` 生成的骨架很薄，真正的结构是随着业务长出来的。一个中等规模的服务的典型形态：

```text title="目录结构"
src/
  main.ts                # bootstrap：全局管道、前缀、监听端口
  app.module.ts          # 根模块，导入所有功能模块
  common/
    filters/http-exception.filter.ts
    interceptors/response.interceptor.ts
    guards/jwt-auth.guard.ts
  config/
    configuration.ts
    env.validation.ts
  users/
    users.module.ts
    users.controller.ts
    users.service.ts
    dto/create-user.dto.ts
  prisma/prisma.service.ts
test/
  app.e2e-spec.ts
```

一个功能模块自己包含 controller、service、DTO，`users.module.ts` 声明 `controllers` 与 `providers`，`app.module.ts` 只负责 `imports`。依赖只在模块内部可见，跨模块必须显式 `exports`，这条规则是 Nest 能长期维护的关键。

## 依赖注入

`@Injectable()` 标记的类可以放进容器，由容器负责实例化和注入。构造函数的参数类型被编译进元数据，容器据此找到对应的 provider。

```ts title="src/users/users.service.ts"
import { Injectable, NotFoundException } from '@nestjs/common';

export interface User {
  id: number;
  name: string;
  createdAt: Date;
}

@Injectable()
export class UsersService {
  private readonly users = new Map<number, User>();

  constructor(private readonly clock: ClockService) {} // 构造器注入

  findOne(id: number): User {
    const user = this.users.get(id);
    if (!user) throw new NotFoundException(`user ${id} not found`);
    return user;
  }

  create(name: string): User {
    const id = this.users.size + 1;
    const user = { id, name, createdAt: this.clock.now() };
    this.users.set(id, user);
    return user;
  }
}

@Injectable()
export class ClockService {
  now(): Date {
    return new Date();
  }
}
```

```ts title="src/users/users.module.ts"
import { Module } from '@nestjs/common';
import { UsersController } from './users.controller';
import { UsersService, ClockService } from './users.service';

@Module({
  controllers: [UsersController],
  providers: [
    UsersService,
    ClockService,
    // 自定义 provider 的三种形式
    { provide: 'API_KEY', useValue: process.env.API_KEY },
    {
      provide: 'DB_CONFIG',
      useFactory: async (): Promise<{ url: string }> => ({
        url: process.env.DATABASE_URL ?? '',
      }),
    },
    // useClass：按条件替换实现，常用于「测试替换真实现」
    { provide: ClockService, useClass: ClockService },
  ],
  exports: [UsersService], // 其他模块要在 imports 后才能注入
})
export class UsersModule {}
```

三种 provider 写法的区别：`useValue` 直接给一个对象（配置、mock）；`useClass` 给一个类，容器帮你实例化（策略模式、测试替换）；`useFactory` 给一个返回值的函数，可以 `async`、可以 `inject: [OtherService]` 依赖别的 provider。

循环依赖（A 依赖 B、B 依赖 A）在 Nest 里会抛 `Nest can't resolve dependencies`，解决办法是两边都用 `forwardRef(() => XxxModule)` 与 `@Inject(forwardRef(() => XxxService))`，但更该做的是重构——循环依赖几乎总是说明职责划分有问题。

## 控制器与参数

```ts title="src/users/users.controller.ts"
import {
  Body, Controller, Get, Param, ParseIntPipe, Post, Query, DefaultValuePipe,
} from '@nestjs/common';
import { UsersService } from './users.service';
import { CreateUserDto } from './dto/create-user.dto';

@Controller('users')
export class UsersController {
  constructor(private readonly users: UsersService) {}

  @Get()
  list(
    @Query('page', new DefaultValuePipe(1), ParseIntPipe) page: number,
    @Query('q') q?: string,
  ) {
    return { page, q: q ?? null };
  }

  @Get(':id')
  findOne(@Param('id', ParseIntPipe) id: number) {
    return this.users.findOne(id); // 找不到时 service 抛 NotFoundException
  }

  @Post()
  create(@Body() dto: CreateUserDto) {
    return this.users.create(dto.name);
  }
}
```

`@Param('id', ParseIntPipe)` 让参数在进入方法前就变成 `number`，非法值自动返回 400。`@Body()` 整个对象由 `ValidationPipe`（下一节）校验。其余常用装饰器：`@Headers()`、`@Ip()`、`@Req()`、`@Res()`（拿到底层 response 会失去自动序列化，慎用）。方法返回对象/数组会自动序列化成 JSON，返回 `undefined` 则是 204。

## 管道、守卫、拦截器、过滤器

这四个概念常被混在一起。用一句话区分：

| 概念 | 类比 | 执行时机 | 典型用途 |
| --- | --- | --- | --- |
| Pipe（管道） | 校验器 + 转换器 | 进入 handler 之前 | 校验 DTO、类型转换 |
| Guard（守卫） | 门卫 | 管道之前 | 鉴权、角色校验 |
| Interceptor（拦截器） | 环绕切面 | handler 前后 | 包装响应、计时、缓存 |
| Filter（异常过滤器） | 全局兜底 | 抛错之后 | 统一错误格式 |

**请求生命周期**：Middleware → Guards → Interceptors（前）→ Pipes → Handler → Interceptors（后）→ Filter（出错时）。

```ts title="src/users/dto/create-user.dto.ts"
import { IsInt, IsOptional, IsString, Length, Min } from 'class-validator';

export class CreateUserDto {
  @IsString()
  @Length(1, 50)
  name!: string;

  @IsInt()
  @Min(18)
  @IsOptional()
  age?: number;
}
```

```ts title="src/main.ts（全局启用 ValidationPipe）"
import { ValidationPipe } from '@nestjs/common';
import { NestFactory } from '@nestjs/core';
import { AppModule } from './app.module';

async function bootstrap() {
  const app = await NestFactory.create(AppModule);

  app.useGlobalPipes(new ValidationPipe({
    whitelist: true,               // 丢弃 DTO 里没声明的字段
    forbidNonWhitelisted: true,    // 出现多余字段直接 400
    transform: true,               // 转换成 DTO 实例，隐式类型转换
    transformOptions: { enableImplicitConversion: true },
  }));
  app.setGlobalPrefix('api');
  app.enableShutdownHooks();       // 让 OnModuleDestroy 生效
  await app.listen(Number(process.env.PORT) || 3000);
}

bootstrap();
```

```ts title="src/common/guards/jwt-auth.guard.ts"
import {
  CanActivate, ExecutionContext, Injectable, UnauthorizedException,
} from '@nestjs/common';
import { JwtService } from '@nestjs/jwt';
import type { Request } from 'express';

@Injectable()
export class JwtAuthGuard implements CanActivate {
  constructor(private readonly jwt: JwtService) {}

  async canActivate(ctx: ExecutionContext): Promise<boolean> {
    const req = ctx.switchToHttp().getRequest<Request>();
    const [type, token] = (req.headers.authorization ?? '').split(' ');
    if (type !== 'Bearer' || !token) {
      throw new UnauthorizedException('missing bearer token');
    }
    try {
      // 给 Request 做 declare global 类型扩展后，这里可以写 req.user
    (req as Request & { user?: unknown }).user = await this.jwt.verifyAsync(token);
    } catch {
      throw new UnauthorizedException('invalid token');
    }
    return true;
  }
}

// 用法：@UseGuards(JwtAuthGuard) 挂在控制器或单个方法上
```

```ts title="src/common/interceptors/response.interceptor.ts"
import {
  CallHandler, ExecutionContext, Injectable, NestInterceptor,
} from '@nestjs/common';
import { Observable, map } from 'rxjs';

@Injectable()
export class ResponseInterceptor implements NestInterceptor {
  intercept(ctx: ExecutionContext, next: CallHandler): Observable<unknown> {
    const started = Date.now();
    return next.handle().pipe(
      map((data) => ({
        data,
        meta: {
          path: ctx.switchToHttp().getRequest().url,
          ms: Date.now() - started,
        },
      })),
    );
  }
}
```

```ts title="src/common/filters/http-exception.filter.ts"
import {
  ArgumentsHost, Catch, ExceptionFilter, HttpException, HttpStatus,
} from '@nestjs/common';
import type { Response } from 'express';

@Catch() // 不传参数表示捕获所有异常
export class AllExceptionsFilter implements ExceptionFilter {
  catch(err: unknown, host: ArgumentsHost) {
    const res = host.switchToHttp().getResponse<Response>();
    const status = err instanceof HttpException
      ? err.getStatus()
      : HttpStatus.INTERNAL_SERVER_ERROR;
    const message = err instanceof HttpException
      ? err.getResponse()
      : 'internal server error';
    if (status >= 500) console.error(err); // 5xx 记录完整堆栈
    res.status(status).json({ error: { status, message } });
  }
}
```

三个全局注册方式二选一：`app.useGlobalFilters(new AllExceptionsFilter())` 不需要 DI；想在过滤器里注入 `Logger`、`MetricsService`，就用模块里的 `providers: [{ provide: APP_FILTER, useClass: AllExceptionsFilter }]`。管道、守卫、拦截器同理有 `APP_PIPE`、`APP_GUARD`、`APP_INTERCEPTOR`。

这套组合的效果：任何 DTO 字段错误自动 400，未带 token 自动 401，业务异常统一结构，成功响应统一包装，代码里几乎看不到 try/catch。

::: tip 中间件与拦截器的区别
中间件跑在 Nest 的路由之前，只知道原始的 `req`/`res`，拿不到「即将执行哪个 handler」，也不能在 `next()` 之后改写结果（除非自己监听响应）。拦截器绑定在具体 handler 上，能用 `ExecutionContext` 拿到 handler 与 metadata（`Reflector.getAllAndOverride`），还能用 RxJS 操作符改写返回值。日志、计时、响应包装用拦截器；读 body、加公共 header、静态文件用中间件。
:::

## 配置与环境

`@nestjs/config` 把 `.env` 和环境变量统一成 `ConfigService`，并在启动时做校验，避免「生产环境才因为少一个变量崩掉」。

```bash title="bash"
npm i @nestjs/config zod
node --env-file=.env dist/main.js   # Node 24 也可以不装 dotenv
```

```ini title=".env"
PORT=3000
DATABASE_URL=postgres://user:pass@localhost:5432/app
JWT_SECRET=change-me-in-prod
NODE_ENV=development
```

```ts title="src/config/env.validation.ts"
import { z } from 'zod';

const schema = z.object({
  NODE_ENV: z.enum(['development', 'test', 'production']).default('development'),
  PORT: z.coerce.number().int().positive().default(3000),
  DATABASE_URL: z.string().url(),
  JWT_SECRET: z.string().min(32),
});

export function validateEnv(raw: Record<string, unknown>) {
  const parsed = schema.safeParse(raw);
  if (!parsed.success) {
    throw new Error(`环境变量不合法: ${JSON.stringify(parsed.error.flatten())}`);
  }
  return parsed.data;
}
```

```ts title="src/app.module.ts"
import { Module } from '@nestjs/common';
import { ConfigModule } from '@nestjs/config';
import { UsersModule } from './users/users.module';
import { validateEnv } from './config/env.validation';

@Module({
  imports: [
    ConfigModule.forRoot({ isGlobal: true, validate: validateEnv, cache: true }),
    UsersModule,
  ],
})
export class AppModule {}
```

注入后 `config.getOrThrow('DATABASE_URL')` 返回类型安全的字符串，`isGlobal: true` 让所有模块不用逐个 import。Nest 11 的 `ConfigModule` 支持 `validate` 直接返回解析后的对象，校验通过的键还能覆盖原值（比如把 `PORT` 转成 number）。

## 数据库接入

- **TypeORM**：`TypeOrmModule.forRootAsync({ inject: [ConfigService], useFactory: ... })` 把连接配置交给 ConfigService，实体用 `forFeature([User])` 注入 `Repository<User>`。
- **Prisma**：手写一个 `PrismaService extends PrismaClient implements OnModuleInit, OnApplicationShutdown`，在 `onModuleInit` 里 `$connect()`，两者都要在模块里 `providers` + `exports`。Nest 也有社区的 `nestjs-prisma` 封装，但一个几十行的 service 往往更透明。

两句话的取舍：TypeORM 与 Nest 集成最深（Repository 注入、事务装饰器），但 API 变动多、类型推导弱；Prisma 的 schema 与迁移体验最好、类型最准，代价是多一层代码生成。

## 生命周期钩子

```ts title="src/prisma/prisma.service.ts"
import { Injectable, OnApplicationShutdown, OnModuleInit } from '@nestjs/common';
import { PrismaClient } from '@prisma/client';

@Injectable()
export class PrismaService extends PrismaClient
  implements OnModuleInit, OnApplicationShutdown {
  async onModuleInit(): Promise<void> {
    await this.$connect();
  }

  async onApplicationShutdown(signal?: string): Promise<void> {
    console.log('shutting down', signal);
    await this.$disconnect();
  }
}
```

常用钩子：`onModuleInit`（依赖注入完成、模块装好后跑，适合建连接、预热缓存）、`onApplicationBootstrap`（所有模块都 init 完）、`onModuleDestroy` / `onApplicationShutdown` / `beforeApplicationShutdown`（关闭顺序相关）。**关闭类钩子只有在 `app.enableShutdownHooks()` 或调用 `app.close()` 时才会触发**，否则收到 SIGTERM 进程直接结束，连接池不会优雅关闭。

## 测试

Nest 的 DI 让单元测试很容易：可以用 `Test.createTestingModule` 把真实依赖换成 mock。

```ts title="src/users/users.service.spec.ts"
import { Test } from '@nestjs/testing';
import { UsersService, ClockService } from './users.service';

describe('UsersService', () => {
  let service: UsersService;
  let clock: ClockService;

  beforeEach(async () => {
    const moduleRef = await Test.createTestingModule({
      providers: [
        UsersService,
        { provide: ClockService, useValue: { now: () => new Date('2026-01-01') } },
      ],
    }).compile();

    service = moduleRef.get(UsersService);
    clock = moduleRef.get(ClockService);
  });

  it('creates user with injected clock', () => {
    const user = service.create('ada');
    expect(user.name).toBe('ada');
    expect(clock.now()).toEqual(new Date('2026-01-01'));
  });

  it('throws NotFoundException for unknown id', () => {
    expect(() => service.findOne(99)).toThrow('user 99 not found');
  });
});
```

```ts title="test/users.e2e-spec.ts"
import { INestApplication, ValidationPipe } from '@nestjs/common';
import { Test } from '@nestjs/testing';
import request from 'supertest';
import { AppModule } from '../src/app.module';

describe('Users (e2e)', () => {
  let app: INestApplication;

  beforeAll(async () => {
    const moduleRef = await Test.createTestingModule({ imports: [AppModule] })
      .compile();
    app = moduleRef.createNestApplication();
    app.useGlobalPipes(new ValidationPipe({ whitelist: true }));
    await app.init();
  });

  afterAll(async () => {
    await app.close(); // 触发 OnApplicationShutdown，释放连接池
  });

  it('创建用户', () => {
    return request(app.getHttpServer())
      .post('/users')
      .send({ name: 'ada', age: 30 })
      .expect(201)
      .expect((res) => expect(res.body.name).toBe('ada'));
  });

  it('非法参数返回 400', () => {
    return request(app.getHttpServer())
      .post('/users')
      .send({ name: '' })
      .expect(400);
  });
});
```

单测与 e2e 的分工：service 层用 `Test.createTestingModule` 做单元测试，不起 HTTP 服务器；e2e 用 `createNestApplication` + `supertest` 跑完整管道，验证的是序列化、管道、过滤器这些「装配正确性」。e2e 要连真实数据库时，用 Testcontainers 或独立测试库，别在测试里 mock 掉 SQL。

## 小结

- NestJS 用模块、装饰器、依赖注入把结构固定下来，团队越大收益越明显，小项目可能觉得啰嗦。
- 依赖只在模块内可见，跨模块要 `exports`；循环依赖用 `forwardRef` 兜底，但优先重构。
- 四种请求处理组件：Guard 鉴权 → Pipe 校验 → Interceptor 环绕 → Filter 兜底，顺序固定。
- `ValidationPipe` + `class-validator` 是 Nest 的默认校验方案；全局开启 `whitelist` 才能挡住多余字段。
- 成功后统一包装用拦截器，错误统一结构用 `@Catch()` 过滤器，两者都建议用 `APP_*` token 注册以便注入依赖。
- 配置交给 `@nestjs/config`，并在启动时就做环境校验，`env.validation.ts` 比运行时报错便宜得多。
- `OnModuleInit` 建连接、`onApplicationShutdown` 释放连接，前提是 `app.enableShutdownHooks()`。
- 测试分两层：`Test.createTestingModule` 测单元，`supertest` 测装配，e2e 记得 `app.close()`。
