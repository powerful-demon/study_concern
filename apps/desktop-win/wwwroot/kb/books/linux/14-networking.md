网络问题是 Linux 运维里最"玄"的一类：同样是「连不上」，可能出在 DNS、路由、防火墙、端口监听、应用配置任何一层。这一章给一套**从下往上的诊断顺序**，以及每一层对应的工具。

## 地址与网卡

```bash title="查看网络"
ip -br addr                 # 网卡与地址（简洁）
ip addr show eth0
ip route                    # 路由表
ip -6 addr                  # IPv6
```

| 命令（旧） | 命令（新） | 说明 |
| --- | --- | --- |
| `ifconfig` | `ip addr` | 网卡与地址 |
| `route -n` | `ip route` | 路由表 |
| `netstat -lntp` | `ss -lntp` | 监听端口 |
| `arp -a` | `ip neigh` | ARP 邻居表 |
| `iptables -L` | `nft list ruleset` / `ufw status` | 防火墙规则 |

`net-tools`（`ifconfig`、`netstat`）在很多新发行版里默认不装，直接学 `ip` 和 `ss` 更省事。

```bash title="常用 ip 操作"
sudo ip addr add 192.0.2.50/24 dev eth0     # 临时加地址
sudo ip route add 10.0.0.0/8 via 192.0.2.1  # 临时加路由
sudo ip link set eth0 up / down
```

临时配置重启就没了，持久化配置在 Ubuntu 24.04 用 **Netplan**（`/etc/netplan/*.yaml`），RHEL 系用 **NetworkManager**（`nmcli`）。

```yaml title="/etc/netplan/50-static.yaml"
network:
  version: 2
  ethernets:
    eth0:
      dhcp4: false
      addresses: [192.0.2.50/24]
      routes:
        - to: default
          via: 192.0.2.1
      nameservers:
        addresses: [223.5.5.5, 8.8.8.8]
```

```bash title="应用 Netplan"
sudo netplan try        # 有回滚保护，推荐的写法
sudo netplan apply
```

::: warn netplan apply 断网风险
远程操作时，静态 IP 配错会导致 SSH 断开。用 `netplan try` 会在超时后自动回滚，比 `apply` 安全。
:::

## DNS

```bash title="排查域名解析"
cat /etc/resolv.conf            # 当前使用哪些 DNS（可能是 systemd-resolved 的链接）
resolvectl status               # systemd-resolved 的解析配置
getent hosts example.com        # 走系统解析器（和普通程序一致）
dig +short example.com          # 直接问 DNS
dig @223.5.5.5 example.com      # 指定 DNS 服务器
nslookup example.com
```

`getent hosts` 和 `dig` 的差别很重要：`getent` 走 `/etc/nsswitch.conf`（先查 `/etc/hosts`、再查 DNS），普通的 `curl` 也走这套；`dig` 绕过 hosts 直接问 DNS。**排查时先用 `getent` 确认程序视角**。

```text title="解析顺序（nsswitch）"
hosts: files dns
# 先 /etc/hosts，再 DNS
```

常见问题：`/etc/resolv.conf` 被 NetworkManager/resolved 覆盖、容器里 DNS 是 127.0.0.11、修改 `/etc/hosts` 没生效（有缓存如 `systemd-resolved` 需要 `resolvectl flush-caches`）。

## 监听端口

```bash title="谁在听"
ss -lntp                    # TCP 监听（-l 监听，-n 不解析，-t TCP，-p 进程）
ss -lnup                    # UDP
ss -tn state established | head
ss -s                       # 汇总统计
```

输出里 `0.0.0.0:8080` 表示监听所有网卡，`127.0.0.1:8080` 表示只接受本机访问。**「本机 curl 通、外部连不上」的第一嫌疑就是只监听 127.0.0.1。**

## 防火墙

| 工具 | 发行版 | 背面 |
| --- | --- | --- |
| `ufw` | Ubuntu 默认 | iptables/nftables |
| `firewalld` | RHEL 系默认 | nftables |
| `nftables` | 通用底层 | 内核 netfilter |

```bash title="ufw"
sudo ufw status verbose
sudo ufw allow 22/tcp
sudo ufw allow from 192.0.2.0/24 to any port 3306
sudo ufw enable          # 别忘了先放行 22，否则把自己关在外面
```

```bash title="firewalld"
sudo firewall-cmd --list-all
sudo firewall-cmd --permanent --add-service=http
sudo firewall-cmd --reload
```

```bash title="nftables（直接看规则）"
sudo nft list ruleset
sudo nft list chain inet filter input
```

排查时先用 `ufw status` 或 `firewall-cmd --list-all` 看是不是自己加的规则拦了，再看云厂商的安全组——**云主机的安全组在系统防火墙之外**，两层都要放行。

## 连通性测试

```bash title="分层测试"
ping -c 3 1.1.1.1              # 网络通不通（ICMP）
ping -c 3 example.com          # DNS + 网络（可能被 ICMP 禁）
nc -zv example.com 443         # TCP 端口是否开放
nc -zvu dns.example.com 53     # UDP 端口
curl -v https://example.com    # 完整 HTTP 过程（握手、证书、响应头）
curl -o /dev/null -s -w "%{http_code} %{time_total}\n" https://example.com
traceroute example.com         # 路径与哪一跳断了
mtr -rwc 20 example.com        # 连续 traceroute + 丢包统计
```

`curl -v` 的输出能直接看出问题在第几步：解析、TCP 连接、TLS 握手、发请求、收响应。这比猜快得多。

## 抓包

```bash title="tcpdump"
sudo tcpdump -i any -nn port 443
sudo tcpdump -i eth0 -nn 'host 192.0.2.10 and port 3306' -w db.pcap
sudo tcpdump -i any -nn 'tcp[tcpflags] & tcp-syn != 0'   # 只看 SYN
```

抓到 `.pcap` 后用 Wireshark 打开，或在服务器上 `tcpdump -r db.pcap -nn` 查看。三个常见判断：

| 现象 | 含义 |
| --- | --- |
| 只见 SYN 没 SYN-ACK | 端口没监听、被防火墙丢包、安全组拦截 |
| SYN 后立刻 RST | 端口没监听，或服务拒绝 |
| 握手正常但无应用数据 | 应用层卡住，看 CPU / 日志 |

## 排查顺序

```text title="从下往上"
1. ip addr / ip route    本机地址与路由对不对
2. ping 网关             二层/三层通不通
3. getent hosts 域名     DNS 解析对不对
4. nc -zv 目标端口       四层通不通
5. ss -lntp             本机服务是否在监听、监听在哪个地址
6. ufw / firewall-cmd / 安全组
7. curl -v / tcpdump     应用层问题
8. 应用日志
```

## 代理与内网

```bash title="命令行代理"
export https_proxy=http://127.0.0.1:7890
export no_proxy=localhost,127.0.0.1,.internal
curl -x http://127.0.0.1:7890 https://example.com   # 单次
```

内网访问不通时，先确认有没有路由、需不需要经跳板机（第 15 章的 `ProxyJump`），再看目标机器的防火墙。

## 小结

- 用 `ip` 与 `ss` 替代 `ifconfig` 和 `netstat`；
- 持久化网络配置 Ubuntu 用 Netplan、RHEL 用 NetworkManager；
- DNS 排查先 `getent hosts`，再 `dig`；
- 只监听 `127.0.0.1` 是「外部连不上」的头号原因；
- 系统防火墙和云安全组是两层，都要放行；
- 判断用 `nc` 测端口、`curl -v` 看应用层、`tcpdump` 抓包看 SYN/RST；
- 按「地址 → 路由 → DNS → 端口 → 防火墙 → 应用」的顺序排查。

下一章讲 SSH 与远程管理。
