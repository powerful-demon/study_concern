# packages/judge · 判题

首版判题直接调用本机 Docker，参数已在 M0/A2 验证（点击到输出 377 ms）。

## 固定参数（不可改）

```
docker run --rm --network none --user 65534:65534 --read-only \
  --memory 256m --cpus 1 --pids-limit 64 \
  -v "<workDir>:/work" python:3.12-alpine python /work/main.py
```

| 参数 | 值 | 原因 |
| --- | --- | --- |
| 网络 | `--network none` | 防止代码外联 |
| 用户 | 非 root | 降权 |
| 根文件系统 | `--read-only` | 防写入 |
| 内存 | 256m（Java 512m） | 防 OOM 拖垮宿主 |
| CPU | 1 核 | 防跑满 |
| 进程数 | 64 | 防 fork 炸弹 |
| 超时 | 5 s | 防死循环 |
| 输出 | 截断 64 KB | 防刷屏 |

## 语言镜像

| 语言 | 镜像 | 状态 |
| --- | --- | --- |
| Python | `python:3.12-alpine` | 已实测 |
| C | `gcc:13`（或 `gcc:14`） | W5 接入 |

镜像按需拉取；**第一次运行前必须预拉**，否则 5 秒超时会先被拉镜像吃掉。

## Docker 不可用时

按需求 D2 降级本机直跑，但必须：

1. 明确提示「Docker 不可用，已降级」；
2. 带超时保护；
3. 记录到日志。

## 环境前置（A2 踩坑）

Windows 上 Docker 的命名管道拒绝低完整性令牌。安装向导必须引导用户加入 `docker-users` 组：

```cmd
fix-docker-permission.cmd   :: 见 m0/a2-winui-demo/
```

否则每次判题都要过 UAC。

## 之后放什么

- `images/`：各语言 Dockerfile（需要固定工具链版本时）
- `languages.json`：语言配置（镜像、编译命令、运行命令、超时）
- `cases/`：题目的用例生成脚本
