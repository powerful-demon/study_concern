一个「新建待办」的小表单，过去要写三份代码：`app/api/todos/route.ts` 里的 POST 处理函数、客户端 `fetch` 调用、以及加载中与错误状态的一堆 `useState`。App Router 把这三件事收进了一个概念：Server Action（服务端动作）——一个带 `"use server"` 标记的异步函数，表单可以把它直接当 `action` 用，Next.js 自动生成对应的 HTTP 端点并接好序列化协议。

由此带来两个变化。第一，不用再手写 API 路由，「客户端触发、服务端执行」的操作少了一整层样板。第二，表单是渐进增强（progressive enhancement）的：`<form action={fn}>` 里的 fn 是服务端函数，JS 没加载完、用户禁用脚本时，提交依然能到达服务端并执行。这一章从定义讲到鉴权，把 Server Action 的边界一次说清。

## 为什么需要 Server Actions

对比一下两种写法的差异，就明白为什么它成了默认选择：

| 维度 | Route Handler + fetch | Server Action |
| --- | --- | --- |
| 端点定义 | 手写 `route.ts` 并导出 `POST` | 函数加 `"use server"` 即自动暴露 |
| 客户端调用 | 拼请求体、解析 JSON、判断状态码 | 直接调用函数或作为 `action` 传入 |
| 类型 | 请求体与响应体手动声明，易漂移 | 端到端复用函数签名 |
| 无 JS 时提交 | 需自行设计表单与跳转 | 原生表单提交即可 |
| 提交后刷新数据 | 客户端再请求一次 | action 内调 `revalidatePath` |
| 适用调用方 | 任意客户端、第三方 | 只服务本应用的界面 |

Server Action 不是万能的 API 替代品。它面向本应用的 UI 提交路径；要给移动端、第三方系统或 Webhook 提供接口，Route Handler 才是正确的地方。

## 定义与约束

定义很简单：异步函数，文件顶部写 `"use server"`，或者函数体第一行写 `"use server"`。前者让文件里的所有导出都成为 Server Action，后者只标记单个函数。

```ts title="app/todos/actions.ts"
"use server";

import { revalidatePath } from "next/cache";
import { auth } from "@/lib/auth";

export async function createTodo(formData: FormData) {
  const session = await auth();
  if (!session) {
    throw new Error("未登录");
  }

  const title = String(formData.get("title") ?? "").trim();
  if (!title) {
    throw new Error("标题不能为空");
  }

  await db.todo.create({
    data: { title, userId: session.userId },
  });

  revalidatePath("/todos");
}
```

单函数写法常见于把 action 放在 Page 文件里执行数据库操作，因为 `"use server"` 不能写在含其他导出的普通文件顶部。三条硬约束：必须 `async`；参数与返回值必须可序列化（字符串、数字、布尔、`null`、普通对象、数组、`FormData`、`Date`、`Map`、`Set` 等，不能是函数或类实例）；只能在服务端执行，但允许从 Client Component import，编译时会替换成对端点的调用。

::: warn 参数必须逐个过滤
`FormData` 里的值永远是字符串或文件，客户端可以塞进任意内容。不要直接 `formData.get("price")` 当数字用，也不要相信 `formData.get("role")` 是「用户本来就有权限设置的角色」。所有字段进数据库之前都要校验和转换。
:::

## 在表单里使用

最简单的用法是在 Server Component 里把 action 交给 `<form action>`。不需要 `useState`、不需要 `onSubmit`、不需要 `preventDefault`。

```tsx title="app/todos/page.tsx"
import { createTodo } from "./actions";

export default async function TodosPage() {
  const todos = await db.todo.findMany();

  return (
    <>
      <form action={createTodo}>
        <input name="title" placeholder="要做什么？" />
        <button type="submit">添加</button>
      </form>
      <ul>
        {todos.map((todo) => (
          <li key={todo.id}>{todo.title}</li>
        ))}
      </ul>
    </>
  );
}
```

在 Client Component 里，import 同一个 `createTodo` 即可。这种跨层导入是允许的：Next.js 编译时保证它只在服务端执行。

```tsx title="app/todos/todo-form.tsx"
"use client";

import { createTodo } from "./actions";

export function TodoForm() {
  return (
    <form action={createTodo}>
      <input name="title" placeholder="要做什么？" />
      <button type="submit">添加</button>
    </form>
  );
}
```

## `useActionState`：返回值、错误与 pending

上面的写法有个问题：错误和反馈只能靠抛异常或整页刷新。React 19 里稳定的 `useActionState` 把 action 的返回值、pending 状态一起交给组件。签名是 `useActionState(action, initialState)`，返回 `[state, formAction, isPending]`；交给它的 action 变成 `(prevState, formData) => newState`。

```ts title="app/todos/actions.ts"
"use server";

export type FormState = { ok: boolean; error?: string };

export async function createTodo(
  _prev: FormState,
  formData: FormData,
): Promise<FormState> {
  const title = String(formData.get("title") ?? "").trim();
  if (!title) {
    return { ok: false, error: "标题不能为空" };
  }

  await db.todo.create({ data: { title } });
  revalidatePath("/todos");
  return { ok: true };
}
```

```tsx title="app/todos/todo-form.tsx"
"use client";

import { useActionState } from "react";
import { createTodo, type FormState } from "./actions";

const initial: FormState = { ok: false };

export function TodoForm() {
  const [state, formAction, isPending] = useActionState(
    createTodo,
    initial,
  );

  return (
    <form action={formAction}>
      <input name="title" aria-label="待办内容" />
      {state.error && <p role="alert">{state.error}</p>}
      <button type="submit" disabled={isPending}>
        {isPending ? "保存中…" : "添加"}
      </button>
    </form>
  );
}
```

坑在这里：如果 action 内部调用了 `redirect()`，返回值永远不会到达客户端——跳转优先，`state` 保持上一次的值。另外，未捕获的异常在开发环境会冒到错误边界，生产环境只会看到通用的服务端错误，所以「可预期的失败」用返回值表达，「不可预期的失败」才抛。

## `useFormStatus`：在子组件里读提交状态

`useFormStatus` 来自 `react-dom`，不是 `react`，导入路径写错是最常见的失误。它的用法很严格：必须在 `<form>` 的子组件里调用，调用它的组件本身要放在 form 内部，否则永远返回 `pending: false`。

好处是不用把 `isPending` 一层层 prop 传下去，一个通用提交按钮可以被任意表单复用。

```tsx title="app/components/submit-button.tsx"
"use client";

import { useFormStatus } from "react-dom";

export function SubmitButton({ label }: { label: string }) {
  const { pending } = useFormStatus();

  return (
    <button type="submit" disabled={pending}>
      {pending ? "提交中…" : label}
    </button>
  );
}
```

```tsx title="app/todos/todo-form.tsx"
import { createTodo } from "./actions";
import { SubmitButton } from "@/app/components/submit-button";

export function TodoForm() {
  return (
    <form action={createTodo}>
      <input name="title" aria-label="待办内容" />
      <SubmitButton label="添加" />
    </form>
  );
}
```

两个 hook 的选择标准很清楚：需要读返回值、展示校验错误，用 `useActionState`；只需要一个按钮的禁用态，`useFormStatus` 更轻、更可复用。

## `useOptimistic`：先给用户看到结果

提交后等一次往返，跨区域可能就是两百毫秒以上。乐观更新（optimistic update）的思路是：先假设成功，立即把结果渲染出来，等服务端返回；失败就回滚。`useOptimistic(state, reducer)` 返回当前乐观状态和一个补充函数。

```tsx title="app/todos/todo-list.tsx"
"use client";

import { useOptimistic } from "react";
import { addTodo } from "./actions";

type Todo = { id: string; title: string; pending?: boolean };

export function TodoList({ todos }: { todos: Todo[] }) {
  const [optimistic, addOptimistic] = useOptimistic(
    todos,
    (current, title: string) => [
      ...current,
      { id: `tmp-${title}`, title, pending: true },
    ],
  );

  async function handleAdd(formData: FormData) {
    const title = String(formData.get("title") ?? "");
    addOptimistic(title);
    await addTodo(formData);
  }

  return (
    <ul>
      {optimistic.map((todo) => (
        <li key={todo.id} data-pending={todo.pending}>
          {todo.title}
        </li>
      ))}
    </ul>
  );
}
```

读的是传入的 `todos`。乐观状态只在一次 transition 期间有效，transition 结束后自动回落到真实的 `todos`。所以「回滚」不用手写：action 抛错或返回错误时，临时项自己就消失了。想给用户提示，就在 `handleAdd` 里接住 action 的错误，交给另一个状态展示。

坑在这里：补充函数必须在 transition 里调用。在 form 的 action 里、或包在 `startTransition` 里都可以；直接在普通事件处理器里调，状态会立刻被丢弃，看起来像「没生效」。

## 输入校验：Zod 的 `safeParse`

HTML 属性上的 `required`、`maxLength` 只是体验层面的糖。服务端必须再验一遍，因为请求可以被任意构造。Zod 是目前最通用的做法：定义 schema，用 `safeParse` 拿到结构化结果，失败时把字段级错误返回给表单。

```ts title="app/todos/schema.ts"
import { z } from "zod";

export const todoSchema = z.object({
  title: z.string().trim().min(1, "标题不能为空").max(80, "最多 80 字"),
  priority: z.coerce.number().int().min(1).max(5).default(3),
});

export type TodoInput = z.infer<typeof todoSchema>;
```

```ts title="app/todos/actions.ts"
"use server";

import { todoSchema } from "./schema";

export type State = {
  errors?: Record<string, string[]>;
  message?: string;
};

export async function createTodo(
  _prev: State,
  formData: FormData,
): Promise<State> {
  const parsed = todoSchema.safeParse({
    title: formData.get("title"),
    priority: formData.get("priority"),
  });

  if (!parsed.success) {
    return {
      errors: parsed.error.flatten().fieldErrors,
      message: "请检查输入",
    };
  }

  await db.todo.create({ data: parsed.data });
  revalidatePath("/todos");
  return { message: "已添加" };
}
```

表单侧把 `errors.title` 渲染到对应输入框下面，并加 `aria-invalid`。这套模式在无 JS 时同样成立：原生提交、服务端校验、错误状态随 RSC Payload 渲染回来。

## 安全：action 就是公开的 HTTP 端点

这是最容易被忽略的一条。Server Action 会被编译成可通过 POST 调用的端点，任何能打开页面的人都能构造请求调用它，路径难猜不是安全措施。自己在 action 里做三件事：

1. **鉴权**：读取 session，判断是否登录。布局或页面里的检查远远不够，因为 action 可以被直接调用，不经过任何页面渲染。
2. **归属校验**：更新、删除之前确认记录属于当前用户。只拿 `id` 去删，意味着用户 A 能删用户 B 的数据。
3. **不信任客户端传值**：`userId`、`role`、`price` 这类字段必须由服务端决定。

```ts title="app/todos/actions.ts"
"use server";

import { revalidatePath } from "next/cache";
import { auth } from "@/lib/auth";

export async function deleteTodo(formData: FormData) {
  const session = await auth();
  if (!session) throw new Error("未登录");

  const id = String(formData.get("id"));

  // 只删属于当前用户的记录，userId 从 session 取
  const result = await db.todo.deleteMany({
    where: { id, userId: session.userId },
  });

  if (result.count === 0) {
    throw new Error("记录不存在或无权限");
  }

  revalidatePath("/todos");
}
```

::: danger 永远不要把鉴权交给上一层
布局里判断了「未登录就跳转」，不代表里面的 action 安全。攻击者不会先渲染页面再触发 action，他们直接 POST。把鉴权当作 action 自身的第一行，把它当成一个独立的公开接口来写。
:::

## 与 Route Handler 的取舍

两个机制都能被客户端调用，但用途不同。判断只需要问三个问题：调用方是不是自己的 Next.js 界面？需不需要无 JS 也能提交表单？要不要给第三方一个稳定的 URL 与请求格式？

| 场景 | Server Action | Route Handler |
| --- | --- | --- |
| 表单提交、按钮触发的增删改 | 首选 | 也可，但样板更多 |
| 提交后立即刷新页面数据 | 用 `revalidatePath` | 客户端需手动 `refresh` |
| 渐进增强、无 JS 可用 | 原生支持 | 需额外设计 |
| 第三方服务、移动端 App 调用 | 不适用 | 首选 |
| Webhook、支付回调 | 不适用 | 首选（稳定 URL） |
| 自定义响应头、流式、文件下载 | 不适合 | 首选 |
| 可缓存的 GET 返回 JSON | 不适用 | 首选 |

实践中常见的组合是：页面的写操作走 Server Action，`app/api/*` 只保留给外部集成、文件下载以及需要特定状态码的端点。

## 小结

- Server Action 是带 `"use server"` 的异步函数，免去手写 API 路由，并天然支持无 JS 的渐进增强提交。
- `"use server"` 写在文件顶部时整个文件的导出都是 action；写在函数体第一行只标记单个函数。
- 参数和返回值必须可序列化，`FormData` 里的值一律当字符串看待，逐字段校验再转换。
- `useActionState` 处理返回值、错误与 pending；`useFormStatus` 用于 form 内部的子组件，从 `react-dom` 导入。
- 调用了 `redirect()` 的 action 不会回传返回值；可预期的失败用返回值表达，不可预期的才抛异常。
- `useOptimistic` 只在 transition 期间生效，结束后自动回滚；补充函数必须在 transition 内调用。
- 服务端用 Zod 的 `safeParse` 做校验并返回字段级错误，客户端校验只负责体验。
- action 是公开端点，鉴权与归属校验必须在函数内部完成，不要信任客户端传来的 `userId`。
