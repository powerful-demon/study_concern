日志分析、数据清洗、临时统计——这些事用编程语言写会显得很重，用 `grep`、`sed`、`awk` 加上几个小工具就能一行搞定。这一章讲透这三个命令和它们背后的正则。

## 正则表达式基础

三个命令都支持正则，语法基本一致（POSIX BRE/ERE）：

| 写法 | 含义 | 例子 |
| --- | --- | --- |
| `.` | 任意一个字符 | `a.c` 匹配 abc |
| `*` | 前一个字符 0 次或多次 | `ab*c` 匹配 ac、abc |
| `+` | 前一个字符 1 次或多次 | `ab+c` 匹配 abc，不匹配 ac |
| `?` | 前一个字符 0 或 1 次 | `colou?r` |
| `^` `$` | 行首、行尾 | `^ERROR` |
| `[abc]` `[a-z]` | 字符集合与范围 | `[0-9]+` |
| `\b` | 单词边界 | `\broot\b` |
| `\|` 或 `|` | 或（BRE 用 `\|`，ERE 用 `|`） | `(cat|dog)` |
| `(...)` | 分组与捕获 | `([0-9]{1,3}\.){3}` |

`grep` 默认 BRE，`grep -E` 用 ERE；`sed -E` 同理；`awk` 的正则是 ERE。

::: tip 别背，用 grep -o 试
不确定正则对不对，用 `echo '测试字符串' | grep -oE '正则'` 试一下，最直观。
:::

## grep：按内容找行

```bash title="grep 常用选项"
grep "ERROR" app.log                 # 含 ERROR 的行
grep -i "error" app.log              # 忽略大小写
grep -n "ERROR" app.log              # 带行号
grep -c "ERROR" app.log              # 统计行数
grep -v "DEBUG" app.log              # 排除匹配的行
grep -E "ERROR|WARN" app.log         # 或
grep -w "root" /etc/passwd           # 全词匹配
grep -A2 -B2 "panic" dmesg.log       # 显示前后 2 行
grep -r "listen 80" /etc/nginx       # 递归搜索目录
grep -rn --include="*.conf" "port" . # 只搜某类文件
grep -oE "([0-9]{1,3}\.){3}[0-9]{1,3}" access.log | sort -u
```

| 选项 | 作用 | 场景 |
| --- | --- | --- |
| `-E` | 扩展正则 | 用 `|`、`+`、`?` |
| `-o` | 只输出匹配部分 | 提取 IP、URL |
| `-r` / `-R` | 递归 | 搜代码仓库 |
| `-l` | 只列文件名 | 找出哪些文件包含 |
| `-q` | 静默，只返回状态 | 脚本里判断 |
| `-F` | 固定字符串 | 含有 `.` `*` 时更快 |
| `--color=auto` | 高亮 | 加进 alias |

## sed：按规则修改文本

`sed` 的工作方式是「逐行读取 → 按脚本处理 → 输出」。

```bash title="sed 最常用的写法"
sed -n '10,20p' file              # 打印 10-20 行
sed -n '/ERROR/,/END/p' file      # 打印两个模式之间的行
sed 's/old/new/' file             # 每行替换第一处
sed 's/old/new/g' file            # 每行替换所有
sed -i.bak 's/old/new/g' file     # 原地修改并留 .bak 备份
sed -E 's/([0-9]+)s/\1 seconds/g' # 捕获组
sed '/^#/d; /^$/d' file           # 删注释行与空行
sed 's/^[[:space:]]*//' file      # 去行首空白
sed -n '5p;10p' file              # 打印多行
```

常用地址写法：

| 地址 | 含义 |
| --- | --- |
| `3p` | 第 3 行 |
| `2,5p` | 第 2 到 5 行 |
| `/re/p` | 匹配正则的行 |
| `/start/,/end/p` | 从匹配 start 到匹配 end |
| `$` | 最后一行 |
| `!` 取反 | `sed '/^#/!d'` 只保留非注释 |

::: warn -i 前先看输出
`sed -i` 直接改文件。先不加 `-i` 跑一遍看输出对不对，再加 `-i.bak` 留备份。`sed -i ''` 是 macOS 的写法，Linux 不需要。
:::

## awk：按列处理与统计

`awk` 的工作方式是「逐行读取 → 按分隔符切字段 → 执行 `{动作}`」，天然适合结构化文本。

```bash title="awk 基础"
awk '{print $1, $3}' file            # 第 1 与第 3 列
awk -F: '{print $1}' /etc/passwd     # 用冒号分隔
awk 'NR>1' file                      # 跳过表头
awk '/ERROR/ {print $0}' app.log     # 带条件的行
awk 'END {print NR}' file            # 统计行数
```

内置变量：

| 变量 | 含义 |
| --- | --- |
| `$0` | 整行 |
| `$1`…`$NF` | 各字段，`$NF` 是最后一个 |
| `NR` | 当前行号（总行数） |
| `NF` | 当前行字段数 |
| `FS` / `OFS` | 输入/输出分隔符 |
| `FILENAME` | 当前文件名 |

### 统计与聚合

```bash title="统计 Nginx 访问日志"
# 状态码分布
awk '{print $9}' access.log | sort | uniq -c | sort -rn

# 每个 IP 的请求数 Top 10
awk '{print $1}' access.log | sort | uniq -c | sort -rn | head -10

# 求平均响应时间（第 10 列为秒）
awk '{sum += $10; n++} END {printf "%.3f\n", sum / n}' access.log

# 按分钟内错误数统计
awk '$9 >= 500 {print substr($4, 2, 17)}' access.log | sort | uniq -c
```

不用管道，`awk` 自己也能聚合：

```bash title="awk 自带 count"
awk '{count[$1]++} END {
  for (ip in count) printf "%8d %s\n", count[ip], ip
}' access.log | sort -rn | head
```

### 格式化输出

```bash title="awk printf 与条件"
# 表格对齐输出
awk 'BEGIN {printf "%-20s %8s\n", "name", "size"}
     {printf "%-20s %8d\n", $1, $5}' files.txt

# 多条件过滤
awk '$9 == 500 && $10 > 2 {print $1, $4, $7}' access.log

# 按列求和
df -h | awk 'NR>1 {print $1, $5}'
```

## 小工具配合

| 命令 | 作用 |
| --- | --- |
| `sort` | 排序（`-n` 数值、`-h` 人类可读大小、`-k2` 按第 2 列、`-r` 逆序） |
| `uniq -c` | 去重并计数（**必须先 sort**） |
| `cut -d: -f1,3` | 按分隔符取列 |
| `tr -s ' '` | 压缩重复字符 |
| `xargs -0 -n1` | 把输入变成参数 |
| `paste` | 合并多列 |
| `column -t` | 输出成对齐的表格 |
| `tee` | 同时写文件与屏幕 |

```bash title="经典流水线"
# 日志中各路径的访问量 Top 10
awk '{print $7}' access.log | sort | uniq -c | sort -rn | head -10

# 去重后按字母排
grep -ohE '[a-z]+@example\.com' mail.txt | sort -u

# 把空格分隔改成逗号分隔
awk '{printf "%s,%s\n", $1, $2}' data.txt

# 找出各目录大小并格式化为表格
du -sh */ | sort -rh | column -t
```

::: tip 该用哪个
**找行**用 `grep`，**改文本**用 `sed`，**按列统计**用 `awk`。三者可以混用：`grep` 筛行 → `awk` 取列 → `sort | uniq -c` 统计，这是最常用的组合。
:::

## 小结

- `grep` 找行，`-E` 用扩展正则，`-o` 提取、`-r` 递归；
- `sed` 按行改文本，`-i` 会直接改文件，先不加 `-i` 看输出；
- `awk` 按列处理，`NR`/`NF`/`$1..$NF` 是核心，`END {}` 里做聚合；
- `sort | uniq -c | sort -rn` 是统计模板，`uniq` 前必须先 `sort`；
- `cut`、`tr`、`xargs`、`column` 能让输出更好看或更好用；
- 组合顺序通常是：筛行 → 取列 → 统计 → 排序。

下一章讲进程与信号：程序跑起来之后，谁在管它。
