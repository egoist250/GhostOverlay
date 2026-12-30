# GhostOverlay V1.2.3 架构与开发约束

> 当前版本 **V1.2.3（2026-12-31 审计修复后）**，基线为 V1.2.2 归档（`archive/GhostOverlay-v1.2.2/`）。本文取代 V1.1.1 旧开发文档中已过期的 `PanelUiMetrics`、`WindowX/WindowY`、`Release/` 清空重建等内容。
> 相关文档：[README](../README.md) · [REQUIREMENTS](REQUIREMENTS.md) · [DATA_SCHEMA](DATA_SCHEMA.md) · [ATLAS_INTEGRATION](ATLAS_INTEGRATION.md) · [先读我](先读我.md) · [地图核对](地图核对.md) · [TEST_RESULTS_V1.2.3](TEST_RESULTS_V1.2.3.md)。

## 一、模块结构

```text
src/GhostOverlay/（主工程；根目录另有 tests/docs/scripts/tools/release/archive）
App.xaml.cs
  ├─ 单实例 Mutex（Local\GhostOverlay.SingleInstance）
  ├─ GameDataRepository.Load → AtlasOverlayLoader（只读 Data/ 与 Atlas；校验/降级/atlas-adjusted 核对）
  ├─ PathSafety（相对路径约束；SEC-03 拒绝重解析点/越界）
  ├─ PortableSettingsStore（默认内存；仅“记住设置”时写 EXE 旁 portable-settings.json；SEC-04 临时文件安全替换）
  ├─ --preview       → PreviewWindow（离线资料/地图/鬼魂/校验预览）
  ├─ --ghost-query   → GhostQueryWindow（独立鬼魂查询；设置入口闭包 F-05）
  ├─ --diagnostics   → DiagnosticsWindow（窗口/DPI/资料库/异常诊断；SEC-02 完整异常展示）
  └─ 正常模式 → OverlayController
        ├─ GameWindowTracker（仅进程名 + Win32 窗口只读信息）
        ├─ KeyboardShortcutMonitor（GetAsyncKeyState 只读轮询按下沿）
        ├─ QuerySession（MapRoundState + GhostQueryState + 显示意图/暂停；切层复位）
        ├─ MapQueryWindow → MapPanelView → FloorPlanView → FieldNotes
        ├─ GhostQueryWindow → GhostCardView（三态证据 + 5 列日志 + 同窗短卡/整行详情）
        ├─ MapSelectorWindow（F10 面板内选图状态；受限高中入口方案）
        ├─ SettingsWindow（界面大小 40%–120%、联动/独立微调、快捷键、显示模式、记住设置、恢复默认位置）
        ├─ TrayIconService（托盘菜单/状态栏；按住模式、静默、暂停文案使用自定义快捷键）
        ├─ PanelDock + GameClientArea + PanelWindowPlacement + PanelDragController
        │     （唯一布局入口 Arrange/Capture；独立可空 Anchor；物理像素客户区；点击穿透；真实拖动捕获）
        ├─ WindowFocusService（前台激活/归还/光标裁剪；F-02 对话框期间 Alt+Tab 前台许可）
        ├─ EvidenceFilter（三态筛选；DATA-F4 拟魂提示基于证据候选集合）
        └─ AppLogger（仅内存日志；SEC-02 记录异常类型/消息/堆栈/内部异常）
```

界面资源：`Integration/Casebook.xaml` + `Assets/Casebook/paper.png`（Resource，编译进程序集）+ `Themes/PaperScrollBars.xaml`；面板 390×362 设计视图由 `Viewbox` 随物理框等比适配。V1.2.1 已删除 `PanelUiMetrics.cs` 与 `WindowX/WindowY`（旧窗口位置/旧缩放实现），当前不存在这些类型；界面大小由 `PanelDock` 与设置滑块统一驱动。

数据/资源流：`src/GhostOverlay/Data/*.json` 与 `src/GhostOverlay/Assets/Atlas/atlas.json`、`base/**/*.png` 随程序复制；`src/GhostOverlay/Assets/Atlas/field-notes.json` 以 `<EmbeddedResource ... LogicalName="GhostOverlay.FieldNotes.json" />` 编译进 `GhostOverlay.dll`，运行时由 `FieldNotes` 读取并按 `image` 相对路径 + `sha256` 匹配楼层；`MapPanelView` 生成图例（`钥` / `A·待验证` 等），`FloorPlanView` 调用 `FieldNotes.Draw` 绘制（24 步环形避让 + 引线）。详见 [DATA_SCHEMA](DATA_SCHEMA.md) 与 [ATLAS_INTEGRATION](ATLAS_INTEGRATION.md)。

## 二、核心不变量

- **无游戏侵入**：不读取/修改游戏内存、不注入 DLL、不挂钩、不模拟输入、不修改游戏文件、不截图/OCR/日志同步、不联网、不遥测；`GameWindowTracker` 仅使用进程名 `Phasmophobia` + 最大可见顶层窗口（不校验可执行路径/签名，属本地同名进程信任假设，SEC-06）；快捷键仅 `GetAsyncKeyState` 观察按下沿。该边界不是零窗口交互：`WindowFocusService` 在取得/归还焦点时会调用 `ShowWindow`、`SetForegroundWindow`、`AttachThreadInput`、`SetFocus`、`ClipCursor(IntPtr.Zero)` 等标准窗口 API（仅本应用取得前台或安全归还时，SEC-05）。
- **默认静默 / 显式打开**：启动不显示面板；玩家按 F6/F7 或托盘菜单打开。**F-01**：无游戏时经托盘显式恢复/显示的面板不被前台轮询误隐藏。
- **状态外置**：`GhostQueryState` 与 `MapRoundState` 由 `QuerySession` 持有，窗口只读写状态引用/回调。F7 开关/关闭按钮、切图、F8 切层、失焦、F9 暂停、界面缩放均不清空证据标记、排除、候选、搜索、仅看候选、已选鬼魂或地图缩放/方案/选中项。只有“重置筛选”（保留当前查看鬼魂）、结束调查（按钮/Ctrl+F12/托盘）或退出（清空全部）清空相应内容。
- **切层复位**：`QuerySession.CycleFloor`/`SetFloor` 与 `MapPanelView.SwitchToPointFloor` 在跨层时复位地图内部缩放/平移（同层开关不重置）；图例跨层跳转保留目标高亮。
- **双窗口并存**：F6/F7 独立开/关；关闭一个只影响对应窗口并返回游戏焦点（若本应用持有焦点且前台安全）；若 F10/设置仍在操作则等待最后一个交互界面关闭；关闭 F7 不使 F6 闪现（V1.2.2 BUG-01/02 保持）。
- **前台策略**：仅游戏前台或本应用地图/鬼魂交互窗口前台（含搜索框、设置/选图对话框）时响应快捷键与保持显示；切到其他软件/Alt+Tab 只隐藏不关闭，切回仅恢复此前开着的面板且不抢焦点。**F-02**：对话框期间 Alt+Tab 的前台许可判定正确，不误把外部应用当允许前台；**F-03**：游戏最小化但本应用交互面板仍在前台时保留面板；**F-04**：最小化到托盘过程不闪现。窗口句柄仅通过 `WindowInteropHelper` 读取，不写入持久化配置。
- **F7 打开/延迟激活**：每次 F7 打开重新进入前台交互状态；延迟重试前重新校验代次/逻辑打开/实例/可见/非模态对话框/前台许可（Alt+Tab 后不抢焦点）；独占全屏激活失败仅日志提示，不强行解锁系统鼠标。
- **暂停**：F9 暂停隐藏全部面板并返回焦点，保留开关意图与状态；仅 F9/托盘可恢复（仍受前台许可约束）。
- **地图交互**：`FloorPlanView` 按实际底图像素尺寸计算内接等比内容矩形，图钉锚点 = 内容矩形左上 + 归一化坐标 × 显示宽高；圆号绘于 `displayX/displayY`（缺失回退 `x/y`），偏移时从真实落点画引线；内部缩放 100%–400%/拖动/复位不改窗口大小；留白、缩放、拖动、DPI 换算不重复乘 DPI。
- **学校规则**：褐石高中受限版未选入口方案不画点、图例为空（也不显示地图笔记）；三方案各 7 件，任何时刻只汇总当前方案；普通版默认正门门厅放大层。
- **地图笔记**：`src/GhostOverlay/Assets/Atlas/field-notes.json` 共 22 条（7 `钥` + 15 条 A–D 待验证）；`FieldNotes.For(floor)` 要求 `ImageStatus=="available"`、`floor.Image` 与 `"Assets/Atlas/" + note.image` 忽略大小写相等、`note.sha256 == floor.Sha256`（忽略大小写）；笔记不计入 7 件计数；`pending`（受限未选方案）时不绘制。改 JSON 后需重建并重跑 `tools/generate_map_notes_doc.py`。
- **界面大小**：设置滑块 40%–120%、步进 5%、默认 50%（1920×1080 下两框各 390×362 物理像素，按客户区与 DPI 钳制）；地图/鬼魂默认联动、可取消独立微调；实时预览、取消恢复、保存提交；不以整窗位图缩放罚没可读性。
- **定位/Anchor**：`PanelDock.Arrange/Capture` 是唯一布局入口；两个独立可空 `Anchor` 初始为空；只有真实拖动超过系统阈值并捕获后松开才写回；普通点击/Show/Hide/Loaded/Tick/切层/筛选/缩放/改窗口尺寸不写位置；整框限制在客户区内；失去捕获取消未提交拖动；双击拖动柄只复位该侧；设置“恢复默认位置”清空两侧 Anchor（不清调查状态）；游戏移动/改尺寸/换屏/DPI/缩放变化按新客户区重排、不累加偏移。
- **便携配置**：仅 `RememberSettings=true` 保存时写 `AppContext.BaseDirectory/portable-settings.json`；不写注册表/AppData/系统目录；写入失败只警告且设置仍内存生效；取消勾选并保存尽力删除旧文件。**SEC-03/04**：拒绝重解析点/硬链接/越界路径；临时文件 + 安全替换。
- **健壮性**：**SEC-01** 加载畸形/缺字段/类型异常 Atlas 不崩溃，记录警告并降级/回退；**SEC-02** 异常日志完整记录类型/消息/堆栈/内部异常（仅内存、字段长度上限）并在诊断界面展示；**SEC-07** 设置校验（空 `Shortcuts` 等 null）不崩溃。
- **数据口径**：数据库/Atlas 目标 0.21.0.1（数据库 1.1.0）；笔记 `checkedThrough=0.21.1.0`、A–D `status=待验证`、`gameVerified=false`；旧 26 条（钥/躲/藏/险）废弃。详见 [DATA_SCHEMA](DATA_SCHEMA.md)。

## 三、快捷键（默认，可自定义）

| 键 | 行为 |
| --- | --- |
| F6 | 打开/关闭地图窗口；未选图先弹出地图选择；关闭保留地图/方案/楼层/缩放/选中项；不写 Anchor |
| F7 | 打开/关闭鬼魂查询窗口；关闭保留全部查询状态；与 F6 独立可并存 |
| F8 | 在当前方案内切换楼层（未选入口方案的受限高中不切层）；跨层复位缩放/平移 |
| F9 | 暂停/恢复全部辅助显示并保留状态；仅 F9/托盘可恢复 |
| F10 | 进入/退出可操作的面板内选图状态；关闭后恢复穿透并归还游戏焦点 |
| Ctrl+F12 | 手动结束调查并清空全部本局状态 |

托盘菜单与状态栏提示使用当前自定义快捷键。快捷键的过滤/观察逻辑与设置校验由 `KeyboardShortcutMonitor`、`SettingsValidator` 负责；`GHOSTOVERLAY_ONLY` 是**测试运行器**的调试过滤环境变量，不是运行期热键功能。

## 四、构建与测试

- 环境：Windows x64；`.NET SDK **10.0.405**`（`global.json` 固定 `10.0.405`，`rollForward=latestFeature`，`allowPrerelease=false`）；无 NuGet 包依赖；WPF `net10.0-windows`。
- 构建与测试命令（**不是 `dotnet test`**，测试为自定义控制台运行器）：

```powershell
dotnet build src/GhostOverlay/GhostOverlay.csproj -c Debug
dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Debug
dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Release
```

- 一键验证：`pwsh ./scripts/verify.ps1`（或 `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1`）——校验 `dotnet --version` 与 `global.json` 完全一致；**拒绝 `GHOSTOVERLAY_ONLY`**（过滤子集不得冒充全量验收）；对 Debug/Release 执行 `dotnet build` + `dotnet run`，要求输出“失败 0 项”、无“过滤模式”、通过/失败/跳过统计满足失败 0/跳过 0/通过 > 0；预览图输出重定向到临时目录并清理。
- 测试运行器：`tests/GhostOverlay.SmokeTests/Program.cs` 为入口（共 **23 项** `Run(...)` 注册：20 项既有回归 + 3 项审计回归）；`V2Tests.cs` 为 V1.2.0–V1.2.2 回归；`AuditSecurityTests.cs`（SEC-01/02/03/04/07）、`AuditCorrectnessTests.cs`（F-01…F-04）、`AuditDataTests.cs`（DATA-F1/F3/F4）为 V1.2.3 审计回归用例，均已接入并实际运行（2026-12-31：Debug/Release 均 23/23 通过、0 失败、0 跳过，详见 [TEST_RESULTS_V1.2.3](TEST_RESULTS_V1.2.3.md)）。`GHOSTOVERLAY_ONLY=<子串>` 仅用于本地调试：会打印“过滤模式（非全量结果）；跳过 N 项”和 `[跳过]` 行，不得作为验收结果；`scripts/verify.ps1` 会拒绝过滤模式。
- 预览图：默认写入 `samples/previews-20261218/`（可用 `GHOSTOVERLAY_PREVIEW_DIR` 重定向）；仓库不预置 `samples/`，运行测试生成，预览图不进入发布包。
- 排除项：`src/GhostOverlay/GhostOverlay.csproj` 的 `DefaultItemExcludes` 已排除 `tests/`、`samples/`、`Backups/`、`archive/`、`audit/`、`release/`、`tools/`、`scripts/`、`.github/`、`docs/`（V-01；源码已迁入 `src/GhostOverlay/`）；`bin/`、`obj/`、`Release/` 由 `.gitignore` 忽略。

## 五、发布（`publish.bat` → `scripts/publish.ps1`）

- `publish.bat` 仅把参数转发给 `scripts/publish.ps1`；**版本单一来源**是 `src/GhostOverlay/GhostOverlay.csproj` 的 `<Version>`（当前 `1.2.3`），ZIP 名、清单与 `release/README.md` 均由该版本生成。旧 `publish.bat` 的“拒绝覆盖 + 写 `Release-1.2.3\` + 根目录 ZIP”行为已废弃。
- 正式发布（默认）流程：
  1. 先执行 `scripts/verify.ps1`（Debug/Release 构建 + 全量冒烟，必须全部通过）；`-SkipTests` 仅本地调试，会在 `release-manifest.json` 的 `testSummary.mode=skipped` 与 `release/README.md` 明确标记，**不能作为正式发布依据**。
  2. `dotnet publish src/GhostOverlay/GhostOverlay.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=none -p:PathMap=<repoRoot>=/_/ -o <staging>`（非单文件、不裁剪、去除 PDB、固定源码路径映射）。
  3. 复制 `PRIVACY.txt`；校验必需文件（`GhostOverlay.exe`/`GhostOverlay.dll`/`deps.json`/`runtimeconfig.json`/`PRIVACY.txt`/`Data/*.json`/`Assets/Atlas/atlas.json`/50 张 PNG）；校验禁止内容（`.pdb`、`.cs`、`.xaml`、`.md`、`.bat`/`.ps1`、`.diff`、`.log`、便携配置、测试程序集，以及 `tests`/`archive`/`samples`/`audit`/`scripts`/`docs`/`release`/`.git`/`.github` 等目录）。
  4. 用 .NET `ZipArchive` 生成 ZIP：条目正斜杠 `/`、顶层 `GhostOverlay/`、UTF-8、Optimal；回读校验条目数与文件数一致、无反斜杠、无越界路径。
  5. 生成 `SHA256SUMS`（`<ZIP大写SHA256>  <ZIP名>`）、`release-manifest.json`（`version`、`commit`、`sdkVersion`、`builtAtUtc`、`configuration=Release`、`runtime=win-x64`、`zipFile`、`zipSize`、`zipSha256`、`fileCount`、逐文件 `files[]{path,size,sha256}`、`testSummary`、`sourceStatus`、`privacyFile`）与 `release/README.md`。
  6. 暂存目录 `.staging-*` 就绪后替换 `release/GhostOverlay/` 与 4 个发布文件（ZIP/SHA256SUMS/release-manifest.json/README.md），失败回滚；不把旧 ZIP/旧 staging 纳入压缩，可重复运行。
- 产物路径（统一 `release/`，可用 `-OutputRoot` 覆盖用于测试）：`release/GhostOverlay/`、`release/GhostOverlay-v1.2.3-win-x64.zip`、`release/SHA256SUMS`、`release/release-manifest.json`、`release/README.md`。发布包只含程序运行所需 exe/DLL、.NET 运行时、`Data/` 正式数据、`Assets/Atlas/`（`atlas.json` + 50 PNG）与 `PRIVACY.txt`；不含 `field-notes.json` 松散文件（嵌入 DLL）、`Assets/Atlas/README.md`、Casebook 松散资源（嵌入）、文档、测试、脚本、归档/审计目录、便携配置。
- `release/` 由发布脚本生成；2026-12-31 已按正式流程重新发布：`release/GhostOverlay/`、`release/GhostOverlay-v1.2.3-win-x64.zip`（75,849,991 字节，SHA-256 `D12B25D6…C9D4`，327 文件）、`release/SHA256SUMS`、`release/release-manifest.json`、`release/README.md`；文档中的发布/测试占位符已回填。

## 六、数据与文档维护

- 数据来源：`src/GhostOverlay/Data/sources.json` 现为 **151 条**（补登记见 DATA-F1）；`src/GhostOverlay/Assets/Atlas/base` 50 个 PNG 路径对应 45 个唯一 SHA-256（5 对普通/受限复用，见 DATA-F2）；Atlas 17 图 / 50 图层（46 主 + 4 备用）/ 19 套布局每套 7 件 / **119 主 + 14 备 = 133 点位**；地图笔记 22 条（7 `钥` + 15 条 A–D 待验证）。
- 修改 `src/GhostOverlay/Assets/Atlas/field-notes.json` 后：同步 `tests/GhostOverlay.SmokeTests/Program.cs` 的 22 / 7 钥 / 15 条 A–D 断言 → 重建运行程序（嵌入资源）→ 运行 `python tools/generate_map_notes_doc.py` 覆盖 `docs/地图核对.md` → 更新 [DATA_SCHEMA](DATA_SCHEMA.md)/[ATLAS_INTEGRATION](ATLAS_INTEGRATION.md)/[README](../README.md) 的计数口径。**禁止手改 `docs/地图核对.md`。**
- 修改 `src/GhostOverlay/Assets/Atlas/atlas.json`/`src/GhostOverlay/Data/maps.json` 后：整套同步 50 PNG 与 SHA-256、`cursed-possessions.json`、`database-version.json`、校验测试；如涉及版本/数量同步修改本文档与 `README`、`REQUIREMENTS`。
- 生成 V1.2.2 → V1.2.3 增量补丁：`python tools/generate_changes_diff.py`（默认写 `%TEMP%\GhostOverlay-v1.2.3-changes.diff`，不触碰仓库）；正式补丁已由 `python tools/generate_changes_diff.py --output docs/changes.diff` 重新生成（脚本在临时基线副本上完成 `git apply --check`、`git apply` 并逐文件 SHA-256 比对）。旧的 `docs/changes.diff`（26 条旧数据、文件头损坏）已废弃。
- `src/GhostOverlay/Assets/Atlas/README.md` 已补建（Atlas 2 结构、50/45/5 对复用、field-notes 说明）；它是开发维护资产，不复制到发布包。仓库**没有** `Backups/`；旧文档引用的 `Backups/`、`V1.2.0_ACCEPTANCE_REPORT.md`、`OPTIMIZATION_REPORT_V1.2.1.md`、`PERFORMANCE_V1.2.1.md`、`VERIFICATION.md`、`TESTING.md`、`F7_FIX_REPORT.md` 均不存在，不再引用；V1.2.2 历史报告仅保留 `docs/history/BUGFIX_REPORT_V1.2.2.md`、`docs/history/TEST_RESULTS_V1.2.2.md`、`docs/history/CHANGES_V1.2.2.diff`，仅适用于 V1.2.2。

## 七、本次审计验收映射（摘要）

| 编号 | 位置/行为 | 验证方式（详见 [TEST_RESULTS_V1.2.3](TEST_RESULTS_V1.2.3.md)） |
| --- | --- | --- |
| SEC-01 | `AtlasOverlayLoader`/`GameDataRepository` 畸形 Atlas 降级 | `AuditSecurityTests` 畸形 Atlas 用例 + 数据回归 |
| SEC-02 | `AppLogger` + `DiagnosticsWindow` 完整异常 | 异常日志用例 + 诊断窗口展示 |
| SEC-03 | `PathSafety` 拒绝重解析点 | junction 用例 |
| SEC-04 | `PortableSettingsStore` 临时文件安全替换/拒绝硬链接 | 硬链接/替换用例 |
| SEC-07 | `SettingsValidator` 空值防御 | 空 `Shortcuts` 用例 |
| F-01…F-05 | `OverlayController` 托盘恢复/对话框 Alt+Tab/最小化保留/不闪现/`App.xaml.cs` 独立模式设置闭包 | F-01…F-04 自动化回归通过；F-05 为代码修复+静态复核/构建通过，独立模式双开设置 GUI 未实机；真实桌面交互列为未实机 |
| DATA-F1…F4 | 来源 151、50/45 口径、新旧名统一、拟魂提示搜索边界 | 数据/证据测试与脚本自检 |
| V-01/发布治理/CI/过滤提示/PDB | csproj 排除、`scripts/publish.ps1`、`scripts/verify.ps1`、`.github/workflows/ci.yml`、测试运行器提示 | 已实测：含 `archive/` 工作区 Debug/Release 0 警告 0 错误、23/23；正式发布 327 文件、ZIP 无 PDB/正斜杠、清单/SHA256SUMS 通过；CI 配置已落盘，远端 Actions 未运行 |
