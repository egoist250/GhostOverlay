# GhostOverlay V1.2.2 BUG 修复报告

- 基线版本：**V1.2.1**（2026-12-19 已完成性能优化并通过用户实际游戏体验；326 文件 / 173,103,811 字节 / 165.08 MiB；ZIP 75,885,562 字节 / 72.37 MiB；SHA-256 `1136C19B638FF7FBB8DB2D2FFBED2FE828D1741298FF12644E24817796E4FA83`）
- 修复版本：**V1.2.2**（`Version=1.2.2`、`AssemblyVersion=1.2.2.0`、`FileVersion=1.2.2.0`、`InformationalVersion=1.2.2`；目标游戏数据库版本 `v0.21.0.1` 保持不变）
- 日期：2026-12-19
- 回退备份：`Backups\before-V1.2.2-20261219\`（`Source\` 完整 V1.2.1 源码 142 文件、`Release-v1.2.1\` 326 文件、`GhostOverlay-v1.2.1-win-x64-before-V1.2.2.zip`、`production-resources-sha256.txt` 62 项）
- 保护结果：62 项生产资源（`Assets/**`、`Data/**`、`Integration/Casebook.xaml`、`Integration/PanelDock.cs`）SHA-256 与 V1.2.1 基线 **62/62 完全一致**；旧版 `GhostOverlay-v1.2.1-win-x64.zip`、`GhostOverlay-v1.2.0-win-x64.zip`、`GhostOverlay-v1.1.1-win-x64.zip` 均未被覆盖（V1.2.1 ZIP 哈希仍为 `1136C19B...4FA83`）。

## 一、四个问题的根因、修复方法与验证

### BUG-01：同时打开 F6/F7 时，关闭 F7 导致 F6 地图短暂闪烁【P0】

**实际复现情况：** 用户已在真实游戏中确认该现象。离线源码调用链与新增回归测试（测试 B）确认了根因；修复后测试 A/B 通过。

**实际根因：**
1. `OverlayController.Tick()` 在 `HandleShortcuts()` 之前调用 `ComputeAllowedForeground(current, ...)`，快捷键处理之后又用**同一个旧快照**再次调用 `ComputeAllowedForeground(current, ...)`，随后 `SyncWindowVisibility(allowedForeground)`。
2. 旧 `ComputeAllowedForeground` 混用了两个时刻的前台状态：游戏前台取自旧快照 `current.IsForeground`，插件窗口前台取自实时 `NativeMethods.GetForegroundWindow()`。
3. 当 F6 地图与 F7 鬼魂同时打开、鬼魂窗口在前台时：
   - 旧快照 `current.IsForeground = false`（采集快照时前台是鬼魂窗口）；
   - 用户按 F7 关闭鬼魂 → `HandleShortcuts` 隐藏鬼魂并归还游戏焦点；
   - 实时 `GetForegroundWindow()` 已返回游戏窗口，但旧快照 `current.IsForeground` 仍为 `false`；
   - 第二次 `ComputeAllowedForeground` 得到 `gameForeground=false`、`ownForeground=false` → `allowedForeground=false`；
   - `SyncWindowVisibility(false)` 调用 `HidePanels()` → `HideMapWindow()` 把 F6 地图隐藏；
   - 下一个 Tick 实时前台为游戏、`allowedForeground=true` → `ShowMapWindow()` 重新显示地图，形成用户看到的一次短暂闪烁。
4. 次要放大因素：`PanelWindowPlacement.SetClickThrough` 在扩展样式未变化时仍执行 `SetWindowPos(SWP_FRAMECHANGED)`；`ApplyPanelInteraction`/`SetInteractive` 重复写入相同交互状态并重复取消拖动。

**修改方法：**
- `OverlayController.ComputeAllowedForeground`：统一使用**同一次实时采集**的 `GetForegroundWindow()` 句柄同时判断游戏前台与插件窗口前台；`gameForeground = gameHwnd != 0 && foreground == gameHwnd && !current.IsMinimized && current.HasClientArea`，不再使用旧快照 `current.IsForeground`。保留 `IsForegroundAllowed` 的既有许可规则。
- `Services/PanelWindowPlacement.SetClickThrough`：计算 `updated` 后若 `updated == style` 直接返回，不再写扩展样式、不再调用 `SetWindowPos`；仅当样式确实变化时调用 `SetWindowLongPtr`（保留 Win32 错误检查）并执行一次 `SetWindowPos(SWP_FRAMECHANGED)`；鼠标穿透实现本身未改。
- `MapQueryWindow.SetInteractive`：记录已应用状态与窗口句柄；状态相同且句柄未变化时直接返回；首次初始化、新窗口、句柄变化或状态变化时重新应用。`Views/FloorPlanView.IsInteractive` setter 同样幂等，状态未变化不重复 `EndDrag`。
- `OverlayController.ApplyPanelInteraction`：保留对 `SetPickerOpen` 的独立调用（不因交互状态幂等而被跳过），并依赖上述幂等实现消除重复样式写入、重复 `SetWindowPos`、重复取消拖动与无意义刷新。
- **未额外添加 3.2 的 100–150ms 焦点交接保护**：修复实时前台判定与幂等样式更新后，测试 A/B 中 100 次关闭 F7 期间地图 `IsVisibleChanged` 为 0，无需无条件延迟隐藏或额外保护窗口。

**测试 A/B 实测（100 次循环，每次 F7 打开→关闭→用过期快照模拟同 Tick 同步）：**

| 指标 | 实测值 |
| --- | --- |
| 地图额外 Hide 次数（`MapHideCount` 增量） | **0** |
| 地图额外 Show 次数（`MapShowCount` 增量） | **0** |
| 地图 `IsVisibleChanged` 次数 | **0** |
| 地图 `Loaded` / `Unloaded` 次数 | **0 / 0** |
| 地图窗口实例创建次数 | **0 次额外创建**（仍为 1 个实例） |
| 地图图片解码次数 | **0 次额外解码**（`ImageLoadCount` 仍为 1） |
| 地图非必要重新定位次数（`PlaceWindowBox`） | **0** |
| 过期快照 `IsForeground=false` + 实时前台=游戏时 `ComputeAllowedForeground` | `allowed=true, ownForeground=false, gameForeground=true` |
| 关闭 F7 后地图扩展样式 | 仅 1 次必要变化（交互→穿透）；同 Tick 同步与重复相同状态不再写样式/不再 `SetWindowPos` |
| 地图位置 / 当前楼层 / 缩放 / 平移 | 全部不变；窗口句柄保持有效 |
| 地图 `IsInteractiveMode` / 鼠标穿透 | 关闭 F7 后恢复穿透、不可交互 |

### BUG-02：同时打开两个面板时，关闭 F6 可能提前归还游戏焦点【P0】

**实际复现情况：** 外部源码审查发现的潜在缺陷（**预防性修复**，非用户实机复现）。源码调用链可直接确认：旧 F6 关闭路径仅判断 `if (mapWasForeground) ReturnGameFocusIfBorrowedAfterHide(...)`，没有像 F7 关闭路径那样检查 `IsAnyInteractiveUiOpen`；此外地图/鬼魂关闭按钮、窗口意外 `Closed`、对话框关闭等路径的焦点判断也不完全对称。

**修改方法：**
- 新增小型私有方法 `OverlayController.FinalizePanelClose(bool closedWasForeground, IntPtr closedHwnd)` 统一普通关闭后的决策：
  1. 先 `ApplyPanelInteraction()` 应用剩余面板交互状态；
  2. 若 `!IsAnyInteractiveUiOpen`（F7/F10/设置对话框均不生效）：仅当被关闭面板原为前台时按既有借用规则归还游戏焦点；
  3. 若仍有交互界面：**绝不归还游戏焦点**；仅当被关闭面板原为前台且当前前台安全（游戏、本应用窗口/同进程、空或失效句柄；若为其他真实应用进程则放弃）时，将交互焦点交接给仍可见的 F7，或仍处于交互状态的地图（F10 选图）；
  4. 若剩余交互面板已拥有前台则不重复激活；若用户已切换到其他应用则不抢焦点。
- 复用 `ActivateGhostWindowForInteraction` / `ActivateMapWindowForPicker` 执行安全交接，不新增独立焦点管理器。
- 统一接入路径：F6/F7 快捷键关闭、地图右上角关闭按钮与 Esc、鬼魂右上角关闭按钮与 Esc、F10 关闭/提交选图（`CloseMapPickerInternal`）、窗口意外 `Closed` 事件、F9 暂停。设置/选图对话框关闭（`RestoreFocusAfterDialog`）增加 `IsFocusHandoffSafe` 与 `IsAnyInteractiveUiOpen` 保护。
- 结束调查、游戏退出、程序退出仍走原有独立清理逻辑（真正关闭窗口、清空状态）。

**验证（测试 C/D）：** 双面板打开，地图取得焦点后分别用 F6 快捷键和地图关闭按钮关闭地图：F7 保持可见、焦点交给 F7（仅 1 次激活）、不归还游戏焦点、F7 证据按钮点击/搜索输入正常；F7 已在前台时关闭地图不重复激活；最后关闭 F7 才归还游戏焦点。F10 选图 + F7 时关闭 F7：`MapPickerOpen` 与 `PickerOverlay.Visibility` 保持、地图保持可交互（不恢复穿透）、焦点交给地图、不提前归还游戏；最后退出 F10 才恢复穿透并归还游戏焦点。

### BUG-03：Alt+Tab 切换其他应用时，F10 选图状态可能被错误清除【P1】

**实际复现情况：** 外部源码审查发现的潜在缺陷（**预防性修复**，非用户实机复现）。旧 `HideMapWindow()` 同时服务于“用户明确关闭地图”和“Alt+Tab/游戏最小化/失去前台许可等临时隐藏”，内部无条件执行 `_session.SetMapPickerOpen(false)` 与 `_mapWindow.SetPickerOpen(false)`；后者会清空 `_pendingLayoutMap`、重置 `PickerMapStep`/`PickerLayoutStep` 与 `PickerSearchBox.Text`，导致切出再回来选图步骤与搜索文本丢失。

**修改方法：**
- `OverlayController.HideMapWindow` 改为只负责临时隐藏：`CancelDragPending()`、仅释放属于地图窗口的鼠标捕获、`Hide()`；**不再重置 `MapPickerOpen`、不再调用 `SetPickerOpen(false)`**，保留业务状态与面板内选图控件状态。
- 明确关闭/清理路径继续调用 `CloseMapPickerInternal(applyFocus:false)` 或等价清理：F6 关闭地图、地图关闭按钮/Esc、F10 退出、选图提交、F9 暂停、结束调查（`QuerySession.EndSurvey`）、游戏退出/窗口重建（`ClearSurveyState`/`EndSurvey`）、程序退出（销毁窗口）。
- `MapQueryWindow.SetPickerOpen`：状态未变化时仅校正 `PickerOverlay.Visibility`，不重置搜索文本/布局步骤/待选方案；状态变化时保持原有初始化/清理行为。进入选图时延迟聚焦搜索框增加 `IsActive` 检查，不向非活动窗口抢焦点。
- `MapQueryWindow.RefreshFromState` 不再在临时隐藏重开时重建选图地图列表，保留列表按钮实例与滚动位置；选图列表仍在进入选图、搜索文本变化时构建。
- 临时隐藏重开时 `MapPickerOpen` 与 `PickerOverlay.Visibility` 保持一致，并保持 `_pendingLayoutMap`、搜索文本、布局步骤、已选地图/楼层/方案。

**验证（测试 E）：** 覆盖普通地图显示、F7 查询状态（证据/搜索/已选鬼魂/详情展开/滚动）、F10 选图（已输入搜索文本“褐石”、已进入褐石高中限制区域布局选择步骤、3 个布局按钮、待选地图 `_pendingLayoutMap`、地图拖动 Anchor、缩放/平移）。Alt+Tab 切到其他应用后双面板隐藏、其他应用保持前台、无激活/归还调用、无鼠标捕获；切回游戏后恢复双面板显示、不强制抢焦点、选图步骤/搜索文本/布局按钮/列表按钮实例/鬼魂详情/滚动/地图缩放拖动全部保留、不重建窗口、不重复解码。另验证游戏最小化/恢复同样保留 F10 状态。

### BUG-04：F7 延迟激活任务可能在用户切换到其他应用后抢夺前台焦点【P1】

**实际复现情况：** 外部源码审查发现的潜在缺陷（**预防性修复**，非用户实机复现）。旧 `ActivateGhostWindowForInteraction` 首次激活失败后通过 `Dispatcher.BeginInvoke(..., ApplicationIdle)` 延迟重试；重试 lambda 只检查 `_disposed`、`_ghostActivationGeneration`、`_session.GhostPanelOpen`、`_ghostWindow` 实例、`window.IsVisible`，没有在真正执行前重新确认实时前台窗口，也没有检查模态对话框；若用户在重试执行前 Alt+Tab 到其他应用或打开设置/选图窗口，重试仍会调用 `ActivateForInteraction()` 抢焦点。

**修改方法：**
- 重试 lambda 保留原有全部检查，并新增：
  1. `_dialogOpen` 为真（设置/地图选择模态对话框）直接放弃；
  2. `_latestSnapshot?.Handle` 非零且 `IsWindow(gameHwnd)` 有效；
  3. 实时 `GetForegroundWindow()` 非零，且只允许：游戏窗口、鬼魂窗口自身（已在前台则不重复激活）、或地图窗口且 `!_session.MapPickerOpen && !_dialogOpen`；其他真实应用、设置窗口、F10 选图地图在前台时一律放弃；
  4. 确认允许后才调用 `TryActivateWindowForInteraction(window)`（生产路径即 `window.ActivateForInteraction()`）。
- `_ghostActivationGeneration` 失效路径确认：关闭 F7、隐藏 F7（Alt+Tab/失焦/最小化/同步隐藏）、结束调查（`CloseGhostWindowInternal`）、游戏退出/窗口重建（`ClearGhostWindowInternal`）、程序退出（`_disposed` 且清理递增）、新的一次 F7 主动打开（`ActivateGhostWindowForInteraction` 开头递增）均使旧任务失效。
- 未新增无限重试、持续抢焦点计时器或全局强制焦点接管；地图选图/其他延迟任务同步检查：`MapQueryWindow` 选图搜索框延迟聚焦增加 `IsActive` 检查；DPI 重排延迟任务只重排可见面板、不激活窗口。

**验证（测试 F）：** 使用内部测试钩子模拟 F7 首次激活失败并排队延迟重试：正常允许场景重试执行 1 次并成功；关闭 F7、Alt+Tab 到其他应用、设置窗口前台（`_dialogOpen=true`）、结束调查、游戏退出、新一次 F7 打开替代旧任务、F10 选图地图前台等场景下，旧延迟任务均不再调用激活。

## 二、实际修改的文件（相对项目根）

| 文件 | 修改摘要 |
| --- | --- |
| `OverlayController.cs` | 实时前台统一判定；`FinalizePanelClose` 统一关闭焦点决策；`HideMapWindow` 临时隐藏保留 F10 状态；延迟激活实时前台/模态/有效性保护；`IsFocusHandoffSafe`；F6/F7/关闭按钮/关闭选图/暂停/对话框焦点路径统一；Show/Hide 计数与内部测试钩子（无生产日志/磁盘写入）；版本日志/注释 1.2.2 |
| `Services/PanelWindowPlacement.cs` | `SetClickThrough` 样式未变化时提前返回，仅样式变化时 `SetWindowLongPtr`（保留错误检查）+ `SetWindowPos(SWP_FRAMECHANGED)`；内部测试计数（无生产日志） |
| `MapQueryWindow.xaml.cs` | `SetInteractive` 幂等（状态+窗口句柄）；`SetPickerOpen` 同状态保留内部状态并校正覆盖层可见性；临时隐藏重开不重建选图列表；选图延迟聚焦增加 `IsActive` 检查 |
| `Views/FloorPlanView.cs` | `IsInteractive` setter 幂等，状态未变化不重复 `EndDrag` |
| `GhostOverlay.csproj` | 版本升至 1.2.2 / 1.2.2.0；保留自包含、非单文件、不裁剪、win-x64、zh-Hans 卫星资源与 embedded 调试类型 |
| `publish.bat` | `VERSION=1.2.2`，发布 `GhostOverlay-v1.2.2-win-x64.zip` |
| `DiagnosticsWindow.xaml.cs` | 诊断窗口版本文案 V1.2.1 → V1.2.2 |
| `Services/MonitorLayout.cs` | 注释版本说明更新为 V1.2.2（无行为变化） |
| `tests/GhostOverlay.SmokeTests/Program.cs` | 测试横幅 V1.2.2；注册 4 项 V2.2 新测试（共 20 项） |
| `tests/GhostOverlay.SmokeTests/V2Tests.cs` | 保留原 16 项有效测试（焦点断言改用离线前台模拟器以避免桌面其他应用干扰，窗口/样式/捕获仍真实执行）；新增测试 A–G（窗口稳定性、Alt+Tab 状态保留、F7 延迟激活安全、交互压力）及辅助方法 |
| `README.md` / `CHANGELOG.md` | 文档更新至 V1.2.2（不进入正式运行包） |

未修改：`Assets/**`、`Data/**`、`Integration/Casebook.xaml`、`Integration/PanelDock.cs`、UI 布局/美术、数据库与地图坐标、快捷键默认值、拖动/缩放/定位/复位机制、V1.2.1 窗口复用/延迟创建/图片按需加载/轮询频率/发布精简参数。

## 三、测试诊断与正式版零额外磁盘日志

- 新增的计数器/测试钩子（`MapShowCount`、`MapHideCount`、`PanelWindowPlacement.SetClickThroughStyleWriteCount` 等、`ForegroundWindowProviderForTest`、`ActivateWindowOverrideForTest`、`ReturnFocusToGameOverrideForTest`）均为 `internal` 内存字段/属性，不写日志文件、不写注册表、不产生正式版本磁盘输出。
- 正式发布包 `Release\GhostOverlay\` 326 文件，无测试/报告/源码/旧 ZIP/诊断脚本；解压 ZIP 到全新临时目录启动主程序、`--diagnostics`、`--ghost-query` 后文件数保持 326、无新增文件、无 `portable-settings.json`。
- 原有 `AppLogger` 仍为纯内存队列；`DiagnosticsWindow` 仍仅内存文本与剪贴板复制。

## 四、V1.2.1 性能成果保持情况

本次未改动轮询频率（`ActiveTickMs=50`、`UnfocusedTickMs=200`、`NoGameTickMs=1000`、`NoGameRediscoverMs=1000`、`GameRediscoverMs=4000` 全部保持不变），未新增定时器、后台任务队列或持续重试；窗口复用、延迟创建、图片按需加载/同路径复用、状态签名刷新与精简发布方式全部保留。测试确认：

- V2.1 窗口复用测试（F6/F7 各 100 次、交替 100 次、图片解码计数、状态/位置保留、快速开关、真正释放）通过；
- V2.2 测试 A 100 次关闭 F7 地图额外 Hide/Show 均 0、无重新定位、无重新解码；
- `SetClickThrough` 幂等使重复相同状态不再调用 `SetWindowPos`，较 V1.2.1 减少无效样式刷新；
- 发布包保持 **326 文件**；体积 173,103,811 → **173,107,907 字节**（+4,096 字节，165.08 → **165.09 MiB**）；ZIP 75,885,562 → **75,887,409 字节**（72.37 MiB）；无新增运行时/框架文件。
- 未重复执行 V1.2.1 的长时间性能基准（按任务要求只确认未破坏既有成果）；真实游戏内长时间资源表现仍属未实机项。

## 五、尚未真实游戏验证的项目（需用户实机确认）

1. 真实 Phasmophobia 内同时打开 F6/F7，反复按 F7 关闭，确认左侧地图不再出现任何闪烁。
2. 真实游戏内双面板同时打开，点击地图取得焦点后按 F6/点击地图关闭按钮，确认 F7 继续可交互、不提前归还游戏焦点；再关闭 F7 后游戏鼠标控制恢复。
3. 真实游戏内 F10 选图（含输入搜索文本、褐石高中限制区域布局选择步骤）时 Alt+Tab 切出再切回，确认选图进度与搜索文本保持、切出期间不拦截其他应用、切回不抢焦点。
4. 真实游戏内 F7 首次激活失败（独占全屏/前台锁）后立即 Alt+Tab 或打开设置窗口，确认旧延迟激活任务不抢焦点。
5. 独占全屏/无边框全屏/窗口化、真实 1080p/1440p/4K/超宽屏/混合 DPI 多显示器下的焦点与位置表现。
6. 真实游戏内长时间运行与高频开关下的资源占用（本次仅完成离线自动化回归与发布包检查）。

## 六、版本与发布交付

| 项目 | 值 |
| --- | --- |
| 版本 | `Version=1.2.2` / `AssemblyVersion=1.2.2.0` / `FileVersion=1.2.2.0` / `InformationalVersion=1.2.2` |
| 正式发布目录 | `Release\GhostOverlay\`：326 文件，173,107,907 字节（165.09 MiB），仅含 `Assets`/`Data`/`zh-Hans` 与运行时/应用文件 |
| 正式便携 ZIP | `GhostOverlay-v1.2.2-win-x64.zip`：75,887,409 字节（72.37 MiB），SHA-256 `D5E08B3C7EA4E8F01F5B063D7C88C2EEF7A8D0774F73E6A4FADBA7AB3121C49B` |
| 审查包 | `GhostOverlay_Review_V1.2.2.zip`：完整最新源码+测试工程+`CHANGES_V1.2.2.diff`+本报告+`TEST_RESULTS_V1.2.2.md`+`FILE_SIZES_V1.2.2.csv` |
| 差异文件 | `CHANGES_V1.2.2.diff`：以 V1.2.1 备份源码为基准，10 个文本源码/配置/测试文件 unified diff |
| 发布包逐文件体积 | `FILE_SIZES_V1.2.2.csv`：326 行（UTF-8 BOM） |
| 数据库版本 | `Data/database-version.json` 未修改 |
