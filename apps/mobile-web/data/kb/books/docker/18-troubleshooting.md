这一章按「现象」组织，每一条都给出从哪看、看什么、下一步做什么。排障的关键不是记命令，而是**按层缩小范围**。

## 总原则：从外到内

```text title="排查顺序"
能不能创建容器？
  → 镜像在不在、有没有拉取权限
容器起来了吗？
  → docker ps 看状态，docker logs 看原因
进程在跑吗？
  → docker top / exec ss -lntp
网络通吗？
  → 监听地址 → 端口发布 → 同网络互通 → 宿主 → 防火墙
资源够吗？
  → docker stats、inspect OOMKilled、df -h
```

## 现象一：容器起不来

```bash title="三步定位"
docker ps -a                      # 看 Exited 状态与退出码
docker logs web --tail 100        # 启动报错
docker inspect web \
  --format '{{.State.ExitCode}} {{.State.OOMKilled}} {{.State.Error}}'
```

| 退出码 | 含义 | 常见原因 |
| --- | --- | --- |
| 1 | 应用错误 | 配置缺失、端口占用、依赖连不上 |
| 127 | 命令不存在 | `CMD` 写错、路径不对 |
| 126 | 无执行权限 | 文件没有 `x`、shebang 错 |
| 137 | SIGKILL | OOM 或手动 kill |
| 143 | SIGTERM | 正常被停止 |

快速进入现场：

```bash title="镜像入口有问题时"
docker run -it --rm --entrypoint sh myapp:1.0
```

## 现象二：容器起来但服务不可用

```bash title="按层查"
docker exec -it web ss -lntp           # 监听在哪
docker port web                         # 端口映射
docker exec -it web wget -qO- localhost:8080/healthz
curl -v http://127.0.0.1:8080/healthz  # 宿主视角
```

最常见的三个原因：

1. 应用监听 `127.0.0.1` 而不是 `0.0.0.0`；
2. 端口没发布或映射错；
3. 宿主防火墙 / 云安全组没放行。

## 现象三：容器之间连不上

```bash title="同网络测试"
docker network ls
docker inspect api --format '{{json .NetworkSettings.Networks}}'
docker run --rm --network app_net nicolaka/netshoot \
  sh -c "getent hosts db; nc -zv db 5432"
```

| 检查 | 结论 |
| --- | --- |
| 两个容器不在同一网络 | 创建共享网络并加入 |
| 用默认 bridge | 名字解析不可用，必须自定义网络 |
| 服务没监听 | 目标容器内部问题 |
| 连上了但报权限错误 | 数据库账号/密码/白名单 |

## 现象四：磁盘满了

```bash title="找空间去哪了"
df -h /var/lib/docker
docker system df -v
sudo du -sh /var/lib/docker/* | sort -h | tail
sudo du -sh /var/lib/docker/containers/*/*-json.log | sort -h | tail
```

| 大头 | 处理 |
| --- | --- |
| 容器日志 | 配 `max-size`，或 `docker logs` 后清空不能用截断 |
| 悬空镜像 | `docker image prune` |
| 构建缓存 | `docker builder prune` |
| 停止的容器 | `docker container prune` |
| 未使用的卷 | 确认后 `docker volume prune` |

::: warn 别直接删文件
`/var/lib/docker` 下的文件由 Docker 管理，手动删除可能让镜像与容器状态不一致。优先用 `prune` 与 `system df`。
:::

## 现象五：CPU 打满

```bash title="定位到容器与进程"
docker stats --no-stream
docker top <容器>
docker exec <容器> top -b -n1 | head -15
```

如果容器内看不到进程，用宿主机：

```bash title="宿主机视角"
pid=$(docker inspect <容器> --format '{{.State.Pid}}')
ps -ef --forest | grep -A5 "$pid"
```

常见原因：死循环、同步阻塞、GC 频繁、定时任务重跑。`--cpus` 只能限制它影响别人的范围，不能解决它本身慢。

## 现象六：内存 OOM

```bash title="确认与处理"
docker inspect <容器> --format '{{.State.OOMKilled}}'
docker events --filter event=oom --since 1h
dmesg -T | grep -i "killed process" | tail
```

| 情况 | 处理 |
| --- | --- |
| 运行时堆上限大于容器内存 | 调小堆（JVM `MaxRAMPercentage`、Node `max-old-space-size`） |
| 真内存泄漏 | 导出堆、分析增长对象 |
| 突发流量 | 加内存限制或扩容 |
| 大量缓存 | 给缓存加容量上限 |

## 现象七：构建失败

```bash title="构建排查"
docker build --progress=plain -t app . 2>&1 | tail -50
docker build --no-cache -t app .         # 排除缓存干扰
```

| 报错 | 原因 |
| --- | --- |
| `COPY failed: file not found` | 构建上下文没包含该文件（`.dockerignore` 或路径大小写） |
| `no space left on device` | 构建缓存或磁盘满 |
| `failed to solve` 网络类 | 基础镜像拉取失败，检查网络与认证 |
| `npm ERR!` 依赖安装 | 版本不兼容、私有源认证 |
| 多架构构建失败 | 平台相关依赖，用 `--platform` 或换基础镜像 |

## 现象八：daemon 本身出了问题

```bash title="看 daemon 日志"
systemctl status docker
journalctl -u docker -n 200 --no-pager
cat /etc/docker/daemon.json | python3 -m json.tool   # 校验 JSON
```

| 现象 | 处理 |
| --- | --- |
| `Cannot connect to the Docker daemon` | daemon 没起、socket 权限 |
| `daemon.json` 写错 | 修正 JSON 后 `systemctl restart docker` |
| 重启 daemon 杀掉了所有容器 | 配 `live-restore: true` |
| 存储驱动报错 | 检查 `data-root` 磁盘与文件系统 |

## 现象九：数据丢了

```bash title="先别删任何东西"
docker volume ls
docker volume inspect <名字>       # 看 Mountpoint
docker inspect <容器> --format '{{json .Mounts}}'
```

| 情况 | 处理 |
| --- | --- |
| 没挂卷 | 数据在可写层，容器删了就没，只能抢救：`docker cp` 前先 `docker commit` |
| 挂错卷 | 找到原卷，挂回去 |
| `compose down -v` | 卷已删，只能从备份恢复 |
| 误删 `data-root` | 从磁盘快照恢复 |

## 小结

- 按「创建 → 启动 → 进程 → 网络 → 资源」的顺序缩小范围；
- 已退出的容器与退出码是最常被忽略的线索；
- 网络问题依次查监听地址、端口发布、同网络互通、宿主、防火墙；
- 磁盘与内存问题先看 `docker system df` 与 OOM 标志；
- 构建失败先看 `.dockerignore` 与磁盘；
- 数据丢了先停下，用 `docker volume inspect` 与 `docker inspect` 还原现场。

下一章讲生态与替代方案。
