SSH 是管理远程 Linux 的唯一日常入口。会用和用好之间差着几步：免密登录、连接别名、端口转发、断线续传，以及一波必须做的安全加固。

## 第一次连接

```bash title="连接"
ssh user@192.0.2.10
ssh -p 2222 user@192.0.2.10        # 自定义端口
ssh user@host 'df -h; uptime'      # 执行一条命令后退出
```

第一次连接会提示确认主机指纹（fingerprint），输入 `yes` 后写入 `~/.ssh/known_hosts`。**指纹突然变了**说明可能换了机器或遭到中间人攻击，先确认再接。

```bash title="生成密钥对"
ssh-keygen -t ed25519 -a 100 -C "laptop@2026"
# 生成 ~/.ssh/id_ed25519（私钥）与 id_ed25519.pub（公钥）
```

`ed25519` 比 RSA 更短更安全，现在的 OpenSSH 都支持。老系统要求 RSA 时用 `ssh-keygen -t rsa -b 4096`。

## 免密登录

把公钥放到服务器的 `~/.ssh/authorized_keys`：

```bash title="用 ssh-copy-id 最省事"
ssh-copy-id user@192.0.2.10
# 或者手动
cat ~/.ssh/id_ed25519.pub | ssh user@host '
  mkdir -p ~/.ssh
  chmod 700 ~/.ssh
  cat >> ~/.ssh/authorized_keys
  chmod 600 ~/.ssh/authorized_keys'
```

```text title="正确的权限（错了会登录失败）"
~/.ssh                 700
~/.ssh/authorized_keys 600
/home/user             755 或 700
```

::: warn 权限过宽会被直接拒绝
`authorized_keys` 是 644、家目录是 777 时，sshd 在默认的 `StrictModes yes` 下会拒绝登录，日志里是 `Authentication refused: bad ownership or modes`。用 `ssh -v` 和服务器的 `/var/log/auth.log` 一起看。
:::

## 配置别名与跳板

`~/.ssh/config` 是提升效率的关键：

```text title="~/.ssh/config"
Host prod
    HostName 192.0.2.10
    User deploy
    Port 22
    IdentityFile ~/.ssh/id_ed25519

Host db
    HostName 10.0.1.20
    User dba
    ProxyJump prod

Host *.internal
    User admin
    ProxyJump prod
    ServerAliveInterval 30
```

有了别名，`ssh prod`、`ssh db` 就够了；访问内网机器自动通过 `prod` 跳转。`ServerAliveInterval 30` 能减少 NAT 设备把空闲连接掐断的问题。

## 端口转发

| 场景 | 命令 | 效果 |
| --- | --- | --- |
| 本地端口 → 远端服务 | `ssh -L 8080:127.0.0.1:80 host` | 访问本机 8080 即访问远端 80 |
| 远端端口 → 本地服务 | `ssh -R 9000:127.0.0.1:3000 host` | 远端 9000 指向本机 3000 |
| 动态代理（SOCKS5） | `ssh -D 1080 host` | 浏览器配 SOCKS5 走远端网络 |

**别用跳板机连数据库**，用 `-L` 把数据库端口转到本地，比开放公网端口安全得多：

```bash title="访问内网 MySQL"
ssh -N -L 13306:db.internal:3306 prod
mysql -h 127.0.0.1 -P 13306 -u app -p
```

`-N` 表示不执行远程命令，只转发。

## 传文件

```bash title="scp 与 rsync"
scp app.tar.gz user@host:/opt/
scp -r ./dist user@host:/var/www/
rsync -avz --progress ./dist/ user@host:/var/www/dist/
rsync -avz --delete ./dist/ user@host:/var/www/dist/
rsync -avz --partial user@host:/data/backup.tar.gz ./
```

`rsync` 只传差异，**部署和备份首选**；`scp` 适合单次小文件。注意 `rsync` 源目录末尾的斜杠：`./dist/` 表示「复制目录内容」，`./dist` 表示「复制目录本身」。

## 服务端配置

```ini title="/etc/ssh/sshd_config.d/99-hardening.conf"
Port 22
PermitRootLogin no
PasswordAuthentication no
PubkeyAuthentication yes
KbdInteractiveAuthentication no
AllowUsers deploy admin
MaxAuthTries 3
ClientAliveInterval 300
ClientAliveCountMax 2
X11Forwarding no
```

改完先检查配置再重载，**不要直接重启**：

```bash title="安全地生效"
sudo sshd -t                     # 先做语法与配置检查
sudo systemctl reload ssh        # 重载（不是 restart）
```

::: danger 改 sshd 前先留着当前会话
改 `sshd_config` 时保留一个已登录的终端不要关。新配置有错或把密钥设错，你能从旧会话里改回来。配置检查通过再重载，最后再开一个新窗口验证能登录。
:::

## 安全清单

| 项目 | 做法 |
| --- | --- |
| 禁用 root 登录 | `PermitRootLogin no` |
| 禁用密码登录 | `PasswordAuthentication no`，只留密钥 |
| 限制来源 | 防火墙只放行办公网 IP |
| 换端口 | 减少扫描日志噪声（不是安全措施本身） |
| 失败拦截 | `fail2ban` 封禁爆破 IP |
| 密钥口令 | 给私钥加 passphrase，用 ssh-agent 缓存 |
| 会话超时 | `ClientAliveInterval` 与 `ClientAliveCountMax` |
| 审计 | 关注 `/var/log/auth.log` 中的失败登录 |
| 端口转发 | 关掉不需要的 `AllowTcpForwarding` |

```bash title="看爆破来源"
sudo grep "Failed password" /var/log/auth.log | tail -20
sudo journalctl -u ssh --since "1 hour ago" | grep -c "Failed"
```

## 常见问题

**`Permission denied (publickey)`**：公钥没放进 `authorized_keys`、权限不对、或 `sshd_config` 里 `PubkeyAuthentication no`、`AllowUsers` 没包含你。

**`Broken pipe` / 连接随机断开**：NAT/防火墙空闲超时。客户端配 `ServerAliveInterval 30`，服务端配 `ClientAliveInterval`。

**`WARNING: REMOTE HOST IDENTIFICATION HAS CHANGED`**：主机指纹变了，确认机器没被换过，再 `ssh-keygen -R host` 删掉旧记录。

**`Too many authentication failures`**：客户端 `ssh-agent` 里的密钥太多。`-o IdentitiesOnly=yes -i 指定私钥` 解决。

**连不上且无日志**：先 `telnet host 22` 或 `nc -zv host 22` 判断是网络不通还是服务没起，再看 `systemctl status ssh`。

## 小结

- 用 `ed25519` 密钥免密登录，`authorized_keys` 权限必须严格；
- `~/.ssh/config` 配置别名与跳板，`ProxyJump` 访问内网；
- `-L` / `-R` / `-D` 三种端口转发，别为了连库开公网端口；
- 部署用 `rsync`，注意源目录末尾斜杠；
- 服务端禁用 root 与密码登录，`sshd -t` 校验后再 reload；
- 保留一个已登录会话再改 sshd 配置；
- 排障顺序：网络通不通 → 服务在不在 → 认证日志。

下一章进入运维进阶：性能分析。
