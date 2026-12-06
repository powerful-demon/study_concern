# packages/contracts · 契约

首版只放 **JSON Schema**，用于约束内容管线的生成产物与题库数据；桌面端与脚本按同一份契约校验。

| 文件 | 约束对象 | 依据 |
| --- | --- | --- |
| `level.schema.json` | 关卡（正文/示例/随堂题/来源/事实断言） | 需求 6.6.5 |
| `problem.schema.json` | 题目（题面/用例/提示/来源类型） | 需求 6.3、PB-1 |

## 用法

Node 侧（后续 `packages/content`）：

```js
// 用 ajv 或手工校验；首版 demo 见 m0/a3-llm-level/generate.mjs
```

C# 侧（后续 `apps/desktop-win`）：用 `JsonSchema.Net` 或 NJsonSchema，**不要手写一套字段校验**。

## 约定

- 关卡正文 ≤600 字（schema 里写死）；
- `sources` 至少 2 条，且 `used_for` 只能是「讲法参考 / 事实核对」；
- `claims[].verified_by` 必须是官方文档链接（Wikipedia 不算）；
- 题目 `tests` 至少 5 条，改编题必须给 `origin_url`。

> 这两个 schema 是从 v0.7 首版范围里长出来的；等 v1 加工坊/论文时再扩，不要提前加字段。
