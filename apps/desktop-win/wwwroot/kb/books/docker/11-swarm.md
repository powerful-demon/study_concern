## Swarm 集群

Compose 把容器全放在一台机器上：这台机器一挂服务全挂，流量涨了也只能手工起副本。Swarm 模式是 Docker Engine 自带的集群能力，不用装额外组件，几台装了 Docker 的机器跑几条命令就能组成集群，Compose 文件改几处就能直接部署出去。

判断标准很简单：团队小、服务数量在几十个以内、要的是「多机 + 副本 + 滚动更新 + 自动重启」，Swarm 是成本最低的答案。需要丰富生态（CRD、Operator、服务网格、成熟可观测性栈）、大量第三方集成、以及简历上更容易对上的技能时，选 Kubernetes。

::: note Swarm 仍内置在 Docker 里
Swarm 模式（`docker swarm`）至今是 Docker Engine 的内置功能，不是删掉的实验特性。官方重心转向 Kubernetes 后新特性少、文档更新慢，但调度、覆盖网络、服务发现这些核心能力依然稳定可用。
:::

### 初始化集群与加入节点

```bash title="terminal (manager 节点)"
# --advertise-addr 填该节点对其它节点可达的 IP
docker swarm init --advertise-addr 192.168.10.11

# 输出里给出加入命令，worker 与 manager 各一条
docker swarm join-token worker
docker swarm join-token manager
```

```bash title="terminal (worker 节点)"
docker swarm join \
  --token SWMTKN-1-3f9xa2c7vq-worker-token \
  192.168.10.11:2377
```

```bash title="terminal"
docker node ls
docker info --format '{{.Swarm.LocalNodeState}}'
```

节点名单里的角色与状态：

| 节点 | 角色 | 说明 |
| --- | --- | --- |
| `mgr1` | Leader | 当前 Raft 写入的 leader，故障时自动重新选举 |
| `mgr2` | Reachable | 备用 manager，接受 API 但不写 Raft |
| `mgr3` | Reachable | 第三个 manager，保证多数派 |
| `w1` | Worker | 只跑任务，不参与集群决策 |

两个数字要记住：

- manager 用奇数，通常 3 或 5。Raft 需要多数派（quorum）才能写入，偶数个没有额外收益。
- 3 个 manager 容忍 1 个故障，5 个容忍 2 个；再往上只增加写延迟。

维护节点时先排空再下线：

```bash title="terminal"
docker node update --availability drain w1   # 标记不可调度并迁走任务
docker node update --availability active w1  # 维护完恢复
```

worker 节点自己退出集群用 `docker swarm leave`，manager 节点必须加 `--force`，随后在其它 manager 上执行 `docker node rm w1` 清理记录。

::: warn 控制面端口只对内网开放
Swarm 依赖 2377（集群管理）、7946（节点间通信）、4789（覆盖网络数据面）。这三个端口必须在内网互通，把 2377 暴露到公网等于把控制面交出去。
:::

### 部署服务

`docker service create` 适合快速验证，`docker stack deploy` 适合把 Compose 文件直接搬到集群。

```bash title="terminal"
docker service create \
  --name web \
  --replicas 3 \
  --publish published=8080,target=80 \
  --network front \
  --update-order start-first \
  --update-delay 10s \
  --update-parallelism 1 \
  --limit-memory 256M \
  registry.example.com/shop/web:1.4.2

docker service ls
docker service ps web
docker service logs -f web
```

```yaml title="stack.yaml"
version: "3.8"

services:
  web:
    image: registry.example.com/shop/web:1.4.2
    ports:
      - target: 80
        published: 8080
        mode: ingress
    networks:
      - front
    deploy:
      replicas: 3
      update_config:
        order: start-first
        parallelism: 1
        delay: 10s
        failure_action: rollback
      rollback_config:
        order: stop-first
        parallelism: 1
      restart_policy:
        condition: on-failure
        delay: 5s
        max_attempts: 3
      resources:
        limits:
          cpus: "0.50"
          memory: 256M
    healthcheck:
      test: ["CMD", "wget", "-qO-", "http://127.0.0.1/healthz"]
      interval: 10s
      retries: 3

  agent:
    image: registry.example.com/shop/agent:1.4.2
    deploy:
      mode: global
    networks:
      - front

networks:
  front:
    driver: overlay
    attachable: true
```

```bash title="terminal"
docker stack deploy -c stack.yaml shop
docker stack services shop
docker stack ls
docker stack rm shop
```

坑在这里：`docker stack deploy` 读 Compose 文件，但**只认 `deploy:` 段**。顶层的 `ports`、`depends_on`、`restart` 在 stack 里大多被忽略：端口要写 `target`/`published` 长语法，重启策略要写进 `deploy.restart_policy`。`depends_on` 更是完全不生效，有依赖的服务要自己做重试。

副本与全局模式：

- `--replicas 3`：在可调度节点里挑 3 个位置跑任务，同一个节点可以放多个副本。
- `--mode global`：每个可调度节点各跑一个，适合日志采集、监控 agent 这类「每台机器都要有」的服务。

滚动更新与回滚：

```bash title="terminal"
docker service update \
  --image registry.example.com/shop/web:1.5.0 \
  --update-order start-first \
  --update-delay 5s \
  web

docker service ps web --no-trunc   # 看每个任务的新旧版本与状态
docker service rollback web        # 一次性回到上一个 spec
```

`--update-order` 有两个值：`stop-first` 先停旧再起新，有短暂空窗但省资源；`start-first` 先起新再停旧，业务不中断，但需要额外容量。生产环境常用 `start-first` 配合 `--update-delay`，避免同时重启所有副本。

### 覆盖网络与 routing mesh

```bash title="terminal"
docker network create --driver overlay --attachable shopfront
docker network ls
```

覆盖网络（overlay）基于 VXLAN，把多台主机上的容器接进同一个逻辑二层网络。集群初始化后会自动创建两个网络：

| 网络 | 用途 |
| --- | --- |
| `ingress` | 对外发布端口的默认网络，所有 published 端口都走它 |
| `docker_gwbridge` | 每个节点上把 overlay 接回宿主物理网的桥 |

routing mesh 是 Swarm 的招牌特性：`--publish` 之后，**任意节点**的该端口都能访问服务，哪怕这个节点上没有任何副本。流量先进入目标节点的 ingress 网络，再由内部负载均衡转发到真正运行任务的节点。

```bash title="terminal"
# 从任意节点访问都可以，包括没有副本的节点
curl -s http://192.168.10.13:8080/healthz
```

只想让「有副本的机器」监听端口时，用 host 模式发布：

```bash title="terminal"
docker service create \
  --name web \
  --publish mode=host,target=80,published=8080 \
  registry.example.com/shop/web:1.4.2
```

host 模式少一跳转发，代价是失去「任意节点可访问」，通常要配外部负载均衡器使用。

::: tip 服务发现
同一个 overlay 网络内，服务名就是 DNS 名，`web`、`api` 可以直接互访。Swarm 为每个服务分配 VIP（虚拟 IP）做四层负载均衡；想绕过 VIP 直连具体任务，用 `tasks.<服务名>`。
:::

### secret、config 与存储

```bash title="terminal"
echo "s3cr3t-value" | docker secret create db_password -
docker config create nginx_conf ./nginx/default.conf
docker secret ls
docker config ls
```

```bash title="terminal"
docker service create \
  --name api \
  --secret db_password \
  --config source=nginx_conf,target=/etc/nginx/conf.d/default.conf \
  --mount type=volume,source=apidata,destination=/data \
  registry.example.com/shop/api:1.4.2
```

secret 与 config 存在 manager 的 Raft 日志里，默认加密存储（启用 autolock 后还受额外密钥保护）。挂进容器是 `/run/secrets/<名字>` 与 `/run/configs/<名字>`，不通过环境变量暴露，`docker inspect` 也看不到内容。

存储是 Swarm 的短板：

| 类型 | 行为 | 使用建议 |
| --- | --- | --- |
| `type=volume`（默认 local 驱动） | 卷只存在于任务所在节点 | 无状态服务、本地缓存 |
| `type=bind` | 挂宿主目录，同样只在本节点生效 | 配合 `--constraint` 固定节点 |
| 共享卷驱动（NFS、云盘等） | 需要先装插件 | 有状态服务必须走这条 |

```bash title="terminal"
docker service create \
  --name db \
  --constraint 'node.labels.dc == dc1' \
  --mount type=volume,source=pgdata,destination=/var/lib/postgresql/data \
  postgres:16-alpine
```

坑在这里：Swarm 没有真正的持久卷调度。同一个服务的副本被调度到不同节点时，每个副本各拿一份**新的空卷**。有状态服务要么 `--replicas 1` 加节点约束，要么接 NFS 之类的共享驱动。

### 更新策略与依赖

滚动更新之外，还有几处和 Compose 写法不一样、但每次部署都要用到的地方：

- **更新失败策略**：`failure_action` 设为 `rollback`，某个副本连续起不来时自动退回上一个规格，而不是把集群卡在半更新状态。
- **健康检查参与更新判断**：服务配了 `healthcheck` 后，新任务必须变成 healthy 才算更新成功，否则按 `failure_action` 处理。
- **依赖关系**：`depends_on` 在 stack 里不生效。数据库这类依赖要靠应用自身重试，或者把初始化放进入口脚本。

```bash title="terminal"
# 查看某个服务当前的更新状态与历史
docker service inspect web --format '{{json .UpdateStatus}}'
docker service ps web --filter desired-state=running
```

::: key 任务、容器与服务的区别
service 是声明的期望状态，task 是一次具体的调度实例，task 对应一个容器。`docker ps` 看到的容器名形如 `shop_web.1.abc123`，重启、替换任务时容器会换掉，service 本身不变。
:::

### 局限性

| 局限 | 具体表现 | 对应替代 |
| --- | --- | --- |
| 没有 CRD | 无法扩展 API，没有 Operator 生态 | Kubernetes |
| 扩缩容能力弱 | 没有内置 HPA，只能靠脚本调副本数 | K8s HPA、KEDA |
| 可观测性薄 | 没有内置的指标与事件体系 | Prometheus + K8s 生态 |
| 社区活跃度下降 | 新特性少，集成文档更偏 K8s | K8s 或托管 K8s |
| 多租户与策略弱 | RBAC 粒度粗，缺少准入控制 | K8s RBAC 加 OPA / Gatekeeper |

```bash title="terminal"
# 应急扩缩容只能手工或脚本，K8s 里这是 HPA 自动做的
docker service scale web=6 api=4
```

### 小结

- Swarm 是 Docker Engine 内置的集群模式，适合中小规模、人手少、追求几条命令上线的场景。
- `docker swarm init` 建立集群，worker 与 manager 用不同 token 加入；manager 用奇数个（3 或 5）保证 Raft 多数派。
- 维护节点前先 `docker node update --availability drain`，把任务迁走再关机。
- `docker stack deploy -c` 直接吃 Compose 文件，但只认 `deploy:` 段，端口、重启策略、副本数都要写成 deploy 语法。
- 滚动更新用 `start-first` 加 `--update-delay` 减少空窗，`docker service rollback` 一键回退。
- overlay 网络承载服务间通信；ingress 网络加 routing mesh 让任意节点都能访问已发布端口，host 模式只在本机监听。
- 默认 local 卷固定在单个节点，有状态服务必须配共享存储驱动或节点约束，否则副本各拿一份空卷。
- 生态、自动扩缩容与细粒度策略是 Swarm 的天花板，需要这些能力时就迁到 Kubernetes。
