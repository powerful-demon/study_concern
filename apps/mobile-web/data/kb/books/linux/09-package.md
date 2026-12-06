## 为什么包管理器比 `make install` 更重要

服务器上装软件只有两条路：走包管理器，或者自己动手。前者把「谁装了什么、装了哪个版本、依赖谁」记在数据库里，能回滚、能审计、能批量对齐版本；后者一旦出问题，三个月后你自己也说不清 `/usr/local/lib` 里那堆 `.so` 是谁的地盘。所以日常工作的默认答案永远是包管理器，源码编译只在需要特定编译选项或上游还没打包时才作为例外。

Ubuntu 24.04 LTS（Noble）与 Debian 13（trixie）用 apt，Rocky Linux 10 与 RHEL 10 用 dnf，容器镜像里常见 apk，老牌桌面发行版 Arch 用 pacman。命令名字不同，做的事是同一套：同步索引、解依赖、安装、记录、回滚。先把对照表放进脑子里，跨系统看文档就不会迷路。

## 包管理器对照表

| 发行版 | 高层工具 | 底层工具 | 包格式 | 索引缓存位置 |
| --- | --- | --- | --- | --- |
| Ubuntu / Debian | `apt` | `dpkg` | `.deb` | `/var/lib/apt/lists` |
| Rocky / RHEL / Fedora | `dnf` | `rpm` | `.rpm` | `/var/cache/dnf` |
| Arch / Manjaro | `pacman` | `pacman` | `.pkg.tar.zst` | `/var/lib/pacman/sync` |
| openSUSE | `zypper` | `rpm` | `.rpm` | `/var/cache/zypp` |
| Alpine（容器常用） | `apk` | `apk` | `.apk` | `/var/cache/apk` |

底层工具（dpkg、rpm）只负责「把这个文件包装上去/卸下来」，不做依赖求解；高层工具（apt、dnf）才负责去仓库找依赖。这解释了一个经典现象：`dpkg -i` 报依赖缺失，换成 `apt install ./pkg.deb` 就好了。同理，`rpm -ivh` 缺依赖时必须交给 dnf 处理，`rpm` 只适合查询。

各家的查询命令也一一对应：apt 用 `apt-cache`、`dpkg`，dnf 用 `dnf repoquery` 与 `rpm -q`，pacman 用 `pacman -Qs` 与 `pacman -Ql`，apk 用 `apk info`。真要天天用某一个，记那一套就够；跨发行版写运维脚本时才需要一张总表。

## apt 日常：update 与 upgrade 不是一回事

`apt update` 只刷新「有哪些包、哪个版本」的索引，不动系统上一个文件；`apt upgrade` 才真正按新索引升级已装的包。很多人第一次更新完再查版本没变，就是只做了前者。

```bash title="日常更新与升级"
sudo apt update          # 同步索引，不改动系统
sudo apt upgrade         # 升级已安装的包，不删除任何包
sudo apt full-upgrade    # 升级，必要时允许卸载/新增包
sudo apt list --upgradable
```

`apt upgrade` 碰到必须新装或卸载依赖才能升级的情况会「保留不升」，这在桌面和服务器上都可能留下一个长期不动的包；`apt full-upgrade` 会替你做决定，包括为了升级内核而卸载旧的元包。生产环境上先 `apt list --upgradable` 看一眼再动手，尤其注意内核、systemd、openssl 交叉升级的那一次。

```bash title="安装、卸载与查询"
sudo apt install nginx         # 装
sudo apt install -y nginx      # 不问确认，适合脚本
sudo apt remove nginx          # 卸二进制，保留配置文件
sudo apt purge nginx           # 连配置文件一起删
sudo apt search "http server"  # 在包名和描述里搜
apt show nginx                 # 版本、依赖、大小、维护者
apt list --installed | grep nginx
apt-cache policy nginx         # 候选版本、来源仓库
sudo apt autoremove --purge    # 清理不再被依赖的孤儿包
```

`apt-cache policy` 是最值得养成习惯的一条：它直接告诉你候选版本来自哪个源。第三方源混进来导致版本错乱时，一眼就能看出来；升级「卡住不动」时，看这条也比看一堆报错快。

### 版本锁定

某个包升上去就坏（比如数据库、驱动、被 PPA 顶掉版本的基础库），可以用 `apt-mark hold` 冻结。被 hold 的包在 upgrade 时会被跳过，直到你 unhold。

```bash title="锁定与解锁版本"
sudo apt-mark hold postgresql-16
apt-mark showhold
sudo apt-mark unhold postgresql-16
```

真正的「钉住某个版本」还需要让候选版本可选，例如显式安装带版本号的包名，否则源里一旦换了版本，unhold 后仍是升到最新。RHEL 系对应的是 `dnf versionlock add <包名>`，需要先装 `python3-dnf-plugin-versionlock`。

::: warn hold 只是让 upgrade 跳过，不会阻止别人手动装
`apt-mark hold` 对 `apt install 具体版本` 不设防，也对 `apt full-upgrade` 里被依赖强制拉起的场景不完全保险。关键机器把版本写进配置管理，比单靠 hold 稳。
:::

## 源配置：从 sources.list 到 deb822

Ubuntu 22.04 及以前是 `/etc/apt/sources.list` 一行一个源；**Ubuntu 24.04 起默认改用 deb822 格式**，每个源一个 `/etc/apt/sources.list.d/*.sources` 文件，`sources.list` 只剩一行注释。两种格式 apt 都认，混用也没问题，但新机器上别再往 `sources.list` 里追加，否则下次换镜像你会漏掉 deb822 的文件。

```ini title="/etc/apt/sources.list.d/ubuntu.sources"
Types: deb
URIs: https://mirrors.aliyun.com/ubuntu/
Suites: noble noble-updates noble-backports noble-security
Components: main restricted universe multiverse
Signed-By: /usr/share/keyrings/ubuntu-archive-keyring.gpg
```

`Types: deb` 表示二进制包源，需要源码包再加一行 `deb-src`；`Suites` 对应以前的发行代号（Debian 13 的 `trixie` 与 `trixie-security` 各占一个源）。换国内镜像时只需替换 `URIs`，多个 URI 用空格隔开可以做成「主备」，apt 会按顺序尝试。

```bash title="换镜像与验证源"
sudo cp /etc/apt/sources.list.d/ubuntu.sources ~/ubuntu.sources.bak
OLD='http://archive.ubuntu.com/ubuntu/'
NEW='https://mirrors.tuna.tsinghua.edu.cn/ubuntu/'
sudo sed -i "s|$OLD|$NEW|g" \
  /etc/apt/sources.list.d/ubuntu.sources
sudo apt update
apt-cache policy nginx | head -n 8
```

Debian 13 同理，把 `URIs` 换成 `https://mirrors.tuna.tsinghua.edu.cn/debian/`，`Suites` 写 `trixie trixie-updates trixie-backports`，security 源单独一条指向 `https://mirrors.tuna.tsinghua.edu.cn/debian-security/`。

### 添加第三方源：`signed-by` 是唯一正确姿势

老教程让你 `apt-key add`，或者把公钥直接丢进 `/etc/apt/trusted.gpg.d/`。前一种方式在 apt 2.4 后已被标记为弃用，后一种的问题是那个 keyring 对所有源生效——任何一个源被攻破，都能伪造其他源的包。正确做法是每个第三方源配自己的 keyring，用 `signed-by` 限定它只对这个源有效。

```bash title="添加第三方源（以 Docker 为例）"
sudo install -m 0755 -d /etc/apt/keyrings
curl -fsSL https://download.docker.com/linux/ubuntu/gpg \
  | sudo gpg --dearmor -o /etc/apt/keyrings/docker.gpg
sudo chmod a+r /etc/apt/keyrings/docker.gpg
```

再写源文件。用老的单行格式要带 `signed-by=`，用 deb822 则写 `Signed-By:`，两者不能混在同一个源里。

```bash title="写入第三方源并验证"
echo "deb [arch=amd64 signed-by=/etc/apt/keyrings/docker.gpg] \
https://download.docker.com/linux/ubuntu noble stable" \
  | sudo tee /etc/apt/sources.list.d/docker.list
sudo apt update
```

`gpg --dearmor` 把 ASCII armor 的公钥转成 apt 要的二进制 keyring，路径必须是绝对路径。验证时 `apt update` 不报 `NO_PUBKEY` 就说明 signing key 配对了。

::: danger 不要用 apt-key，也不要 `--allow-unauthenticated`
`apt-key` 已弃用，`--allow-unauthenticated` / `--force-yes` 等于关掉签名校验——那和直接跑来路不明的二进制没有区别。签名过不去就去修 key，不是绕过它。
:::

## dpkg 底层：查文件、查归属、修依赖

apt 报错时经常让 dpkg 出面。dpkg 的用法简单：`-l` 列已装包，`-L` 列某个包装了哪些文件，`-S` 反查某个文件属于哪个包。

```bash title="dpkg 常用查询"
dpkg -l | grep nginx           # 已安装包，第一列是状态
dpkg -L nginx-core             # 这个包装了哪些文件
dpkg -S /etc/nginx/nginx.conf  # 这个文件属于哪个包
dpkg -s openssl                # 看包状态与依赖
dpkg --print-architecture      # 本机的包架构
```

`dpkg -l` 第一列的两位状态码值得记：`ii` 正常安装，`rc` 已卸载但配置残留（`apt purge` 可清），`iU` 半配置，`iF` 半安装。卡在半安装状态的包会让后续所有 apt 操作失败，用 `dpkg --configure -a` 补完。

离线拿到的 `.deb`，`dpkg -i` 装上去十有八九报缺依赖，这是正常现象：dpkg 不解依赖。修法是用 apt 补齐，不要一遍遍重试 `-i`。

```bash title="用 .deb 安装并修复依赖"
sudo dpkg -i ./tool_2.1.0_amd64.deb
sudo apt -f install                # 补装缺失依赖并完成配置
sudo dpkg -l | grep tool           # 确认已进入 ii 状态
```

第二种写法 `sudo apt install ./tool_2.1.0_amd64.deb` 更好，apt 会自己先解依赖，通常不用再来修复那一步。注意路径里要带 `./`，否则 apt 会当成包名去源里找。

## RHEL 系：dnf

Rocky Linux 10 与 RHEL 10 用 dnf5，命令和 dnf 基本一致。仓库定义在 `/etc/yum.repos.d/*.repo`，每个文件里可以有多个 `[repo-id]` 段。

```ini title="/etc/yum.repos.d/internal.repo"
[internal]
name=Internal Mirror
baseurl=https://mirror.example.com/rocky/10/BaseOS/x86_64/os/
enabled=1
gpgcheck=1
gpgkey=file:///etc/pki/rpm-gpg/RPM-GPG-KEY-Rocky-10
```

```bash title="dnf 日常操作"
sudo dnf install nginx -y
sudo dnf localinstall ./tool-2.1.0-1.x86_64.rpm
sudo dnf update                        # 等价 upgrade
sudo dnf provides /usr/sbin/apachectl  # 反查文件属于哪个包
sudo dnf history                       # 事务历史，有 ID
sudo dnf history undo 17               # 撤销第 17 次事务
dnf repoquery --installed nginx        # 查已装包详情
dnf repolist --all                     # 全部仓库及启用状态
sudo dnf config-manager --set-enabled epel
sudo dnf module list nodejs
sudo dnf module enable nodejs:20
```

`dnf history undo` 是 dnf 相对 apt 的明显优势：apt 没有内建的回滚。上生产前 `dnf history` 记下事务号，出问题当场回退。RHEL 官方订阅的机器还有 `subscription-manager status` 和 `subscription-manager repos --list-enabled` 两句话——它管的是「你有没有资格访问这些仓库」，而不是包本身。

模块（module）是 RHEL 系独有的概念：同一个包可以有多个版本流（比如 Node.js 18 与 20），用 `dnf module list nginx` 看可选流，`sudo dnf module enable nginx:1.26` 选定之后再安装。Rocky 10 上很多模块已经并入常规仓库，但碰到「装上去版本不对」时，先 `dnf module list` 看一眼。

## 手动安装方式怎么选

| 方式 | 优点 | 缺点 | 适用 |
| --- | --- | --- | --- |
| `.deb` / `.rpm` | 走系统数据库，能查能卸 | 需自己解依赖，升级要手动 | 厂商只发包文件 |
| snap | 自带依赖、自动更新、沙箱 | 启动慢、`/tmp` 挂载点怪异 | 桌面应用、自动更新工具 |
| flatpak | 依赖统一、沙箱清晰 | 需要额外运行时层 | 桌面 GUI 程序 |
| AppImage | 单文件、免安装 | 不带更新、不带桌面集成 | 尝鲜、临时工具 |
| 源码编译 | 任意编译选项、最新版本 | 不进数据库、升级靠自觉 | 需要特定特性或补丁 |

容器镜像则一律走包管理器：`apk add`（Alpine）、`apt-get install --no-install-recommends`。Dockerfile 里别用 `apt` 而用 `apt-get`，前者的输出格式和进度条不适合日志，官方镜像文档也明确要求。

### 从源码编译的完整流程

源码编译不是黑魔法，就是「配置 → 编译 → 安装」三步。真正容易出事的是最后一步把文件铺到 `/usr/local` 之后，下一次系统升级没人记得那批文件从哪来。

```bash title="源码编译标准流程"
sudo apt install build-essential pkg-config
sudo apt build-dep nginx     # 装构建依赖（需要 deb-src 源）
cd /usr/local/src && tar xf nginx-1.27.0.tar.gz
cd nginx-1.27.0
./configure --prefix=/usr/local/nginx --with-http_v2_module \
  --with-http_ssl_module
make -j$(nproc)
sudo make install
```

`./configure` 通过时会把检测到的编译器和头文件写在末尾汇总里，失败了先看 `config.log`。`make -j$(nproc)` 用满所有核心，编译阶段几乎不可能出错，出错通常是缺 dev 包。`make install` 会往 `--prefix` 里铺文件，装完 `ldconfig` 一次让新装的库被系统认到。

```bash title="用 checkinstall 记录源码安装"
sudo apt install checkinstall
sudo checkinstall --pkgname=nginx-local --pkgversion=1.27.0 \
  --backup=no --deldoc=yes
dpkg -l | grep nginx-local
sudo apt remove nginx-local
```

`checkinstall` 会在 `make install` 时监视文件写入并打包，代价是它替 apt 管的只有文件清单，不会记录正确的依赖关系。结论很直白：能用发行版包就用发行版包，源码编译必须配一份安装记录。

::: note 换镜像后 `apt update` 卡在 Waiting for headers
多半是代理或镜像端 `Connection: keep-alive` 行为和 apt 的 HTTP pipelining 冲突。先在 `apt.conf.d` 里关掉 pipeline，或者换 HTTPS 源，再不行就用 `curl -I` 直接测镜像的 `InRelease` 地址。
:::

## 常见故障与对症处理

```bash title="问题排查命令合集"
sudo lsof /var/lib/dpkg/lock-frontend   # 看谁占着锁
sudo fuser -v /var/lib/dpkg/lock        # 等价
sudo dpkg --configure -a                # 补完半配置的包
sudo apt --fix-broken install           # 修依赖断裂
sudo apt clean && sudo apt update       # 索引坏了重建
```

**`Could not get lock /var/lib/dpkg/lock`**：昨天没退干净的 `apt` 进程、unattended-upgrades 正在跑、或者 cloud-init 在装包。用 `lsof` 确认，能等的就等它跑完；确认是僵尸进程再 `kill`，别一上来就 `rm` 锁文件——锁文件本身几乎不会是坏的。**GPG 签名错误**：`NO_PUBKEY` 说明缺公钥，按上面的 `signed-by` 方式补；`Release file expired` 是系统时间跑偏；`InRelease is not valid yet` 同样是时钟问题，`sudo timedatectl set-ntp true` 之后重试。**依赖冲突**：报 `unmet dependencies` 时先 `apt --fix-broken install`，再考虑卸掉冲突包，最后才降级。源里混了多个发行代号（比如 noble 和 jammy 并存）会让冲突陷入死循环，退回去用 `apt-cache policy` 查每个包的来源。

```conf title="/etc/apt/apt.conf.d/99disable-pipelining"
Acquire::http::Pipeline-Depth "0";
Acquire::http::No-Cache "true";
Acquire::https::Timeout "25";
```

**升级后磁盘被 `/var/cache/apt/archives` 撑满**：`sudo apt clean` 清缓存，`sudo apt autoremove` 清掉旧内核。`/boot` 只有 512MB 的老规矩在容器时代仍适用，一次内核升级就会把它塞满。

::: key 排查顺序比命令本身重要
锁 → 签名 → 索引 → 依赖，这四步是递进的。锁没释放时一切 apt 命令都会失败，签名不对时索引根本拉不下来，索引坏了时依赖解析必然出错。按顺序排，别跳步。
:::

## 小结

- `apt update` 刷索引，`apt upgrade` 才动文件；要允许新增/卸载时用 `full-upgrade`。
- `apt-mark hold` 冻结版本，`showhold` 查看；彻底钉版本要显式装 `包名=版本号`。
- Ubuntu 24.04 起的 deb822 源写在 `/etc/apt/sources.list.d/*.sources`，换镜像只需改 `URIs`。
- 第三方源一律用独立 keyring 加 `signed-by`，`apt-key` 已弃用，永不使用 `--allow-unauthenticated`。
- `dpkg -S` 查文件归属、`dpkg -L` 查包内容；`dpkg -i` 缺依赖用 `apt -f install` 或直接 `apt install ./x.deb`。
- RHEL 系用 `dnf provides` 反查、`dnf history undo` 回滚、`dnf module` 选版本流，仓库在 `/etc/yum.repos.d/`。
- 源码编译三步 configure / make -j$(nproc) / make install，用 `checkinstall` 留下可卸载的记录。
- 四大故障按 锁 → 签名 → 索引 → 依赖 的顺序排查，不要跳步。
