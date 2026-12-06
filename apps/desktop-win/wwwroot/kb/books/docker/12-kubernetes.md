## 从 Docker 到 Kubernetes

在单机上用 Compose 跑得好好的应用，上线一段时间后开始出问题：主机重启服务全断、流量高峰只能手工加容器、几套环境的配置慢慢漂移。Kubernetes（简称 K8s）解决的是大规模、多机器、长期运行的调度问题。

迁移不是把命令换个名字，而是把「手工启动容器」的思维换成「声明期望状态，让控制器去收敛」。这一章不讲 K8s 全貌，只回答一个问题：已经会 Docker 的人，怎么把现有东西对应过去，以及什么时候**不该**迁。

### 概念对应

| Docker / Compose | Kubernetes | 说明 |
| --- | --- | --- |
| 镜像 | 镜像 | 同一个 OCI 镜像两边都能跑 |
| 容器 | Pod | Pod 是最小调度单位，可含多个容器 |
| `docker run` | Deployment / StatefulSet | 前者管无状态，后者管有状态与稳定标识 |
| `--network` | Service / Ingress | Service 给稳定集群 IP，Ingress 管七层入口 |
| volume / 命名卷 | PersistentVolumeClaim | 按存储类动态申请，与 Pod 生命周期解耦 |
| `compose.yaml` | Helm chart / Kustomize | 模板化与多环境叠加 |
| `restart: always` | 控制器自愈 | 由 kubelet 与控制器重建，不依赖退出码 |
| `HEALTHCHECK` | liveness / readiness 探针 | 前者决定重启，后者决定是否接流量 |
| `.env` 与 `environment` | ConfigMap / Secret | 配置与密钥独立管理、可热更新 |
| `docker service`（Swarm） | Deployment + Service | 副本数写在 `spec.replicas` |

最容易踩的一格是「容器 → Pod」：一个 Pod 可以放多个容器，它们共享同一个网络命名空间（同一个 IP、同一组端口）和挂载的卷。sidecar 模式就建立在这上面，日志采集器、服务网格代理、配置同步器都塞进同一个 Pod 跟主容器用 `localhost` 通信。

::: key Pod 是原子的
Pod 内的容器永远一起调度、一起重启。主容器挂了整个 Pod 会被替换。`localhost:8080` 在 Pod 里访问的是同 Pod 的另一个容器，不是宿主。
:::

### 健康检查的语义差异

Docker 的 `HEALTHCHECK` 只有一个结论：healthy 或 unhealthy，出问题后要不要重建由外部策略决定。K8s 拆成三种探针，语义完全不同：

| 探针 | 失败后果 | 典型用途 |
| --- | --- | --- |
| `readinessProbe` | 从 Service 后端摘除，**不重启** | 启动慢、依赖未就绪、临时过载 |
| `livenessProbe` | 重启容器 | 死锁、进程卡死、无法自愈 |
| `startupProbe` | 启动期间屏蔽其他探针 | 冷启动时间长的 JVM 应用 |

坑在这里：把依赖数据库的检查写进 `livenessProbe`，数据库抖动一下所有 Pod 一起被重启，故障被放大。依赖检查放 readiness，liveness 只判断进程自身是否还活着。

### 从 docker run 到 Pod

```bash title="terminal (原来的跑法)"
docker run -d --name web \
  -p 8080:8080 \
  -e APP_ENV=prod \
  --memory 512m \
  --restart always \
  registry.example.com/shop/web:1.4.2
```

同样的东西在 K8s 里拆成 ConfigMap、Deployment、Service 三个对象：

```yaml title="web-configmap.yaml"
apiVersion: v1
kind: ConfigMap
metadata:
  name: web-config
  namespace: shop
data:
  APP_ENV: prod
  LOG_LEVEL: info
```

```yaml title="web-deployment.yaml"
apiVersion: apps/v1
kind: Deployment
metadata:
  name: web
  namespace: shop
spec:
  replicas: 3
  selector:
    matchLabels:
      app: web
  strategy:
    type: RollingUpdate
    rollingUpdate:
      maxSurge: 1
      maxUnavailable: 0
  template:
    metadata:
      labels:
        app: web
    spec:
      securityContext:
        runAsNonRoot: true
        runAsUser: 10001
      containers:
        - name: web
          image: registry.example.com/shop/web:1.4.2
          ports:
            - containerPort: 8080
          envFrom:
            - configMapRef:
                name: web-config
          resources:
            requests:
              cpu: 100m
              memory: 128Mi
            limits:
              cpu: 500m
              memory: 512Mi
          readinessProbe:
            httpGet:
              path: /readyz
              port: 8080
            initialDelaySeconds: 3
            periodSeconds: 5
          livenessProbe:
            httpGet:
              path: /livez
              port: 8080
            initialDelaySeconds: 15
            periodSeconds: 10
            failureThreshold: 3
          securityContext:
            allowPrivilegeEscalation: false
            readOnlyRootFilesystem: true
            capabilities:
              drop: ["ALL"]
```

同一个 Pod 里多放一个容器的写法（sidecar 代理，与主容器共享网络）：

```yaml title="web-deployment-sidecar.yaml"
spec:
  template:
    spec:
      containers:
        - name: web
          image: registry.example.com/shop/web:1.4.2
          ports:
            - containerPort: 8080
        - name: log-shipper
          image: registry.example.com/ops/fluent-bit:3.1
          args: ["-i", "tail", "-p", "path=/var/log/web/*.log"]
          volumeMounts:
            - name: weblogs
              mountPath: /var/log/web
      volumes:
        - name: weblogs
          emptyDir: {}
```

`log-shipper` 和 `web` 用同一个 `emptyDir` 卷交换日志，`web` 只要把日志写进 `/var/log/web` 即可。两个容器共享网络，`log-shipper` 里访问 `localhost:8080` 就是主容器。

```yaml title="web-service.yaml"
apiVersion: v1
kind: Service
metadata:
  name: web
  namespace: shop
spec:
  type: ClusterIP
  selector:
    app: web
  ports:
    - name: http
      port: 80
      targetPort: 8080
```

```bash title="terminal"
kubectl apply -f web-configmap.yaml
kubectl apply -f web-deployment.yaml
kubectl apply -f web-service.yaml
kubectl -n shop get pods -o wide
kubectl -n shop rollout status deploy/web
kubectl -n shop port-forward svc/web 8080:80
```

几个和 Docker 直觉不一样的地方：

- 没有 `--restart` 选项。Pod 挂了由 ReplicaSet 重建，节点挂了由调度器换个地方。
- Pod 的 IP 会变，Service 的 ClusterIP 不变；服务间用 `web.shop.svc.cluster.local` 这类 DNS 名互访。
- `containerPort` 只是声明，真正对外靠 Service 与 Ingress；`targetPort` 必须等于容器实际监听的端口。
- 配置来自 ConfigMap，改完要 `kubectl rollout restart deploy/web` 才生效，`envFrom` 不会热更新到已运行的容器。

### 迁移路径

顺序不要乱。镜像在 K8s 里跑不起来，后面的编排全是白搭。

1. **让镜像可跑、可配置**：遵循 12-Factor，配置从环境变量读，日志写 stdout/stderr，不把重要数据落在本地容器文件系统，监听 `0.0.0.0` 而不是 `127.0.0.1`，收到 `SIGTERM` 能优雅退出。
2. **固定镜像**：用不可变 tag 或 digest，镜像放在集群节点能访问的私有仓库。
3. **最小验证**：先用一个裸 Pod 或 `kubectl run` 跑起来，确认启动、探针、资源请求没问题。
4. **转成编排对象**：小应用可以先用 `kompose convert` 把 `compose.yaml` 转成 K8s 资源，再手工补齐探针、资源限制与安全上下文。
5. **模板化**：多环境用 Helm chart 或 Kustomize，把镜像 tag、副本数、资源、域名做成参数。

```bash title="terminal"
# 用 kompose 把现有 compose 文件转成 K8s 资源
docker run --rm -v "$PWD":/work -w /work \
  ghcr.io/kompose/kompose:latest convert -f compose.yaml

# 或本地安装 kompose 后直接执行
kompose convert -f compose.yaml --replicas 3 -o ./k8s
kubectl apply -f ./k8s
```

kompose 的产物是起点，不是终点。它不会替你加 `readinessProbe`、不会设置 `securityContext`、也不会把 `depends_on` 变成有意义的启动依赖，这些都要手工补。

```yaml title="values.yaml（Helm 片段）"
image:
  repository: registry.example.com/shop/web
  tag: "1.4.2"

replicaCount: 3

resources:
  requests:
    cpu: 100m
    memory: 128Mi
  limits:
    cpu: 500m
    memory: 512Mi

ingress:
  enabled: true
  host: shop.example.com
```

### 部署与回滚的对照

| 操作 | Compose / Swarm | Kubernetes |
| --- | --- | --- |
| 拉起服务 | `docker compose up -d` | `kubectl apply -f k8s/` |
| 扩缩容 | `docker compose up --scale web=3` | `kubectl scale deploy/web --replicas=3` |
| 更新镜像 | `docker compose up -d --build` | `kubectl set image` 或改 chart 再 apply |
| 查看状态 | `docker compose ps` | `kubectl get pods,svc -o wide` |
| 查看日志 | `docker compose logs -f api` | `kubectl logs -f deploy/api` |
| 进入容器 | `docker compose exec api sh` | `kubectl exec -it deploy/api -- sh` |
| 回滚 | `docker service rollback` | `kubectl rollout undo deploy/web` |
| 校验配置 | `docker compose config` | `kubectl apply --dry-run=server -f k8s/` |

```bash title="terminal"
kubectl -n shop set image \
  deploy/web web=registry.example.com/shop/web:1.5.0
kubectl -n shop rollout status deploy/web
kubectl -n shop rollout undo deploy/web --to-revision=2
kubectl -n shop describe pod web-7c9f8d5b6-x2qkz
```

`describe` 末尾的 Events 是排查 `ImagePullBackOff`、`CrashLoopBackOff`、探针失败的第一入口，信息量通常比只看日志大。

::: warn 不要迁了就跑
K8s 的坑大多不在「能不能跑」，而在网络策略、存储类、镜像拉取凭证、资源配额、节点驱逐。上线前用预发环境跑一遍真实流量。
:::

### 什么时候不适合上 K8s

「生产环境」前面还有一个更重要的问题：值不值得。

- **团队规模**：没有能维护控制面、懂网络与存储的人，K8s 会变成每天的救火现场。托管 K8s 省掉控制面运维，但工作负载、网络、权限的复杂度还在。
- **服务数量**：三五个服务、单机够用，Compose 或 Swarm 明显更省事。K8s 的收益随服务数与节点数放大。
- **流量规模**：需要多副本弹性扩容、频繁滚动发布、多租户隔离时才值得。流量平稳的中小站，一台大机器加反向代理就能撑住。
- **运维成本**：控制面升级、证书轮换、CNI 与 CSI 插件、监控告警栈，都是持续投入。

```bash title="terminal"
# 想先看看 K8s 长什么样，本地起一个单节点集群就够
kind create cluster --name demo
kubectl get nodes
kind delete cluster --name demo
```

开发机上的 Docker Desktop 也自带单节点 K8s，勾选后在 `kubectl` 里就能用，验证 YAML 与探针行为足够了。

::: tip 迁移的真实收益
从 Compose 迁到 K8s，收益不是「更高级」，而是部署方式收敛成声明式：版本可回滚、配置与密钥独立、副本与探针统一。这笔收益换不来投入时，就该先留在 Compose。
:::

### 小结

- K8s 是声明式的：你描述期望状态，控制器负责收敛；Docker 更多是命令式地启动一个容器。
- 最小调度单位是 Pod 而不是容器；多容器 Pod 共享网络命名空间与卷，sidecar 就靠这一点工作。
- `docker run` 对应 Deployment，服务发现对应 Service，七层入口对应 Ingress，卷对应 PVC，配置对应 ConfigMap 与 Secret。
- Docker 的 `HEALTHCHECK` 在 K8s 里拆成 readiness 与 liveness：依赖检查放 readiness，否则依赖抖动会引发集体重启。
- 迁移顺序固定：镜像可跑且遵循 12-Factor → 固定镜像与仓库 → 裸 Pod 验证 → kompose 或手写资源 → Helm / Kustomize 模板化。
- kompose 只是起点，探针、资源限制、安全上下文、网络策略都要手工补齐。
- 团队小、服务少、流量平稳时，Compose 或 Swarm 的投入产出比更高；上 K8s 前先算清运维成本。
