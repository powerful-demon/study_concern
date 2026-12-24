# 桌面端数据库回归

不启动 WinUI，直接链接 `apps/desktop-win/Data/*.cs`，在临时 SQLite 库上验证：

- `GetDoneLevelCount()` 只统计当前用户的 `approved / published` 关卡；
- `retired` 关卡上的历史 `done` 记录迁移后仍保留、但既不计入完成数，也不出现在导出明细；
- 学习路径列表、统一计数器、Markdown 导出概览与明细四者口径一致；
- `published` 计入完成数，`reading` 和其他用户的进度不计入。

## 运行

仓库根目录自带离线 .NET 工具链（`.tools/`）时，直接运行：

```bat
tests\desktop-win.database-tests\run-tests.cmd
```

有真实的 v0.11.3 数据库副本（例如 `.dsh\v0.12-test\user-v0113-copy.db`）时，可追加路径做一次真实迁移回归。测试只操作复制到临时目录的副本，不改原库：

```bat
tests\desktop-win.database-tests\run-tests.cmd .dsh\v0.12-test\user-v0113-copy.db
```

预期真实旧库结果：236 个现行关 → 316 个；原始 `done` 7 行保留（6 行现行 + 1 行 retired）；完成数为 **6 / 316**，导出明细 6 条 `✓ 完成`。
