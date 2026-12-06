有一类包不解决具体业务，而是让写代码这件事本身更舒服：命令行更好看、日志更清楚、配置更好管。这一章讲这些「万能工具包」。

## 命令行：typer

```python title="typer：类型注解即 CLI"
import typer
from pathlib import Path
from typing import Annotated

app = typer.Typer(help="数据处理工具")


@app.command()
def convert(
    src: Annotated[Path, typer.Argument(
        exists=True, readable=True, help="输入文件")],
    dst: Annotated[Path, typer.Argument(help="输出")] = Path("out.json"),
    pretty: Annotated[bool, typer.Option("--pretty/--no-pretty")] = True,
    level: Annotated[int, typer.Option("-l", min=0, max=9)] = 3,
) -> None:
    """把文件转成 JSON。"""
    typer.echo(f"{src} -> {dst} (level={level}, pretty={pretty})")


if __name__ == "__main__":
    app()
```

```bash title="效果"
python app.py convert data.csv out.json --pretty -l 5
python app.py convert --help          # 自动生成的帮助
```

| 特性 | 说明 |
| --- | --- |
| 类型注解即参数 | `int` 校验整数、`Path` 校验文件存在 |
| `Annotated` | 加 `help`、范围、别名 |
| 子命令 | `@app.command()` 组合成多命令工具 |
| 自动补全 | 支持 bash / zsh / fish |

::: tip typer 和 argparse 怎么选
标准库 `argparse` 没有依赖，适合简单脚本；参数超过三个、要子命令与自动补全时，`typer` 写起来快得多，代码量大约省一半。
:::

## 终端输出：rich

```python title="rich：表格、进度条、语法高亮"
from rich.console import Console
from rich.progress import track
from rich.table import Table

console = Console()

table = Table(title="依赖检查", show_header=True)
table.add_column("包", style="cyan")
table.add_column("版本", justify="right")
table.add_column("状态", style="green")
table.add_row("httpx", "0.27.2", "ok")
table.add_row("pydantic", "2.9.1", "ok")
console.print(table)

for _ in track(range(50), description="处理中..."):
    pass

console.print("[bold red]错误[/] 配置缺失", highlight=False)
```

| 组件 | 用途 |
| --- | --- |
| `Console` | 统一输出，自动处理颜色与宽度 |
| `Table` | 对齐的表格 |
| `Progress` / `track` | 进度条 |
| `Panel` / `Tree` | 分隔框、目录树 |
| `Syntax` | 代码高亮 |
| `Console.export_html()` | 导出带样式的 HTML |

## 日志：loguru

标准库 `logging` 配置繁琐，`loguru` 开箱即用。

```python title="loguru"
from loguru import logger

logger.remove()                       # 去掉默认 handler
logger.add(
    "logs/app.log",
    rotation="10 MB",                 # 按大小滚动
    retention="7 days",               # 保留 7 天
    compression="zip",
    level="INFO",
    enqueue=True,                     # 多进程安全
    backtrace=True,
    diagnose=False,                   # 生产环境关掉，避免泄露变量
)

logger.info("服务启动 port={}", 8000)   # 用 {} 惰性格式化
logger.warning("重试 {}/{}", 2, 3)
logger.bind(user_id=42).info("命中缓存")  # 结构化上下文

try:
    1 / 0
except ZeroDivisionError:
    logger.exception("计算失败")
```

::: warn `diagnose=False` 是生产默认值
`diagnose=True` 会在异常时打印局部变量，方便调试，但可能把密码、令牌写进日志。生产环境务必关掉。
:::

## 配置：pydantic-settings

```python title="pydantic-settings"
from functools import lru_cache
from pydantic import Field
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    model_config = SettingsConfigDict(
        env_file=".env",
        env_file_encoding="utf-8",
        env_prefix="APP_",
        extra="ignore",
    )

    debug: bool = False
    database_url: str = "sqlite:///app.db"
    workers: int = Field(default=4, ge=1, le=64)
    allowed_hosts: list[str] = ["localhost"]


@lru_cache
def get_settings() -> Settings:
    return Settings()


def main() -> None:
    s = get_settings()
    print(s.workers, s.allowed_hosts)


if __name__ == "__main__":
    main()
```

```text title=".env"
APP_DEBUG=true
APP_WORKERS=8
APP_ALLOWED_HOSTS=["api.example.com","localhost"]
```

| 来源 | 优先级 |
| --- | --- |
| 直接传参 `Settings(workers=2)` | 最高 |
| 环境变量 | 高 |
| `.env` 文件 | 中 |
| 默认值 | 最低 |

## 定时任务：APScheduler

```python title="APScheduler"
from apscheduler.schedulers.blocking import BlockingScheduler
from apscheduler.triggers.cron import CronTrigger


def sync_orders() -> None:
    print("同步订单")


sched = BlockingScheduler(timezone="Asia/Shanghai")
sched.add_job(sync_orders, CronTrigger(hour=2, minute=0), id="sync")
sched.add_job(sync_orders, "interval", minutes=30)
sched.start()
```

| 触发器 | 用途 |
| --- | --- |
| `cron` | 按时刻（每天 2 点） |
| `interval` | 固定间隔 |
| `date` | 一次性 |

::: note 单进程才用 BlockingScheduler
多实例部署时进程内调度会让任务重复执行。这种场景应该用外部调度（Celery beat、系统 cron、Kubernetes CronJob），进程内调度只适合单实例。
:::

## 序列化与校验

| 库 | 用途 |
| --- | --- |
| `orjson` | 最快的 JSON 库 |
| `msgspec` | 高性能序列化 + 校验 |
| `dataclasses`（标准库） | 轻量数据类 |
| `attrs` | 比 dataclass 更早、功能更多 |

```python title="orjson 与 dataclass"
import dataclasses
import orjson


@dataclasses.dataclass(slots=True)
class Point:
    x: float
    y: float


p = Point(1.0, 2.0)
print(orjson.dumps(dataclasses.asdict(p)))
print(orjson.loads(b'{"a": 1}'))
```

::: tip orjson 的注意点
`orjson.dumps` 返回 `bytes` 而不是 `str`；默认不支持 `NaN`/`Infinity`，也不支持非字符串键。追求极致性能才换，普通场景标准库 `json` 足够。
:::

## 重试与限流

```python title="tenacity"
from tenacity import (
    retry, stop_after_attempt, wait_exponential, retry_if_exception_type
)
import httpx


@retry(
    retry=retry_if_exception_type(httpx.TransportError),
    stop=stop_after_attempt(4),
    wait=wait_exponential(multiplier=0.5, max=8),
    reraise=True,
)
def fetch(url: str) -> dict:
    r = httpx.get(url, timeout=5)
    r.raise_for_status()
    return r.json()
```

::: warn 重试要区分错误类型
只对网络抖动、5xx、超时重试；对 4xx（参数错、没权限）重试只会浪费时间。指数退避 + 上限次数是标配，避免把对方打挂。
:::

## 小结

- 命令行工具用 `typer`，类型注解直接变成参数校验和帮助文档。
- 交互式输出用 `rich`，表格、进度条、树形结构都能直接生成。
- 日志用 `loguru`，生产关掉 `diagnose`。
- 配置用 `pydantic-settings`，优先级是入参 > 环境变量 > `.env` > 默认值。
- 进程内定时任务只适合单实例，多副本部署用外部调度器。
- 注意力集中在少数几个核心库上，工具库换得太频繁反而增加维护成本。
- 标准库 `logging` / `argparse` / `json` 足够覆盖多数场景，第三方包是在痛点上补强，而不是替代。
