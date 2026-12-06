测试是唯一能让你放心改代码的东西。这一章讲 pytest 的核心用法：夹具、参数化、打桩、覆盖率，以及怎么调试失败。

## 为什么是 pytest

```python title="最小测试"
def add(a: int, b: int) -> int:
    return a + b


def test_add() -> None:
    assert add(1, 2) == 3
```

```bash title="运行"
uv add --dev pytest
uv run pytest -q                    # 安静模式
uv run pytest -k "add"              # 按名字筛选
uv run pytest tests/test_x.py::test_add -x   # 失败即停
uv run pytest -s                    # 显示 print
uv run pytest -vv --tb=short        # 详细 + 短回溯
```

pytest 用原生 `assert`，失败时自动重写断言表达式并打印中间值——不需要 `assertEqual` 这类方法。

| 特性 | unittest | pytest |
| --- | --- | --- |
| 断言 | `assertEqual` 等 | 原生 `assert` |
| 夹具 | `setUp`/`tearDown` | fixture（可组合、可作用域） |
| 参数化 | 需第三方 | 内置 |
| 插件生态 | 少 | 极丰富 |

## 夹具 fixture

```python title="conftest.py"
import pytest
from dataclasses import dataclass


@dataclass
class Client:
    token: str

    def get(self, path: str) -> dict:
        return {"path": path, "token": self.token}


@pytest.fixture(scope="session")
def db_conn():
    print("建立连接（整个会话一次）")
    yield "conn"
    print("关闭连接")


@pytest.fixture
def client(db_conn: str) -> Client:
    return Client(token="t-" + db_conn)
```

```python title="tests/test_client.py"
def test_get(client: Client) -> None:
    assert client.get("/me")["token"] == "t-conn"
```

| 作用域 | 生命周期 |
| --- | --- |
| `function`（默认） | 每个测试一次 |
| `class` | 每个测试类一次 |
| `module` | 每个文件一次 |
| `session` | 整次运行一次 |

::: tip yield 之前是准备，之后是清理
夹具用 `yield` 而不是 `return` 时，`yield` 之后的代码保证执行，等价于 `with` 的退出段。数据库回滚、临时目录删除都放在这里。
:::

## 参数化

```python title="一份逻辑测多个输入"
import pytest
from typing import Any


@pytest.mark.parametrize(
    ("expr", "expected"),
    [
        ("1+1", 2),
        ("2*3", 6),
        ("10/4", 2.5),
    ],
)
def test_eval(expr: str, expected: float) -> None:
    assert eval(expr) == expected


@pytest.mark.parametrize("bad", ["", "abc"])
def test_payload_rejected(bad: str) -> None:
    with pytest.raises(ValueError):
        int(bad)


@pytest.mark.parametrize(
    "value,ok",
    [(1, True), (-1, False)],
    ids=["positive", "negative"],
)
def test_sign(value: int, ok: bool) -> None:
    assert (value > 0) is ok
```

## 打桩与 mock

```python title="替换外部依赖"
from unittest.mock import AsyncMock, MagicMock, patch

import httpx
import pytest


def fetch_price(symbol: str) -> float:
    r = httpx.get(f"https://api.example.com/{symbol}", timeout=5)
    return float(r.json()["price"])


@patch("mymod.httpx.get")
def test_fetch_price(mock_get: MagicMock) -> None:
    mock_get.return_value.json.return_value = {"price": "12.5"}
    assert fetch_price("AAPL") == 12.5
    mock_get.assert_called_once()


async def test_async_dep() -> None:
    fake = AsyncMock(return_value={"ok": True})
    assert (await fake())["ok"] is True


def test_side_effect() -> None:
    m = MagicMock(side_effect=[1, 2, ValueError("boom")])
    assert m() == 1 and m() == 2
    with pytest.raises(ValueError):
        m()
```

::: warn patch 的目标是「使用处」而不是「定义处」
`mymod.py` 里 `import httpx` 并调用 `httpx.get`，就要 patch `mymod.httpx.get`。patch `httpx.get` 不会影响已经绑定的模块引用。这是 mock 最常踩的坑。
:::

## 异常与断言技巧

```python title="常用断言"
import pytest
from decimal import Decimal


def test_raises_with_message() -> None:
    with pytest.raises(ValueError, match=r"必须为正数"):
        raise ValueError("金额必须为正数")


def test_approx() -> None:
    assert 0.1 + 0.2 == pytest.approx(0.3)
    assert Decimal("1.10") == Decimal("1.1")


def test_warns() -> None:
    with pytest.warns(DeprecationWarning):
        import warnings
        warnings.warn("old api", DeprecationWarning)
```

## 覆盖率

```bash title="pytest-cov"
uv add --dev pytest-cov
uv run pytest --cov=src/mypkg --cov-report=term-missing
uv run pytest --cov=src/mypkg --cov-report=html
uv run pytest --cov=src/mypkg --cov-fail-under=80
```

::: note 覆盖率是下限不是目标
80% 覆盖率说明「大部分代码被执行过」，不代表测对了。把 100% 当 KPI 会产出大量无断言的垃圾测试。优先覆盖**分支逻辑、边界值、错误路径**。
:::

## 组织与常见插件

```text title="测试目录"
tests/
├── conftest.py                 # 共享夹具
├── test_api.py
├── unit/
│   └── test_models.py
└── integration/
    └── test_db.py
```

```toml title="pytest 配置"
[tool.pytest.ini_options]
testpaths = ["tests"]
addopts = "-q --strict-markers --strict-config"
markers = [
    "slow: 慢测试",
    "integration: 需要外部服务",
]
```

| 插件 | 用途 |
| --- | --- |
| `pytest-cov` | 覆盖率 |
| `pytest-asyncio` | 异步测试（`@pytest.mark.asyncio`） |
| `pytest-xdist` | `-n 4` 并行跑 |
| `pytest-mock` | 提供 `mocker` 夹具 |
| `hypothesis` | 基于属性的随机测试 |
| `pytest-benchmark` | 性能基准 |
| `freezegun` | 冻结时间 |

```python title="异步与属性测试"
import pytest
from hypothesis import given, strategies as st


@pytest.mark.asyncio
async def test_async_add() -> None:
    async def add(a: int, b: int) -> int:
        return a + b
    assert await add(1, 2) == 3


@given(st.lists(st.integers()))
def test_sort_is_idempotent(xs: list[int]) -> None:
    assert sorted(sorted(xs)) == sorted(xs)
```

## 调试

```bash title="调试手段"
pytest --pdb                 # 失败时进调试器
pytest --trace               # 每一步都进调试器
pytest -l                    # 失败时打印局部变量
pytest -x --lf               # 失败即停，只跑上次失败的
python -m pdb main.py        # 调试脚本
```

| 命令 | 作用 |
| --- | --- |
| `breakpoint()` | 3.7+ 内置，等价于 `pdb.set_trace()` |
| `p x` | 打印变量 |
| `n` / `s` / `r` | 下一行 / 步入 / 返回 |
| `bt` | 调用栈 |
| `interact` | 进入交互环境 |

::: tip 现代替代品
`pdb` 够用但简陋。日常排查用 `pytest -l` 看局部变量，复杂问题用 VS Code / PyCharm 断点，或 `pip install pysnooper` 追踪执行流。
:::

## 小结

- pytest 用原生 `assert`，失败时自动重写并展示中间值。
- 夹具用 `yield` 写准备与清理，作用域按开销选择。
- `parametrize` 让一份逻辑覆盖多组输入，`ids` 让失败信息可读。
- `patch` 的目标永远是使用处，mock 错了会得到「测试通过但代码是坏的」。
- `pytest.raises(..., match=...)` 同时校验异常类型和消息。
- 覆盖率当参考，20% 到 80% 最有价值，追 100% 会产出无意义测试。
- CI 里跑 `--cov-fail-under`，把覆盖率作为护栏而不是目标。
- `pytest --pdb -l` 是定位失败最快的手段。
