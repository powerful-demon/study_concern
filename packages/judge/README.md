# packages/judge · 判题

W5 状态：**C 语言判题已接入桌面端**（`apps/desktop-win/Judge/`），5 道样例题正解 5/5、错解 5/5、误判 0（本沙箱走本机 gcc 降级；Docker 路径待在正常桌面验证）。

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
| Python | `python:3.12-alpine` | 已实测（A2） |
| C | `gcc:13` | W5 已实现；本沙箱 Docker 权限不足，走本机 gcc 验证了判题链路，Docker 路径待在正常桌面 `docker pull gcc:13` 后验证 |

## W5 实现（C）

- 入口：`apps/desktop-win/Judge/JudgeService.cs`；环境体检 `JudgeEnvironment.cs`；自检 `JudgeSelfTest.cs`。
- Docker 路径是**一个容器编译 + 顺序跑多个用例**：挂载工作目录到 `/work`，
  容器内 `TMPDIR=/work/tmp`（`--read-only` 下仍可写卷），每个用例 `timeout 5s`，
  退出码/输出/耗时写回文件，宿主读回后按「退出码 0 且输出 TrimEnd 后逐字一致」判定。
- 本机降级：同一套 5 s / 64 KB 规则，编译一次、逐个用例喂 stdin；与实验室共用 `ProcessRunner`。
- Docker 不可用不静默：结果页显示「Docker 不可用（原因）· 已降级本机 gcc（LB-5）」。
- 5 道样例题与正解/错解在 `apps/desktop-win/Data/SeedProblems.cs`，冒烟会验证 0 误判。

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
