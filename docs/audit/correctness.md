# GhostOverlay V1.2.3 核心正确性审计报告（task-3）

> **状态：终稿（续审完成 2026-12-31）。**
> 本报告在中期稿基础上完成续审：F-01/F-02 已在隔离临时副本中动态验证；补读 Settings/MapSelector/Preview/Diagnostics/App/GameDataRepository/HotkeyParser/MonitorLayout/AppLogger/V2Tests 等路径；复核 D-01；新增 F-03（游戏最小化且本应用面板前台时被隐藏，与 `IsForegroundAllowed` 单测断言矛盾）、F-04（游戏最小化时托盘打开鬼魂窗闪现后隐藏）、F-05（`--ghost-query` 独立模式设置二次打开回退旧值，静态确认）与 D-02（开发者/预览文案残留）。
> 审计为只读：未修改任何业务源码、Data、Assets、docs、README、release 或配置，未运行 `publish.bat`；工作区唯一写入为本文件。动态验证仅在 `%TEMP%\go-audit-final`（`git archive --format=zip HEAD` 导出的快照副本，含临时探针 `AuditProbe.cs`）与 `%TEMP%\go-audit-fakegame`（临时模拟游戏窗口）中进行，工作区未产生新的 samples/bin/obj 或源码改动（`git diff` 为空，未跟踪文件仍仅为原有 `docs/changes.diff`、`docs/先读我.md`、`docs/地图核对.md`、`archive/`、`audit/`）。

## 1. 范围与方法

### 1.1 审计对象

- 工作目录：`E:\GhostOverlay`，git HEAD `e1b4b64`（V1.2.3 候选源码）；SDK：.NET 10.0.405；OS：Windows。
- 范围：核心状态机（`OverlayController`/`QuerySession`）、窗口交互与焦点归还（`GhostQueryWindow`/`MapQueryWindow`/`SettingsWindow`/`MapSelectorWindow`/`PreviewWindow`/`DiagnosticsWindow`/`App`）、相关服务（`TrayIconService`/`MonitorLayout`/`HotkeyParser`/`AppLogger`/`PortableSettingsStore`/`SettingsValidator`/`EvidenceFilter` 等）以及既有离线测试覆盖。
- 不属本子代理结论范围：数据内容与 Atlas 50 底图哈希/点位数值（数据子代理）、安全与发布包（安全/验收子代理）。`GameDataRepository` 仅核查加载/合并/校验编排与路径解析等非数据逻辑。

### 1.2 验证基线（沿用中期 + 本次续审）

**沿用中期证据（同一 HEAD `e1b4b64`，`%TEMP%\go-audit-correctness` 独立副本，`GHOSTOVERLAY_TEST_TRACE=1`）：**
- `dotnet run --project tests\GhostOverlay.SmokeTests\GhostOverlay.SmokeTests.csproj -c Debug` → **通过 20 项，失败 0 项**（exit 0）。
- 同命令 `-c Release` → **通过 20 项，失败 0 项**（exit 0）；生成 16 张预览图于临时副本 `samples\previews-20261218\`（未逐张视觉检查）。
- 结论：当前工作树自洽，22 条注记/7 钥/15 待验证、切层复位断言在 Windows 临时副本可编译并通过；可补充交接文档“新增测试尚未在 Windows 执行”的空白。

**本次续审（`%TEMP%\go-audit-final`，`git archive --format=zip HEAD` 导出 + 复制 `docs/`，源码与工作区一致）：**
- 仅在临时副本新增 `tests\GhostOverlay.SmokeTests\AuditProbe.cs` 并在临时 `Program.cs` 注册 `Run("审计探针 F-01/F-02 动态验证", TestAuditProbe)`；未改工作区任何文件。
- 探针使用真实 WPF 窗口、真实 `OverlayController` 私有 `Tick`/`OpenGhostQueryFromTray`（反射调用，与既有测试 `SetPrivateField` 同口径）与 `FocusSimulator`（既有测试的前台模拟器）。
- 为让 `GameWindowTracker` 真实发现“游戏窗口”，在 `%TEMP%\go-audit-fakegame` 编译了一个最小 WinForms 窗口，程序集名 `Phasmophobia.exe`（标题 `Phasmophobia Audit Dummy`，位于屏外，仅测试期间运行，测试结束 `Kill` 清理；未接触真实游戏）。
- 探针运行（Debug）：**通过 1 项，失败 0 项**（exit 0）；同时在临时副本复跑既有测试 `前台焦点策略`、`Alt+Tab 状态保留`、`延迟激活安全`、`窗口稳定性` → **各通过 1 项，失败 0 项**。

**探针原始输出摘录（关键行）：**

```text
[PROBE F-01] phasmophobiaProcessCount=0
[PROBE F-01] step1 tray-open: GhostPanelOpen=True ghostVisible=True creates=1 show=1
[PROBE F-01] step2 tick-no-game: ghostVisible=True hide=0
[PROBE F-01] step3 paused: IsPaused=True ghostVisible=False GhostPanelOpen=True hide=1
[PROBE F-01] step4 resumed: IsPaused=False ghostVisible=False GhostPanelOpen=True show=1
[PROBE F-01] step5 tick-after-resume: ghostVisible=False show=1 hide=1
[PROBE F-01] step6 tray-open-again: ghostVisible=True show=2 creates=1
[PROBE F-02] SettingsWindow Topmost=True ShowInTaskbar=False WindowStyle=None AllowsTransparency=True IsVisible=True
[PROBE F-02] tick1 discoveredGame=True
[PROBE F-02] resolvedGameHwnd=0x60F38 client=1002x664
[PROBE F-02] after F7: ghostVisible=True ghostTopmost=True foregroundIsGhost=True
[PROBE F-02] after F6: mapVisible=True mapTopmost=True
[PROBE F-02] caseA dialogOpen foreground=SettingsDialog: ghostVisible=True mapVisible=True
[PROBE F-02] caseB dialogOpen foreground=OtherApp: ghostVisible=True mapVisible=True
[PROBE F-02] caseC dialogClosed foreground=OtherApp: ghostVisible=False mapVisible=False
[PROBE F-02] caseD dialogClosed foreground=Game: ghostVisible=True mapVisible=True
[PROBE TOPMOST] zOrderIndex(top=0) panel=13 dialog=14 otherApp=56 total=490 panelVisible=True dialogVisible=True panelTopmost=True dialogTopmost=True
[PROBE TOPMOST] panelAboveOther=True dialogAboveOther=True
[PROBE TOPMOST] MapSelectorWindow Topmost=True ShowInTaskbar=False WindowStyle=None AllowsTransparency=True
[PROBE MIN] before minimize: ghostVisible=True ghostForeground=True
[PROBE MIN] after SW_MINIMIZE: isIconic=True clientBoxNull=True
[PROBE MIN] tick(game minimized + ghost foreground): ghostVisible=False ghostHideCount=1
[PROBE MIN] SyncWindowVisibility(true)(game minimized + ghost foreground): ghostVisible=False
[PROBE MIN] after tick snapshot=min=False client=True allowedProbe=True
[PROBE MIN] restored client=Box { X = -13993, Y = -13970, Width = 1585, Height = 962 } query=Box { X = -12761, Y = -13639, Width = 322, Height = 299 } usable=True requested=True open=True paused=False
[PROBE MIN] after restore + tick: ghostVisible=True ghostShowCount=2 ghostHideCount=1
[PROBE MIN] closed ghost: visible=False open=False
[PROBE MIN] tray-open while game minimized: visibleImmediately=True open=True show=3
[PROBE MIN] next tick after tray-open minimized: ghostVisible=False open=True hide=3
```

### 1.3 证据分级口径

- **已动态验证**：在临时副本以真实代码 + 真实 WPF 窗口/模拟游戏窗口运行探针复现；不含真实 Phasmophobia/真实键鼠 Alt+Tab。
- **静态判断**：逐行代码路径 + 既有单测断言/文档对照确定，未动态运行（F-05、D-01、D-02 等）。
- **未实测**：真实游戏前台/独占全屏/跨进程 Alt+Tab/多显示器/DPI/真实托盘点击等，见 §4。

## 2. 发现

| ID | 严重级别 | 标题 | 证据等级 | 状态 |
| --- | --- | --- | --- | --- |
| F-01 | Medium | 无游戏时托盘打开鬼魂窗，托盘暂停→恢复后窗口不重现 | 已动态验证（临时副本） | 保留 |
| F-02 | Medium | 设置/选图模态对话框打开期间 Alt+Tab 到其他程序，Topmost 面板仍停留在其他软件之上 | 已动态验证（分支 + Topmost z-order；未真实按键） | 保留 |
| F-03 | Medium（条件性；独占全屏下可能为 High） | 游戏最小化（含独占全屏失焦被最小化）且本应用面板在前台时，`Tick` 仍无条件隐藏面板，与 `IsForegroundAllowed` 及单测断言矛盾 | 已动态验证（模拟最小化窗口）+ 静态 | 新增 |
| F-04 | Low | 游戏运行但最小化时从托盘打开鬼魂查询，窗口闪现并抢焦点后在下一次 Tick 立即隐藏 | 已动态验证（模拟最小化窗口） | 新增 |
| F-05 | Low–Medium | `--ghost-query` 独立模式保存设置后，本次运行内再次打开设置仍显示旧值，取消会回退旧缩放 | 静态判断（C# 值传递语义确定） | 新增 |
| D-01 | Info/Low | 交接文档/diff 与工作树实际源码不一致（26 条注记 vs 22 条） | 已核对（文件计数 + 测试） | 保留并重核 |
| D-02 | Info | 开发者/预览模式文案残留（`--diagnostics` 写“五列日志顺序”；`--preview` 页脚写“严格按进入调查卡车后激活”） | 静态核对 | 新增（低优先级） |

### F-01（Medium）：无游戏时经托盘打开的鬼魂窗口，托盘暂停后恢复不会重新显示

- **位置**：`OverlayController.cs:1467-1502`（`TogglePauseByUser`，恢复分支 `:1490-1498` 仅在 `_latestSnapshot is GameWindowSnapshot snapshot && !_dialogOpen` 时 `SyncWindowVisibility`）、`:229-244`（`Tick` 无游戏分支；`:236-239` 仅在 `!GhostPanelOpen || _ghostWindow is not { IsVisible: true }` 时调用 `HideGhostWindow()`，无恢复显示路径）、`:650-698`（`SyncWindowVisibility`，`:657-665` 要求有快照且客户区有效）、`:1570-1597`（`OpenGhostQueryFromTray`，`:1577-1589` 无游戏时用 `MonitorLayout.TryGetWorkArea` 工作区回退并 `ShowGhostWindow(..., activateForInteraction:true)`）、`:1457-1465`（`SetPausedByUser`）；`Services/TrayIconService.cs:38-42`（暂停项仅绑定 `onPause`，无游戏也可用）、`:113-118`（暂停/恢复项仅由 `isPaused` 控制使能）、`:84`（托盘双击同样走 `onOpenGhostQuery`）；`Services/QuerySession.cs:152`（`IsGhostWindowRequested => GhostPanelOpen && !IsPaused`）、`:183-190`（`TogglePause` 不改 `GhostPanelOpen`）。
- **触发步骤（已动态复现）**：
  1. 游戏未运行（`_tracker.Poll` 返回 null，`_latestSnapshot == null`）；托盘“鬼魂查询与证据筛选…”（或双击托盘）→ `OpenGhostQueryFromTray` → 工作区回退 → 鬼魂窗可见（探针：`GhostPanelOpen=True ghostVisible=True creates=1 show=1`）。
  2. 下一次 `Tick` 无游戏分支：`GhostPanelOpen=true` 且窗口可见 → 不隐藏（探针：`ghostVisible=True hide=0`）。
  3. 托盘“暂停全部辅助显示” → `SetPausedByUser(true)` → `TogglePauseByUser`：`IsPaused=true`、`HidePanels()` 隐藏鬼魂窗，`GhostPanelOpen` 保持 true（探针：`IsPaused=True ghostVisible=False GhostPanelOpen=True hide=1`）。
  4. 托盘“恢复全部辅助显示” → `TogglePauseByUser` 恢复分支因 `_latestSnapshot == null` 跳过 `SyncWindowVisibility`；`IsPaused=false`（探针：`ghostVisible=False GhostPanelOpen=True show=1`）。
  5. 后续每 `Tick` 走无游戏分支：`HideGhostWindow()` 为无操作，无任何显示恢复路径（探针：两次 Tick 后仍 `ghostVisible=False show=1 hide=1`）。
  6. 再次点击托盘鬼魂项 → `OpenGhostQueryFromTray` 重新 `ShowGhostWindow` 才恢复（探针：`ghostVisible=True show=2 creates=1`，实例复用、状态未丢）。
- **实际 vs 期望**：实际恢复后鬼魂窗仍隐藏；期望按 `REQUIREMENTS.md:69` §5.7“暂停保留所有状态与开关意图，恢复后还原此前可见状态（仍受前台许可约束）”——此场景无游戏、无前台许可障碍（无游戏时托盘鬼魂窗按设计保持可见，见 `OverlayController.cs:234` 注释与 README §二），恢复应重现暂停前可见的鬼魂窗。
- **影响**：无游戏时用托盘查鬼魂 → 误点暂停/恢复后窗口“消失”，玩家以为状态丢失（状态实际保留，再点托盘才回来）；与“暂停只隐藏并保留状态，仅 F9/托盘可恢复”的承诺不一致。仅影响常规模式 + 无游戏 + 托盘打开鬼魂窗；`--ghost-query` 独立模式由 `App.StartStandaloneGhostQuery` 单独管理，不走此路径。
- **修复建议**：`TogglePauseByUser` 恢复分支在 `_latestSnapshot == null` 时，若 `_session.GhostPanelOpen && _ghostWindow != null`（或已有 `GhostPanelOpen` 意图），用与 `OpenGhostQueryFromTray` 相同的工作区回退（`MonitorLayout.TryGetWorkArea(IntPtr.Zero)` → `ToDockBox` → `ShowGhostWindow(..., activateForInteraction:false)`，不抢焦点），或让 `Tick` 的 `!gamePresent` 分支在 `!IsPaused && _session.IsGhostWindowRequested` 且窗口已存在但隐藏时按上次/工作区位置恢复显示（仅恢复已创建实例，不自动创建新窗口）。
- **置信度**：高（调用链确定 + 临时副本动态复现，探针 6 步输出如上）。
- **现有测试覆盖**：**未覆盖**。`tests/GhostOverlay.SmokeTests/V2Tests.cs:1287-1293` 仅在游戏快照存在、双面板打开时测试 F9 暂停/恢复；`tests/.../Program.cs:530-539` 仅测 `QuerySession.TogglePause` 状态标志。全测试目录检索无 `Tray`/`OpenGhostQueryFromTray`/`托盘` 用例（grep 0 命中）。

### F-02（Medium）：设置/选图模态对话框打开期间 `Tick` 不处理前台许可，Alt+Tab 到其他程序时 Topmost 面板仍停留在其他软件之上

- **位置**：`OverlayController.cs:268-281`（`_dialogOpen` 分支在 `UpdateForegroundTracking` 之后直接 `ApplyPanelInteraction()` / `ArrangeVisiblePanels` / `UpdateTray` / `return`，不调用 `ComputeAllowedForeground`/`SyncWindowVisibility`，也不隐藏任何窗口）；`:398-422`（`IsForegroundAllowed` 的 `ownForeground` 仅认地图/鬼魂两个句柄，不含对话框）；`:1599-1669`（`OpenSettingsDialog`：`:1609` 置 `_dialogOpen=true`，`:1619` `ShowDialog()`，`finally` 清标志后 `:1662-1666` 才按实时前台 `SyncWindowVisibility`）；`:1514-1568`（`OpenMapSelectorDialog` 同构）；`:650-665`（`SyncWindowVisibility` 也含 `!_dialogOpen` 条件）。
- **窗口属性（已读 XAML 顶部 + 动态读取实例属性）**：
  - `SettingsWindow.xaml:1-19`：`WindowStyle="None"`、`AllowsTransparency="True"`、`ResizeMode="CanResize"`、`ShowInTaskbar="False"`、`Topmost="True"`（探针实例：`Topmost=True ShowInTaskbar=False WindowStyle=None AllowsTransparency=True`）。
  - `MapSelectorWindow.xaml:1-17`：`WindowStyle="None"`、`AllowsTransparency="True"`、`ResizeMode="NoResize"`、`ShowInTaskbar="False"`、`Topmost="True"`（探针实例属性同上）。
  - 面板窗口：`GhostQueryWindow.xaml:8-16`（`Topmost="True"`、`ShowInTaskbar="False"`、`ShowActivated="True"`）、`MapQueryWindow.xaml:8-15`（`Topmost="True"`、`ShowInTaskbar="False"`、`ShowActivated="False"`）。
- **触发步骤**：窗口化/无边框全屏游戏在前台 → F7 打开鬼魂面板（Topmost）→ 点击面板 ⚙（或托盘设置/地图选择）打开模态设置/选图对话框（`_dialogOpen=true`，`ShowDialog()` 期间同一 Dispatcher 的 `DispatcherTimer` 继续 `Tick`）→ 对话框仍打开时 Alt+Tab 到浏览器等其它程序（游戏未最小化）。
- **实际（动态验证）**：
  - 临时副本探针（真实 WPF 鬼魂窗/地图窗 + 真实 `SettingsWindow` 实例 + 模拟游戏窗口 + `FocusSimulator`，`_dialogOpen` 用与既有测试相同的反射置位方式模拟模态期）：
    - `caseA dialogOpen foreground=SettingsDialog: ghostVisible=True mapVisible=True`（设计意图：实时预览保持可见）；
    - `caseB dialogOpen foreground=OtherApp: ghostVisible=True mapVisible=True`（**缺陷**：前台已切到其他程序，面板仍可见）；
    - `caseC dialogClosed foreground=OtherApp: ghostVisible=False mapVisible=False`（对照：对话框关闭后同一前台立刻隐藏）；
    - `caseD dialogClosed foreground=Game: ghostVisible=True mapVisible=True`（切回游戏恢复）。
  - Topmost z-order 实测：真实 Topmost 面板与真实 `SettingsWindow`（均 `Topmost=True`）在非 Topmost“其他应用”窗口激活后仍位于其上方（z-order 索引 top=0：`panel=13`、`dialog=14`、`otherApp=56`；`panelAboveOther=True`、`dialogAboveOther=True`，且两者 `IsVisible=True`）。WPF `Topmost` 窗口失活后仍留在 topmost 带，不随 Alt+Tab 降到普通窗口之下。
- **期望**：`REQUIREMENTS.md:65` §5.3“切到其他软件或最小化时仅隐藏不关闭且不响应，切回游戏仅恢复此前可见/打开的面板”。对话框打开且用户 Alt+Tab 离开时，面板不应继续压在其他软件之上；`REQUIREMENTS.md:75` §6.2 的“实时预览当前可见面板”应仅在本应用/游戏仍处于前台时成立。
- **影响**：设置/选图对话框打开期间切到浏览器、聊天等窗口，鬼魂/地图面板（以及 Topmost 的模态对话框本身）仍悬浮在其他程序之上，遮挡内容；对“切到其他软件仅隐藏”的承诺失效。属于中等频率操作（改设置时切窗口查资料/对比）可触发。
- **修复建议**：
  1. 在 `_dialogOpen` 分支计算前台许可，并把对话框自身句柄（或同进程窗口）纳入“本应用前台”判定（`IsForegroundAllowed` 增加 dialog hwnd 参数/重载，或 `OpenSettingsDialog`/`OpenMapSelectorDialog` 保存 `dialogHwnd` 供 `ComputeAllowedForeground` 使用）。
  2. 当前台为游戏或本应用对话框/面板时保持面板可见并执行 `ArrangeVisiblePanels`（满足实时预览）；当前台为其他程序或游戏最小化时调用 `SyncWindowVisibility(false)`（或至少 `HidePanels()`），但保留 `_dialogOpen` 与对话框状态，回到游戏/对话框后再恢复。
  3. 对话框本身 `Topmost=True` 且 `ShowInTaskbar=False`，即使隐藏面板仍会悬浮于其他程序之上且不在 Alt+Tab 列表；建议同步处理（如前台为非本应用时暂时隐藏/取消 Topmost，或设置 `ShowInTaskbar=True`/Owner 使其可被切回），需与“实时预览/模态不丢焦点”设计一起评审。
- **置信度**：高（代码路径 + 临时副本 A/B/C/D 动态验证 + Topmost z-order 实测）。保留项：未真实按 Alt+Tab 键、未用真实跨进程浏览器/真实 Phasmophobia 做端到端截图；`ShowDialog()` 模态循环本身用 `_dialogOpen` 字段 + 真实 `SettingsWindow` 实例模拟（WPF 模态对话框继续泵 Dispatcher 消息属框架既定行为）。
- **现有测试覆盖**：**未覆盖“对话框打开时 Alt+Tab”**。`V2Tests.cs:2221-2239`（F-3）仅用 `SetPrivateField(controller, "_dialogOpen", true)` 验证“延迟激活任务不得从设置窗口抢焦点”，未调用 `Tick`/未验证面板可见性；全测试目录无 `OpenSettingsDialog`/`OpenMapSelectorDialog`/`ShowDialog` 调用（grep 0 命中）；`TestAltTabStatePreservationV22`（`:1893-2142`）在无对话框状态下用 `SyncWindowVisibilityForTest(false/true)` 验证隐藏/恢复。

### F-03（Medium，条件性；独占全屏下可能为 High）：游戏最小化且本应用面板在前台时，`Tick` 仍无条件隐藏面板，与 `IsForegroundAllowed` 及单测断言矛盾

- **位置**：`OverlayController.cs:247-258`（`clientBox = GameClientArea.TryGetBox(current.Handle)` 为 null 时直接 `HidePanels()`、`_lastClientBox=null`、`_layoutDirty=true`、`_focusBorrowedFromGame=false` 后 `return`，发生在 `UpdateForegroundTracking`/`ComputeAllowedForeground` 之前）；`:650-665`（`SyncWindowVisibility` 中 `visible = allowedForeground && !_session.IsPaused && !_dialogOpen && clientBox != null`，即使 `allowedForeground=true`，客户区为 null 仍隐藏）；`:398-422`（`IsForegroundAllowed`：`:409-413` 明确“本应用交互窗口在前台时始终允许交互：独占全屏游戏失焦时可能被系统最小化，不能因此把刚取得焦点的 F7 面板立刻隐藏”）；`tests/GhostOverlay.SmokeTests/Program.cs:600-601,606`（单测断言“独占全屏失焦导致游戏最小化时，已取得焦点的鬼魂窗口仍应允许交互”“游戏无客户区但鬼魂窗口在前台时仍应允许交互”）。
- **触发步骤**：游戏运行中（窗口化/无边框/独占全屏）→ F7 打开鬼魂窗（或 F10 地图可交互、设置对话框打开）使本应用窗口在前台 → 游戏窗口变为最小化（`IsIconic=true`，`GameClientArea.TryGetBox` 返回 null；独占全屏游戏在失焦时可能由系统/游戏自行最小化，代码注释亦如此假设）→ 下一次 `Tick`。
- **实际（动态验证）**：临时副本探针中，真实模拟游戏窗口经 `ShowWindow(SW_MINIMIZE)` 后 `isIconic=True clientBoxNull=True`；将模拟前台设为鬼魂窗口句柄（`ghostForeground=True`）后调用真实 `Tick`：`ghostVisible=False ghostHideCount=1`；直接 `SyncWindowVisibility(true)` 同样 `ghostVisible=False`。随后 `SW_RESTORE` + 放大客户区（1585×962，Query 322×299 可用）后 `Tick`：`ghostVisible=True ghostShowCount=2`——即隐藏是“最小化期间临时隐藏”，游戏恢复且客户区足够时恢复显示（但恢复时 `activateForInteraction:false`，不重新取得焦点）。
- **期望**：按 `IsForegroundAllowed` 的规则与 `Program.cs:600-606` 的既有断言，游戏最小化/无客户区但本应用交互窗口在前台时应保持可交互、不隐藏；按 `REQUIREMENTS.md:8` §零.1 与 `:65` §5.3，F7 每次打开都必须取得正常前台焦点并可操作，切到其他软件或最小化时才隐藏（此时前台是本应用面板，不是其他软件）。
- **影响**：若真实 Phasmophobia 在独占全屏下因 F7 抢焦点而被系统最小化（代码注释承认“可能”），则 F7 面板会在下一次 Tick（≤200ms）被隐藏，玩家无法交互，表现为“独占全屏按 F7 后窗口闪一下消失”，直到切回游戏才重现且不自动取得焦点——即独占全屏下 F7 主功能失效。窗口化/无边框模式（游戏不最小化、客户区仍有效）不受影响。**真实游戏独占全屏是否触发最小化未实机验证**，故严重级别标注为条件性 Medium（若实机复现则升为 High）。
- **修复建议**：
  1. 调整 `Tick` 顺序：在 `clientBox == null` 分支先计算前台归属；若前台为本应用交互窗口（地图/鬼魂/对话框，且非 `_dialogOpen` 预览等特殊态），保留面板可见（可跳过重排、沿用上次位置，不写回异常尺寸/Anchor），仅当本应用不在前台或游戏最小化且前台是其他程序时 `HidePanels()`。
  2. `SyncWindowVisibility` 对 `ownForeground` 情形放宽 `clientBox != null` 要求（已有窗口时只隐藏不重排；或 `ArrangeVisiblePanels` 仅在客户区有效时执行），与 `IsForegroundAllowed` 的纯函数规则保持一致。
  3. 同时在该分支重置 `_wasAllowedForeground=false`、`_inputNeedsSync=true`，避免恢复时跳过 `KeyboardShortcutMonitor.SyncStates` 造成旧按键状态误触发（静态观察，见 `OverlayController.cs:286-290`）。
- **置信度**：高（`Tick`/`SyncWindowVisibility` 动态复现 + 与既有单测断言直接矛盾）；对真实 Phasmophobia 独占全屏失焦最小化的触发概率为中等（未实机）。
- **现有测试覆盖**：**纯函数层已断言允许（`Program.cs:600-601,606`），但 `Tick`/`SyncWindowVisibility` 层未覆盖**。`TestAltTabStatePreservationV22` 的“游戏最小化”用例（`V2Tests.cs:2091-2117`）仅在 `focus.Foreground=gameHwnd`（游戏非前台/最小化且本应用不在前台）时调用 `SyncWindowVisibilityForTest(true)`，期望隐藏，与 F-03 场景（本应用窗口在前台）不同；无 `Tick` 级“游戏最小化 + 本应用窗口前台”用例。

### F-04（Low）：游戏运行但最小化时从托盘打开鬼魂查询，窗口闪现并抢焦点后在下一次 Tick 立即隐藏

- **位置**：`OverlayController.cs:1570-1597`（`OpenGhostQueryFromTray`：`:1578-1583` `GetCurrentGameClientBox()` 返回 null 时不论“无游戏”还是“游戏最小化/客户区无效”，一律回退 `MonitorLayout.TryGetWorkArea` 工作区；`:1588` `ShowGhostWindow(available, activateForInteraction:true)` 显示并激活）；`:247-258`（下一次 `Tick` 发现游戏存在但 `clientBox == null` → `HidePanels()`）；`Services/TrayIconService.cs:47-48,84`。
- **触发步骤**：游戏运行中且已最小化（`_latestSnapshot` 非空、`IsMinimized=true`/无客户区）→ 托盘“鬼魂查询与证据筛选…”（或双击托盘）。
- **实际（动态验证）**：临时副本探针在模拟游戏窗口最小化后调用 `OpenGhostQueryFromTray`：`visibleImmediately=True open=True show=3`（窗口立即显示并尝试激活）；紧接着一次 `Tick`：`ghostVisible=False open=True hide=3`（窗口被隐藏，`GhostPanelOpen` 仍为 true；游戏恢复且客户区足够后按 F-01 同路径可恢复显示）。
- **期望**：游戏已运行但最小化时，要么明确不显示（保持状态，待游戏恢复后再显示，不闪现、不抢焦点），要么像无游戏托盘模式一样保持可交互；不应“显示后 200ms 内消失”。按 `REQUIREMENTS.md:65` §5.3 最小化时仅隐藏，不应先激活再隐藏。
- **影响**：低。视觉闪现 + 短暂抢焦点；状态不丢，游戏恢复后仍可见（与 F-01 不同，F-01 是恢复后不重现）。与 F-03 同源（`clientBox == null` 处理与前台/最小化判定不一致）。
- **修复建议**：`OpenGhostQueryFromTray` 区分 `_latestSnapshot == null`（无游戏，走工作区回退）与“游戏存在但最小化/无客户区”（不显示或按 F-03 修复后的规则处理，可仅保持 `GhostPanelOpen=true` 并 `UpdateTray`，待游戏恢复前台时由 `SyncWindowVisibility` 显示）。
- **置信度**：高（临时副本动态复现）。
- **现有测试覆盖**：**未覆盖**（无托盘/`OpenGhostQueryFromTray` 测试）。

### F-05（Low–Medium）：`--ghost-query` 独立模式保存设置后，本次运行内再次打开设置仍显示旧值，取消会回退旧缩放

- **位置**：`App.xaml.cs:103-128`（`StartStandaloneGhostQuery`：`:105` `UserSettings settings = PortableSettingsStore.LoadOrDefault(...)`；`:115` 闭包 `() => OpenStandaloneSettings(queryWindow!, settings, baseDirectory, workArea)` 捕获该局部变量；`:121` 用该 `settings` 计算首次布局）、`:137-160`（`OpenStandaloneSettings(GhostQueryWindow queryWindow, UserSettings settings, ...)`：`:139-142` 用形参 `settings` 构造 `SettingsWindow`；`:143-148` 保存后 `settings = dialog.ResultSettings.Clone();` 仅重赋方法形参，`:146-147` 应用于窗口并写便携配置；`:149-152` 取消分支用形参 `settings` 回退预览；`:154-159` 用形参重新 `Arrange`）。`Models/SettingsModels.cs:69-104`：`UserSettings` 为引用类型，`Clone()` 返回新实例。
- **触发步骤**：以 `GhostOverlay.exe --ghost-query` 启动 → 点面板 ⚙ 打开设置 → 把界面大小从 50% 改到 80% 并“保存设置”（窗口即时应用 80%；若勾选“记住设置”则同时写盘）→ 再次点 ⚙ 打开设置。
- **实际（静态推演）**：第二次打开时 `OpenStandaloneSettings` 收到的是 `StartStandaloneGhostQuery` 闭包中仍指向初始对象的 `settings`（`UserSettings` 为类，重赋形参不改变调用方变量），因此对话框滑块显示 50% 而非已保存的 80%；若此时点“取消”，`:151` 执行 `queryWindow.ApplyUiMetrics(settings.EffectiveGhostScalePercent)` → 把窗口缩回 50%，本次运行内“已保存”的 80% 被回退（但磁盘上的 `portable-settings.json` 仍是 80%，下次启动又变回 80%）。`--ghost-query` 首次保存的当次调用内窗口应用 80% 正确（`:146` 用重赋后的形参）。
- **期望**：保存后本次运行内再次打开设置应显示当前生效的 80%，取消应回退到当前生效的 80%；便携配置与内存状态一致（与常规模式 `OverlayController.OpenSettingsDialog` 的 `_settings = dialog.ResultSettings.Clone()` 行为一致，见 `OverlayController.cs:1622`）。
- **影响**：仅 `--ghost-query` 独立模式、且在同一次运行内多次打开设置时出现；造成设置显示与生效值不一致、取消操作意外回退缩放。属真实功能缺陷，不涉及数据丢失（磁盘配置正确）。
- **修复建议**：把独立模式设置保存为字段或引用容器（如 `private UserSettings? _standaloneSettings;` 在 `StartStandaloneGhostQuery` 赋值、`OpenStandaloneSettings` 中更新该字段并供闭包读取），或让 `OpenStandaloneSettings` 返回更新后的 `UserSettings` 并由调用方回写捕获变量（例如把逻辑改为 `StartStandaloneGhostQuery` 内局部函数 `void OpenSettings()` 直接更新外层 `settings`）。同时可补一条离线测试/可测重构验证“保存→再次打开→取消”不丢失当前值。
- **置信度**：高（C# 引用传递/形参重赋语义确定，代码路径短且无其他回写）；**未动态运行** `--ghost-query` 双开设置（未启动真实 WPF App 进程）。
- **现有测试覆盖**：**未覆盖**。全测试目录无 `--ghost-query`/`OpenStandaloneSettings`/`StartStandaloneGhostQuery` 用例（grep 无命中）；`TestSettingsAndPortableStore`（`Program.cs:664` 起）仅测试 `SettingsWindow` 与 `PortableSettingsStore` 本身，不经过 `App`。

### D-01（Info/Low，文档与追溯性）：交接文档/diff 与工作树实际源码不一致（26 条注记 vs 22 条）

- **证据（实际工作树，本次重核）**
  - `Assets/Atlas/field-notes.json` 实际 **22 条**：`钥`×7 + `A`×6 + `B`×5 + `C`×3 + `D`×1（PowerShell `ConvertFrom-Json` 计数：`array count=22`，`glyph[钥]=7 / A=6 / B=5 / C=3 / D=1`）。
  - `Views/MapPanelView.xaml.cs:498-502`：图例标签为 `"钥" => "钥", _ => $"{n.glyph}·待验证"`。
  - `Views/FieldNotes.cs:19-22`（仅 `ImageStatus=available` 且 `"Assets/Atlas/"+image` 与 `floor.Image` 忽略大小写相等且 sha256 相等才匹配）、`:24-54`（与图钉/其他注记冲突时 24 步避让半径 22/34/46、画引线、18×18 方标完全在图片矩形内；`Clear()` 使用 `scene.Pins` 的 `BadgeCenter`（>=21 DIP）与 `used`（>=22 DIP））。
  - `tests/GhostOverlay.SmokeTests/Program.cs:292-296`：断言 `notes.Count == 22`、`钥 == 7`、`A/B/C/D == 15`。
- **证据（交接材料）**
  - `docs/changes.diff` 共 719 行，`"glyph":` 行共 **26 条**（含“躲/藏/险”旧分类）；`docs/changes.diff:568-591` 为旧版 `FieldNotes.Draw`（仅“<21 跳过”，无避让/引线/边界检查）；`:699-701` 旧测试断言 `notes.Count == 26`、`钥 == 7`、`险 == 4`；`:498-502` 附近为旧版托盘提示上下文（当前源码对应内容已不同）。
  - `docs/地图核对.md` 共 32 行，为 26 行旧注记；`docs/先读我.md:30` 写“预览脚本在 Node 模拟页面元素逐页计数 133+26”。
- **影响**：按交付文档审查/验收会误判实际行为（例如认为图例有“躲/藏/险”三类说明、认为共 26 个注记）；`changes.diff` 不是当前源码的可信增量；`release/`（2026-12-26）与 `archive/old-RC1` 是否与本工作树（源码 2026-12-25 10:53）一致无法由该 diff 证明，需另行核对二进制/嵌入资源（属验收/发布子代理范围）。
- **建议**：重新生成 `changes.diff` 与核对表/先读我，使其与 tracked 源码一致；或在交接包中明确“文档所述为上一轮候选”。不要以旧 26 条 diff 作为当前 V1.2.3 的验收依据。
- **置信度**：高（逐文件计数 + 测试通过）。
- **现有测试覆盖**：测试只覆盖“实际 22 条”的断言，不校验文档一致性。

### D-02（Info，低优先级文案残留）：`--diagnostics` 写“五列日志顺序”；`--preview` 页脚写旧激活语义

- **位置/证据**：
  - `DiagnosticsWindow.xaml.cs:117`：`builder.AppendLine(" 鬼魂查询：F7 打开/关闭右侧窗口；七项证据三态（未处理/确认/排除）、候选计数、五列日志顺序未命中置灰、仅看候选；…")`；实际为 **三列**：`REQUIREMENTS.md:55` §4.3“默认日志三列顺序（游戏原生日志英文名字母序 A→Yurei）”，`GhostQueryWindow.xaml.cs:15` 注释亦为“三列日志顺序”，`Program.cs` 测试名“三列日志顺序”。同段 `:117` 与 `archive/GhostOverlay-v1.2.2/DiagnosticsWindow.xaml.cs:117` 完全相同，属旧版文案未同步。
  - `PreviewWindow.xaml:97` 页脚：`正常模式请直接双击 GhostOverlay.exe（严格按进入调查卡车后激活）`；“进入调查卡车后激活”是旧版自动识别/自动显示语义，当前 V1.2.3 为纯手动、默认静默、由玩家 F6/F7/托盘主动打开（`REQUIREMENTS.md:18` §一.2、`README.md:19`、`OverlayController.cs:12-15`）。该文本仅出现在 `--preview` 开发/验收窗口。
- **影响**：不影响运行逻辑；会误导开发者/验收者（诊断文本与实际列数不符、预览页脚与手动模式定位不符）。
- **建议**：将 `DiagnosticsWindow.xaml.cs:117` 的“五列”改为“三列”；将 `PreviewWindow.xaml:97` 页脚改为“正常模式请直接双击 GhostOverlay.exe（纯手动查询，默认静默，按 F6/F7 或托盘打开）”。
- **置信度**：高（静态文本对照）。
- **现有测试覆盖**：未覆盖文案一致性（`TestDataRepository`/预览图测试不校验该句；`AssertVisibleTextClean` 仅检查禁用英文/ID token）。

## 3. 已核查、未发现问题的路径

### 3.1 中期已核查条目（续审复核，保留证据）

- **切层复位（V1.2.3 改动）**：`Services/QuerySession.cs:154-181`（`CycleFloor` → `SetFloor`；`SetFloor` 先比较同层再 `ResetViewport()`，同层返回 false 不重置；`ResetViewport` 清 Zoom/Pan/SelectedPointId/ExpandedPointId，`Models/RoundStateModels.cs:141-148`）。`OverlayController.cs:592-618`（F8：未选入口方案/单层不切；`CycleFloor` 后 `RefreshFromState`）。`Views/MapPanelView.xaml.cs:746-769`（图例/图钉跨层跳转：仅当 `FloorIndex` 改变才把 Zoom/Pan 归 1/0，保留调用前设置的 Selected/Expanded → 高亮保留；同层不重置）；`:714-744`（图例/图钉点击先设 Selected/Expanded 再 `SwitchToPointFloor`）；`:436-455`（楼层按钮走 `_session.SetFloor`）。与 `docs/先读我.md:19` 和实际测试 `tests/.../Program.cs:550-...`（Zoom=3/PanX=124/SelectedPointId 被 F8 清除；`SelectedPointId == null`；`SelectLayout` 归零）一致。**未发现缺陷。**
- **会话状态保留/清理语义**：`Models/RoundStateModels.cs:85-107`（`ResetFilters` 清除证据/排除/搜索/仅看候选、保留已选鬼魂；`ResetAll` 另清已选/展开/滚动）；`Models/RoundStateModels.cs:150-157`（`MapRoundState.ResetAll`/`ResetViewport`）；`QuerySession.EndSurvey`（`:207-217`）清 Map/Ghost/开关键/Anchor/Picker/暂停；`StartOrUpdateMap`（`:50-66`）重置楼层/视口；`SelectLayout`（`:75-91`）只重置地图侧。`OverlayController.EndSurveyFromUser`（`:1719-1742`）调 `EndSurvey`+`ClosePanelsInternal`+归还焦点；`HandleGameLost`/`ClearSurveyState`（`:1744-1762`）。**未发现缺陷。**
- **F6/F7 关闭/隐藏分离与焦点归还**：`OverlayController.cs:482-590`（F6/F7 切换、F10、Ctrl+F12 分派）、`:1042-1083`（`FinalizePanelClose`：仍有 F7/F10/对话框时不提前归还游戏焦点；无交互界面且关闭面板原为前台才按借用规则归还）、`:323-351`（`_focusBorrowedFromGame` 借用追踪；切到其他程序清标记）、`:1785-1841`（`ReturnGameFocusIfBorrowedAfterHide`/`ReturnFocusToGame` 先隐藏后看真实前台）、`:1168-1196`（`HideMapWindow`/`HideGhostWindow` 仅取消拖动、释放本窗口捕获、隐藏；ghost 递增激活代次使排队重试失效）。`WindowFocusService.cs:15-112`（`TryActivateWindow` → `TryBringToForeground`；`TryReturnFocusToGame` 对最小化游戏先 `ShowWindow(SW_RESTORE)`；`ClipCursor(IntPtr.Zero)` 仅在确实取得前台时调用；AttachThreadInput finally 分离）。**未发现缺陷。**
- **快捷键观察式轮询**：`Services/KeyboardShortcutMonitor.cs:67-130`（`SyncStates` 重新获得前台时写上一帧；`Poll` 仅下降→上升沿触发；`onlyAllowedAction` 暂停时只允许 PauseResume；修饰键精确匹配；`mapKeyDown` 仍更新）。`OverlayController.cs:457-480`（Hold 模式 `HoldMapKeyDown` 写入、松开时 `SyncWindowVisibility`；暂停/失焦后 `_inputNeedsSync` 使 `SyncStates` 重同步）。**未发现缺陷。**（F-03 修复建议中提到的“最小化分支未置 `_wasAllowedForeground/_inputNeedsSync`”为相关静态观察，未单独判为已复现缺陷。）
- **F7 打开时激活/延迟重试**：`OverlayController.cs:845-916`、`:1085-1166`（`_ghostActivationGeneration` 失效旧重试；重试仅在实时前台为游戏/本鬼魂窗/非选图状态地图时执行；Alt+Tab 后放弃；独占全屏失败仅日志）。**未发现缺陷。**（既有 `延迟激活安全` 测试在临时副本复跑通过。）
- **面板几何/拖动/命中**：`Integration/PanelDock.cs:11-38`（默认 1920×1080@50% Map(37,359,390,362)、Query(1493,359,390,362)；Anchor 归一化；缩放按可用空间钳制）；`Services/PanelWindowPlacement.cs:28-46,73-125`（`SWP_NOZORDER|SWP_NOACTIVATE` 放置；点击穿透样式幂等写入）；`Services/PanelDragController.cs:94-151,157-210,305-350`（阈值内不捕获不提交；拖动夹在客户区；失焦/丢捕获取消并还原原框；双击拖动柄仅复位该侧；`FinishPointer` 在客户区不大于面板时还原不写 Anchor）；`GhostQueryWindow.xaml.cs:102-108,140`、`MapQueryWindow.xaml.cs:56-62,100`；`OverlayController.cs:924-991`（仅在拖动提交/双击/设置恢复默认位置时写 Anchor 或重排）。**未发现缺陷。**
- **地图内部缩放/平移/图钉命中**：`Views/FloorPlanView.cs:231-254`（`ZoomAt` 以光标为锚：推导 newPan 公式与 `ComputeContentRect` 一致，随后 `SetViewport` 按图片实际宽高夹取平移）；`:537-556,598-616`（`ClampViewport`/`ClampViewportForImage`：maxPan=(draw−viewport)/2）；`:445-506`（`BuildSnapshot`：锚点用 x/y，圆牌中心用 displayX/Y 缺失回退 x/y，跳过 NeedsRecalibration/缺 x/y/无物品项）；`:287-314`（左键命中图钉优先，否则开始拖动）；`:618-625`（窗口尺寸变化只夹取视口）；`MapPanelView.xaml.cs:793-812`（ViewportChanged 写回 session；+/- 按钮 1.2 倍；复位）。**未发现缺陷。**
- **新注记绘制与图钉避让**：`Views/FieldNotes.cs:19-22`（仅 ImageStatus=available 且 “Assets/Atlas/”+image 与 floor.Image 忽略大小写相等且 sha256 相等才匹配）；`:24-54`（以 `scene.ImageRect` 定位；避让图钉圆牌中心 21 DIP、既往注记 22 DIP；24 次尝试仍不清则跳过；目标位置画引线；方标需完全落在图片矩形内；颜色按钥/险/藏/其它）。`Views/FloorPlanView.cs:389-391`（有图且 `_showPins && _floor != null` 才绘制；注记先于图钉绘制，图钉在上层；注记不参与命中，仅图例说明）。`MapPanelView.xaml.cs:248`（`EmptyFloorHint` 仅在无点位且无注记时显示）。各带注记楼层与 `RenderLegend` 合并方案楼层计数已核对（详见中期稿）；**未发现缺陷；注记/引线/避让的视觉效果未实机检查（预览图仅生成未逐张查看）。**
- **证据三态与拟魂规则**：`Services/EvidenceFilter.cs:36-62`（先手动排除；`MatchesEvidence`：Confirmed 必须 possible、Excluded 必须非 possible、Unknown 无约束；possible=ghost.Evidence+SpecialEvidence+AdditionalEvidence+NightmareForcedEvidence 经 `ResolveEvidenceId` 映射去重）；`:108-171`（ResolveEvidenceId 按 id/NameZh/NameEn/Aliases 归一化匹配，另有中文速查习惯名兜底；找不到返回 null → 该证据名不计入 possible）；`:174-210`（`BuildMimicHint`：仅当 orb 为 Confirmed/Excluded 时输出；各分支与候选一致）。`GhostQueryWindow.xaml.cs:299-301` 只在 hint 非空时显示。`Views/GhostCardView.xaml.cs:58-128`（剩余证据数按卡片 evidence/forced/additional 三组求 mark!=Excluded 计数，拟魂额外灵球注明“不占 3 项标准证据名额”）、`:420-437`（`ResolveMark` 通过 `ResolveEvidenceId`）；`GhostQueryWindow.xaml.cs:490-500,699-708`（点击循环 Unknown→Confirmed→Excluded→Unknown，写回外部 state 后 `RefreshAll`）。**未发现缺陷。**（`BuildMimicHint` 的“灵球已排除：拟魂仍在候选中。”分支在正常逻辑下不可达，属防御性代码；不判为 bug。）
- **鬼魂查询刷新/滚动/展开**：`GhostQueryWindow.xaml.cs:213-241`（状态签名只含 marks/excluded/search/onlyCandidates/selected/detailsExpanded；外部状态变化才全量刷新）、`:243-379`（先保存 CardScrollOffset；ghostChanged 时滚动归 0；卡片键含 ghostId+marks+DetailsExpanded 才重渲染；空选中隐藏卡并回顶；签名末尾更新）、`:407-428`（恢复滚动夹到 ScrollableHeight 后回写 state）、`:430-438`（ScrollChanged 跟踪，除非 suppress/pending/未加载）、`:440-451`（展开状态写 state 并更新签名/卡片键，不 RefreshAll）、`:453-469`（收起按钮回顶）、`:519-540`（点击鬼魂：changed 时归顶并抑制跟踪；同鬼魂重复点击不重置滚动）、`:542-561`（重置/全部重置 + 清缓存）。`Views/GhostCardView.xaml.cs:33-156`（Render 重建全部文本/证据条/长资料，`SetDetailsExpansion` 抑制事件防回环）、`:381-418`（收起/切换事件；`_suppressDetailsToggle` 防重入）。**未发现缺陷。**（“隐藏重开后滚动位置保持”的实际断言仅在测试中通过；真实模态隐藏→Show 的 Loaded 触发路径未实机。）
- **设置校验/便携配置/对话框**：`Services/SettingsValidator.cs:19-72`（快捷键解析、重复组合检测、游戏常用键冲突仅对无 Ctrl/Alt/Win 的单键；模式枚举；三比例 40–120 且 5% 步进；联动时把 Map/Ghost 比例同步为 UiScale）；`Models/SettingsModels.cs:14-34`（UiScale Clamp/Snap/Format）、`:91-93`（Effective* 比例：联动取 UiScale）；`Services/PortableSettingsStore.cs:33-69`（不存在→默认；反序列化→强制 RememberSettings=true→校验失败回退默认）；`:75-133`（Remember=false 时删除旧文件，失败仅警告；Remember=true 写 `.tmp` 后 `Move(overwrite)`，失败清理并返回警告，内存设置已生效）；`OverlayController.cs:1599-1669`（保存后 `_settings`/`_shortcuts` 重建、Toggle 模式清 Hold 键、`ApplyPreviewSettings`、便携保存警告气泡；取消/异常回退 `original`；finally 清 `_dialogOpen`、重同步输入、恢复焦点；随后按当前实时前台 `SyncWindowVisibility`）；`SettingsWindow.xaml.cs:111-196`（滑块联动/独立、恢复默认 50%、恢复全部默认、预览回调）、`:279-291`（保存前校验，失败显示错误不关窗）。**未发现缺陷。**（独立模式设置回写问题见 F-05；`PortableSettingsStore` 未实际写盘测试于本次审计，仅读测试名。）

### 3.2 本次续审新增核查条目

- **`SettingsWindow.xaml` 完整布局/属性**：`:1-19` Window 属性（见 F-02）；`:161-472` 三行 Grid（标题栏/滚动内容/底部操作栏），`:229-240` `UiScaleSlider` 40–120、Tick 5、`IsSnapToTickEnabled`、`ValueChanged=OnScaleChanged`；`:268-279` `MapScaleSlider`、`:294-305` `GhostScaleSlider` 同范围；`:246-252` `LinkScaleCheckBox` 有 `Checked/Unchecked=OnLinkChanged`；`:356-383` 6 个快捷键框均 `IsReadOnly` + `PreviewKeyDown="ShortcutBox_PreviewKeyDown"`；`:450-467` 取消 `IsCancel`、保存 `IsDefault`；`:209-212` 内容放 `ScrollViewer`，最小高度下界面大小滑块仍可滚动到达（符合 §6.3）。`ClampToWorkArea`（`SettingsWindow.xaml.cs:40-55`）对离屏测试位置不重置；最小尺寸/小工作区边界见 §3.3。**未发现功能性缺陷。**
- **`MapSelectorWindow.xaml(.cs)` 完整**：XAML `:1-17` Window 属性（见 F-02）；`:26-39` 工作区钳制（MaxWidth≥360、MaxHeight≥400，离屏测试位置不重置）、`:45-93` 中/英/ID/别名过滤（受限名补“（限制区域）”，默认选当前图或首项，空结果禁用确定）、`:100-126` 确定/结束调查/取消/关闭、`:128-140` 标题栏拖动。`OverlayController.cs:1514-1568`（`ShowDialog` accepted → `EndSurveyRequested` 优先，否则 `StartOrUpdateMap(map)`+刷新；finally 清 `_dialogOpen` 并 `RestoreFocusAfterDialog`；之后按实时前台同步可见性）。**未发现缺陷**（F-02 的 Topmost 对话框共性除外）。
- **`PreviewWindow.xaml(.cs)`（`--preview`）**：`PreviewWindow.xaml:1-10` 普通窗口（非 Topmost、ShowInTaskbar 默认、无 Controller）；`:31-93` 三个 Tab（鬼魂图鉴/地图与诅咒物品/数据库校验与来源）；`.xaml.cs:32-100` 构造只读取 `_repository`（`Items.ToDictionary`、`Ghosts`/`Maps` 填充、`RenderDiagnostics`），`:180-286` 地图切换只读、`:288-323` 布局切换、`:339-450` 楼层切换与点位卡片、`:452-520` 诊断文本；图片路径经 `PathSafety.TryResolveUnderRoot` + `File.Exists`（`:355`）。`App.xaml.cs:47-56` 仅 `--preview` 分支创建并 `Show()`，不启动 `OverlayController`/托盘/热键，`ShutdownMode=OnLastWindowClose`。**未发现逻辑缺陷**（页脚旧文案见 D-02；`PreviewWindow` 复用 `FloorPlanView` 为独立实例，静态看不影响正式运行）。
- **`DiagnosticsWindow.xaml(.cs)`（`--diagnostics`）**：`DiagnosticsWindow.xaml:1-13` 普通只读窗口；`.xaml.cs:26-49` `DispatcherTimer` 250ms 随 `Loaded` 启动、`Closed` 停止并解绑；`:51-85` `_tracker.Poll` 只读、文本未变化不重绘；`:87-136` 只读诊断文本；`:155-166` 复制到剪贴板不写盘；`:168-171` 关闭窗口。`App.xaml.cs:66-75` 创建/显示并 `ShutdownMode=OnLastWindowClose`。**未发现逻辑缺陷**（“五列”文案见 D-02）。
- **`App.xaml.cs` 启动/参数时序**：`:21-33` 单实例互斥 `Local\GhostOverlay.SingleInstance`（第二实例弹提示后 `Shutdown(0)`，不释放非己有互斥体）；`:42-90` 加载资料库 → `--preview` → `--ghost-query` → `--diagnostics` → 正常模式（数据错误先提示，再 `PortableSettingsStore.LoadOrDefault` 并 `new OverlayController(...).Start()`）；各模式 `MainWindow`/`ShutdownMode` 设置顺序正确；`:162-193` `OnExit` 先 `Dispose` 控制器再释放互斥体；`:195-210` 全局异常记录（Dispatcher 异常标记 Handled）。`--ghost-query`：`GhostQueryWindow.xaml.cs:65-88,756-799` 关闭按钮/Esc 在 `_onRequestClose==null` 时 `Close()`，配合 `OnLastWindowClose` 正常退出；结束调查无回调时 `ResetAllQueryState()` 仅重置；设置回调进入 `OpenStandaloneSettings`（其二次打开回写缺陷见 F-05）。**除 F-05 外未发现时序缺陷。**
- **`Services/HotkeyParser.cs`**：`:72-159` 解析：空/格式/多主键/缺主键/未知键报错；修饰键 Ctrl/Alt/Shift/Win 大小写不敏感、去重后 OR；`:161-204` 主键支持 A–Z、0–9、F1–F24（严格 `F`+数字）、命名键与小键盘；`:135-156` 显示顺序 Ctrl/Alt/Shift/Win。`ModNoRepeat` 恒置位对观察式轮询无影响。**未发现缺陷。**
- **`Services/MonitorLayout.cs`**：`:12-54` 有句柄按窗口所在显示器、无句柄按主显示器取工作区；DPI 取 `GetDpiForWindow`/`GetDpiForSystem`，无效回退 96；工作区宽高≤0 返回 false。仅被 `OpenGhostQueryFromTray` 无游戏回退使用（F-04 是其调用方场景问题，非本类缺陷）。**未发现缺陷。**
- **`Services/AppLogger.cs`**：`:9-54` 仅内存 `Queue<LogEntry>`（上限 500，锁保护），无文件/注册表/网络写入；`HasErrors` 按 `ERROR` 级别统计。**未发现缺陷。**（中期稿 §3 提到的 `MonitorLogger` 在当前工作树不存在，实际为 `AppLogger`；`Services/` 下无其他日志类。）
- **`Services/GameDataRepository.cs` 非数据部分**：`:138-352` `Load` 编排（必需/可选文件、空记录忽略、Atlas 主/校准选择与回退、合并后统计、`database-version.json` 计数一致性警告、检查项、日志）；`:369-413` `ReadDataFile`（必需缺失/解析失败入 `issues`；可选缺失仅 warning）；`:354-367` `FindItem/FindMap/FindGhost/FindSource/TryResolveAssetPath`（空 id 返回 null，路径经 `PathSafety`）；`:415-1131` 的物品/地图/点位/鬼魂字段校验与引用校验归数据范围，未逐条核对数据值。**未发现核心状态/加载时序缺陷。**（可选文件解析失败只增 `parseErrors` 不进 `DataIssues`，会令检查项“JSON 解析与文件存在性”显示失败而 `HasErrors=false`；属数据校验口径，交数据子代理评估。）
- **`ShowGhostWindow` / `ShowMapWindow` 调用点与 `activateForInteraction` 语义**：`OverlayController.cs:554`（F7 显式打开，true）、`:686`（`SyncWindowVisibility` 恢复显示，false）、`:904`（窗口已隐藏后 `ShowGhostWindow` 内 `activateForInteraction` 分支）、`:914`（窗口已可见且显式打开时激活/还原最小化）、`:1588`（托盘显式打开，true）；新窗口创建路径 `:874-884` 用 `gameWasForegroundBeforeShow` 记录借用来源。`ShowMapWindow`（`:789-839`）始终 `ShowActivated=false`，由 F10 `ActivateMapWindowForPicker` 单独激活。语义一致：显式用户打开才抢焦点，失焦/暂停/Alt+Tab 恢复不抢焦点。**未发现缺陷**（F-04 为托盘在游戏最小化时误用 true 路径）。
- **`FinalizePanelClose` 的 `closedWasForeground` 与 `OnMapWindowClosed`/`OnGhostWindowClosed`**：`OverlayController.cs:1042-1083` 逻辑与调用点核对——`HandleAction`（`:519` mapWasForeground、`:544` ghostWasForeground）、关闭按钮（`:1245`、`:1256`）、`CloseMapPickerInternal`（`:1371` `wasOpen && mapWasForeground`）、`OnMapWindowClosed`（`:1324`）/`OnGhostWindowClosed`（`:1340`）硬编码 `true`。后两者只在窗口自身 `Closed` 事件触发（正常路径 Alt+F4 仅作用于前台窗口，硬编码 true 与事实相符；`ClosePanelsInternal`/`Dispose` 先 `-=` 解绑再 `Close()`，不会走回调）；未发现可触发错归还/抢焦点的用户路径（退出阶段 `Application.Shutdown` 的极端时序仅可能产生日志/激活尝试，未判为缺陷）。
- **F10 不在前台语义**：`OverlayController.cs:1379-1407`（`ToggleMapPickerByHotkey`：先置 `MapPickerOpen=true` 并 `UpdateTray`；若 `_latestSnapshot` 缺失/前台不允许/客户区无效则直接 return，保持状态不抢焦点；下次 `Tick` 允许时由 `SyncWindowVisibility` 的 `mapWanted = IsMapWindowRequested || MapPickerOpen`（`:674`）显示地图，不自动调用 `ActivateMapWindowForPicker`）。按需求“回到前台仅恢复显示、不抢焦点”语义成立；`TestAltTabStatePreservationV22` E3（`:2010-2135`）覆盖 F10 隐藏保留搜索/布局步骤与恢复。**未发现缺陷。**
- **托盘状态/提示**：`Services/TrayIconService.cs:87-132`（字符串变化才更新；暂停/恢复互斥；地图项仅 `gamePresent` 可点；结束调查项 `surveyActive || ghostQueryOpen`）；`OverlayController.cs:1843-1897`（暂停提示改用 `_settings.Shortcuts.PauseResume`、默认静默提示用自定义快捷键文本、`mapPanel` 显示条件含 `MapPickerOpen`、无游戏时仍更新状态）。与 V1.2.3 三处托盘提示改动一致；`UpdateTray` 的 `foreground` 用快照 `IsForeground` 而非实时 `ComputeAllowedForeground` 仅可能使状态栏文案滞后一个 tick，未判为 bug。**未发现缺陷。**

### 3.3 已核查的边界/设计取舍（记录，不判为缺陷）

- **极小客户区 `IsPanelBoxUsable`（`OverlayController.cs:709-713`，>=140×130 且完全在客户区内）**：探针观察到模拟游戏窗口恢复后客户区 668×442、50% 缩放时 Query 面板计算为 136×126 → 被隐藏（不写 Anchor/不保存异常尺寸）；把客户区放大到 1585×962 后 322×299 正常显示。符合“极小异常客户区只隐藏”的设计，但对真实小窗口/高缩放下玩家可能看不到面板，建议在产品层确认最小可用客户区预期。
- **对话框工作区钳制**：`SettingsWindow.ClampToWorkArea`（`:40-55`）与 `MapSelectorWindow.ClampToWorkArea`（`:26-39`）使用 `SystemParameters.WorkArea`（主屏工作区，DIP）并保证 `MaxWidth/MaxHeight ≥ MinWidth/MinHeight`；在常规 1080p/1440p/4K 下满足 `REQUIREMENTS.md:77` §6.4“收进显示器工作区”，但极小工作区（如高 DPI 小屏可用 DIP 高度 <484）时 `MinHeight=460` 可能仍超出 `area.Height-24`；多屏时对话框固定夹到主屏工作区而非游戏所在屏。属边界限制，未判为缺陷。
- **`UpdateTray` 文案滞后一 tick**：使用快照 `IsForeground`，非核心可见性决策（实际隐藏由 `ComputeAllowedForeground` 实时前台决定），未判为缺陷。
- **`BuildMimicHint` 不可达分支**：防御性代码，未判为缺陷。

## 4. 覆盖缺口 / 未实测项

### 4.1 未实机 / 未动态验证

- **真实 Phasmophobia**：窗口化/无边框/独占全屏下的前台检测、F7 激活/焦点归还、独占全屏失焦是否真被系统最小化（F-03 的触发前提）、Alt+Tab 返回、真实鼠标命中/拖动/滚轮、游戏退出/重启时序——全部未实机。
- **真实跨进程 Alt+Tab/Win+D**：F-02 用 `FocusSimulator` 切换模拟前台句柄 + 真实 Topmost 窗口 z-order 验证；未真实按 Alt+Tab、未对真实浏览器/游戏做端到端截图；`ShowDialog()` 模态循环用 `_dialogOpen` 字段 + 真实 `SettingsWindow` 实例模拟（WPF 模态泵消息为框架既定行为）。
- **真实托盘交互**：`NotifyIcon` 右键菜单/双击/气泡在真实桌面通知区域的点击与焦点行为未实机；F-01/F-04 通过反射调用 `OpenGhostQueryFromTray` + `HandleAction(PauseResume)` 动态验证控制器逻辑，未点击真实托盘图标。
- **`--ghost-query` 独立模式**：F-05 为静态确认，未真实启动独立进程并二次打开设置验证；独立模式窗口拖动/多屏定位未实测。
- **`WindowFocusService` 的 Win32 效果**：`SetForegroundWindow`/`AttachThreadInput`/`ClipCursor`/`SW_RESTORE` 真实系统行为仅由既有测试模拟钩子覆盖，未实机验证。
- **`--preview` / `--diagnostics` 真实启动**：仅静态读代码与既有 `TestMapSelectorWindow`/`TestSettingsAndPortableStore` 等离线窗口测试；未真实运行 `GhostOverlay.exe --preview/--diagnostics/--ghost-query` 进程。
- **视觉验收**：16 张预览图已生成于临时副本，未逐张查看；注记/引线/避让、纸面样式、DPI 缩放视觉未人工验收。
- **多显示器/混合 DPI/负坐标**：`PanelDock` 几何与 `MonitorLayout` 有离线单测/计算核对；真实多屏与 100%/150% DPI 切换未实机。
- **真实 `PortableSettingsStore` 写盘失败/覆盖**：本次仅静态读代码与既有测试名，未在临时副本单独构造写盘失败用例。

### 4.2 既有测试覆盖缺口（与发现对应）

- 无托盘相关测试：全测试目录检索 `Tray`/`TrayIconService`/`OpenGhostQueryFromTray`/`OpenMapSelectorFromTray` 均 0 命中 → F-01、F-04 无回归保护。
- 无真实对话框入口测试：`OpenSettingsDialog`/`OpenMapSelectorDialog`/`ShowDialog` 0 命中；`_dialogOpen` 仅在 `V2Tests.cs:2229/2234/2306` 为延迟激活安全测试置位，不验证 Tick 可见性 → F-02 无回归保护。
- “游戏最小化”用例（`V2Tests.cs:2091-2117`）只覆盖“本应用不在前台时隐藏”，未覆盖“本应用窗口在前台”的 Tick 路径；`IsForegroundAllowed` 纯函数断言（`Program.cs:600-606`）与 Tick 实际行为不一致 → F-03 无集成级保护。
- 无 `--ghost-query`/`--preview`/`--diagnostics` 启动模式与 `App` 层测试 → F-05 无回归保护。
- 测试对“Alt+Tab 状态保留”多数通过 `SyncWindowVisibilityForTest(false/true)` 直接调用，而非驱动真实 `Tick()`（`Tick` 内部调用真实 `GameWindowTracker.Poll`，离线测试难以注入；本次探针用临时模拟游戏进程才得以驱动真实 `Tick`）。建议后续为 `OverlayController` 增加可注入的 tracker/快照源（仅测试用），以覆盖 Tick 级状态机。
- 文档一致性（D-01/D-02）无测试断言。

### 4.3 范围边界

- 数据内容（`Data/*.json`、Atlas 点位/坐标/哈希/19 套布局计数、来源数等）由数据子代理核查；本报告仅引用既有 20/20 基线与加载编排核对结果。
- 安全/发布包（`release/`、`archive/`、`publish.bat`、二进制与源码一致性）由其他子代理/验收流程核查；未运行 `publish.bat`。
- 当前工作树无 `MonitorLogger.cs`（仅 `Services/AppLogger.cs`）；中期稿 §3 所列 `MonitorLogger` 作废。

## 5. 历史待办完成记录（原 §4 逐条闭环）

| 原待办 | 状态 | 完成证据 |
| --- | --- | --- |
| 1. 读 `SettingsWindow.xaml` 顶部/窗口属性，复核 F-02；查现有测试是否覆盖“对话框打开时 Alt+Tab”；定级 | ✅ 完成 | 读 `SettingsWindow.xaml:1-472`、`MapSelectorWindow.xaml:1-60`；F-02 定级 Medium 并动态验证（探针 caseA–D + Topmost z-order）；测试覆盖检索 0 命中（`_dialogOpen` 仅延迟激活用例） |
| 2. 临时副本为 F-01/F-02 写最小验证 | ✅ 完成 | `%TEMP%\go-audit-final`（zip 导出 HEAD）新增临时 `AuditProbe.cs`；F-01 六步动态复现；F-02 四场景动态复现 + Topmost z-order 实测；探针 1/1 通过；工作区零改动 |
| 3. 读完 §3 所列文件；核对现有测试对每条发现的覆盖 | ✅ 完成 | 补读 Settings/MapSelector/Preview/Diagnostics/App/GameDataRepository/HotkeyParser/MonitorLayout/AppLogger/V2Tests 关键段；发现 F-03/F-04/F-05/D-02；每条发现均标注测试覆盖；临时副本复跑 4 条既有相关测试通过 |
| 4. 继续扫描高风险路径：对话框嵌套交叠、`ShowGhostWindow` 各调用点、`FinalizePanelClose` 的 `closedWasForeground`、`OnMapWindowClosed`/`OnGhostWindowClosed`、Preview/Diagnostics/App 参数模式 | ✅ 完成 | 见 §3.2；发现 F-05（App 独立模式设置回写）与 F-04（托盘+最小化）；对话框 `_dialogOpen` 互斥防嵌套（`OpenSettingsDialog`/`OpenMapSelectorDialog` 首行 `if (_disposed || _dialogOpen) return`）；Closed 事件解绑顺序核对无错归还 |
| 5. 将本报告替换为最终版，把 task-3 标记 complete，并回报 lead | ✅ 完成 | 本文件即终稿；task-3 已按共享任务流程标记 complete；要点回报 lead |

## 6. 结论与修复优先级

**总体结论**：V1.2.3 候选源码的核心状态机（会话状态、切层复位、F6/F7 焦点归还、延迟激活保护、窗口复用、面板几何/命中、证据筛选）整体自洽，既有离线测试 20/20（Debug/Release，中期副本）与本次临时副本相关复跑均通过。但续审确认 4 个可动态复现的窗口可见性/状态缺陷（F-01、F-02、F-03、F-04）与 1 个静态确认的独立模式设置回写缺陷（F-05）；F-01/F-02 为中等频率操作即可触发，F-03 在独占全屏下可能导致 F7 不可用（触发前提待实机确认）。交接文档与源码不一致（D-01）会误导验收，应同步修正。以上为“候选完成 + 证据链 + 剩余风险”口径，真实 Phasmophobia 实机项未验证，不宣称实机通过。

**修复优先级建议：**

| 优先级 | 条目 | 理由/修复要点 | 建议回归用例 |
| --- | --- | --- | --- |
| P1 | F-01 | 无游戏托盘鬼魂窗暂停→恢复不重现；恢复分支加工作区回退显示（不抢焦点）或 Tick 无游戏分支按 `IsGhostWindowRequested` 恢复已存在窗口 | 无游戏：托盘开鬼魂→暂停→恢复→窗口可见；暂停保留状态；再次暂停/恢复循环 |
| P1 | F-02 | 对话框打开 + Alt+Tab 后 Topmost 面板停留其他程序之上；`_dialogOpen` 分支纳入前台许可（对话框句柄计为本应用），非本应用前台时隐藏面板并处理 Topmost 对话框 | 对话框打开 + 前台切到其他程序 → 面板隐藏；切回对话框/游戏 → 恢复预览；关闭对话框后行为不变 |
| P1 | F-03 | 游戏最小化 + 本应用面板前台被 Tick 隐藏（独占全屏风险）；`clientBox==null` 分支先判前台归属，本应用前台时保留可见/沿用位置；同步重置 `_wasAllowedForeground/_inputNeedsSync` | 最小化模拟窗口 + 本应用窗口前台 → 面板保持可见；非本应用前台/无客户区 → 隐藏；恢复后重排；实机独占全屏复测 |
| P2 | F-04 | 游戏最小化时托盘开鬼魂窗闪现后隐藏；区分“无游戏”与“游戏最小化”，最小化时不显示/不抢焦点，仅保留状态待恢复 | 最小化游戏 + 托盘鬼魂项 → 不闪现、状态保留、恢复游戏后按许可显示 |
| P2 | F-05 | `--ghost-query` 独立模式设置二次打开显示旧值/取消回退；把 `settings` 改为字段或回写捕获变量 | 独立模式保存 80% → 再开设置显示 80% → 取消仍 80%；保存后重启加载 80% |
| P3 | D-01 | 重新生成 `changes.diff`/核对表/先读我，或明确标注旧候选；核对发布包与工作树一致性 | 文档计数/图例/测试断言三方一致 |
| P3 | D-02 | 修正 `--diagnostics`“五列→三列”、`--preview` 页脚旧激活文案 | 文案核对（可选） |

**审计完成口径**：本报告已覆盖 task-3 全部待办；所有动态验证仅在临时副本进行，工作区唯一改动为本文件。未实机项与覆盖缺口见 §4，需在发布前由实机验收与对应子代理补足。
