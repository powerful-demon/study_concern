这一章是查漏补缺用的。前半部分是真实项目里反复出现的问题，中间是面试常问的问题，最后一页是速查表。

## 20 个高频坑

### 镜像与构建

**1. `latest` 部署。** 每次拉到的可能不是同一个镜像，回滚无从谈起。用版本号或 digest。

**2. `COPY . .` 放在装依赖之前。** 改一行代码就重装全部依赖，构建从 30 秒变 5 分钟。先拷 `package*.json` 再拷源码。

**3. 没有 `.dockerignore`。** 把 `node_modules`、`.git`、`dist` 一起发进构建上下文，构建又慢又大。

**4. 删除文件以为能减小镜像。** 删除只是在上面加了一层白障，清理必须和安装在同一个 `RUN` 里。

**5. 用 Alpine 装 glibc 依赖。** `node-gyp`、`sharp` 等原生模块在 musl 上编译失败。换 `debian-slim` 或装兼容层。

### 容器运行

**6. `CMD` 用 shell 形式。** PID 1 是 `sh`，`docker stop` 的 SIGTERM 传不到应用，等 10 秒被强杀。用 exec 形式或加 `--init`。

**7. 容器一启动就退出。** 主进程结束容器就结束。前台运行、看 `docker logs` 与退出码。

**8. 数据写在可写层。** 删容器就丢。数据库、上传文件必须挂卷。

**9. `docker restart` 解决一切。** 现象消失但根因还在。先看日志和退出码。

### 网络与存储

**10. 用了默认 bridge 网络。** 容器之间不能用名字解析。创建自定义网络。

**11. 应用只监听 `127.0.0.1`。** 容器内必须监听 `0.0.0.0` 才能被外部访问。

**12. 只绑 `0.0.0.0` 暴露全部接口。** 数据库类的服务应该只绑内网或本机。

**13. bind mount 后容器里是空的。** 宿主机路径不存在，`-v` 默默建了空目录。先确认路径。

**14. 权限问题。** 容器以非 root 跑，挂载目录属主是 root。用 `--user` 或 `chown`，SELinux 加 `:z`。

### 资源与安全

**15. 不配资源限制。** 一个容器 OOM 或吃满 CPU 拖垮整台机器。至少加 `--memory`、`--cpus`、`--pids-limit`。

**16. 用 root 跑容器。** 镜像里加 `USER`，运行时加 `--read-only`、`--cap-drop`。

**17. 挂载 `docker.sock` 进容器。** 等于把宿主机控制权交出去，CI 场景尤其危险。

### 运维与排查

**18. 日志不轮转。** `json-file` 无限增长，几天后磁盘满，Docker 无法创建新容器。

**19. 只看 `docker ps`。** 已退出的容器才是线索，用 `docker ps -a` 加 `docker inspect` 看退出码与 OOM。

**20. 清理时顺手 `system prune --volumes`。** 把数据卷一起删了。先 `docker system df` 看明白再动手。

::: tip 怎么避免这些坑
靠工具：`.dockerignore`、`docker scout` / Trivy 扫描、`docker compose config` 校验、CI 里的镜像检查、统一的生产 Dockerfile 模板。把检查放进流水线，比背清单有效。
:::

## 面试题

### 基础

**Q：Docker 和虚拟机的区别？**

容器共享宿主机内核，用 namespace 做隔离、cgroup 做资源限制，启动快、开销小但隔离弱；虚拟机通过 Hypervisor 虚拟化硬件、每个 VM 有独立内核，启动慢、开销大、隔离强。

**Q：镜像和容器是什么关系？**

镜像是只读的层叠文件系统加元数据，是模板；容器是镜像加一个可写层和运行中的进程，是实例。删容器不会删镜像，删容器会丢可写层数据。

**Q：Docker 的架构？**

CLI → dockerd（守护进程）→ containerd → runc。构建走 BuildKit，网络与卷由 dockerd 管理。

**Q：镜像为什么分层？**

层可复用、可缓存：多个镜像共享同一层，构建时未变化的层直接命中缓存；容器只在最上面加一个可写层。

**Q：构建缓存怎么命中？**

每条指令生成一层，缓存键基于指令内容与父层摘要；某层失效后，后面所有层都会重新构建。所以把不常变的内容放前面。

### 容器运行

**Q：容器为什么会一启动就退出？**

容器跟着主进程走，主进程退出容器就结束。常见原因是前台命令放到了后台、配置错误、依赖服务未就绪。

**Q：`CMD` 和 `ENTRYPOINT` 的区别？**

`ENTRYPOINT` 是固定的执行程序，`CMD` 提供默认参数，`docker run` 后面的参数会替换 `CMD`。两者组合使用时用 exec 形式。

**Q：`docker stop` 发生了什么？**

向 PID 1 发 SIGTERM，如果 10 秒内没退出就发 SIGKILL。应用没处理 SIGTERM 就会被强杀。

**Q：`--memory` 和 `--memory-swap` 的关系？**

`--memory` 是物理内存上限，`--memory-swap` 是内存加 swap 的总上限；超限触发 OOM Killer。

### 存储与网络

**Q：volume、bind mount、tmpfs 的区别？**

volume 由 Docker 管理、位于 data-root 下，适合生产数据；bind mount 挂宿主机任意路径，适合开发；tmpfs 在内存里，容器停止即消失。

**Q：容器之间怎么互相访问？**

把它们加入同一个自定义网络，用容器名或服务名解析；默认 bridge 网络不支持按名字解析。

**Q：容器访问外部网络需要什么？**

宿主开启 IP 转发与 NAT（`iptables`）规则，Docker 默认配置好；自定义网段冲突时要改 `default-address-pools`。

### 编排与运维

**Q：Compose 和 Kubernetes 的区别？**

Compose 面向单机多容器，适合开发与小规模部署；K8s 面向多机集群，有调度、自愈、弹性伸缩与服务发现。

**Q：如何减小镜像体积？**

小基础镜像、多阶段构建、合并 RUN 并清理缓存、`.dockerignore`、去掉编译工具与文档。

**Q：容器日志怎么处理？**

应用写 stdout，容器用 `local`/`json-file` 并配轮转，集中采集用 Fluent Bit、Promtail 等转发到日志平台。

**Q：容器安全的关键措施？**

非 root 运行、只读根文件系统、最小 capabilities、资源限制、定期重建并扫描镜像、固定 digest、不挂载 docker.sock。

## 速查表

### 镜像

| 命令 | 作用 |
| --- | --- |
| `docker build -t app:1.0 .` | 构建镜像 |
| `docker pull nginx:alpine` | 拉取镜像 |
| `docker images` / `docker image ls` | 列出镜像 |
| `docker history app:1.0` | 看各层 |
| `docker save -o a.tar app:1.0` | 导出镜像 |
| `docker load -i a.tar` | 导入镜像 |

### 容器

| 命令 | 作用 |
| --- | --- |
| `docker run -d -p 8080:80 --name web nginx` | 后台运行并映射端口 |
| `docker ps -a` | 全部容器 |
| `docker logs -f web` | 跟踪日志 |
| `docker exec -it web sh` | 进入容器 |
| `docker inspect web` | 完整信息 |
| `docker stats` | 资源占用 |
| `docker rm -f web` | 强删 |

### 卷与网络

| 命令 | 作用 |
| --- | --- |
| `docker volume ls` | 列出卷 |
| `docker network create app_net` | 创建网络 |
| `docker network inspect app_net` | 看网络详情 |
| `docker run --network app_net ...` | 加入网络 |

### Compose

| 命令 | 作用 |
| --- | --- |
| `docker compose up -d` | 启动 |
| `docker compose down -v` | 停止并删卷 |
| `docker compose logs -f` | 日志 |
| `docker compose config` | 校验并展开配置 |
| `docker compose exec api sh` | 进服务 |

### 排障顺序

```text title="起不来 / 连不上先看这里"
起不来 → docker ps -a → docker logs → docker inspect（退出码/OOM）
        → docker run -it --entrypoint sh 镜像
连不上 → 应用监听地址 → docker port → 自定义网络 → 宿主 curl → 防火墙
磁盘满 → docker system df → du -sh /var/lib/docker/* → prune
内存 OOM → docker stats → inspect OOMKilled → events --filter event=oom
```

## 写在最后

Docker 的知识点其实不多，难的是理解它背后的 Linux：命名空间、cgroup、网络、挂载、信号。

如果你能独立完成下面这件事，这本手册的内容就算真正掌握了：

> 为一个多服务项目写出一份又快又小的多阶段 Dockerfile，用 Compose 在本地一键拉起，构建镜像推到私有仓库，在 CI 里带缓存构建并扫描，部署后用日志、指标与 exec 处理一次真实的线上故障。

从第 1 章读到这里，你已经有了全部素材。剩下的就是动手。
