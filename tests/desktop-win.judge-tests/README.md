# 桌面端本机编译器回归

不启动 WinUI，直接链接 `apps/desktop-win/Judge/ProcessRunner.cs`，验证本机 gcc 不依赖用户继承的临时目录：

- 负控：`TEMP / TMP / TMPDIR` 指向不存在的目录且不传新环境，gcc 失败；
- 生产 helper 在工作目录下创建 `tmp`，并把 `TEMP / TMP / TMPDIR` 指过去；
- 同一份失败输入在传入该环境后编译成功，生成程序输出 `5050`。

## 运行

```bat
tests\desktop-win.judge-tests\run-tests.cmd
```

需要本机可用的 gcc（PATH 或 MSYS2 常见安装位置）；找不到时退出码为 2，不把未验证当作通过。
