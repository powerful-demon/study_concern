写了几万行 JavaScript 会得出一个共识：真正难的不是语法，而是「这个值到底可能是什么」。类型系统把这件事从运行时提前到了编辑器和 CI。这一章讲 TypeScript 的主干，以及怎么用得值。

## 类型从哪来

```ts title="推断与注解"
// 推断：绝大多数情况不需要手写类型
const count = 3;                 // 3（字面量类型）
let total = 0;                   // number
const names = ["a", "b"];        // string[]

// 注解：函数参数、返回值、复杂对象
function add(a: number, b: number): number {
  return a + b;
}

// 返回值通常让它推断，写注解的场景是「想固定对外契约」
function pick<T>(list: T[]): T | undefined {
  return list[0];
}
```

::: tip 什么时候该写类型注解
三条规则：**函数参数必写**；**公共 API 的返回值建议写**（固定契约，防止实现变化破坏调用方）；**局部变量几乎不用写**（推断已经够了）。到处写类型只会让代码变啰嗦。
:::

## 对象类型：interface 与 type

```ts title="两种写法"
interface User {
  readonly id: number;
  name: string;
  email?: string;            // 可选
  tags: string[];
}

type Status = "idle" | "loading" | "done";
type UserMap = Record<string, User>;
type Callback = (err: Error | null, data?: User) => void;

// interface 可以声明合并，type 不行
interface User {
  createdAt: Date;
}
```

| 对比 | `interface` | `type` |
| --- | --- | --- |
| 对象形状 | 支持 | 支持 |
| 联合 / 交叉 / 元组 | 不支持 | 支持 |
| 声明合并 | 支持 | 不支持 |
| 性能 | 稍快（可缓存） | 条件类型时较慢 |
| 推荐场景 | 对象契约、可扩展 | 联合、工具类型 |

::: note 项目里怎么选
对象结构用 `interface`，联合类型、函数类型、工具类型用 `type`。两者功能高度重叠，团队统一一种也可以——重要的是一致。
:::

## 联合、交叉与收窄

```ts title="可辨识联合"
type Shape =
  | { kind: "circle"; r: number }
  | { kind: "rect"; w: number; h: number };

function area(s: Shape): number {
  switch (s.kind) {
    case "circle":
      return Math.PI * s.r ** 2;
    case "rect":
      return s.w * s.h;
  }
}
```

```ts title="类型守卫"
interface Cat { meow(): void }
interface Dog { bark(): void }

function isCat(pet: Cat | Dog): pet is Cat {
  return "meow" in pet;
}

function speak(pet: Cat | Dog) {
  if (isCat(pet)) {
    pet.meow();          // 收窄为 Cat
  } else {
    pet.bark();          // 收窄为 Dog
  }
}

// 内置守卫
function len(x: string | string[] | null) {
  if (x == null) return 0;          // null | undefined 被排除
  if (typeof x === "string") return x.length;
  return x.length;
}
```

| 收窄方式 | 作用 |
| --- | --- |
| `typeof x === "string"` | 原始类型 |
| `x instanceof Date` | 类实例 |
| `"key" in obj` | 属性存在 |
| `Array.isArray(x)` | 数组 |
| `x.kind === "a"` | 可辨识联合 |
| 自定义 `x is T` | 任意条件 |

::: warn 收窄只在同一作用域有效
把变量传进函数或放进回调后，之前的收窄会失效，因为编译器无法保证期间它没被修改。需要时把收窄结果存进新常量。
:::

## 泛型

```ts title="约束与默认值"
function getKey<K extends keyof T, T>(
  obj: T,
  key: K
): T[K] {
  return obj[key];
}

const user = { id: 1, name: "ann" };
const name = getKey(user, "name");    // string

// 默认类型参数
type Result<T, E = Error> =
  | { ok: true; value: T }
  | { ok: false; error: E };

function unwrap<T>(r: Result<T>): T {
  if (!r.ok) throw r.error;
  return r.value;
}
```

::: tip 泛型别写成 T 越多越好
一个函数如果出现四个以上类型参数，通常意味着该拆分或用重载。泛型的目标是「让调用方少写注解」，写到最后调用方不得不显式传类型参数，说明设计有问题。
:::

## 工具类型

```ts title="内置工具类型"
interface Article {
  id: number;
  title: string;
  body: string;
  draft: boolean;
}

type PartialArticle = Partial<Article>;   // 全可选
type RequiredArticle = Required<Article>; // 全必填
type Preview = Pick<Article, "id" | "title">;
type NoBody = Omit<Article, "body">;
type ReadonlyArticle = Readonly<Article>;

type Keys = keyof Article;                // 联合字面量
type ValueOf<T> = T[keyof T];

// 从常量派生类型
const roles = ["admin", "editor"] as const;
type Role = (typeof roles)[number];       // "admin" | "editor"
```

| 工具类型 | 作用 |
| --- | --- |
| `Partial` / `Required` | 全部可选 / 必填 |
| `Readonly` | 只读 |
| `Pick` / `Omit` | 挑字段 / 去字段 |
| `Record<K, V>` | 构造字典类型 |
| `Exclude` / `Extract` | 从联合里剔除 / 提取 |
| `NonNullable` | 去掉 `null` 与 `undefined` |
| `ReturnType` / `Parameters` | 从函数类型取返回值 / 参数 |

## 条件类型与映射类型

```ts title="条件类型"
type IsString<T> = T extends string ? true : false;
type A = IsString<"a">;       // true
type B = IsString<1>;         // false

// 分布式条件类型：联合会被逐个处理
type ToArray<T> = T extends unknown ? T[] : never;
type C = ToArray<string | number>;  // string[] | number[]

// 阻止分布
type ToArray2<T> = [T] extends [unknown] ? T[] : never;
```

```ts title="映射类型"
type Mutable<T> = {
  -readonly [K in keyof T]: T[K];
};

type Nullable<T> = {
  [K in keyof T]: T[K] | null;
};

// 把深层属性都变成可选
type DeepPartial<T> = {
  [K in keyof T]?: T[K] extends object
    ? DeepPartial<T[K]>
    : T[K];
};
```

::: warn 类型体操要有上限
条件类型与映射类型能表达非常复杂的逻辑，但也会让错误信息难以阅读、编译变慢。业务代码里建议只用 `Partial`/`Pick`/`Omit` 这类常规工具，复杂类型放在独立文件并加注释。
:::

## any / unknown / never

```ts title="三者区别"
let a: any = 1;
a.foo.bar();          // 编译通过，运行时崩

let u: unknown = 1;
// u.foo;             // 编译报错，必须先收窄
if (typeof u === "number") {
  u.toFixed(2);       // 合法
}

function fail(): never {
  throw new Error("unreachable");
}
```

| 类型 | 含义 | 用途 |
| --- | --- | --- |
| `any` | 放弃检查 | 只在迁移期临时使用 |
| `unknown` | 未知但安全 | 外部输入、`catch` 参数 |
| `never` | 不可能有值 | 穷尽检查、永不返回的函数 |

```ts title="用 never 做穷尽检查"
type Action = { type: "add" } | { type: "remove" };

function reduce(action: Action) {
  switch (action.type) {
    case "add":
      return 1;
    case "remove":
      return -1;
    default: {
      const _exhaustive: never = action;
      return _exhaustive;
    }
  }
}
```

::: danger `any` 会传染
一个 `any` 传进函数后，里面的所有属性访问都失去检查，错误会一路传到很远的地方。开启 `noImplicitAny` 并优先用 `unknown` 收窄，是保持类型系统有效的底线。
:::

## 声明文件与第三方类型

```ts title="declare 与环境类型"
// env.d.ts
declare const __BUILD_TIME__: string;

declare module "*.svg" {
  const content: string;
  export default content;
}

interface ImportMetaEnv {
  readonly VITE_API_BASE: string;
}
```

```bash title="给没有类型的包补声明"
npm i -D @types/lodash        # 官方 DefinitelyTyped 包
```

```ts title="手写模块声明"
// types/legacy-lib.d.ts
declare module "legacy-lib" {
  export function init(options: { url: string }): void;
  export const version: string;
}
```

## tsconfig 关键项

```json title="一个较严的基线"
{
  "compilerOptions": {
    "target": "ES2022",
    "module": "ESNext",
    "moduleResolution": "bundler",
    "lib": ["ES2023", "DOM"],
    "strict": true,
    "noUncheckedIndexedAccess": true,
    "noImplicitOverride": true,
    "exactOptionalPropertyTypes": true,
    "verbatimModuleSyntax": true,
    "skipLibCheck": true,
    "noEmit": true
  }
}
```

| 选项 | 效果 |
| --- | --- |
| `strict` | 打开 `strictNullChecks` 等一整套检查 |
| `noUncheckedIndexedAccess` | `arr[i]` 返回 `T \| undefined` |
| `exactOptionalPropertyTypes` | 可选属性不能显式传 `undefined` |
| `verbatimModuleSyntax` | 强制 `import type`，保证类型可被擦除 |
| `skipLibCheck` | 跳过 `node_modules` 里的类型检查 |

::: tip 存量项目怎么逐步上 strict
先开 `noImplicitAny`，再开 `strictNullChecks`，一次一个；或者按目录拆分，先给新代码加 `// @ts-strict` 相关的隔离配置。一次性全开会导致几百个错误，最后通常被整体关闭。
:::

## 小结

- 类型主要靠推断，函数参数必写，公共返回值建议写，局部变量不写。
- 对象用 `interface`，联合与工具类型用 `type`，团队内保持一致更重要。
- 可辨识联合加 `switch` 是最实用的建模方式，`never` 能做穷尽检查。
- 泛型不是越多越好，出现四个以上类型参数说明该重新设计。
- `Partial`/`Pick`/`Omit`/`Record` 覆盖了大部分日常需求，复杂类型体操要克制。
- `any` 会传染，外部输入用 `unknown` 收窄；迁移期才允许少量 `any`。
- 第三方包缺类型时装 `@types/*` 或手写 `.d.ts`，类型声明也是代码。
- 新项目开 `strict`，存量项目逐个选项推进，别一次全开。
