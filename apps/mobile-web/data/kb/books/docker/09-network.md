容器网络是 Docker 里最容易「玄学」的部分：本机 curl 通、另一个容器连不上、服务起来但宿主访问不了。这一章把网络模型、DNS 解析和排查顺序讲清楚。

## 五种网络驱动

| 驱动 | 用途 | 特点 |
| --- | --- | --- |
| `bridge` | 默认，容器间通信 | 每个容器有独立 IP，NAT 出网 |
| `host` | 直接使用宿主网络 | 没有隔离，性能最好，端口冲突风险 |
| `overlay` | 跨主机通信（Swarm） | 多机容器像在同一网段 |
| `macvlan` | 容器拿到局域网 IP | 适合需要被局域网直接访问的设备模拟 |
| `none` | 无网络 | 纯离线任务 |

```bash title="网络管理"
docker network ls
docker network inspect bridge
docker network create --subnet 10.10.0.0/24 app_net
docker run -d --network app_net --name api myapp
```

## bridge 网络与端口发布

默认的 `bridge` 网络有个重要限制：**容器之间不能用名字互相解析**。要按名字访问，必须用**自定义网络**：

```bash title="自定义网络支持 DNS"
docker network create app_net
docker run -d --network app_net --name db postgres:17
docker run -d --network app_net --name api -e DB_HOST=db myapp
```

现在 `api` 容器里 `ping db`、连 `db:5432` 都能直接通，因为 Docker 在内置 DNS 里注册了容器名。

```bash title="端口发布"
docker run -d -p 8080:80 nginx        # 宿主 8080 → 容器 80
docker run -d -p 127.0.0.1:8080:80 nginx  # 只绑定本机
docker run -d -P nginx                # 随机映射 EXPOSE 的端口
```

| 写法 | 含义 |
| --- | --- |
| `-p 8080:80` | 所有网卡 8080 转发到容器 80 |
| `-p 127.0.0.1:8080:80` | 只有本机可访问，生产更安全 |
| `-p 80/udp` | 指定协议 |

::: warn 「服务在本机通，外部不通」的三大原因
1. 应用只监听 `127.0.0.1`（容器内必须监听 `0.0.0.0`）；
2. 端口绑定在 `127.0.0.1`（上面第二条）；
3. 宿主防火墙 / 云安全组没放行。
:::

## host 与 macvlan

```bash title="host 网络"
docker run --network host nginx
# 容器直接用宿主 80 端口，不需要 -p
```

host 网络没有 NAT 开销，适合对延迟极敏感的场景（如高性能网关）。代价是失去网络隔离，端口必须自己规划。

```bash title="macvlan"
docker network create -d macvlan \
  --subnet=192.168.1.0/24 \
  --gateway=192.168.1.1 \
  -o parent=eth0 lan_net

docker run --network lan_net --ip 192.168.1.50 nginx
```

macvlan 让容器像同一网段的物理机一样被访问。限制：宿主本身通常无法 ping 通 macvlan 容器（这是内核行为），且需要网卡支持混杂模式。

## 容器内 DNS

```bash title="DNS 相关"
docker run --dns 223.5.5.5 --dns-search example.com myapp
docker run --add-host api.internal:10.0.0.8 myapp
cat /etc/resolv.conf
```

- 默认继承宿主的 DNS 配置（Desktop 下是内置 DNS 127.0.0.11）；
- 自定义网络里的容器名由 Docker 内置 DNS 解析；
- 需要解析固定内部域名时用 `--add-host`。

## 排查连通性

按顺序查，不要跳步：

```text title="排查顺序"
1. 容器在不在跑             docker ps
2. 应用有没有监听           docker exec web ss -lntp
3. 监听在哪个地址           0.0.0.0 还是 127.0.0.1
4. 端口有没有发布           docker port web
5. 同网络内能不能通         docker exec api nc -zv db 5432
6. 宿主能不能通             curl -v http://127.0.0.1:8080
7. 防火墙/安全组是否放行
```

```bash title="常用排查命令"
docker exec -it api sh -c "getent hosts db; nc -zv db 5432"
docker logs --tail 50 web
docker inspect web --format '{{json .NetworkSettings.Networks}}' | head
docker run --rm --network app_net nicolaka/netshoot dig db
```

`netshoot` 是一个带 `dig`、`curl`、`tcpdump`、`nmap` 的镜像，临时排障非常好用。

## 网络隔离与组合

```bash title="前后端分离的隔离"
docker network create frontend
docker network create backend

docker run -d --network frontend --name web nginx
docker run -d --network frontend --network backend --name api myapp
docker run -d --network backend --name db postgres:17
```

`web` 和 `db` 不在同一个网络里，互相不可见——这是最小权限的网络实践。

## 常见问题

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| 容器内 `ping db` 不通 | 用了默认 bridge 网络 | 创建自定义网络 |
| 连接被拒绝 `Connection refused` | 服务没监听或端口错 | `ss -lntp` 看监听地址 |
| 宿主 curl 通、外部不通 | 绑定 127.0.0.1 或防火墙 | 改绑定或放行 |
| 两个容器 IP 冲突 | 与内网网段重叠 | 配 `default-address-pools` 或换子网 |
| 容器访问外部超时 | 宿主转发或 DNS 问题 | 查 `sysctl net.ipv4.ip_forward`、DNS |
| host 网络端口被占 | 同端口已有进程 | 换端口或换驱动 |

```ini title="/etc/docker/daemon.json（避免网段冲突）"
{
  "default-address-pools": [
    { "base": "10.200.0.0/16", "size": 24 }
  ]
}
```

公司内网大量使用 `172.17.x.x`（Docker 默认网段）时，很容易冲突，改一下默认网段就行。

## 小结

- bridge 是默认网络，自定义网络才支持容器名解析；
- `-p` 发布端口，需要外部访问就别只绑 `127.0.0.1`；
- host 网络无隔离，适合高性能场景，注意端口规划；
- overlay 用于多机，macvlan 用于拿到局域网 IP；
- DNS 默认继承宿主，自定义网络内用容器名；
- 排查顺序：容器 → 监听 → 地址 → 端口 → 同网通 → 宿主 → 防火墙。

下一章讲 Compose，把多容器应用写成一份文件。
