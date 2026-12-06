表单是业务代码里最容易变脏的地方：校验规则散落各处、错误提示靠手写、提交状态重复维护、动态字段越加越乱。这一章讲清楚受控与非受控的取舍，以及用 React Hook Form + Zod 把表单做成配置。

## 受控与非受控

```jsx title="受控：每个字段都是 state"
function ControlledForm() {
  const [email, setEmail] = useState("");

  return (
    <form onSubmit={(e) => { e.preventDefault(); save(email); }}>
      <input
        value={email}
        onChange={(e) => setEmail(e.target.value)}
      />
      <button>保存</button>
    </form>
  );
}
```

```jsx title="非受控：让 DOM 自己管值"
function UncontrolledForm() {
  const emailRef = useRef(null);

  return (
    <form onSubmit={(e) => {
      e.preventDefault();
      save(emailRef.current.value);
    }}>
      <input ref={emailRef} defaultValue="" />
      <button>保存</button>
    </form>
  );
}
```

| 对比 | 受控 | 非受控 |
| --- | --- | --- |
| 值存哪 | React state | DOM 节点 |
| 实时校验/联动 | 容易 | 要读 ref |
| 每次输入 | 触发重渲染 | 不触发 |
| 适合 | 需要联动、格式化 | 简单表单、文件、大表单性能 |

::: warn 受控与非受控不能中途切换
`value` 传了 `undefined` 又变成有值，或者一开始有 `value` 后来没了，React 会警告「组件从受控变成非受控」。初始值统一用 `""`、`0`、`[]` 这类确定类型。
:::

## React Hook Form

大表单里逐字段 `useState` 会导致每次输入整页重渲染。React Hook Form（下称 RHF）用非受控 + 订阅的方式，只在需要时更新。

```bash title="安装"
npm i react-hook-form zod @hookform/resolvers
```

```jsx title="注册与提交"
import { useForm } from "react-hook-form";

function LoginForm({ onSubmit }) {
  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm({ defaultValues: { email: "", password: "" } });

  return (
    <form onSubmit={handleSubmit(onSubmit)}>
      <input
        {...register("email", {
          required: "请输入邮箱",
          pattern: { value: /^\S+@\S+$/, message: "格式不正确" },
        })}
      />
      {errors.email && <p role="alert">{errors.email.message}</p>}

      <input
        type="password"
        {...register("password", { required: "请输入密码" })}
      />
      {errors.password && <p role="alert">{errors.password.message}</p>}

      <button disabled={isSubmitting}>登录</button>
    </form>
  );
}
```

| API | 用途 |
| --- | --- |
| `register` | 绑定字段与校验规则 |
| `handleSubmit` | 校验通过后执行提交 |
| `formState.errors` | 错误信息（按字段名索引） |
| `formState.isDirty` | 是否有改动 |
| `watch` | 订阅字段值（会触发重渲染，慎用） |
| `setValue` / `reset` | 手动赋值 / 重置 |
| `useFieldArray` | 动态字段数组 |

::: tip `register` 用展开而不是逐个 prop
`{...register("email")}` 会一次性带上 `name`、`onChange`、`onBlur`、`ref`。手动只接 `onChange` 会导致校验与重置失效。
:::

## 用 Zod 做类型与校验

```ts title="schema.ts"
import { z } from "zod";

export const registerSchema = z
  .object({
    email: z.string().min(1, "请输入邮箱").email("邮箱格式不正确"),
    password: z.string().min(8, "至少 8 位"),
    confirm: z.string(),
    age: z.coerce.number().int().min(18, "需年满 18 岁"),
  })
  .refine((v) => v.password === v.confirm, {
    message: "两次输入不一致",
    path: ["confirm"],
  });

export type RegisterForm = z.infer<typeof registerSchema>;
```

```jsx title="接进 RHF"
import { zodResolver } from "@hookform/resolvers/zod";
import { useForm } from "react-hook-form";
import { registerSchema } from "./schema";

const form = useForm({
  resolver: zodResolver(registerSchema),
  defaultValues: { email: "", password: "", confirm: "", age: 18 },
});
```

::: key 一份 schema 同时给出运行时校验与 TS 类型
`z.infer` 从 schema 推导类型，表单字段名、提交函数的入参都由它保证一致。改规则只改一处，不会出现「类型说有 age，校验里却没有」。
:::

## 异步校验与提交状态

```jsx title="异步校验用户名是否存在"
const schema = z.object({
  username: z.string().min(3).refine(
    async (name) => !(await isTaken(name)),
    { message: "该用户名已被占用" }
  ),
});
```

```jsx title="提交错误统一展示"
function SubmitErrors({ error }) {
  if (!error) return null;

  if (error.status === 422 && error.fieldErrors) {
    return (
      <ul role="alert">
        {Object.entries(error.fieldErrors).map(([field, msg]) => (
          <li key={field}>{field}: {msg}</li>
        ))}
      </ul>
    );
  }

  return <p role="alert">{error.message}</p>;
}
```

::: note 服务端校验错误要回填到字段
接口返回 422 且带字段级错误时，用 `setError("email", { message })` 回填，用户看到的提示位置与前端校验一致。只弹一个 toast 会让用户不知道该改哪。
:::

## 动态字段

```jsx title="useFieldArray：增删行"
import { useFieldArray, useForm } from "react-hook-form";

function ContactForm() {
  const { control, register, handleSubmit } = useForm({
    defaultValues: { contacts: [{ name: "", phone: "" }] },
  });

  const { fields, append, remove } = useFieldArray({
    control,
    name: "contacts",
  });

  return (
    <form onSubmit={handleSubmit(save)}>
      {fields.map((field, index) => (
        <div key={field.id}>
          <input {...register(`contacts.${index}.name`)} />
          <input {...register(`contacts.${index}.phone`)} />
          <button type="button" onClick={() => remove(index)}>删除</button>
        </div>
      ))}
      <button type="button" onClick={() => append({ name: "", phone: "" })}>
        添加联系人
      </button>
    </form>
  );
}
```

::: danger 动态字段的 key 必须用 `field.id`
用数组下标做 key，删除中间一行时输入框内容会串位。RHF 的 `fields` 每项自带稳定的 `id`，必须用它。
:::

## 文件上传

```jsx title="受控文件输入的写法"
function AvatarUpload() {
  return (
    <input
      type="file"
      accept="image/*"
      onChange={(e) => {
        const file = e.target.files?.[0];
        if (file) upload(file);        // 不能给 file 输入传 value
      }}
    />
  );
}
```

```jsx title="提交 multipart"
async function upload(file: File) {
  const body = new FormData();
  body.append("file", file);

  const res = await fetch("/api/upload", { method: "POST", body });
  if (!res.ok) throw new Error("上传失败");
  return res.json();
}
```

::: note `<input type="file">` 永远是「特殊受控」
浏览器的安全限制不允许给 file 输入赋非空 `value`，所以它无法真正受控。要控制「已选文件」的展示，把文件存进 state，输入框本身用 `key` 或 `reset()` 清空。
:::

## React 19：表单 Action

```jsx title="useActionState 处理提交"
import { useActionState } from "react";

async function submitProfile(_prev, formData) {
  const parsed = schema.safeParse(Object.fromEntries(formData));
  if (!parsed.success) return { errors: parsed.error.flatten().fieldErrors };

  await api.save(parsed.data);
  return { ok: true };
}

function ProfileForm() {
  const [state, formAction, pending] = useActionState(submitProfile, {});

  return (
    <form action={formAction}>
      <input name="email" />
      {state.errors?.email && <p role="alert">{state.errors.email}</p>}
      <button disabled={pending}>保存</button>
    </form>
  );
}
```

| 方案 | 适合 |
| --- | --- |
| `useState` 手写 | 两三个字段 |
| React Hook Form + Zod | 大部分业务表单 |
| Formik | 老项目，新项目不推荐 |
| `<form action>` + `useActionState` | React 19 生态、Next Server Actions |

## 小结

- 受控组件把值放 state，能联动与实时校验；非受控把值交给 DOM，适合简单表单与大表单性能场景。
- 受控与非受控不能中途切换，初始值类型要固定。
- React Hook Form 用非受控加订阅，避免每个字符触发整页重渲染。
- `register` 必须整体展开，只接 `onChange` 会让校验与重置失效。
- Zod 一份 schema 同时产出运行时校验与 TS 类型，规则只维护一处。
- 服务端返回的字段级错误要用 `setError` 回填到对应字段。
- `useFieldArray` 的 key 必须用 `field.id`，用下标会让输入内容串位。
- 文件输入无法真正受控，文件存 state、输入框靠重置清空。
