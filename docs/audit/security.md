# GhostOverlay V1.2.3 安全与稳定性审计报告

- **共享任务**：`task-2`（tree `tree-bf680f3a5df3b49b`，leaf `security`）
- **受审对象**：`E:\GhostOverlay`（Windows x64 / C# / .NET 10 / WPF 离线工具，V1.2.3）
- **审计范围**：`Interop/NativeMethods.cs`；`Services` 下 `GameWindowTracker`、`KeyboardShortcutMonitor`、`WindowFocusService`、`PanelDragController`、`PanelWindowPlacement`、`PathSafety`、`PortableSettingsStore`、`SettingsValidator`、`HotkeyParser`、`AppLogger`、`TrayIconService`、`GameClientArea`、`MonitorLayout`、`GameDataRepository`、`AtlasOverlayLoader`；`OverlayController` 与 `App.xaml.cs` 相关调用；并对照 `README.md`、`REQUIREMENTS.md`、`docs/DEVELOPMENT.md` 的安全声明。
- **审计方式**：全量静态阅读指定模块 + 生产源码 API 扫描 + 发布 ZIP 条目核查 + 在 `%TEMP%\go-sec-audit` 下复制相关源码/数据建立隔离验证工程进行最小输入实证（未改动工作区任何业务文件；未运行 `publish.bat`）。
- **总体结论**：就“读改游戏内存 / 注入 / 挂钩 / 模拟输入 / 截屏 OCR / 联网上传 / 写注册表或系统目录 / 管理员权限”这些红线而言，**代码与声明一致，未发现远程利用、提权、代码执行或数据外传类漏洞**。确认 **1 项 High 稳定性/可用性缺陷**（畸形 Atlas 结构导致启动阶段未处理异常并整体退出）、**1 项 Medium 异常处理/可观测性缺陷**、**5 项 Low 加固或声明的边界问题**。无 `Blocker` / `Critical`。

| ID | 严重级别 | 标题 | 置信度 | 现有测试覆盖 |
| --- | --- | --- | --- | --- |
| SEC-01 | **High**（稳定性/可用性；安全利用面 Low） | 畸形 Atlas / atlas-adjusted 结构导致启动阶段未处理异常，整体退出而非降级 | 高（源码 + 隔离工程实证） | 仅正常数据、语法损坏兼容/不兼容路径；无畸形结构测试 |
| SEC-02 | **Medium** | UI 线程异常被无条件吞掉、仅写纯内存日志且不保留堆栈；主循环异常去重并隐藏全部面板，故障静默 | 高（静态证据；未做 WPF 运行时触发） | 无 |
| SEC-03 | **Low** | `PathSafety` 只做词法前缀校验，不解析 junction/符号链接；根目录内重解析点可指向根外 | 高（junction 实证） | 无 |
| SEC-04 | **Low** | 便携配置固定 `.tmp` 名写入会跟随硬链接/符号链接覆盖外部目标文件；`Local\` 互斥不覆盖跨会话竞态 | 高（硬链接实证；符号链接未单独实测） | 正常保存/删除/目录不存在/非法 JSON；无链接与并发测试 |
| SEC-05 | **Low** | “零游戏侵入 / 不修改游戏窗口”措辞与 `AttachThreadInput`、`ShowWindow`、`SetForegroundWindow`、`SetFocus`、`ClipCursor` 的实际行为边界不一致 | 高（静态证据；实机副作用未测） | 仅纯函数前台策略与测试钩子；真实 P/Invoke 路径无测试 |
| SEC-06 | **Low** | 游戏窗口仅按进程名 `Phasmophobia` + 最大可见顶层窗口匹配，无路径/签名校验，任意同名本地进程可被误认 | 高（静态证据） | 无 |
| SEC-07 | **Low** | `SettingsValidator.Validate` 对 `Shortcuts == null` 的 `UserSettings` 抛 `NullReferenceException`，与第 28 行防御意图矛盾 | 高（隔离工程实证） | 正常值/重复绑定/范围/步进/联动有测试；无空对象测试 |

---

## 一、范围与方法

### 1.1 逐项核对的声明来源

| 声明 | 来源 |
| --- | --- |
| 不读改游戏内存、不注入 DLL、不挂钩、不模拟输入、不修改游戏文件、不截图/OCR/模板识别/日志推断、不联网、不上传、不请求管理员权限、不常驻后台服务 | `README.md:19-21`、`REQUIREMENTS.md:18-20`、`docs/DEVELOPMENT.md:31`、`Interop/NativeMethods.cs:5-8`、`Interop/NativeMethods.cs:160-166` |
| 不写注册表、AppData 或系统目录；日志仅内存；仅用户勾选“记住设置”并保存时写 EXE 旁 `portable-settings.json`，失败回退内存 | `README.md:22`、`REQUIREMENTS.md:20-21`、`docs/DEVELOPMENT.md:42`、`Services/AppLogger.cs:5-8`、`Services/PortableSettingsStore.cs:12-15` |
| 单实例运行；退出后无残留进程/后台任务 | `REQUIREMENTS.md:22`、`App.xaml.cs:9-33, 162-193` |
| 仅按进程名 + Win32 窗口信息定位游戏 | `docs/DEVELOPMENT.md:16, 31`、`Services/GameWindowTracker.cs:23-26` |
| 快捷键仅轮询 `GetAsyncKeyState` 读取按下沿，不注册全局热键、不拦截/模拟输入 | `REQUIREMENTS.md:64`、`docs/DEVELOPMENT.md:31, 36`、`Services/KeyboardShortcutMonitor.cs:45-49` |
| 任何 JSON 解析、引用、坐标或资源问题都会记录到 `DataIssues`/`DataWarnings` 并展示，绝不静默吞掉；`Load` 负责校验/降级/atlas-adjusted 核对 | `Services/GameDataRepository.cs:9-12`、`docs/DEVELOPMENT.md:10`、`docs/ATLAS_INTEGRATION.md:50` |
| 面板只定位/切换本应用窗口，不改变 Z 序（`SWP_NOZORDER`）、不激活（`SWP_NOACTIVATE`）、不抢焦点 | `Services/PanelWindowPlacement.cs:8-11, 37-45, 72-113` |

### 1.2 实际执行的方法

1. **逐行阅读**上列全部 `Services`/`Interop` 文件、`App.xaml.cs`、`OverlayController.cs`（全 1918 行）、`DiagnosticsWindow.xaml.cs`、`SettingsWindow.xaml.cs` 相关调用、`Views/FloorPlanView.cs` 图片加载、`Views/MapPanelView.xaml.cs` 资源解析、`Views/FieldNotes.cs`、`Models/AtlasModels.cs`、`Models/SettingsModels.cs`、`GhostOverlay.csproj`、`app.manifest`、`publish.bat`。
2. **生产源码 API 扫描**：检索 `DllImport`、进程/内存/注入/钩子/输入模拟/截图/网络/注册表/系统目录/文件写入等符号；结果只命中合法的 Win32 窗口/按键只读查询、唯一进程查询 `Process.GetProcessesByName`、唯一磁盘写入 `PortableSettingsStore`、唯一剪贴板写入 `DiagnosticsWindow` 的显式按钮。
3. **发布 ZIP 条目核查**：读取 `release/GhostOverlay-v1.2.3-win-x64.zip` 中央目录，核对条目数量、体积、禁止分发文件。
4. **`%TEMP%` 隔离实证工程**：将 `Models/*.cs` 与 `GameDataRepository.cs`、`AtlasOverlayLoader.cs`、`PathSafety.cs`、`AppLogger.cs`、`SettingsValidator.cs`、`HotkeyParser.cs`、`PortableSettingsStore.cs` 原样复制到 `%TEMP%\go-sec-audit\src`，以 .NET SDK 10.0.405 编译控制台验证工程；每个 Atlas 场景复制 `Data/` 与 `Assets/Atlas/` 到独立临时根目录后只改动一个 JSON 字段，调用 `GameDataRepository.Load(root, new AppLogger())` 并记录异常类型、消息与前 4 帧堆栈；另做 junction、硬链接、畸形便携配置、空 `Shortcuts` 的独立测试。**来源都是工作区源码的逐字节副本，堆栈行号与工作区文件一致**；测试产物仅在 `%TEMP%\go-sec-audit`（不改工作区）。为严格遵守只读约束，未启动主程序、未运行 `tests/GhostOverlay.SmokeTests`（该测试会向工作区写出预览 PNG 等）。

---

## 二、发现

### SEC-01（High，稳定性/可用性）：畸形 Atlas / atlas-adjusted 结构导致启动阶段未处理异常，整体退出而非降级

**位置**

- `Services/GameDataRepository.cs:228-236, 240-260, 268-278, 279-283`：`canonicalAtlas`/`adjustedCatalog` 解析成功后直接调用 `AtlasOverlayLoader.Apply`（270）与 `ValidateAdjustedCompatibility`（245），两者均无 `try/catch` 包裹。
- `Services/AtlasOverlayLoader.cs:89, 131-133, 297, 312, 342`：`Apply`/`ApplyMap` 直接对可能被 JSON 显式置为 `null` 的集合/元素解引用。
- `Services/AtlasOverlayLoader.cs:688, 708, 715-718, 729-731, 737-738, 839-848`：`ValidateAdjustedCompatibility`/`ValidateLegend` 对主/修订包的集合元素未做空值守卫。
- `Services/AtlasOverlayLoader.cs:786-812, 903-907`：`ValidateLayout` 里的 `ComputeSha256` 未捕获 `IOException`/`UnauthorizedAccessException`（对比 `BuildLayout` 的 `423-438` 有捕获）。
- `Models/AtlasModels.cs:24-26, 37-70`：集合属性只有默认值 `new()`，`System.Text.Json` 遇到显式 `null` 会覆盖为 `null`；代码仍按非空使用。
- `App.xaml.cs:42-100`：`OnStartup` 顶层 `try/catch` 捕获后只弹“启动失败：{ex.Message}”并 `Shutdown(1)`；而 `GameDataRepository.Load` 在 `App.xaml.cs:45` 先于 `--preview`/`--ghost-query`/`--diagnostics` 分支（48、59、67）执行，因此**所有运行模式都会启动失败**。

**触发条件与可复现性**

任一在应用旁 `Assets\Atlas\` 下的本地 JSON 语义畸形即可触发（无需管理员、无需游戏运行）；正式数据本身正常。以下均为 `%TEMP%` 隔离工程实测结果（每例只改一处）：

| 变体 | 实测结果 | 异常抛出位置（工作区源码行） |
| --- | --- | --- |
| 基线（未改动） | `OK AtlasLoaded=True maps=17 ghosts=30 issues=0 warnings=0` | — |
| `atlas.json` 的 `"legend": null` | `NullReferenceException` | `AtlasOverlayLoader.cs:89` ← `GameDataRepository.cs:270` |
| `atlas.json` 的 `"maps": null` | `NullReferenceException` | `AtlasOverlayLoader.cs:131` |
| `atlas.json` 的 `maps[0] = null` | `NullReferenceException` | `AtlasOverlayLoader.cs:133` |
| `maps[0].aliases = null` | `NullReferenceException` | `AtlasOverlayLoader.cs:297` |
| `maps[0].sources = null` | `NullReferenceException` | `AtlasOverlayLoader.cs:312` |
| 含 `alternateLayouts` 的地图 `.alternateLayouts = null` | `NullReferenceException` | `AtlasOverlayLoader.cs:342` |
| `atlas-adjusted.json` 的 `maps[0] = null`（17 项） | `NullReferenceException` | `AtlasOverlayLoader.cs:708` |
| `atlas-adjusted.json` 的 `legend[0] = null` | `NullReferenceException` | `AtlasOverlayLoader.cs:716` |
| `atlas-adjusted.json` 的 `alternateLayouts[0] = null` | `NullReferenceException` | `AtlasOverlayLoader.cs:846` |
| `atlas-adjusted.json` 的 `spawns[0] = null` | `NullReferenceException` | `AtlasOverlayLoader.cs:848` |
| 主 `atlas.json` 地图 key 重复 **且** 存在 `atlas-adjusted.json` | `ArgumentException: An item with the same key has already been added` | `AtlasOverlayLoader.cs:688`（`canonical.Maps.ToDictionary`） |
| 主 `atlas.json` 的 `legend[0] = null` **且** 存在 `atlas-adjusted.json` | `NullReferenceException` | `AtlasOverlayLoader.cs:718` |
| 主 `atlas.json` 的 `maps[0] = null` **且** 存在 `atlas-adjusted.json` | `NullReferenceException` | `AtlasOverlayLoader.cs:688` |
| 存在 `atlas-adjusted.json`，其引用的一张 PNG 被其他进程独占打开 | `IOException: The process cannot access the file ...` | `AtlasOverlayLoader.cs:804`（`ValidateLayout` → `ComputeSha256:905`） |

**已确认正常降级的相邻情况（用于界定缺陷边界，避免扩大化）**

| 变体 | 实测结果 | 结论 |
| --- | --- | --- |
| `atlas.json` 语法损坏（`{ invalid json`） | `OK AtlasLoaded=False maps=17 ghosts=30 issues=2 warnings=1` | `TryReadJson` 捕获 `JsonException`，正常降级 |
| `atlas.json` 中地图 key 重复（无 adjusted） | `OK AtlasLoaded=True ... issues=3`，`firstIssue=... 存在空 key 或重复 Atlas 地图 key ...` | `AtlasOverlayLoader.cs:133-138` 已处理；**原候选“重复 map key 无防御”在此路径不成立，驳回** |
| `legend[0] = null`、`floors[0] = null`、`spawns[0] = null`、`floors = null`、`spawns = null`（仅 `atlas.json`） | 均 `OK`（`AtlasLoaded=True`，`issues/warnings` 增加） | `AtlasOverlayLoader.cs:93, 402, 486, 400, 484` 已有逐项防御；**原候选“元素为 null 全部无防御”部分不成立，降级为仅顶层 `maps` 元素及 map 集合字段、adjusted 路径成立** |
| `atlas-adjusted.json` 副本与主包一致 | `OK`，warning “已载入 … 核对通过” | 原有兼容路径正常 |
| `atlas-adjusted.json` 的 `maps[1].key` 改为与 `maps[0]` 重复 | `OK`，warning “核对未通过：地图 key 集合与主资源包不一致；已忽略并改用 atlas.json” | 修订包重复 key 本身被安全拒绝（`708/731` 之前由 `708` 的集合比较返回 false） |
| `atlas-adjusted.json` 的 `floors[0] = null` | `OK`，warning “核对未通过：存在缺少 id/底图路径的图层；已忽略…” | `ValidateLayout` 有 `floor == null` 检查（788）后安全拒绝 |

**实际行为 vs 期望行为**

- **期望**：按 `GameDataRepository` 注释（`Services/GameDataRepository.cs:10-12`）与模块说明（`docs/DEVELOPMENT.md:10`），任何不合法 JSON/引用/资源问题都应记录到 `DataIssues`/`DataWarnings` 并降级到可用部分（如语法错误、不兼容 adjusted 那样），或至少以明确数据错误提示让 `--preview`/`--diagnostics` 可打开。
- **实际**：结构合法但含显式 `null` 集合/元素、主包重复 key（伴随 adjusted）或 adjusted 校验期 I/O 失败时，未处理异常直接穿透 `GameDataRepository.Load`；`App.OnStartup` 只显示通用“启动失败：Object reference not set to an instance of an object.”（或 `An item with the same key...`）后 `Shutdown(1)`，所有模式都不可用，且 `--preview`/`--ghost-query` 这些本用于查看数据校验/独立查询的入口也无法进入。

**影响**

- 可用性/稳定性：损坏、手工编辑错误、合并冲突或第三方打包的 `atlas.json` / `atlas-adjusted.json` 可让整个应用（含独立鬼魂查询与诊断）无法启动，除非用户手工修复或删除文件；属于本地拒绝服务/数据健壮性问题。
- 不涉及内存破坏、权限提升、代码执行或数据外传；触发要求本地能改写应用目录 `Assets/Atlas` 下文件（用户自身、更新包/解压错误、同目录可写第三方）。因此**稳定性定级 High、安全利用面定级 Low**。

**修复建议**

1. 在 `GameDataRepository.Load` 中用 `try/catch` 包住 `ValidateAdjustedCompatibility` 与 `AtlasOverlayLoader.Apply`：任何非预期异常记录为 `issues`（含异常类型与消息）并回退到主 `atlas.json` 或纯 Data 数据，不让启动路径抛出；`App.OnStartup` 顶层兜底继续保留。
2. 在 `AtlasOverlayLoader` 入口统一做防御性归一化：`atlas.Maps ??= new()`、`atlas.Legend ??= new()`；`Apply` 循环先判 `atlasMap is null`；`ApplyMap` 对 `atlasMap.Aliases/Sources/AlternateLayouts` 使用 `?? new List<...>()`；`ValidateAdjustedCompatibility` 中 `canonical.Maps` 改为显式循环校验（跳过/拒绝空 key、空 map 元素、重复 key），替换 `ToDictionary(m => m.Key)`；`ValidateLegend`/`718` 对 `null` 图例项、备用方案项、spawn 元素先过滤并返回 `reason`。
3. `ValidateLayout` 的 `ComputeSha256` 包 `try/catch (IOException/UnauthorizedAccessException)`，失败时写 `reason` 返回 `false`（与 `BuildLayout:423-438` 对齐）。
4. 增加回归测试：对 `atlas.json` 与 `atlas-adjusted.json` 各构造 `legend=null`、`maps=null`、元素为 `null`、重复 key、不可读 PNG 等最小夹具，断言 `Load` 不抛异常、返回 `DataIssues/DataWarnings` 且可回退；覆盖 adjusted 与无 adjusted 两条路径。

**置信度与测试覆盖**

- 置信度：**高**（源码路径 + 隔离工程对上述变体逐一复现得到异常类型与行号）。
- 现有测试：`tests/GhostOverlay.SmokeTests/Program.cs:267-361`（正式数据正常加载）、`:375-429`（`atlas-adjusted` 兼容与哈希不匹配回退）、`V2Tests.cs`（Atlas 内容/几何）——**没有**任何畸形结构/空元素/重复 key/不可读文件输入测试；`TryResolveAtlasFile`（`GameDataRepository.cs:1099-1115`）甚至未在 `Load` 主路径使用（死代码，低风险）。

---

### SEC-02（Medium）：UI 线程异常被无条件吞掉且只写纯内存日志；主循环异常去重并隐藏全部面板，故障静默且不可诊断

**位置**

- `App.xaml.cs:38-40`：订阅 `DispatcherUnhandledException`、`AppDomain.CurrentDomain.UnhandledException`、`TaskScheduler.UnobservedTaskException`。
- `App.xaml.cs:195-199`：`OnDispatcherUnhandledException` 仅 `_logger?.Error("UI 线程未处理异常", e.Exception); e.Handled = true;`——**任何异常均无条件标记已处理**，无用户提示、无退出/复位策略。
- `App.xaml.cs:201-210`：CLR 未处理异常只记日志（无法阻止进程终止）；未观察任务异常 `SetObserved()` 只记日志。
- `Services/AppLogger.cs:19-20`：`Error` 只拼接 `ex.Message`，不保存 `ex.GetType()`、`StackTrace`、`InnerException`；`:41-53` 仅入内存队列（上限 500）并 `Debug.WriteLine`（仅调试器可见）；`:6-7` 明确不写日志文件（符合“日志仅内存”需求，但同时导致崩溃/异常上下文退出即丢）。
- `OverlayController.cs:164-192`：`OnPollTimerTick` 捕获 `Tick()` 的全部 `Exception`；仅当 `_lastTickError != ex.Message` 才记一条日志（`:178-182`），随后 `try { HidePanels(); } catch { }`（`:184-190`）——**任何异常都隐藏地图与鬼魂两个面板**；`HidePanels` 定义在 `:1198-1202`。
- `OverlayController.cs:1216-1218, 1277-1279, 1300-1302` 等空 `catch` 静默吞异常；`App.xaml.cs:162-171` 退出时同样空 `catch`。
- `DiagnosticsWindow.xaml.cs:123-133` 只展示 `DataIssues`（资料库错误），**不展示 `AppLogger` 内存日志**；正常模式没有查看日志的 UI 入口。

**触发条件与可复现性**

- 路径 A：任意 WPF UI 线程未处理异常（按钮/菜单事件处理、布局/渲染回调、第三方控件事件中的异常等，`--preview`、`--ghost-query`、`--diagnostics` 及正常模式通用）→ 被 `OnDispatcherUnhandledException` 吞掉，应用继续以可能不一致的状态运行。静态可确定；未在本次只读审计中构造 WPF 运行时异常注入。
- 路径 B：`OverlayController.Tick()` 抛异常（例如 `ShowGhostWindow` 在 `_session.SetGhostPanelOpen(true)` 之后构造窗口/调用 `Show()` 失败，或 `UpdateTray`/`FindMap` 异常）→ `OnPollTimerTick` 记录一次（同一消息后续不再记录），调用 `HidePanels()` 隐藏两侧面板；由于 `_session.GhostPanelOpen` 等意图状态在异常前已被置位，下一 Tick 可能再次进入同一失败路径并持续抛错/隐藏，界面表现为“进程和托盘还在，但面板打不开、无任何提示”；状态与界面可能不一致。

**实际行为 vs 期望行为**

- **期望**：未处理异常至少应把完整异常（类型、消息、堆栈、内部异常）保留在可读取的内存诊断中并以限频气泡/提示告知用户，避免“静默假运行”；主循环应区分可恢复的单个动作异常与持续失败，持续失败应明确报错并停止相关定时器或有序退出，而不是伪装成功；`--diagnostics` 或托盘应能看到最近错误。
- **实际**：`e.Handled = true` 对所有异常一视同仁；日志只记 `ex.Message` 且退出即丢、UI 不可见；主循环按消息字符串去重，不同堆栈但同消息的重复故障被折叠；任意 Tick 异常隐藏全部面板并吞掉隐藏过程中的二次异常。

**影响**

- 稳定性与可诊断性：功能静默失效、状态不一致、无法从现场获得堆栈；对游戏内辅助工具可能表现为热键无响应/面板消失且用户误以为程序正常，问题难以复盘。不会直接造成数据损坏、权限提升或安全边界突破；定级 **Medium**。

**修复建议**

1. `AppLogger.Error` 保存 `ex.ToString()`（或类型 + 消息 + 堆栈 + 内部异常），并保留最近 N 条；在 `--diagnostics` 增加“最近日志/错误”区或托盘菜单“复制诊断信息”，仍不写盘以满足“日志仅内存”。
2. `OnDispatcherUnhandledException` 不要无条件 `e.Handled = true`：对已知可恢复 UI 异常可继续但需限频用户提示（托盘气泡/消息框，避免模态阻塞热键循环时慎重）；对未知/持续异常应记录后有序退出，避免僵尸状态。
3. `OverlayController.OnPollTimerTick` 的 `catch` 记录完整异常与计数；按动作/阶段隔离异常，失败时回滚/明确状态；若连续失败超过阈值，停止定时器并通过托盘/消息明确告知错误，而不是每帧继续抛。避免 `HidePanels` 的二次异常被空 `catch` 吞掉。
4. 提取异常处理决策为可单测函数，补充“Tick 抛异常后状态/提示/日志计数”的测试。

**置信度与测试覆盖**

- 置信度：**高**（静态控制流明确；未做 WPF 运行时触发实测，见“未实测与限制”）。
- 现有测试：全仓库测试中对 `DispatcherUnhandledException`、`AppLogger` 异常路径无测试（检索 0 命中；`AppLogger` 仅作为 `Load` 参数出现）。

---

### SEC-03（Low）：`PathSafety` 仅做字符串前缀校验，不解析 junction/符号链接

**位置**

- `Services/PathSafety.cs:16-39`：替换分隔符、拒绝 `Path.IsPathRooted`、拼接后 `Path.GetFullPath`，仅用 `combined.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)` 判断；**不解析最终路径、不检查重解析点（ReparsePoint）、不处理根目录内 junction/symlink**。
- 调用点：`Services/GameDataRepository.cs:366-367`（`TryResolveAssetPath`）、`:522-536`（底图存在性检查）；`Services/AtlasOverlayLoader.cs:416-425`（拼 `Assets/Atlas/` 后解析、哈希）；`:795-806`（adjusted 校验解析、存在性、哈希）；`Views/MapPanelView.xaml.cs:208-213`、`Views/PreviewWindow.xaml.cs:355`、`Views/FloorPlanView.cs:633-655`（最终用解析路径 `File.OpenRead`/`BitmapImage` 读取）。

**触发条件与可复现性**

- 在应用根目录内放置一个目录 junction（或符号链接），指向根外目录；数据/Atlas JSON 引用该链接下的相对路径（如 `base/link/foo.png` 或 Data 中的底图路径）。隔离工程实测：`ps-root\link` 为指向 `ps-outside` 的 junction（`mklink /J` 成功，`Directory.ResolveLinkTarget(..., returnFinalTarget:true)` 返回 `ps-outside`）；`PathSafety.TryResolveUnderRoot(root, "link/secret.txt")` 返回 **`True`**、`full = ...\ps-root\link\secret.txt`、`File.Exists(full) == True`（通过链接读到根外文件）。同一工程中 `..\ps-outside\secret.txt`、`sub/../../ps-outside/secret.txt` 与绝对路径均被正确拒绝（`False`）。
- 若把该 junction 命名并引用为 `Assets/Atlas/base/...` 下的底图，`AtlasOverlayLoader`/`MapPanelView`/`FloorPlanView` 会按根内路径字符串通过校验并实际读取根外文件；若通过根内链接替换 `Data/` 下的 JSON，`TryReadJson` 也会读取根外内容（`Data` 固定路径不经 `PathSafety`，但同样受根内链接影响）。

**实际行为 vs 期望行为**

- **期望**：路径安全应保证“解析后的实际文件位于程序根目录内”，包括拒绝/解析重解析点，至少在读取前验证最终句柄路径。
- **实际**：只阻止词法 `..` 与绝对路径；根内任意 junction/symlink 可绕过，把读取范围扩展到根外任意可读文件（`File.Exists`、哈希计算、位图解码、JSON 解析）。

**影响与定级理由**

- 影响：只读读取根外文件（图片/JSON）；若外部 JSON 通过根内链接被当 Atlas/Data 加载，还可能影响数据解析路径（但 SEC-01 的畸形输入问题独立存在）；不产生写入或权限提升。
- 利用前提是攻击者已能向应用目录写入/创建链接（同用户本地写入、共享可写目录、恶意解压包保留链接），在便携单用户安装模型下该前提已等价于同用户文件写权限，故定级 **Low（纵深防御/信任边界）**，不是可直接利用的高危漏洞。另 `FloorPlanView.LoadImage` 与 `ComputeSha256` 均存在检查后打开文件的 TOCTOU 窗口。

**修复建议**

1. 解析最终物理路径后再做前缀判断：对已存在文件使用 `FileInfo.ResolveLinkTarget(returnFinalTarget: true)`（或 Win32 `GetFinalPathNameByHandleW` 打开只读句柄后校验最终路径在根内）；逐段检查 `FileAttributes.ReparsePoint`，发现重解析点直接拒绝。
2. 对 `Data/` 固定文件的读取同样先解析真实路径；`PortableSettingsStore` 同样不要跟随 `portable-settings.json`/`.tmp` 的链接（见 SEC-04）。
3. 明确文档中的本地信任假设：应用目录与 `Data/`、`Assets/` 应仅由安装者/管理员可写；若分发来源不可信，应先校验哈希/签名。
4. 添加 `PathSafety` 单测：`..`、绝对路径、UNC、混合分隔符、junction/symlink（测试用 `mklink /J` 或预置链接夹具）。

**置信度与测试覆盖**

- 置信度：**高**（junction 实证 + 调用链静态确认）；符号链接本身与 junction 同为重解析点，未单独创建（本机无管理员权限创建符号链接，失败信息“此操作需要管理员权限”）。
- 现有测试：`PathSafety`/`TryResolveUnderRoot` 在测试工程 0 命中，无覆盖。

---

### SEC-04（Low）：便携配置固定 `.tmp` 写入跟随链接覆盖外部文件；`Local\` 互斥不覆盖跨会话/本地进程竞态

**位置**

- `Services/PortableSettingsStore.cs:107-110`：序列化后用固定路径 `string tempPath = path + ".tmp";` 调用 `File.WriteAllText(tempPath, json, ...)`，再 `File.Move(tempPath, path, overwrite: true)`。
- `Services/PortableSettingsStore.cs:114-131`：失败清理时 `File.Exists(tempPath)`/`File.Delete(tempPath)` 同样操作固定 `.tmp` 路径。
- `App.xaml.cs:9-33`：单实例互斥名 `Local\GhostOverlay.SingleInstance`，仅在当前登录会话命名空间内生效（`Local\`）；`:175-190` 退出时仅在 `_ownsMutex` 时 `ReleaseMutex`。
- `Services/PortableSettingsStore.cs:30-31`：配置路径固定为 `AppContext.BaseDirectory\portable-settings.json`（`baseDirectory` 为空时），文件写入位置符合“程序旁”声明。

**触发条件与可复现性**

- 链接跟随：在应用目录预置 `portable-settings.json.tmp` 为指向其他文件的 NTFS 硬链接（同卷可用 `CreateHardLink`，无需管理员）或符号链接（需相应权限）；用户勾选“记住设置”并保存 → `File.WriteAllText(tempPath, ...)` 沿链接写入目标文件内容，随后 `File.Move(tempPath, path, overwrite:true)` 把该目录项改名为 `portable-settings.json`。隔离工程实证：`CreateHardLink(.tmp → victim.txt)` 成功；调用 `PortableSettingsStore.ApplyPersistence(settings, dir, new AppLogger())` 返回 `Persisted=True, Warning=<null>`；`victim.txt` 原内容 `ORIGINAL-VICTIM-CONTENT` 被覆盖为 383 字节的配置 JSON；`portable-settings.json` 存在、`.tmp` 不再存在。符号链接因本机无管理员权限未能创建，未单独实测；Win32 文件写入沿符号链接到目标属标准语义（与硬链接同样被 `File.WriteAllText` 跟随），置信度高但标注未直接执行。
- 跨会话/竞态：`Local\` 互斥只防同一登录会话第二实例；不同登录会话（或同一会话中绕过互斥的其他本地进程）可同时保存同一共享目录。固定 `.tmp` 名导致 A、B 互写/截断同一临时文件，A 的 `File.Move` 可能搬走 B 的内容或失败；`File.Exists(path)` → `File.Delete` 等也存在检查/使用 TOCTOU。没有配置签名/哈希，任何可写程序目录的同用户进程均可篡改配置（但同用户已有写权限，不构成提权）。

**实际行为 vs 期望行为**

- **期望**：保存应是“不跟随链接、唯一临时文件、同目录原子替换”的操作；读取/写入仅限程序旁自有文件；单实例声明若暗示全局唯一应说明仅当前会话。
- **实际**：固定 `.tmp` 名 + 跟随链接写入；互斥是会话级；并发/链接场景下会覆盖链接目标、丢更新或残留临时文件。

**影响与定级理由**

- 影响：若应用目录被另一低权限主体/共享环境写入，可借用户保存设置覆盖任意“运行用户可写”的文件（同一用户权限下的写原语，无法越权）；或破坏/串写配置文件。正常单用户便携目录下风险低，定级 **Low**。
- 单实例在“同会话重复启动”场景工作正常：`createdNew=false` 时显示提示并 `Shutdown(0)`，不会释放未拥有的 mutex（`App.xaml.cs:21-33, 175-190`）。

**修复建议**

1. 临时文件改为同目录唯一名（如 `portable-settings.json.<PID>.<随机>.tmp`），使用 `FileMode.CreateNew` 创建（`FileOptions.WriteThrough` 可选）；写入前用 `FileAttributes.ReparsePoint`/最终路径检查拒绝链接；替换时用 `File.Replace`/`MoveFileEx` 前确认目标不是重解析点；失败清理使用 `FileOptions.DeleteOnClose` 或只删除本次创建的句柄关联文件。
2. 若需跨会话单实例/防并发保存，使用基于程序目录的文件锁或 `Global\` 互斥（注意权限与多用户场景），并在文档中明确 `Local\` 的会话级语义。
3. 保存/读取后校验文件所有者/重解析点；在测试中增加“预置 `.tmp` 硬链接/目录链接”“并发保存”的回归用例。

**置信度与测试覆盖**

- 置信度：**高**（硬链接覆盖已实证；符号链接语义为 Win32 标准但未直接执行；并发竞态为静态分析）。
- 现有测试：`tests/GhostOverlay.SmokeTests/Program.cs:744-800` 覆盖默认不写盘、未勾选不写盘、正常保存与回读、取消删除、目录不存在返回警告、非法 JSON 回退；无链接/并发测试。隔离工程另验证了畸形便携配置均安全回退（`{"shortcuts": null}`、超范围缩放、`null` 根、语法错误、`shortcuts.mapPanel=null` 均返回默认/合法设置且不抛异常）。

---

### SEC-05（Low）：焦点/窗口管理 API 与“零游戏侵入 / 不修改游戏窗口”措辞的边界

**位置**

- `Services/WindowFocusService.cs:15-34`（`TryActivateWindow`：`window.Activate()`，失败继续 `TryBringToForeground`）；`:36-50`（`TryReturnFocusToGame`：游戏最小化时先 `ShowWindow(gameHwnd, SW_RESTORE)`，再置前）；`:52-112`（`TryBringToForeground`：`AttachThreadInput` 挂接当前线程到前台线程与目标线程，`ShowWindow(SW_SHOW)`、`BringWindowToTop`、`SetForegroundWindow`、`SetFocus`，`finally` 中分离；当本插件取得前台且 `releaseCursorClip=true` 时调用 `ClipCursor(IntPtr.Zero)`）。
- `Interop/NativeMethods.cs:45-62, 129-134`：声明 `AttachThreadInput`、`BringWindowToTop`、`SetFocus`、`ShowWindow`、`ClipCursor`、`SetForegroundWindow`。
- `OverlayController.cs:1085-1166`（F7 激活与延迟重试）、`:1764-1841`（焦点归还）、`:999-1012`（激活入口）。
- 声明/注释：`README.md:20`“零游戏侵入”；`REQUIREMENTS.md:19` 列举禁止项；`docs/DEVELOPMENT.md:3` 说明“显式打开 F7…取得前台焦点…解除游戏可能留下的光标裁剪…归还游戏焦点”；`Services/GameWindowTracker.cs:24-26` 注释“不修改游戏窗口”；`Services/PanelWindowPlacement.cs:8-11` 仅约束本应用面板窗口。

**触发条件与行为事实**

- 用户按 F6/F7/F10/托盘打开面板、关闭面板、暂停、结束调查（`OverlayController.cs:519, 544, 1042-1082, 1457-1502, 1719-1742, 1822-1841`）时会走上述路径；F7 显式激活每次打开/F10 选图状态都会调用 `TryActivateWindow`/`TryBringToForeground`。
- 这些调用是标准 Win32 窗口/焦点管理：不读写游戏内存、不注入 DLL、不挂钩、不模拟键鼠输入、不截屏、不访问游戏文件（与 `REQUIREMENTS.md:19` 的枚举禁止项不冲突）。但它们确实会：临时把本线程加入游戏/前台线程输入队列（`AttachThreadInput`，虽在 `finally` 分离）；对目标窗口调用 `ShowWindow`（游戏最小化时会 `SW_RESTORE` 还原游戏窗口）、`BringWindowToTop`、`SetForegroundWindow`、`SetFocus`；在本插件取得前台时用 `ClipCursor(NULL)` 解除**系统级**光标裁剪。
- 因此“零游戏侵入”作为营销性总括、以及 `GameWindowTracker.cs:25`“不修改游戏窗口”的字面表述比实现更宽；README `:68` 与 DEVELOPMENT `:3` 已说明焦点归还/解除裁剪，属于文档内部口径不完全一致，而非隐藏的违规行为。
- 潜在竞态：`OverlayController.ReturnGameFocusIfBorrowedAfterHide`（`:1785-1820`）先检查前台是否仍为本应用/游戏，再调用 `WindowFocusService.TryReturnFocusToGame`（`:1822-1841`）；检查与 `SetForegroundWindow/ShowWindow` 之间用户若切到其他应用，存在把焦点抢回游戏或还原已最小化游戏的窄窗口。当前未做“调用前再次确认前台”的二次校验；`TryReturnFocusToGame` 自身也不检查当前前台归属。

**实际 vs 期望**

- 期望：对“零游戏侵入”的公开声明精确限定为“不读改内存、不注入、不挂钩、不模拟输入、不截屏、不访问游戏文件；仅使用标准窗口焦点 API”；避免“从不修改游戏窗口”的绝对措辞。焦点归还路径尽量不抢用户刚切走的前台。
- 实际：存在对游戏窗口的 `ShowWindow/SetForegroundWindow/SetFocus/AttachThreadInput` 与全局 `ClipCursor` 操作；文档/注释未完整覆盖这一范围。

**影响与定级理由**

- 功能/信任边界：不违反硬性禁止项，但可能影响独占全屏/游戏最小化时的窗口状态、与用户 Alt+Tab 竞态时短暂抢焦点/还原游戏；不会造成内存/文件/网络层面的安全影响。定级 **Low（声明准确性与焦点竞态）**。

**修复建议**

1. 更新 `README.md:20`、`REQUIREMENTS.md:19`、`docs/DEVELOPMENT.md:31` 与 `GameWindowTracker.cs:24-26` 注释，明确列出焦点管理 API 及“仅在本应用显式交互/归还焦点时调用”，将“不修改游戏窗口”改为“不修改游戏内容/文件，仅做标准前台焦点归还与解除光标裁剪”。
2. 在 `TryReturnFocusToGame` 调用前（进入 P/Invoke 前）再次确认 `GetForegroundWindow()` 仍为本应用窗口或游戏自身，否则放弃；对 `SW_RESTORE` 加同样保护，避免抢回已切走用户；记录失败原因而不强行解锁。
3. 实机验证独占全屏、无边框、Alt+Tab、最小化恢复下的焦点/光标行为（见“未实测与限制”）。

**置信度与测试覆盖**

- 置信度：**高**（代码路径明确）；真实游戏窗口副作用与竞态窗口未实机复现。
- 现有测试：`TestFocusPolicy`（`Program.cs:590` 附近）测试纯函数 `IsForegroundAllowed`；窗口/控制器测试通过 `ForegroundWindowProviderForTest`、`ReturnFocusToGameOverrideForTest`、`ActivateWindowOverrideForTest` 等钩子绕开真实 P/Invoke。`WindowFocusService`、`AttachThreadInput`、`ClipCursor`、`GetAsyncKeyState` 在测试工程 0 命中。

---

### SEC-06（Low）：游戏窗口仅按进程名 + 最大可见顶层窗口匹配，无路径/签名校验

**位置**

- `Services/GameWindowTracker.cs:29`（进程名常量 `"Phasmophobia"`）、`:41-75`（`Poll`：缓存校验 `IsWindow` + `GetWindowThreadProcessId` 与缓存 PID 相等，失效或每 4 秒重发现）、`:128-156`（`Process.GetProcessesByName(GameProcessName)`，按进程名建 PID 集合；异常仅捕获 `InvalidOperationException/Win32Exception/NotSupportedException` 并返回 `IntPtr.Zero`）、`:168-205`（`EnumWindows` 筛选可见、非 `WS_EX_TOOLWINDOW`、最小化优先、面积最大窗口）。
- `OverlayController.cs:204-227`（`_tracker.Poll(rediscover)` 作为唯一窗口来源；游戏丢失清空状态）、`:1822-1841`（焦点归还目标来自该追踪快照）。

**触发条件与行为**

- 任意本地进程以 `Phasmophobia.exe` 为映像名启动（真实游戏以外的本地程序、调试残留、同名副本），`FindGameWindow` 会将其最大可见非工具顶层窗口视作游戏窗口；此后前台许可判断（`ComputeAllowedForeground`）、面板定位（客户区 `GetClientRect/ClientToScreen`）、F6-F10 热键响应，以及关闭面板/暂停时 `WindowFocusService.TryReturnFocusToGame` 的 `ShowWindow/SetForegroundWindow` 都会指向该窗口。
- 反向：真实游戏被改名/以其他进程名启动时不会被识别（功能不可用）。多实例同名进程时仅取面积最大者，不区分路径/窗口类/标题。
- 已具备的正确防护：缓存句柄每次检查 `IsWindow` 且校验所属 PID 等于缓存 PID（`:43-48`），能避免 HWND 被系统复用时错误关联到其他进程；进程对象在 `finally` 中 `Dispose`（`:150-155`）。

**实际 vs 期望**

- 期望：至少明确“进程名是本地信任假设”，或在可访问时校验可执行文件路径/数字签名/窗口类，降低被同名本地程序误认的概率。
- 实际：完全按进程名 + 窗口几何选择，无路径/签名/窗口类白名单；与 `docs/DEVELOPMENT.md:31`“仅使用进程名与窗口只读信息”的声明一致，属于设计取舍而非实现偏差。

**影响与定级理由**

- 本地伪造/误识别：同用户本地进程可使插件把其当作游戏并对其执行焦点归还/窗口还原；不能借此读取该进程内存、注入或提权；对普通用户主要风险是隐私/可用性层面的误关联（例如同名程序为截图/录像工具时）。定级 **Low**。

**修复建议**

1. 可选增强：用 `QueryFullProcessImageNameW`（`PROCESS_QUERY_LIMITED_INFORMATION`）或 `Process.MainModule.FileName` 核对映像路径位于预期游戏目录；若因权限无法读取，回退并记录警告；或校验窗口类/标题特征。注意游戏以管理员运行时中等完整性进程可能无法读取路径，需与 UIPI 假设一并实测，避免误伤。
2. 在文档中写明“按进程名匹配，程序目录与本地进程环境视为可信”；至少保留当前 PID 缓存校验。
3. 添加 `GameWindowTracker` 单元/集成测试（可用测试进程模拟同名/无效句柄/进程退出场景，或在测试中注入窗口发现函数）。

**置信度与测试覆盖**

- 置信度：**高**（静态实现）。
- 现有测试：`GameWindowTracker` 在测试工程 0 命中；仅通过 `GameClientArea.TryGetBox(dummyHwnd)` 与控制器测试钩子间接覆盖前台/客户区逻辑。

---

### SEC-07（Low）：`SettingsValidator.Validate` 对 `Shortcuts == null` 抛出 NRE，而非返回校验错误

**位置**

- `Services/SettingsValidator.cs:19-28`：`UserSettings normalized = candidate.Clone();`（27）之后才 `normalized.Shortcuts ??= new ShortcutSettings();`（28）。
- `Models/SettingsModels.cs:95-104`：`UserSettings.Clone()` 第 97 行 `Shortcuts = Shortcuts.Clone()`；当 `Shortcuts` 为 `null` 时在 Clone 内抛 `NullReferenceException`，第 28 行的空值恢复永远不可达。

**触发条件与可复现性**

- 隔离工程实证：`SettingsValidator.Validate(new UserSettings { Shortcuts = null! })` 抛出 `NullReferenceException`，堆栈指向 `Models/SettingsModels.cs:95`（`Clone`）← `Services/SettingsValidator.cs:27`。
- 当前正式输入路径不会触发：`PersistedSettings.ToSettings()` 使用 `Shortcuts?.Clone() ?? new ShortcutSettings()`（`PortableSettingsStore.cs:166-175`）；隔离实证 `{"shortcuts": null}` 的便携配置可正常加载为默认快捷键且 `IsValid=True`。`SettingsWindow.BuildCandidateFromControls()` 始终构造非空 `Shortcuts`。因此这是**潜在 API 契约缺陷**，不是当前可由配置文件触发的崩溃。

**实际 vs 期望**

- 期望：按第 28 行防御意图，`Shortcuts == null` 应被归一化为默认值（或返回“设置对象无效”错误），不抛异常。
- 实际：`Validate` 在该输入下直接 NRE；若未来调用方/反序列化路径传入 `null`，设置窗口打开路径（`OverlayController.cs:1649-1653` 捕获后只记日志）会静默失败，用户看不到设置界面。

**影响与定级理由**

- 仅潜在代码路径；当前便携配置与 UI 路径安全，定级 **Low**。

**修复建议**

- 在 `UserSettings.Clone()` 中改为 `Shortcuts = (Shortcuts ?? new ShortcutSettings()).Clone()`，或把 `SettingsValidator.Validate` 的 `candidate.Shortcuts ??= new ShortcutSettings()` 移到 `Clone()` 之前（但 `Clone()` 本身对 null 不安全，建议两处都修）。
- 增加 `Validate(new UserSettings { Shortcuts = null })` 与 `PersistedSettings` 反序列化空字段测试。

**置信度与测试覆盖**

- 置信度：**高**（隔离工程实测）。
- 现有测试：`Program.cs:141-207` 覆盖默认设置、范围/步进、联动/独立、重复绑定；无 `Shortcuts=null` 测试；便携配置测试覆盖非法 JSON 回退，未覆盖 `{"shortcuts": null}`（本次隔离工程已验证该 JSON 路径正常）。

---

## 三、原暂停会话候选发现的复核处置

| 原候选 | 复核结论 | 理由与最终归属 |
| --- | --- | --- |
| 全局 UI 异常被 `App.xaml.cs:195-199` 无条件 `e.Handled=true`，只写纯内存 `AppLogger`（退出即丢）；`OverlayController` 主循环按消息去重并 `HidePanels` | **确认，定级 Medium** | 行号准确：`App.xaml.cs:195-199`、`AppLogger.cs:19-20,41-53`、`OverlayController.cs:176-190,1198-1202`；补充证据：日志不保留堆栈/类型/内部异常、Diagnostics 不展示内存日志、空 catch、状态可能先置位再抛异常导致持续失败。见 SEC-02。 |
| 畸形 Atlas JSON（`maps`/`legend` 为 null、元素为 null、重复 map key 等）无防御，`AtlasOverlayLoader.cs:89/131-133/688/708/731/848` 附近，`GameDataRepository.cs:267-277` 未捕获，启动失败而非降级 | **确认且扩大证据，定级 High（稳定性）**；但**部分驳回/收窄**原表述 | 确认：`legend=null`（89）、`maps=null`（131）、`maps` 元素 null（133）、`aliases/sources/alternateLayouts=null`（297/312/342）、adjusted 路径 `688/708/716/718/846/848`、adjusted 校验期不可读 PNG（804/905）均实证抛异常且 `GameDataRepository.cs:270/245` 未捕获。收窄：`atlas.json` 中 `legend`/`floor`/`spawn` 数组元素为 null（93/402/486）以及 `floors`/`spawns` 为 null（400/484）均被安全处理并记录 issue；**重复 map key 在 `Apply` 路径（133-138）已被处理，不崩溃**（测试 `atlas-duplicate-map-key` 返回 `issues=3`）；仅“主包重复 key + 存在 adjusted 时 `688` 的 `ToDictionary` 抛 `ArgumentException`”成立。语法错误 JSON 与不兼容 adjusted 能正常降级。见 SEC-01。 |
| `PathSafety.cs` 仅字符串前缀校验、不解析符号链接/联接点；`PortableSettingsStore.cs` 固定 `.tmp` 写入并 `File.Move(overwrite:true)` 的符号链接/单实例边界；`GameWindowTracker` 仅按进程名/窗口缓存；`AttachThreadInput/ShowWindow/SetForegroundWindow/ClipCursor` 与“零游戏侵入”措辞的边界；UIPI 高完整性前台 `GetAsyncKeyState` 待验证假设 | **拆分确认并降级为 Low / 待验证假设** | `PathSafety` junction 实证通过（SEC-03，Low：需本地写目录前提）；`.tmp` 硬链接覆盖实证，符号链接未直接实测（SEC-04，Low；`Local\` 同会话单实例正常，仅跨会话/并发边界）；`GameWindowTracker` 按进程名+面积选择属实且缓存 PID 校验有效（SEC-06，Low 设计边界）；焦点 API 不违反 `REQUIREMENTS.md:19` 枚举的禁止项，但“零游戏侵入/不修改游戏窗口”措辞过宽（SEC-05，Low）；UIPI 无法在本次无管理员/无游戏环境实证，保留为“待验证假设 H1”，不冒充确定漏洞。 |
| 已核查可能是正常项：无联网/遥测/注册表写入、单实例 Mutex、托盘 Icon 资源、FloorPlanView 图片流释放、文本仅作 TextBlock 渲染、发布 ZIP 无禁止分发文件 | **独立复核通过（附边界说明）** | 逐项见第四节；补充边界：`Local\` 互斥是会话级；发布 ZIP 共 328 条目（326 非空文件 + 2 目录项），无禁止分发文件；图片/配置链接问题见 SEC-03/SEC-04。 |

---

## 四、已核查未发现问题清单

| # | 核对项 | 证据与结论 |
| --- | --- | --- |
| 1 | 不读改游戏内存、不注入 DLL、不挂钩、不模拟输入、不截图/OCR/模板识别/日志推断、不修改游戏文件 | `Interop/NativeMethods.cs:39-166` 仅 `user32.dll`/`kernel32.dll` 的窗口枚举、客户区/矩形、DPI、`GetAsyncKeyState`、`SetWindowPos/SetWindowLongPtr/SetWindowDisplayAffinity` 等；无 `OpenProcess/ReadProcessMemory/WriteProcessMemory/VirtualAllocEx/CreateRemoteThread/SetWindowsHookEx/RegisterHotKey/SendInput/keybd_event/mouse_event/GetDC/BitBlt/CopyFromScreen`；生产源码无 `Process.Start`、`unsafe`、`AllowUnsafeBlocks`。`GameWindowTracker` 仅 `Process.GetProcessesByName("Phasmophobia")` 取 PID 后 `EnumWindows` 读取窗口属性；无游戏文件路径或游戏内存访问。`SetWindowDisplayAffinity` 声明存在但生产代码未调用（无影响）。 |
| 2 | 不联网、不上传、无遥测 | 生产源码检索 `HttpClient/WebClient/HttpWebRequest/WebRequest/Socket/TcpClient/UdpClient/NamedPipe/System.Net/Dns` 均无命中；唯一 `Uri` 为 `TrayIconService.cs:179` 的 `pack://application:,...` 本地 WPF 资源；`FieldNotes.cs:15` 读嵌入资源；无遥测/反馈上报代码。 |
| 3 | 不写注册表、AppData 或系统目录；不请求管理员权限 | 生产源码无 `Registry/RegistryKey/Environment.GetFolderPath/SpecialFolder/EventLog/ManagementObject`；`app.manifest:6-12` 声明 `requestedExecutionLevel level="asInvoker" uiAccess="false"`；唯一业务写盘位置为 `PortableSettingsStore.cs:30-31, 107-110` 的 `AppContext.BaseDirectory\portable-settings.json`（及 SEC-04 的 `.tmp`）；`AppLogger.cs:5-8, 41-53` 为纯内存 `Queue`（上限 500）+ `Debug.WriteLine`，不写日志文件；`DiagnosticsWindow.cs:155-166` 仅用户点击按钮时写系统剪贴板，不写盘。 |
| 4 | 单实例 | `App.xaml.cs:9-33` `Mutex(initiallyOwned:true, @"Local\GhostOverlay.SingleInstance", out createdNew)`；第二实例提示后 `Shutdown(0)`，不释放未拥有 mutex；`OnExit`（175-190）仅在 `_ownsMutex` 时 `ReleaseMutex` 并 `Dispose`，捕获 `ApplicationException`。同一登录会话内有效；会话级限制与并发保存边界见 SEC-04。 |
| 5 | 托盘 Icon 资源与释放 | `GhostOverlay.csproj:47` 将 `Assets\GhostOverlay.ico` 作为 WPF `Resource`；`TrayIconService.cs:175-193` 通过 pack URI 加载并用 `using` 释放流，异常回退 `SystemIcons.Application.Clone()`；`Dispose`（138-156）隐藏/释放 `NotifyIcon`、`ContextMenuStrip`、`Icon`（`finally` 确保图标释放）；`ShowBalloonTip` 异常被捕获不影响主流程。 |
| 6 | 图片资源释放与解码路径 | `Views/FloorPlanView.cs:633-656`：`using FileStream`（`FileMode.Open, FileAccess.Read, FileShare.Read`）→ `BitmapImage.CacheOption=OnLoad`、`CreateOptions=IgnoreColorProfile`、`Freeze()`，`EndInit` 在流释放前完成加载，不长期占用文件；`catch` 返回 `null` 降级；`SetScene`（148-182）按规范化路径缓存，切图释放旧引用，空图释放；路径来源经 `MapPanelView.xaml.cs:208-213`（`repository.TryResolveAssetPath`）或 `PreviewWindow.xaml.cs:355`；`TryResolveAssetPath` 的根内链接边界见 SEC-03。 |
| 7 | 文本仅作 WPF 文本/矢量渲染，无 HTML/脚本执行面 | 全量 XAML 仅 WPF 控件（`TextBlock`/`ScrollViewer` 等），无 `WebBrowser`、`Navigate`、`XamlReader`、`XmlReader`/DTD、`BinaryFormatter`、动态程序集加载；数据字段（JSON 中文资料）通过控件属性/`FormattedText`/`TextBlock.Text` 渲染，不解析为标记；`FieldNotes.cs:13-17` 反序列化嵌入式 `GhostOverlay.FieldNotes.json`（编译期资源，运行时不落盘）。 |
| 8 | 发布 ZIP 清洁性 | `release/GhostOverlay-v1.2.3-win-x64.zip`（75,893,428 字节）中央目录共 **328 条目 = 326 个非空文件 + 2 个目录项**，解压总量 **173,127,875 字节**；全部条目位于 `GhostOverlay\` 下；按 `portable-settings|.tmp|atlas-adjusted|preview.html|Backups/|samples/|Templates|.pdb|.cs|.csproj|.bat|.md|.xaml|tests?/` 扫描 **0 命中**；仅含运行所需的 `Data/*.json`、`Assets/Atlas/atlas.json` + 50 张 PNG、应用与运行时二进制/资源。注：本项只做条目审查，未解压执行（见限制）；版本/文档口径差异由 docs 审计负责。 |
| 9 | 便携配置读取健壮性与数据最小化 | `PortableSettingsStore.cs:33-68` 读取固定文件并 `catch (IOException/UnauthorizedAccessException/JsonException/NotSupportedException)` 回退默认；`SettingsValidator.cs:19-72` 校验快捷键、重复绑定、`MapPanelMode`、40%-120%/5% 步进；`PersistedSettings`（`PortableSettingsStore.cs:135-176`）仅固定设置字段，无对局/隐藏数据；隔离工程验证 `{"shortcuts": null}`、`uiScalePercent=2.0`、`null`、语法损坏、`shortcuts.mapPanel=null` 均不抛异常且回退合法默认/拒绝；写入失败只在调用方弹警告并内存生效（`OverlayController.cs:1630-1637`）。链接/临时文件边界见 SEC-04。 |
| 10 | 观察式快捷键（不注册全局热键、不拦截/模拟输入） | `KeyboardShortcutMonitor.cs:61-64` 默认仅 `(NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0`；`:84-110` 按下沿 `down && !wasDown` 检测，长按不连跳；`:112-130` 要求 Ctrl/Alt/Shift/Win 精确匹配；`OverlayController.cs:283-316` 仅在前台许可时轮询并 `SyncStates` 防粘键；无 `RegisterHotKey`、无键盘钩子、不记录按键内容。测试 `Program.cs:209-262` 用注入 `keyStateProvider` 验证单次触发/长按不连跳/暂停只允许恢复/修饰键精确匹配通过（本次未重跑套件，依据现有测试代码）。 |
| 11 | 数据校验主流程（Data JSON）与 Atlas 相邻正常路径 | `GameDataRepository.ReadDataFile/TryReadJson`（`369-413, 1063-1097`）捕获 JSON/IO 异常并记 issues；`LoadItems/LoadMaps/LoadGhosts/ValidateCursedLocation/ValidateAndNormalizeGhost`（415-1061）做重复、必填、长度、范围、坐标 0..1、引用校验，并在去重后构建 `ToDictionary`（76-81）避免重复键异常；Atlas 语法错误、空 `legend`/`floor`/`spawn` 元素、`floors`/`spawns` 为 null、adjusted 不兼容/重复 key/空 floor 元素均可降级（见 SEC-01 表）；真正缺口仅为 SEC-01 列出的结构空值/Element null/adjusted 校验期 I/O 异常。 |
| 12 | 本应用面板定位/样式 API 仅作用于自身窗口 | `PanelWindowPlacement.cs:17-26, 28-46, 48-57, 73-113` 的 hwnd 均来自 `WindowInteropHelper(window)`（本进程 WPF 窗口）；`SetClickThrough` 只改 `WS_EX_TRANSPARENT|WS_EX_NOACTIVATE` 并用 `SWP_NOZORDER|SWP_NOACTIVATE|...|SWP_FRAMECHANGED` 刷新，样式未变化时幂等跳过；`PlaceWindowBox` 使用 `SWP_NOZORDER|SWP_NOACTIVATE|SWP_NOOWNERZORDER|SWP_NOSENDCHANGING`，不激活/不改 Z 序；`PanelDragController` 事件在 `Dispose` 全部退订，失焦/丢失捕获取消未提交拖动并释放捕获（73-92, 281-355）。 |
| 13 | 进程/窗口 API 句柄缓存与 PID 校验 | `GameWindowTracker.cs:41-57` 每次 `Poll` 先验证缓存 `IsWindow` 且 `GetWindowThreadProcessId` 的 PID 等于 `_gameProcessId`，失效立即重发现；`Process` 对象在 `finally` 中释放（150-155）；避免 HWND 复用误关联（同进程同名风险见 SEC-06）。 |
| 14 | 退出与资源释放主路径 | `App.xaml.cs:162-193` `OnExit` 调用 `_controller?.Dispose()`（`OverlayController.cs:148-162` 停止并退订定时器、关闭两侧窗口、释放托盘、置空）；`DiagnosticsWindow.xaml.cs:39-49` 关闭时停定时器并退订；`TrayIconService.Dispose` 幂等（138-156）；`PanelDragController.Dispose` 幂等退订（73-92）。异常路径的静默捕获见 SEC-02；退出阶段空 `catch` 不掩盖安全边界突破。 |

---

## 五、待验证假设（未冒充确定漏洞）

### H1（待验证）：游戏以高完整性（管理员）运行时，`AttachThreadInput`/`SetForegroundWindow`/`GetAsyncKeyState` 可能受 UIPI/完整性级别限制

- **假设**：GhostOverlay 以 `asInvoker` 中等完整性运行（`app.manifest:9`），若 Phasmophobia 以管理员权限运行（高完整性），`WindowFocusService.cs:79-94` 的 `AttachThreadInput` 跨完整性挂接、`SetForegroundWindow`/`SetFocus` 可能失败（代码只检查最终 `GetForegroundWindow()`，未检查每个 API 返回值），且 `KeyboardShortcutMonitor.cs:63` 的 `GetAsyncKeyState` 在更高完整性前台窗口获得焦点时可能返回 0 或不可见，导致 F6-F10 无响应或面板无法取得焦点。
- **为什么不能确认**：本次无管理员会话、无真实 Phasmophobia，未在 Windows 11 上以高完整性前台窗口实测 `GetAsyncKeyState`/`AttachThreadInput` 的具体行为；不同 Windows 版本/游戏全屏模式可能不同。代码本身对激活失败有日志/重试降级（`OverlayController.cs:1104-1165, 1423-1426`），不会崩溃，但用户可能只看到热键无效。
- **验证方法**：在测试机以管理员启动任意高完整性窗口/游戏，以普通权限启动 GhostOverlay，分别验证 `GetAsyncKeyState` 返回值与 F6/F7/F10 响应、`AttachThreadInput` 返回值与 `GetForegroundWindow` 最终结果；查看内存日志（`--diagnostics` 或调试器）。若成立，文档建议“不要以管理员运行游戏”，或在激活/热键失败时给托盘气泡提示。

### H2（待验证）：独占全屏/最小化场景下 `ShowWindow(SW_RESTORE)`、`ClipCursor(NULL)` 的实际副作用与焦点抢回竞态

- **假设**：游戏独占全屏失焦自动最小化后，插件关闭面板调用 `WindowFocusService.TryReturnFocusToGame`（`:43-49`）会先 `SW_RESTORE` 再置前，可能与用户已切到其他应用的操作竞态（`OverlayController.cs:1785-1841` 的检查与调用非原子）；`ClipCursor(IntPtr.Zero)` 在插件取得前台时解除系统光标裁剪，若游戏仍依赖裁剪则可能出现光标逃逸/游戏内鼠标行为异常。
- **为什么不能确认**：无真实游戏与多显示器/独占全屏环境；代码对独占全屏激活失败有警告提示，但实际显示模式组合未实测。
- **验证方法**：实机在窗口化/无边框/独占全屏三种模式下重复 F7/F10/Alt+Tab/最小化/关闭面板，观察光标裁剪、游戏窗口还原与焦点归属。

### H3（待验证）：`%TEMP%` 之外的真实 WPF UI 异常是否会被 `DispatcherUnhandledException` 捕获及捕获后的进程状态

- **假设**：WPF 中部分异常（如渲染线程异常、`StackOverflowException`、`OutOfMemoryException`、`AccessViolationException`）不受 `DispatcherUnhandledException` 处理或进程仍会终止；而可捕获的 UI 异常被 `e.Handled=true` 吞掉后，窗口树/数据绑定可能处于不一致状态，后续热键/面板行为未知。
- **为什么不能确认**：本次未启动主程序或注入 UI 异常（只读审计约束 + 避免产生配置/焦点干扰）；静态可确认处理代码无条件吞异常，但具体运行时表现需测试。
- **验证方法**：在隔离测试环境对 `--preview` 或测试窗口触发已知 UI 事件异常，观察托盘/窗口/进程状态与 `AppLogger.Snapshot()`。

### H4（待验证）：大体积/深层 JSON 或特制图片造成的本地资源消耗

- **假设**：`File.ReadAllText` + `JsonSerializer.Deserialize`（`GameDataRepository.cs:1077-1078`、`PortableSettingsStore.cs:43-44`）与 `BitmapImage` 解码（`FloorPlanView.cs:642-649`）无显式文件大小/像素上限；在本地可写输入被替换的前提下，超大 JSON/特制图片可能造成高内存占用或解码耗时。
- **为什么不能确认**：需构造大文件/图片做资源测量；与 SEC-03 相同前提（本地可写应用资源目录/配置），在单用户便携信任模型下优先级低，故未单独作为确定缺陷计级。

---

## 六、未实测与限制

1. **只读约束**：未修改任何业务源码、`Data/`、`Assets/`、`docs/`、`README`、`release/`、配置；仅写入 `audit/security.md`。未运行 `publish.bat`。未运行完整 `tests/GhostOverlay.SmokeTests`（其会向工作区写出预览图等，与只读约束冲突）；对测试覆盖的结论来自阅读测试源码，而不是本轮重跑结果。
2. **未实机**：未启动 `GhostOverlay.exe`，未安装/运行 Phasmophobia，未实测真实窗口焦点、`AttachThreadInput`、`SetForegroundWindow`、`ClipCursor`、`GetAsyncKeyState`、UIPI 高完整性、独占全屏、多显示器/混合 DPI、Alt+Tab 竞态；SEC-05/SEC-06/H1/H2/H3 的真实副作用与触发范围未动态验证。
3. **SEC-02 未动态触发**：仅静态确认 `e.Handled=true`、日志内容与主循环异常处理；未构造 WPF 运行时异常注入（避免启动应用产生配置/托盘残留与干扰桌面）。
4. **符号链接**：本机无管理员权限，`New-Item -ItemType SymbolicLink` 失败（“此操作需要管理员权限”）；SEC-03 用目录 junction（`mklink /J`，无需管理员）实证，SEC-04 用硬链接（`CreateHardLinkW`）实证；文件符号链接的写入跟随未单独执行，按 Win32 标准语义判断并与硬链接结果一致标注。
5. **隔离工程边界**：`%TEMP%\go-sec-audit` 为工作区源码的逐字节副本 + 复制的最小数据/Atlas 资源；行号与工作区一致；未覆盖 WPF/窗口模块编译（仅编译 Models 与指定 Services/Path/Store/Validator 源文件）。验证输出保存在 `%TEMP%\go-sec-audit\harness-output.txt`，属临时产物、不属于仓库交付物，可安全删除。
6. **发布 ZIP**：只读取中央目录做条目/名称/体积扫描；未解压执行、未做二进制签名/哈希/恶意软件扫描；ZIP 时间戳为 2026-12-26，未验证其与当前源码逐字节对应关系（本报告只就安全分发内容作结论）。
7. **动态环境**：未对 .NET 运行时/WPF 自身在 AppData 的隐式缓存写入做进程级监控，只审计应用源码写盘调用；应用代码本身无 AppData/注册表写入调用。
8. **行号基准**：工作区 `HEAD=e1b4b64` 的当前文件行号；`README` 仍标 V1.2.2、`GhostOverlay.csproj` 为 1.2.3，版本口径差异交由 docs 审计处理，不影响本报告安全结论。

---

## 七、修复优先级

| 优先级 | 事项 | 对应 | 建议时机 |
| --- | --- | --- | --- |
| **P0（先修）** | 给 Atlas/adjusted 加载与校验加异常隔离 + 空值/元素/重复键防御 + `ComputeSha256` 异常处理；补畸形 JSON 回归测试（保证非法数据只进 `DataIssues/DataWarnings` 并可降级） | SEC-01 | 下一次构建/发布前必须完成 |
| **P1（高价值）** | UI/主循环异常处理：保留异常类型/堆栈/内部异常，限频提示用户，避免静默僵尸状态；主循环持续失败时显式报错或有序退出；`--diagnostics`/托盘暴露最近错误 | SEC-02 | 与 P0 同批或紧随其后 |
| **P2（低风险快速修复）** | `UserSettings.Clone()`/`SettingsValidator.Validate` null `Shortcuts` 安全处理 + 测试；便携配置唯一临时文件 + 拒绝跟随重解析点 | SEC-07, SEC-04 | 同批顺手修复 |
| **P3（加固/合规）** | `PathSafety` 最终路径/重解析点校验或明确本地目录信任假设；更新“零游戏侵入/不修改游戏窗口”措辞；焦点归还前二次确认前台，避免抢回 | SEC-03, SEC-05 | 后续迭代或发版说明前 |
| **P4（可选增强）** | `GameWindowTracker` 可执行路径/签名/窗口类校验，并实测 UIPI 高完整性场景后再决定取舍；按 H1-H4 做实机/资源验证 | SEC-06, H1-H4 | 有余力时；至少把 H1 写入已知限制/FAQ |

---

## 附录 A：隔离工程关键输出摘录

- 基线：`OK AtlasLoaded=True maps=17 ghosts=30 issues=0 warnings=0`
- `atlas-legend-null`：`THROW System.NullReferenceException`；`AtlasOverlayLoader.cs:line 89` ← `GameDataRepository.cs:line 270`
- `atlas-maps-null`：`THROW System.NullReferenceException`；`AtlasOverlayLoader.cs:line 131` ← `GameDataRepository.cs:line 270`
- `atlas-map-element-null`：`THROW System.NullReferenceException`；`AtlasOverlayLoader.cs:line 133` ← `GameDataRepository.cs:line 270`
- `atlas-aliases-null` / `atlas-sources-null` / `atlas-altlayouts-null`：`NullReferenceException`；分别 `297` / `312` / `342`（经 `ApplyMap` ← `Apply:178` ← `Load:270`）
- `adjusted-map-element-null`：`NullReferenceException`；`AtlasOverlayLoader.cs:line 708`
- `adjusted-legend-element-null`：`NullReferenceException`；`AtlasOverlayLoader.cs:line 716`
- `adjusted-altlayout-element-null`：`NullReferenceException`；`AtlasOverlayLoader.cs:line 846`
- `adjusted-spawn-element-null`：`NullReferenceException`；`AtlasOverlayLoader.cs:line 848`
- `canonical-dupkey-plus-adjusted`：`ArgumentException: An item with the same key has already been added. Key: 6_tanglewood_drive`；`AtlasOverlayLoader.cs:line 688`
- `canonical-nulllegend-plus-adjusted`：`NullReferenceException`；`AtlasOverlayLoader.cs:line 718`
- `canonical-nullmap-plus-adjusted`：`NullReferenceException`；`AtlasOverlayLoader.cs:line 688`
- `adjusted-image-locked`：`IOException: The process cannot access the file ...`；`AtlasOverlayLoader.cs:line 804`（`ValidateLayout` → `ComputeSha256:905`）
- 正常降级：`atlas-syntax-error` → `OK AtlasLoaded=False maps=17 ghosts=30 issues=2 warnings=1`；`atlas-duplicate-map-key` → `OK AtlasLoaded=True ... issues=3`；`atlas-legend-element-null` / `atlas-floor-element-null` / `atlas-spawn-element-null` / `atlas-floors-null` / `atlas-spawns-null` 均 `OK`（有 issues/warnings）；`adjusted-duplicate-map-key` / `adjusted-floor-element-null` → `OK` 且 warning“核对未通过…已忽略并改用 atlas.json”。
- `PathSafety`：`PathSafety('link/secret.txt') => True full='...\ps-root\link\secret.txt' exists=True`（junction 真实目标 `...\ps-outside`）；`..\ps-outside\secret.txt` / `sub/../../ps-outside/secret.txt` / 绝对路径 → `False`。
- 便携硬链接：`CreateHardLink(.tmp -> victim) => True err=0`；`ApplyPersistence => Persisted=True Warning=<null>`；`victim content='{\r\n  "SchemaVersion": 1, ...'`；`config exists=True .tmp exists=False victim exists=True`。
- 便携畸形读取：`{"shortcuts": null}` → `shortcuts.MapPanel='F6' Remember=True scale=0.5 valid=True`；`{"uiScalePercent": 2.0}` / `null` / `{ invalid json` / `{"shortcuts": {"mapPanel": null}, ...}` → 均 `valid=True`（默认设置回退，无异常）。
- `SettingsValidator.Validate(new UserSettings { Shortcuts = null! })`：`THROW System.NullReferenceException`；`Models/SettingsModels.cs:line 95` ← `Services/SettingsValidator.cs:line 27`。

## 附录 B：发布 ZIP 扫描统计

- 文件：`release/GhostOverlay-v1.2.3-win-x64.zip`，75,893,428 字节。
- 条目：328（326 个非空文件 + 2 个显式目录项 `GhostOverlay\Assets\`、`GhostOverlay\Assets\Atlas\base\`）；解压后总量 173,127,875 字节。
- 禁止分发/开发残留扫描命中：0（`portable-settings.json`、`.tmp`、`atlas-adjusted.json`、`preview.html`、`Backups`、`samples`、`Templates`、`.pdb`、`.cs`、`.csproj`、`.bat`、`.md`、`.xaml`、`tests` 均未出现）。
- `Data/` 7 个 JSON 与 `Assets/Atlas/atlas.json` + 50 张底图 PNG 均在包内；全部条目位于 `GhostOverlay\` 根目录下。
