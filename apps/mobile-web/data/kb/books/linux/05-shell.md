## 脚本是一段被解释的文本

一个 shell 脚本本质是「按顺序交给 bash 执行的命令清单」。门槛很低，坑很多：空格、引号、退出码、`set -e`，任何一样没吃透都会在半夜变成故障。这一章的目标是写出**别人敢放在 cron 和 systemd 里跑**的脚本。

Ubuntu 24.04 / 26.04、Debian 13、Rocky 10 默认都带 bash 5.2。zsh 与 fish 交互更好，但与 bash 有差异，脚本只写 bash。

```bash title="hello.sh"
#!/usr/bin/env bash
# 第一行是 shebang，告诉内核用哪个解释器
echo "hello, $(id -un)"
```

三种执行方式差别很大：

| 方式 | 需要的权限 | 用什么解释器 | 工作目录 / 变量影响 |
| --- | --- | --- | --- |
| `bash script.sh` | 只要可读 | 显式指定的 bash | 子进程执行，父 shell 不受影响 |
| `./script.sh` | 可读 + 可执行（`+x`） | shebang 指定的解释器 | 子进程执行，变量不外泄 |
| `source script.sh` | 只要可读 | 当前 shell | 在当前 shell 里执行，变量、`cd`、`exit` 全部影响当前会话 |
| `. script.sh` | 只要可读 | 当前 shell | 与 `source` 完全相同 |

`./script.sh` 报 `Permission denied` 是没有 `x` 位，`chmod +x script.sh` 即可；shebang 写错会报 `bad interpreter`。`source` 多用于加载函数库或环境变量。

## 变量

```bash title="变量与默认值"
name="ubuntu"          # 等号两边不能有空格
echo "${name}"         # 花括号明确变量边界
echo "$name-24.04"     # 下划线也行，但 - 会被当成字面量
: "${LOG_DIR:=/var/log/app}"
echo "${PORT:-8080}"   # 未设置或为空时用默认值，不修改原变量
echo "${PORT:=8080}"   # 未设置或为空时赋值，会修改原变量
unset PORT
echo "${PORT:?必须设置 PORT}"  # 未设置则报错退出
```

`:-` 只在取值时替换，`:=` 会顺手赋值。两者都把「未设置」和「空串」当成同一件事；要区分用单减号 `${var-default}`。

特殊变量：`$0` 脚本名，`$1` 起是参数，`${10}` 必须带花括号；`$#` 参数个数；`$?` 上条命令退出码；`$$` 当前 shell 的 PID；`$!` 最近的后台进程 PID。`"$@"` 与 `"$*"` 的区别是：

```bash title="args.sh"
#!/usr/bin/env bash
for a in "$@"; do echo "at: [$a]"; done
echo '---'
for a in "$*"; do echo "star: [$a]"; done
```

把脚本用 `bash args.sh "a b" c` 跑一遍：`"$@"` 输出两行，保留参数边界；`"$*"` 只输出一行 `[a b c]`。**永远用 `"$@"`**。

::: key 引号规则
不同引法的展开行为完全不同，这张表是整章的骨架：

| 写法 | 展开内容 | 分词 | 通配符展开 |
| --- | --- | --- | --- |
| `'...'` | 原样，不展开任何东西 | 否 | 否 |
| `"$var"` | 变量、`$(...)`、`$?` 都展开 | 否 | 否 |
| `$(cmd)` | 命令输出 | 是 | 是 |
| `$var` | 变量值 | **是** | **是** |
| `` `cmd` `` | 同 `$(cmd)`，但嵌套时要转义 | 是 | 是 |

此外还有一种 `$'...'`：ANSI-C 引号，支持 `\n`、`\t` 转义，`IFS=$'\n\t'` 就靠它。反引号那行在 Markdown 里需要双反引号包裹才能显示。
:::

## 管道与重定向

```bash title="重定向速查"
cmd > out.log            # 覆盖 stdout
cmd >> out.log           # 追加 stdout
cmd 2> err.log           # 只重定向 stderr
cmd > all.log 2>&1       # stderr 和 stdout 都进同一文件
cmd &> all.log           # bash 简写，同上
cmd 2>&1 > out.log       # 坑：2 先指向旧终端，stdout 才换
sort < input.txt         # 从文件读入 stdin
cmd 2>/dev/null          # 丢弃报错
cmd | tee -a out.log     # 同时写屏幕与文件
```

`2>&1 > file` 与 `> file 2>&1` 顺序不同、效果完全不同：前者 `stderr` 仍打到终端。记住规则——重定向从左到右生效。

`tee` 在需要 `sudo` 写系统文件时特别有用，因为 `sudo echo x > /etc/y` 中重定向是由当前用户 shell 做的：

```bash title="用 tee 写系统文件"
echo 'net.ipv4.ip_forward = 1' | sudo tee /etc/sysctl.d/99-fwd.conf
sudo tee -a /etc/hosts >/dev/null <<'EOF'
10.0.0.5 db.internal
10.0.0.6 cache.internal
EOF
```

here-doc 用 `<<'EOF'`（引号包围分隔符）时内部完全不展开变量，`<<EOF` 则会展开。`<<-` 允许用 Tab 缩进正文，方便嵌在函数里。

::: warn here-doc 的小陷阱
带引号的分隔符里，`$(date)` 不会被求值；不加引号的 `<<EOF` 里 `$HOME` 会被替换，适合生成配置模板。正文里有一行以 `EOF` 开头就会提前结束，所以分隔符尽量用唯一的词。
:::

## 条件判断

```bash title="条件与测试"
if [[ -f /etc/nginx/nginx.conf && -r /etc/nginx/nginx.conf ]]; then
  echo "nginx 配置可读"
fi

[[ "$1" =~ ^[0-9]+$ ]] && echo "参数是纯数字"
[[ "$name" == prod* ]] && echo "生产环境"
[ "$a" -lt "$b" ] && echo "a < b"
[[ -z "$x" ]] && echo "x 为空" || echo "x 非空"
```

`[` 是内建命令，`[[` 是 bash 关键字。`[[` 里 `&&`、`||`、`<`、`>` 不用转义；`==` 右边是通配模式；`=~` 支持扩展正则；**不做分词与通配展开**，所以 `[[ $var == "a b" ]]` 一定安全。`[` 里变量不加引号会报错。

| 构造 | 含义 |
| --- | --- |
| `-e p` / `-f p` / `-d p` | 存在 / 是普通文件 / 是目录 |
| `-r` `-w` `-x` | 当前用户可读 / 可写 / 可执行 |
| `-s p` | 存在且大小不为 0 |
| `-L p` | 是符号链接（断链也成立） |
| `-z s` / `-n s` | 字符串为空 / 非空 |
| `-eq -ne -lt -le -gt -ge` | 整数比较 |
| `==` `!=` `=~` | 字符串相等 / 不等 / 正则匹配 |
| `-nt` `-ot` | 文件修改时间新于 / 旧于 |

数值比较用 `-eq` 这类，不要用 `<`：`[ 10 -lt 9 ]` 才可靠，`[ 10 < 9 ]` 在 `[` 里会被当成重定向。

## 循环

```bash title="for 的四种写法"
for i in 1 2 3; do echo "$i"; done
for i in {1..10}; do echo "$i"; done
for i in $(seq 1 2 10); do echo "$i"; done       # 1 3 5 7 9
for ((i = 0; i < 5; i++)); do echo "$i"; done    # C 风格
for f in /etc/*.conf; do echo "$f"; done          # 通配展开
```

`{1..10}` 是花括号展开，`seq` 是外部命令，大循环里前者更快。`for f in *.log` 无匹配时会原样输出 `*.log`（nullglob 默认关），先 `shopt -s nullglob` 更稳。

逐行读文件是最高频的用法，`IFS=` 用来保留行首行尾空格，`-r` 防止反斜杠被转义：

```bash title="while read"
#!/usr/bin/env bash
while IFS= read -r line; do
  [[ -z "$line" || "$line" == \#* ]] && continue
  echo "处理: $line"
done < /etc/hosts

for pid in $(pgrep -f 'python3 worker.py'); do
  kill -TERM "$pid" && echo "已通知 $pid"
done
```

坑在这里：`cat file | while read` 的循环体在**子 shell** 里执行（管道会 fork），里面改的变量外面看不到。要累积计数就用 `done < file` 或进程替换 `done < <(cmd)`。`until` 是 `while` 的反面，条件为假时继续；`break` 跳出整层，`continue` 跳过本次。

## 函数、返回值与数组

```bash title="函数与数组"
#!/usr/bin/env bash
set -euo pipefail

log() { printf '[%s] %s\n' "$(date +%F' '%T)" "$*"; }

is_valid() {
  local port="$1"          # local 防止污染全局
  ((port > 0 && port < 65536))
}

services=(nginx redis postgres)
log "共 ${#services[@]} 个服务: ${services[*]}"
for s in "${services[@]}"; do
  is_valid 8080 && log "check $s"
done
```

函数的返回值是**退出码**，`return 0` 成功、`return 1` 失败；要返回字符串就 `echo` 出来用 `$(func)` 接。`local` 只在函数内有效。数组：`arr=()` 声明，`arr+=(x)` 追加，`"${arr[@]}"` 展开，`${#arr[@]}` 取长度，`declare -A map=([k]=v)` 是关联数组。

## 严格模式与它的问题

```bash title="严格模式"
set -euo pipefail
IFS=$'\n\t'
```

- `-e`：任何命令返回非零就退出。
- `-u`：引用未定义变量直接报错，避免 `rm -rf "$DIR/"` 变成 `rm -rf /`。
- `-o pipefail`：管道里任意一段失败，整条管道都算失败。
- `IFS=$'\n\t'`：不让读循环在空格处拆词。

`set -e` 有明确例外：命令出现在 `if`、`while` 条件里，或用 `&&`、`||` 连接时**不触发退出**；命令替换里的失败也不会传出（要 `shopt -s inherit_errexit`）。把它当「异常处理」迟早出事，关键步骤自己判断：

```bash title="别指望 set -e"
set -euo pipefail
if ! cd /opt/app; then
  echo "目录不存在" >&2
  exit 1
fi
n=$(ls -1 /opt/app/*.jar 2>/dev/null | wc -l)   # 空目录时不会退出
[[ $n -gt 0 ]] || { echo "没有 jar 包" >&2; exit 2; }
```

## 一个能直接用的模板

下面这个脚本覆盖了参数校验、日志、临时目录清理与 `trap`，照着改就能用：

```bash title="deploy.sh"
#!/usr/bin/env bash
set -euo pipefail
IFS=$'\n\t'

readonly SCRIPT_NAME="$(basename "$0")"
readonly LOG_DIR="${LOG_DIR:-/var/log/deploy}"
GIT_SHA=""
KEEP=5
TMP_DIR=""

usage() {
  cat <<EOF
用法: $SCRIPT_NAME -s <commit-sha> [-k <保留版本数>]
  -s  要部署的 commit
  -k  保留最近几个版本，默认 $KEEP
  -h  显示帮助
EOF
}

log() {
  local level="$1"; shift
  local stamp; stamp="$(date '+%F %T')"
  printf '%s [%s] %s\n' "$stamp" "$level" "$*" >&2
}

cleanup() {
  local rc=$?
  if [[ -n "$TMP_DIR" && -d "$TMP_DIR" ]]; then
    rm -rf -- "$TMP_DIR"
    log INFO "已清理 $TMP_DIR"
  fi
  if ((rc != 0)); then
    log ERROR "脚本异常退出，退出码 $rc"
  fi
  exit "$rc"
}

while getopts ":s:k:h" opt; do
  case "$opt" in
    s) GIT_SHA="$OPTARG" ;;
    k) KEEP="$OPTARG" ;;
    h) usage; exit 0 ;;
    \?) usage >&2; exit 2 ;;
    :) log ERROR "选项 -$OPTARG 缺少参数"; exit 2 ;;
  esac
done

if [[ -z "$GIT_SHA" ]]; then
  usage >&2
  exit 2
fi

mkdir -p "$LOG_DIR"
exec > >(tee -a "$LOG_DIR/deploy.log") 2>&1
trap cleanup EXIT INT TERM

TMP_DIR="$(mktemp -d)"
log INFO "开始部署 $GIT_SHA，临时目录 $TMP_DIR"

tar -C /srv/app -czf "$TMP_DIR/build.tar.gz" --exclude=.git .
git -C /srv/app rev-parse --verify "$GIT_SHA" >/dev/null
log INFO "部署完成"
```

几个要点：`getopts` 只解析短选项，长选项要手写 `case`；`exec > >(tee -a ...) 2>&1` 让后续输出同时进屏幕和日志；`trap cleanup EXIT` 无论成功失败都会执行清理；`rm -rf -- "$TMP_DIR"` 中的 `--` 防止路径以 `-` 开头被当成选项，`-u` 与判空再兜一层底。

## 调试

```bash title="调试与静态检查"
bash -n deploy.sh          # 只做语法检查，不执行
bash -x deploy.sh -s abc   # 打印每条展开后的命令
set -x; ...; set +x        # 只给一段代码开追踪
bash -euxo pipefail deploy.sh
sudo apt -y install shellcheck
shellcheck -S warning deploy.sh
```

`bash -x` 的追踪会混进输出，把 `PS4` 设成带 `BASH_SOURCE` 与 `LINENO` 的格式，每行就能看到文件与行号。shellcheck 能抓「未加引号的变量」「误用 `[`」「不可达代码」等上千类问题，是写 bash 的必备工具，Rocky 上包名是 `ShellCheck`。

::: tip 推荐的本地开发流程
每写完一段就 `shellcheck -S warning`，出错再 `bash -n` 查语法，最后拿真实数据跑。每个 SC 编号都对应一个具体坑，查官方 wiki 比读博客快。
:::

::: note zsh 与 fish 的差异
zsh 兼容大部分 bash 语法，但数组从 1 开始；fish 不是 POSIX shell，`&&`、`$(...)` 都不支持，只能用于交互。**脚本一律 bash**，交互随你。
:::

## 小结

- 脚本开头写 `#!/usr/bin/env bash`；`bash x.sh` 不需要 `x` 位，`./x.sh` 需要，`source` 在当前 shell 里执行。
- 赋值等号两边不能有空格；取值优先 `${var}`；参数用 `"$@"`，绝不用 `"$*"`。
- 变量一定加双引号，只有 `[[ ]]` 里可以放心不加；反引号过时，统一用 `$()`。
- 重定向从左到右生效，所以是 `> file 2>&1` 而不是反过来；写系统文件用 `tee`。
- `[[ ]]` 支持正则、通配、不做分词；数值用 `-eq` / `-lt`，别用 `<`。
- `while read` 要 `IFS= read -r`，管道后是子 shell，变量累积要用 `done < file`。
- `set -euo pipefail` 是底线，但 `if`、`&&`、`||` 里的失败不会触发退出，关键步骤仍要自己判断。
- 调试三件套：`bash -n`、`bash -x`、`shellcheck`；上线脚本必须能被 systemd / cron 无终端运行。
