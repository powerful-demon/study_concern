数据处理是 Python 最强的领域。这一章讲清楚主流库的分工：什么时候用 NumPy、什么时候用 pandas、什么时候该换 Polars，以及画图和机器学习怎么选。

## 怎么选

| 库 | 定位 | 什么时候用 |
| --- | --- | --- |
| **NumPy** | 多维数组与数值计算的基础 | 一切数值计算的底座 |
| **pandas** | 表格数据分析（DataFrame） | 数据量在内存里、需要复杂变换 |
| **Polars** | 基于 Rust 的 DataFrame | 数据大、要快、要流式处理 |
| **Matplotlib** | 静态绘图 | 论文、报告、精确控制 |
| **Plotly** | 交互式图表 | 网页、看板、探索 |
| **scikit-learn** | 传统机器学习 | 分类、回归、聚类、预处理 |
| **PyTorch** | 深度学习 | 神经网络、GPU 训练 |

::: note 一条经验
**数组运算用 NumPy，表格分析用 pandas，数据超过几 GB 考虑 Polars，建模用 sklearn，深度学习才上 PyTorch。** 不要用 pandas 做大规模数值计算，也不要为了「先进」在小数据上硬上 Polars。
:::

## NumPy：数组与向量化

NumPy 的核心是 `ndarray`：连续内存 + 固定 dtype + 向量化运算，把循环下推到 C 层。

```python title="ndarray 基础"
import numpy as np

a = np.array([[1, 2, 3], [4, 5, 6]], dtype=np.float64)
print(a.shape, a.dtype, a.ndim)      # (2, 3) float64 2

# 向量化：不用写循环
print(a * 2 + 1)
print(a.sum(axis=0))                 # 按列求和 [5. 7. 9.]
print(a.mean(), a.std())

# 广播：形状不同也能算
col = np.array([[10], [20]])
print((a + col).shape)               # (2, 3)
```

```python title="切片、索引、布尔筛选"
import numpy as np

rng = np.random.default_rng(42)
x = rng.normal(size=(4, 5))

print(x[0, :2])          # 第一行前两个
print(x[:, -1])          # 最后一列
print(x[x > 0].size)     # 布尔掩码取元素
print(np.where(x > 0, x, 0))   # 条件替换

idx = np.argsort(x[:, 0])
print(x[idx][:2])         # 按第一列排序取前两行
```

| 操作 | 说明 |
| --- | --- |
| `a.reshape(-1, 3)` | 改变形状，-1 表示自动推断 |
| `a.T` / `a.transpose()` | 转置 |
| `np.concatenate` / `np.stack` | 拼接 |
| `np.split` | 切分 |
| `np.einsum` | 爱因斯坦求和，复杂下标运算 |

::: warn 视图 vs 副本
切片返回**视图**，修改会改到原数组；布尔索引和花式索引返回**副本**。不确定时用 `arr.base is not None` 判断或直接 `.copy()`。
:::

```python title="线性代数与统计"
import numpy as np

A = np.array([[3.0, 1.0], [1.0, 2.0]])
b = np.array([9.0, 8.0])

print(np.linalg.inv(A) @ b)        # 解线性方程
print(np.linalg.eigvalsh(A))       # 特征值
print(np.linalg.svd(A, compute_uv=False))
print(np.percentile(np.arange(100), [25, 50, 90]))
```

## pandas：表格分析

两个核心结构：`Series`（一维带标签）和 `DataFrame`（二维带标签）。

```python title="读写与探查"
import pandas as pd

df = pd.read_csv("orders.csv", parse_dates=["created_at"])
print(df.shape, df.dtypes)
print(df.head())
print(df.info())             # 含缺失值统计
print(df.describe())

df.to_parquet("orders.parquet", index=False)   # 比 CSV 快且省空间
```

```python title="筛选与变换"
import pandas as pd

df = pd.read_parquet("orders.parquet")

# 条件筛选
big = df[(df["amount"] > 100) & (df["status"] == "paid")]

# 新增列：向量化，不要用 apply
df["amount_with_tax"] = df["amount"] * 1.06
df["month"] = df["created_at"].dt.to_period("M")

# 分组聚合
by_city = (
    df.groupby("city", as_index=False)
      .agg(orders=("id", "count"), revenue=("amount", "sum"))
      .sort_values("revenue", ascending=False)
)
```

```python title="连接与透视"
import pandas as pd

users = pd.DataFrame({"id": [1, 2], "name": ["ann", "bob"]})
orders = pd.DataFrame({"user_id": [1, 1, 2], "amount": [10, 20, 5]})

merged = orders.merge(
    users, left_on="user_id", right_on="id", how="left"
)
print(merged)

pivot = merged.pivot_table(
    index="name", values="amount", aggfunc=["sum", "mean"]
)
print(pivot)
```

```python title="缺失值与类型"
import pandas as pd

df = pd.read_csv("raw.csv")
print(df.isna().sum())

df["amount"] = pd.to_numeric(df["amount"], errors="coerce")
df = df.dropna(subset=["id"])
df["city"] = df["city"].fillna("未知")

# 分类类型能省内存、加速分组
df["status"] = df["status"].astype("category")
```

| 操作 | 写法 |
| --- | --- |
| 选列 | `df[["a", "b"]]` |
| 条件 | `df[df.a > 0]`，多个条件加括号用 `&` `\|` |
| 索引 | `.loc[行标签, 列名]` / `.iloc[行号, 列号]` |
| 新列 | `df.assign(c=df.a + df.b)` |
| 分组 | `.groupby(...).agg(...)` |
| 透视 | `.pivot_table(...)` |
| 窗口 | `.rolling(7).mean()` |
| 排序 | `.sort_values("a", ascending=False)` |

::: warn SettingWithCopyWarning
`df[df.a > 0]["b"] = 1` 是在临时副本上赋值，不会生效。始终用 `.loc`：`df.loc[df.a > 0, "b"] = 1`。
:::

带 `.apply` 的写法慢在把 Python 函数逐行调用。只有当逻辑无法向量化时才用它，并且优先考虑 `np.where`、`map`、`merge`。

## Polars：大规模表格

Polars 用 Rust 实现、支持多线程与惰性执行，API 与 pandas 不同（表达式的链式风格）。

```python title="Polars 基础"
import polars as pl

df = pl.read_parquet("orders.parquet")

out = (
    df.filter(pl.col("amount") > 100)
      .with_columns(
          (pl.col("amount") * 1.06).alias("amount_with_tax"),
          pl.col("created_at").dt.month().alias("month"),
      )
      .group_by("city")
      .agg(
          pl.len().alias("orders"),
          pl.col("amount").sum().alias("revenue"),
      )
      .sort("revenue", descending=True)
)
```

```python title="惰性执行与流式"
import polars as pl

# lazy() 之后是查询计划，collect() 才真正执行
result = (
    pl.scan_parquet("bigdata/*.parquet")     # 不下全量进内存
      .filter(pl.col("status") == "paid")
      .group_by("city")
      .agg(pl.col("amount").sum())
      .collect(engine="streaming")           # 流式处理
)
```

| 对比 | pandas | Polars |
| --- | --- | --- |
| 实现 | C / Cython | Rust，多线程 |
| 惰性执行 | 无 | `lazy()` + `collect()` |
| 大文件 | 需分块 | `scan_*` 流式 |
| API | 索引 + 方法 | 表达式 |
| 生态 | 最广 | 正在追赶 |

::: tip 迁移策略
读 `scan_parquet` / 写 `write_parquet` 两边通用；真正卡住的是 pandas 的 `apply` 和自定义索引逻辑。数据量不到 1 GB 时，迁移成本通常不划算——先 profile，确认瓶颈真的在 DataFrame 层再换。
:::

## Matplotlib：静态绘图

```python title="基础绘图"
import matplotlib
matplotlib.use("Agg")                  # 无界面环境（服务器/CI）
import matplotlib.pyplot as plt
import numpy as np

x = np.linspace(0, 2 * np.pi, 200)
fig, axes = plt.subplots(1, 2, figsize=(10, 4))

axes[0].plot(x, np.sin(x), label="sin")
axes[0].plot(x, np.cos(x), "--", label="cos")
axes[0].set(title="Trig", xlabel="x", ylabel="y")
axes[0].legend()

axes[1].hist(np.random.default_rng(0).normal(size=1000), bins=30)
axes[1].set_title("Histogram")

fig.tight_layout()
fig.savefig("plot.png", dpi=150)
```

::: warn 中文显示成方框
Matplotlib 默认字体不含中文。加一行 `plt.rcParams["font.sans-serif"] = ["Noto Sans CJK SC", "Microsoft YaHei"]` 和 `plt.rcParams["axes.unicode_minus"] = False` 即可。
:::

## Plotly：交互式图表

```python title="Plotly"
import plotly.express as px
import pandas as pd

df = px.data.gapminder()
fig = px.scatter(
    df.query("year == 2007"),
    x="gdpPercap", y="lifeExp",
    size="pop", color="continent",
    hover_name="country", log_x=True,
)
fig.write_html("gapminder.html")     # 生成独立 HTML
```

| 库 | 输出 | 适用 |
| --- | --- | --- |
| Matplotlib | PNG / PDF / SVG | 论文、报告、精确排版 |
| Seaborn | 基于 Matplotlib，统计图更省事 | 分布、相关性 |
| Plotly | HTML / 图片 | 网页、看板 |
| Altair | Vega-Lite 声明式 | 快速探索 |

## scikit-learn：传统机器学习

```python title="标准流程"
from sklearn.datasets import load_iris
from sklearn.ensemble import RandomForestClassifier
from sklearn.metrics import classification_report
from sklearn.model_selection import cross_val_score, train_test_split
from sklearn.pipeline import make_pipeline
from sklearn.preprocessing import StandardScaler

X, y = load_iris(return_X_y=True)
X_train, X_test, y_train, y_test = train_test_split(
    X, y, test_size=0.2, random_state=42, stratify=y
)

pipe = make_pipeline(
    StandardScaler(),
    RandomForestClassifier(n_estimators=200, random_state=0),
)
pipe.fit(X_train, y_train)
print(classification_report(y_test, pipe.predict(X_test)))
print(cross_val_score(pipe, X, y, cv=5).mean())
```

| 任务 | 常用算法 |
| --- | --- |
| 分类 | `LogisticRegression`、`RandomForest`、`HistGradientBoosting` |
| 回归 | `Ridge`、`RandomForestRegressor`、`GradientBoosting` |
| 聚类 | `KMeans`、`DBSCAN`、`AgglomerativeClustering` |
| 降维 | `PCA`、`TSNE`、`UMAP`（第三方） |
| 预处理 | `StandardScaler`、`OneHotEncoder`、`SimpleImputer` |

::: key 用 Pipeline 装起来
把预处理和模型放进同一个 `Pipeline`，可以避免训练集/测试集信息泄漏，也让交叉验证与线上推理走完全一致的流程。这是 sklearn 最重要的使用习惯。
:::

## PyTorch：深度学习入门

```python title="最小训练循环"
import torch
from torch import nn

X = torch.randn(500, 10)
y = (X.sum(dim=1, keepdim=True) > 0).float()

model = nn.Sequential(nn.Linear(10, 16), nn.ReLU(), nn.Linear(16, 1))
loss_fn = nn.BCEWithLogitsLoss()
opt = torch.optim.Adam(model.parameters(), lr=0.01)

for epoch in range(50):
    opt.zero_grad()
    loss = loss_fn(model(X), y)
    loss.backward()
    opt.step()

print(f"final loss {loss.item():.4f}")
device = "cuda" if torch.cuda.is_available() else "cpu"
print(f"device {device}")
```

::: note 什么时候需要 PyTorch
带 `id`/`__init__` 的 sklearn 能解决的，不要上 PyTorch。文本、图像、序列建模、需要 GPU 或自定义损失时才进深度学习。另外：安装 PyTorch 前先确认 CUDA 版本，直接 `pip install torch` 装的是 CPU 版。
:::

## 小结

- NumPy 是数值计算的底座，向量化比循环快一到两个数量级。
- NumPy 切片是视图，布尔/花式索引是副本，这决定了改数据时要不要 `.copy()`。
- pandas 里优先向量化，`.apply` 是最后的手段，赋值一律走 `.loc`。
- 存中间数据用 Parquet 替代 CSV，快得多也更省空间。
- 数据超过内存时改用 Polars 的 `scan_*` + 流式 `collect`。
- Matplotlib 要手动配置中文字体，否则中文全是方框。
- sklearn 用 `Pipeline` 串起预处理与模型，避免信息泄漏。
- 深度学习先确认设备与 CUDA 版本，简单任务不要上 PyTorch。
