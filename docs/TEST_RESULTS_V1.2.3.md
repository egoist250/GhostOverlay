# GhostOverlay V1.2.3 测试与验收记录

> 状态：**V1.2.3（2026-12-31 审计修复后）最终测试记录**。本文件记录已实际执行的构建、测试、发布与文档自检结果；自动化通过不等于真实游戏/真实桌面通过，未实机项见 §六。
> 相关：[README](../README.md) · [REQUIREMENTS](REQUIREMENTS.md) · [docs/先读我.md](先读我.md) · [CHANGELOG](../CHANGELOG.md) · [docs/地图核对.md](地图核对.md) · [PRIVACY.txt](../PRIVACY.txt) · [AGENTS.md](../AGENTS.md)。

## 一、记录口径

- **自动化（Debug/Release 冒烟）通过 ≠ 真机/实机通过**。测试运行器是自定义控制台进程内验收；窗口/焦点/托盘/DPI/游戏场景使用进程内模拟或计算断言；真实游戏独占全屏、真实跨进程 Alt+Tab、真实系统托盘、多屏/DPI、ZIP 解压后 GUI 启动等必须在 §六 未实机清单中保留。
- 旧 [`TEST_RESULTS_V1.2.2.md`](history/TEST_RESULTS_V1.2.2.md) 的 20/20 仅适用于 V1.2.2，不作为 V1.2.3 的通过证据。
- V1.2.3 的测试由 `scripts/verify.ps1` / `scripts/publish.ps1` 执行与采集；发布记录来自 `release/release-manifest.json`、`release/SHA256SUMS` 与实际 ZIP 校验。

## 二、环境

| 项目 | 值 |
| --- | --- |
| 操作系统 | Windows x64（Windows NT 10.0.26300.0） |
| 运行时 / SDK | `.NET SDK 10.0.405`（`global.json` 固定 10.0.405、`rollForward=latestFeature`；`scripts/verify.ps1` 校验 `dotnet --version` 完全一致）；`net10.0-windows`；无 NuGet 包依赖 |
| 测试运行器 | 自定义控制台运行器 `tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj`（**不是 `dotnet test`**） |
| 构建命令 | `dotnet build src/GhostOverlay/GhostOverlay.csproj -c Debug` / `dotnet build src/GhostOverlay/GhostOverlay.csproj -c Release`（`scripts/verify.ps1` 内置） |
| 测试命令 | `dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Debug` / `-c Release` |
| 一键门禁 | `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1` |
| 测试日期 / 执行人 / commit | 2026-12-31 / lead + 子代理团队 / HEAD `d5740f4ad7ece45c6fc544b52b15b7ea77784c7a`（发布时工作树干净；见 §五） |
| 预览图输出 | 默认 `samples/previews-20261218/`（`GHOSTOVERLAY_PREVIEW_DIR` 可重定向；`verify.ps1` 重定向到临时目录并清理；仓库不预置 `samples/`） |

**过滤提示**：运行器支持 `GHOSTOVERLAY_ONLY=<子串>` 仅本地调试，会打印“过滤模式（非全量结果）；跳过 N 项”与 `[跳过]` 行；`scripts/verify.ps1` 检测到该环境变量直接报错退出，并校验输出含“失败 0 项”、无“过滤模式”、通过/失败/跳过统计为通过 > 0 / 失败 = 0 / 跳过 = 0。**过滤结果不得写入本表作为全量结果。**

## 三、Debug / Release 结果摘要（已实测）

| 配置 | 构建 | 通过 | 失败 | 跳过 | 退出码 | 备注 |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| Debug | 0 警告 0 错误 | 23 | 0 | 0 | 0 | 20 项既有回归 + 3 项审计回归 |
| Release | 0 警告 0 错误 | 23 | 0 | 0 | 0 | 20 项既有回归 + 3 项审计回归 |

- **测试摘要**：Debug 与 Release 均通过 23 项、失败 0 项、跳过 0 项。
- **测试计数**：Debug 23 通过 / 0 失败 / 0 跳过；Release 23 通过 / 0 失败 / 0 跳过。
- **执行入口**：`powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1`（2026-12-31 实际执行，退出码 0）；`cmd /c publish.bat` 正式发布前再次执行同一门禁并通过。
- **断言变更**：地图笔记断言为 **22 条 / 7 条钥 / 15 条 A–D**（旧 26 条已废弃）；来源记录断言由 122 更新为 **151**；新增审计回归 3 项。
- **测试预览**：Debug/Release 各生成 16 张离线预览 PNG 于临时目录（`GHOSTOVERLAY_PREVIEW_DIR`），不污染工作区 `samples/`。

### 3.1 测试注册清单（`Program.cs` 共 23 个 `Run(...)`）

1. 热键解析
2. 设置校验与界面大小范围/步进/联动
3. 观察式快捷键监视器（单次触发/长按不连跳/暂停只允许恢复）
4. 正式数据库、Atlas 2 资源、50 底图哈希与 119+14 点位（含 22 条笔记、151 来源断言）
5. atlas-adjusted 兼容核对、忽略旧坐标与安全回退
6. 三态证据筛选（确认/排除/未处理）与拟魂提示一致性
7. 查询会话状态（地图/鬼魂独立、暂停、结束调查；切层复位断言）
8. 前台焦点策略（游戏/本应用窗口/其他软件/最小化）
9. 地图选择窗口：中文显示/搜索/结束调查入口
10. 设置窗口滑块/联动/独立微调/最小尺寸与便携配置
11. V2 PanelDock/Anchor/整体缩放/1080p/1440p/4K/超宽屏/混合DPI副屏负坐标
12. V2 Atlas 50 图层/19 套布局×7 物/119+14 点位/灯塔同桌/监狱/枫林/高中三路线
13. V2 纸面面板：Casebook 样式、图例/圈号联动、整行详情、状态保留与 10 次重开
14. V2.1 窗口复用：F6/F7 各 100 次、交替 100 次、图片不重复解码、状态/位置保留与真正释放
15. V2.2 窗口稳定性：关闭 F7 地图 100 次不闪烁/过期快照/关闭 F6 保留 F7/关闭 F7 保留 F10
16. V2.2 Alt+Tab 状态保留：地图/鬼魂/F10 选图/搜索文本/布局步骤/详情滚动/缩放拖动
17. V2.2 F7 延迟激活安全：关闭/Alt+Tab/设置窗口/结束调查/游戏退出/新打开替代旧任务
18. V2.2 交互压力：交替 100 次、F10/F7 交替、Alt+Tab 反复、拖动后关闭另一侧、最小化恢复、游戏退出重启
19. V2 交互回归：F6/F7 各 20 次、F7 每次前台、F6 穿透、F10 选图、焦点不抢回、Anchor 重排
20. V2 截图与合成验收图输出
21. **审计回归：安全与 Atlas 健壮性（SEC-01/02/03/04/07）**（`AuditSecurityTests.cs`）
22. **审计回归：核心交互（F-01/F-02/F-03/F-04）**（`AuditCorrectnessTests.cs`）
23. **审计回归：数据来源/旧称/拟魂提示**（`AuditDataTests.cs`）

**审计回归文件覆盖**：

| 文件 | 入口/覆盖 |
| --- | --- |
| `tests/GhostOverlay.SmokeTests/AuditSecurityTests.cs` | `TestAuditSecurityRegressions`：`TestAuditAtlasMalformedCatalog`、`TestAuditPathSafetyJunction`、`TestAuditPortableSettingsHardLink`、`TestAuditSettingsValidatorNull`、`TestAuditAppLoggerException`（SEC-01/02/03/04/07） |
| `tests/GhostOverlay.SmokeTests/AuditCorrectnessTests.cs` | `TestAuditCorrectnessRegressions`：`TestAuditFocusPolicyDialogHandle`、`TestAuditF01NoGameTrayPauseResume`、`TestAuditF02DialogForeground`、`TestAuditF03MinimizedOwnForeground`、`TestAuditF04TrayOpenWhileMinimized`（F-01…F-04） |
| `tests/GhostOverlay.SmokeTests/AuditDataTests.cs` | `TestAuditDataRegressions`：151 条来源登记完整性（DATA-F1）、DATA-F3 新旧称展示/检索/预览一致、DATA-F4 拟魂提示在搜索词下仍基于证据候选、Preview 页脚文案 |

> 三份 `Audit*Tests.cs` 均已在 `Program.cs` 注册并在 Debug/Release 实际执行通过（第 21–23 项）；**F-05 当前没有自动化 GUI 用例**，其验证为代码修复（`App.xaml.cs` 持有/回写 `_standaloneSettings`）+ 构建通过 + 静态复核，真实 `--ghost-query` 双开设置未实机，见 §四/§六。

## 四、审计修复验证项

> 状态口径：`自动化通过` = 已纳入 23 项并在 Debug/Release 实际通过；`静态/代码复核` = 未做真实 GUI/进程级动态验证；`未实机` = 真实桌面/游戏/远端环境未验证。

| 编号 | 验收要求 | 证据位置 / 验证方式 | 状态 / 结果 |
| --- | --- | --- | --- |
| SEC-01 | 畸形/缺字段/类型异常 Atlas 不崩溃，记录警告并安全降级/回退 | `AtlasOverlayLoader`/`GameDataRepository`；`AuditSecurityTests.TestAuditAtlasMalformedCatalog` + 正式数据库/Atlas 测试 | 自动化通过（多例畸形/重复 key+adjusted/占用 PNG）；诊断窗口真实视觉未实机 |
| SEC-02 | 异常日志完整记录类型/消息/堆栈/内部异常（仅内存），诊断窗口展示；UI 异常限频提示/连续异常有序退出 | `AppLogger`/`DiagnosticsWindow`/`App.xaml.cs`；`TestAuditAppLoggerException` + 代码复核/构建 | 自动化通过（日志/诊断文本）；真实 WPF 异常弹窗与诊断窗口视觉未实机 |
| SEC-03 | 路径安全拒绝重解析点（junction/symlink）与越界 | `PathSafety`；`TestAuditPathSafetyJunction`（真实 junction） | 自动化通过（junction 实测；符号链接因当前环境无管理员权限未单独实测） |
| SEC-04 | 便携配置临时文件安全替换；拒绝硬链接/重解析点；失败回退内存 | `PortableSettingsStore`；`TestAuditPortableSettingsHardLink` + 设置/便携配置回归 | 自动化通过（硬链接/临时文件/正常保存）；符号链接目标未单独实测 |
| SEC-07 | 设置校验空值防御（空 `Shortcuts` 等） | `SettingsValidator`；`TestAuditSettingsValidatorNull` + 设置校验回归 | 自动化通过 |
| F-01 | 无游戏托盘打开鬼魂窗→暂停→恢复后重新显示、不抢焦点、状态保留 | `OverlayController`；`TestAuditF01NoGameTrayPauseResume` | 自动化通过（真实 WPF 窗口 + 模拟前台）；真实系统托盘未实机 |
| F-02 | 对话框期间 Alt+Tab：其他应用前台时面板/对话框不压住；回到对话框/游戏恢复 | `OverlayController`；`TestAuditF02DialogForeground` + 焦点策略回归 | 自动化通过（真实 SettingsWindow + 模拟 `_dialogOpen`/前台 + z-order 实测）；真实 ShowDialog 模态循环与真实跨进程 Alt+Tab 未实机 |
| F-03 | 游戏最小化/无客户区但本应用交互面板在前台时保留面板；恢复后正常布局 | `OverlayController`；`TestAuditF03MinimizedOwnForeground` | 自动化通过（真实 SW 最小化假游戏窗口 + 真实客户区逻辑）；真实 Phasmophobia 独占全屏未实机 |
| F-04 | 游戏已运行但最小化时托盘打开鬼魂查询不闪现/不抢焦点，恢复后显示 | `OverlayController`；`TestAuditF04TrayOpenWhileMinimized` | 自动化通过（快照覆盖 + 真实窗口）；真实托盘/真实进程发现路径未实机 |
| F-05 | `--ghost-query` 独立模式保存设置后二次打开显示新值，取消不回退旧缩放 | `App.xaml.cs`：`_standaloneSettings` 字段持有/回写；构建通过 | 静态/代码复核通过；无自动化 GUI 用例，真实独立模式双开设置未实机（已披露） |
| DATA-F1 | `sources.json` 151 条，缺失 URL 全部补登记并统一归一化 | 数据脚本 + `AuditDataTests` + 正式数据库回归 | 自动化通过（151 条、id 唯一、引用 URL 归一化后缺失 0） |
| DATA-F2 | 50 个路径 / 45 个唯一内容 / 5 对复用口径在文档与校验中一致 | 文档 + `GameDataRepository` 校验文案 + 数据/PNG 测试 | 文档/校验文案已更新；50/50 哈希与 19×7/119+14/22 条断言通过；数据脚本实测 45 唯一哈希 |
| DATA-F3 | 鬼魂正文统一卡片新名（雷兽/达彦），旧称保留检索/兼容；Preview 与主卡一致 | `src/GhostOverlay/Data/ghosts.json`、`PreviewWindow.xaml.cs` + `AuditDataTests`/V2 检索回归 | 自动化通过（旧称/新名均可检索，长文本与预览显示新名） |
| DATA-F4 | 拟魂提示基于证据候选集合，不受搜索词误判 | `GhostQueryWindow.xaml.cs` + `AuditDataTests`/证据回归 | 自动化通过 |
| V-01 | `archive/audit/release/tools/scripts/.github/docs` 排除出默认编译/发布 | `src/GhostOverlay/GhostOverlay.csproj` `DefaultItemExcludes` + 含 `archive/` 工作区构建 | 自动化通过（当前工作区 Debug/Release 构建 0 警告 0 错误） |
| 测试运行器过滤提示 | `GHOSTOVERLAY_ONLY` 时打印“过滤模式（非全量结果）；跳过 N 项”；`verify.ps1` 拒绝过滤、要求失败 0/跳过 0 | `Program.cs`、`scripts/verify.ps1` | 隔离验证通过（build-release 线）；正式全量门禁跳过 0；过滤模式未用于验收 |
| PDB 去除 | 发布 `-p:DebugType=none`；发布目录/ZIP 不含 `.pdb` | `scripts/publish.ps1` 参数 + ZIP 清单/DLL 扫描 | 实测通过（327 条目，无 `.pdb`；DLL 不含 `EmbeddedPortablePdb`/`Egoist`） |
| 发布治理 | `publish.bat`→`scripts/publish.ps1`；先 verify；输出 `release/` 五件产物；正斜杠 ZIP/顶层 `GhostOverlay/`/含 `PRIVACY.txt`；原子替换可重复 | `cmd /c publish.bat` 实际执行；核对 `release-manifest.json`、`SHA256SUMS`、ZIP | 实测通过（327 文件、正斜杠 0 反斜杠、顶层一致、无禁止扩展名/目录、含 `PRIVACY.txt`、SHA-256 与清单一致） |
| 构建/发布可复现 | `PathMap` 固定；重复发布清理旧 staging；不把旧 ZIP 纳入 | build-release 隔离验证 + 本次正式发布 | 隔离验证通过（DLL/EXE/deps 跨路径哈希一致、重复发布无残留）；ZIP 容器因时间戳不保证跨时刻字节一致 |
| CI | `.github/workflows/ci.yml` 使用 Windows + SDK 10.0.405 + `scripts/verify.ps1` | 配置复核 | 配置已落盘；远端 GitHub Actions 未运行（未实机） |
| 文档/补丁 | README/CHANGELOG/REQUIREMENTS/DEVELOPMENT/DATA_SCHEMA/ATLAS/先读我/地图核对更新；`changes.diff` 可应用；AGENTS.md 新建 | 文档自检 + `tools/generate_changes_diff.py --output docs/changes.diff` + `git apply --check` | 实测通过（链接检查 0 死链；地图核对 22 行；`changes.diff` 在 V1.2.2 基线 `git apply --check`/应用/树哈希一致；AGENTS.md 已建） |

## 五、发布记录（2026-12-31 实测）

| 项目 | 值 |
| --- | --- |
| ZIP 名称 | `GhostOverlay-v1.2.3-win-x64.zip` |
| ZIP 大小（字节） | `75,849,991`（72.34 MiB） |
| ZIP SHA-256 | `D12B25D6AC4D79EF1A37E74E167797586A1921F96DE1B8D68445639915AFC9D4` |
| ZIP 文件条目数 | `327` |
| 解压目录 | `release/GhostOverlay/`（327 文件） |
| 校验文件 | `release/SHA256SUMS`、`release/release-manifest.json`、`release/README.md` |
| 发布前测试 | Debug 23/23、Release 23/23；失败 0、跳过 0；`release-manifest.json` 的 `testSummary.mode=full` |
| 构建时间（UTC） / commit / SDK | `2026-12-30T20:37:25Z` / HEAD `d5740f4ad7ece45c6fc544b52b15b7ea77784c7a`（`sourceStatus.clean=true`） / `10.0.405` |
| ZIP 内容校验 | 顶层 `GhostOverlay/`；条目全部正斜杠；含 `PRIVACY.txt`；不含 `.pdb`/源码/测试/脚本/文档/便携配置/归档/审计目录；DLL 无嵌入 PDB 标记、无 `Egoist` 路径 |
| 发布时工作区状态 | `release-manifest.json.sourceStatus` 记录 `clean=true`、0 个已修改、0 个未跟踪（发布前已提交全部修复） |

校验命令：`Get-FileHash .\release\GhostOverlay-v1.2.3-win-x64.zip -Algorithm SHA256`（对照 `release/SHA256SUMS` 与 `release-manifest.json`）；Git Bash/WSL 可在 `release/` 下执行 `sha256sum -c SHA256SUMS`。**版本单一来源**为 `src/GhostOverlay/GhostOverlay.csproj` 的 `<Version>1.2.3</Version>`。

## 六、未实机清单（必须保留并逐项确认）

1. **真实 Phasmophobia 独占全屏**：面板显示/激活/焦点归还、F-03 失焦最小化真实触发、独占全屏激活失败提示不强行解锁鼠标；未实机复测。
2. **真实跨进程 Alt+Tab**：游戏 ↔ 外部应用 ↔ 本应用设置/选图对话框之间的前台许可、隐藏/恢复与不抢焦点；自动化使用进程内/模拟窗口，不等于真实 OS 切换。
3. **真实系统托盘**：通知区域图标、菜单项、按住模式/静默/暂停/恢复、自定义快捷键文案、最小化到托盘不闪现（F-01/F-03/F-04 的真实桌面部分）。
4. **多显示器 / 混合 DPI / 负坐标副屏**：100%/150%/200%、1440p/4K/超宽屏的真实窗口物理位置与可读性（仅计算/模拟验证）。
5. **ZIP 解压后的 GUI 启动**：在全新目录解压 `release/GhostOverlay-v1.2.3-win-x64.zip` 后双击 `GhostOverlay.exe` 的首次静默启动、F6/F7/托盘/独立模式（含 F-05 `--ghost-query` 双开设置）实际运行；未实机执行前不得写“发布包 GUI 冒烟通过”。
6. **15 条 A–D 待验证地图笔记**：0.21.1.0 热修后是否仍有效、默认/最小缩放/150% DPI 可读性与遮挡、图例跳转/切层复位后显示；7 条 `钥` 同样未实机验证。
7. **F-05 的真实独立模式设置入口**：`--ghost-query` 保存设置→再次打开→取消的完整 GUI 流程未实机；自动化缺口已披露。
8. **SEC 项的真实攻击面**：符号链接（当前无管理员权限未单独实测）、真实只读目录/权限拒绝等环境组合；自动化用例通过不等于所有部署环境已验证。
9. **CI 远端运行**：`.github/workflows/ci.yml` 已落盘但未在 GitHub Actions 运行。
10. **地图点位/坐标实机一致性**：全部 133 点位为 `accuracy=schematic`、`gameVerified=false` 的示意图坐标，未实机核对与真实游戏位置的一致性；旧 26 条已废弃，不得按旧“画室/楼梯下方”等验收。

## 七、文档与交付线自检记录

- `tools/generate_map_notes_doc.py` 已运行并覆盖 `docs/地图核对.md`：22 条数据行（钥 7、A 6、B 5、C 3、D 1；27 个来源 URL 引用；11 个 mapKey；15 条 `status=待验证`、`checkedThrough=0.21.1.0`、`gameVerified=false`）；生成器重跑幂等。
- `docs/changes.diff` 已由 `tools/generate_changes_diff.py --output docs/changes.diff` 重新生成：在临时 V1.2.2 基线执行 `git apply --check`、`git apply` 并逐文件 SHA-256 比对通过；补丁排除 `archive/`、`docs/audit/`、`release/`、`bin/`、`obj/`、`samples/`、`docs/changes.diff` 自身，包含新增源码/测试/脚本/文档/AGENTS.md 等。
- 文档链接、版本/计数一致性、CHANGELOG 历史保留、旧 26 条残留检查：12+ 份文档相对链接扫描 0 死链；README 不含旧哈希/旧大小；旧 26 条仅出现在“已废弃”说明中；CHANGELOG 历史条目保留。
- `src/GhostOverlay/Data/sources.json` 实测 151 条；50 个 PNG 实测 50 个路径、45 个唯一 SHA-256；`src/GhostOverlay/Assets/Atlas/field-notes.json` 实测 22 条（7 钥 + 15 待验证）；Atlas 17 图/46 主层 + 4 备用层/119+14；`release/GhostOverlay-v1.2.3-win-x64.zip` 327 条目全部正斜杠、顶层 `GhostOverlay/`、含 `PRIVACY.txt`、无 `.pdb`/禁止扩展名/目录、SHA-256 与 `release/SHA256SUMS`/manifest 一致。

## 八、结论口径

- 自动化结果：**Debug 23/23、Release 23/23，失败 0、跳过 0**；发布脚本产物与清单校验通过；自动化通过项与未实机项已分开陈述。
- 真实游戏/真实桌面/CI 远端/独立模式 GUI（F-05）等仍未实机；任何对外声明必须保留 §六 的未实机边界，不得用自动化结果冒充实机验收。
- 发布基于 clean 提交 `d5740f4`（`release-manifest.json.sourceStatus.clean=true`）；随后仅文档/发布记录回填提交与 `v1.2.3` tag 不改变 ZIP 载荷。
