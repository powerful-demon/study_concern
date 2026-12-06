「容器里的数据去哪了」是新手第一个大坑，而「数据卷和目录挂载怎么选」是老手的第二个。这一章把容器存储的三层讲清楚：可写层、volume、bind mount，以及它们的备份与权限问题。

## 三种存储方式

| 方式 | 位置 | 由谁管理 | 适合 |
| --- | --- | --- | --- |
| 可写层 | `/var/lib/docker/overlay2/...` | Docker | 临时文件，**不要放数据** |
| volume | `/var/lib/docker/volumes/` | Docker | 生产数据、数据库、需要备份 |
| bind mount | 宿主机任意路径 | 你自己 | 开发时挂源码、挂配置 |
| tmpfs | 内存 | 内核 | 敏感临时文件、缓存 |

```bash title="三种挂载"
# volume：Docker 管理的命名卷
docker run -d -v mydata:/var/lib/postgresql/data postgres:17

# bind mount：宿主机绝对路径
docker run -v /srv/app/config:/app/config:ro myapp

# tmpfs：内存文件系统
docker run --tmpfs /run:size=64m myapp
```

`-v` 与 `--mount` 的区别：`-v` 简洁，但路径不存在时会自动创建目录；`--mount` 更明确，路径不存在时直接报错。

```bash title="--mount 的写法"
docker run -d \
  --mount type=volume,src=mydata,dst=/var/lib/postgresql/data \
  --mount type=bind,src=/srv/app/config,dst=/app/config,readonly \
  postgres:17
```

## volume 的生命周期

```bash title="volume 管理"
docker volume create mydata
docker volume ls
docker volume inspect mydata        # 看 Mountpoint
docker volume rm mydata             # 只能删未被使用的
docker volume prune                 # 删所有未使用的（危险）
```

关键行为：

- **`docker rm` 不会删 volume**，数据还在，下次挂同一卷还能用；
- `docker rm -v` 会连带删匿名卷；
- `docker compose down -v` 会删 compose 创建的命名卷；
- 多个容器可以挂同一个卷，用于共享数据。

::: danger 数据卷里的数据同样会丢
volume 的生命周期独立于容器，但**没被任何容器使用的卷会被 `prune` 删掉**，误删 `data-root` 也会一起没。生产数据要么定期备份，要么用外部数据库/对象存储。
:::

## 备份与恢复

volume 的数据在宿主机的 `/var/lib/docker/volumes/<名字>/_data`，但**不要直接复制文件**（权限、SELinux 标签、正在写入都可能出问题）。标准做法是用临时容器挂载同一个卷：

```bash title="备份"
docker run --rm \
  -v mydata:/volume \
  -v "$(pwd)":/backup \
  alpine tar -czf /backup/mydata-$(date +%F).tar.gz -C /volume .
```

```bash title="恢复"
docker run --rm \
  -v mydata:/volume \
  -v "$(pwd)":/backup \
  alpine sh -c \
    "rm -rf /volume/* && tar -xzf /backup/mydata-2026-12-05.tar.gz -C /volume"
```

`rm -rf /volume/*` 之前先确认备份文件真的存在且能解压。

## 权限问题

容器里的进程以某个 uid 运行，它写 bind mount 的目录时用的是**宿主机上的真实 uid**。

```text title="典型报错"
Permission denied: '/app/data' is not writable
```

| 原因 | 处理 |
| --- | --- |
| 目录属主是 root，容器以非 root 运行 | `chown -R 1000:1000 /srv/app/data` |
| 容器以 root 写，宿主机普通用户读不了 | 容器里用 `--user 1000:1000` 或镜像里 `USER app` |
| SELinux 拒绝 | bind mount 加 `:z` 或 `:Z` |

```bash title="常见修复"
# 让容器以宿主机用户身份运行
docker run --user "$(id -u):$(id -g)" -v "$(pwd)":/app myapp

# SELinux 环境下挂载目录
docker run -v /srv/data:/data:z myapp
```

::: tip 数据库不要 bind mount 到宿主机目录
Postgres、MySQL 的 data 目录用 **volume** 更稳：权限、fsync、SELinux 都省心。bind mount 只适合必要的场景，比如在宿主机上直接查看配置文件。
:::

## 只读挂载

```bash title="减小攻击面"
docker run -d \
  --read-only \
  --tmpfs /tmp:size=64m \
  -v app-data:/var/lib/app \
  myapp
```

`--read-only` 让根文件系统只读，应用只能写挂载点与内存盘。很多基础镜像需要 `/tmp` 可写，所以要显式加 `tmpfs`。

## 容器之间共享数据

```bash title="两个容器共享一个卷"
docker run -d --name writer -v shared:/data alpine \
  sh -c "while true; do date >> /data/log; sleep 5; done"
docker run --rm -v shared:/data alpine cat /data/log
```

也可以共享宿主机目录，但要注意权限与并发写。

## 常见问题

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| 重启容器数据没了 | 写在了可写层 | 挂 volume |
| bind mount 后容器里是空的 | 宿主机路径不存在，`-v` 自动建了空目录 | 先确认宿主机路径 |
| 容器启动报权限错误 | uid 不匹配 | `--user` 或 `chown` |
| 修改配置文件「没生效」 | 挂载的是旧文件，容器缓存了 | 重启容器或改应用热加载 |
| 磁盘越用越大 | 卷与镜像堆积 | `docker system df`、整理 |

## 小结

- 可写层随容器消失，数据必须挂 volume 或 bind mount；
- volume 由 Docker 管理，适合生产数据；bind mount 适合开发与配置；
- `docker rm` 不删 volume，`prune` 会；
- 备份用临时容器 + tar，不要直接复制 `_data`；
- 权限问题的根源是 uid 不匹配，用 `--user`、`chown` 或 `:z`；
- 生产尽量 `--read-only` + tmpfs + 明确的卷。

下一章讲网络：容器怎么互相找到对方。
