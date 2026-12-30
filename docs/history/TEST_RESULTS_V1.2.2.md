# GhostOverlay V1.2.2 测试结果

- 测试日期：2026-12-19
- 测试对象：GhostOverlay V1.2.2 源码与正式发布包（`Release\GhostOverlay\` / `GhostOverlay-v1.2.2-win-x64.zip`）
- 基线：V1.2.1（`Backups\before-V1.2.2-20261219\` 完整源码/Release/旧 ZIP 副本与 62 项生产资源 SHA-256 基线）
- 测试环境：Windows 11 专业工作站版 x64（10.0.26300），AMD Ryzen 9 9900X3D 24 逻辑处理器，31.1 GB RAM，主屏 2560×1440@150% DPI，.NET SDK 10.0.405 / 自包含运行时 10.0.16；项目根非 Git 仓库。
- 说明：自动化测试使用真实 WPF 窗口、真实 Win32 扩展样式、真实鼠标捕获与真实控件点击/文本事件；由于测试桌面存在其他真实前台应用（Edge）会干扰真实 OS 前台归属，V1.2.2 测试通过 `OverlayController` 的 `internal` 内存测试钩子模拟前台窗口身份、窗口激活与归还焦点调用，以确定性验证焦点决策。生产代码默认路径不受测试钩子影响；真实 OS 前台切换仍需实机确认。

## 一、自动化测试命令与总结果

| 配置 | 命令 | 结果 |
| --- | --- | --- |
| Debug | `dotnet run --project .\tests\GhostOverlay.SmokeTests\GhostOverlay.SmokeTests.csproj -c Debug` | **20/20 通过**，0 失败；构建 0 警告 0 错误 |
| Release | `dotnet run --project .\tests\GhostOverlay.SmokeTests\GhostOverlay.SmokeTests.csproj -c Release` | **20/20 通过**，0 失败；构建 0 警告 0 错误 |

日志文件（临时目录）：`%TEMP%\ghost-v122-debug-final.txt`、`%TEMP%\ghost-v122-release-final.txt`。

### 测试清单（20 项）

| # | 测试项 | 结果 |
| --- | --- | --- |
| 1 | 热键解析 | 通过 |
| 2 | 设置校验与界面大小范围/步进/联动 | 通过 |
| 3 | 观察式快捷键监视器（单次触发/长按不连跳/暂停只允许恢复） | 通过 |
| 4 | 正式数据库、Atlas 2 资源、50 底图哈希与 119+14 点位 | 通过 |
| 5 | atlas-adjusted 兼容核对、忽略旧坐标与安全回退 | 通过 |
| 6 | 三态证据筛选（确认/排除/未处理）与拟魂提示一致性 | 通过 |
| 7 | 查询会话状态（地图/鬼魂独立、暂停、结束调查） | 通过 |
| 8 | 前台焦点策略（游戏/本应用窗口/其他软件/最小化） | 通过 |
| 9 | 地图选择窗口：中文显示/搜索/结束调查入口 | 通过 |
| 10 | 设置窗口滑块/联动/独立微调/最小尺寸与便携配置 | 通过 |
| 11 | V2 PanelDock/Anchor/整体缩放/1080p/1440p/4K/超宽屏/混合DPI副屏负坐标 | 通过 |
| 12 | V2 Atlas 50 图层/19 套布局×7 物/119+14 点位/灯塔同桌/监狱/枫林/高中三路线 | 通过 |
| 13 | V2 纸面面板：Casebook 样式、图例/圈号联动、整行详情、状态保留与 10 次重开 | 通过 |
| 14 | V2.1 窗口复用：F6/F7 各 100 次、交替 100 次、图片不重复解码、状态/位置保留与真正释放 | 通过 |
| 15 | **V2.2 窗口稳定性：关闭 F7 地图 100 次不闪烁/过期快照/关闭 F6 保留 F7/关闭 F7 保留 F10** | 通过 |
| 16 | **V2.2 Alt+Tab 状态保留：地图/鬼魂/F10 选图/搜索文本/布局步骤/详情滚动/缩放拖动** | 通过 |
| 17 | **V2.2 F7 延迟激活安全：关闭/Alt+Tab/设置窗口/结束调查/游戏退出/新打开替代旧任务** | 通过 |
| 18 | **V2.2 交互压力：交替 100 次、F10/F7 交替、Alt+Tab 反复、拖动后关闭另一侧、最小化恢复、游戏退出重启** | 通过 |
| 19 | V2 交互回归：F6/F7 各 20 次、F7 每次前台、F6 穿透、F10 选图、焦点不抢回、Anchor 重排 | 通过 |
| 20 | V2 截图与合成验收图输出 | 通过 |

## 二、新增回归测试与验收项映射

### 测试 A：地图闪烁（`TestWindowStabilityV22`）

1. 打开 F6 地图（`6_tanglewood_drive`，设置缩放 1.45 / 平移 9,-7、选中点位），打开 F7 鬼魂。
2. 重复 100 次：F7 打开 → 关闭 → 以过期快照 `IsForeground=false` 模拟同 Tick 同步。
3. 结果断言全部通过：
   - 地图保持相同 `Window` 实例、保持可见、窗口句柄有效；
   - **地图额外 Hide 次数：0**；
   - **地图额外 Show 次数：0**；
   - **地图 `IsVisibleChanged` 次数：0**（通过事件订阅捕获，不是只检查最终 `IsVisible`）；
   - 地图 `Loaded` / `Unloaded` 次数：0 / 0；
   - 地图窗口创建次数：0 次额外创建（`MapWindowCreateCount` 仍为 1）；
   - 地图图片解码次数：0 次额外解码（`FloorPlanView.ImageLoadCount` 仍为 1）；
   - 地图非必要重新定位次数（`PlaceWindowBox`）：0；
   - 地图位置、当前楼层、缩放、平移全部不变；
   - 关闭 F7 后地图恢复鼠标穿透/不可交互；F7 打开时地图可交互。

### 测试 B：过期前台快照（合并在测试 A 每次循环）

- 构造旧快照 `GameWindowSnapshot(..., IsForeground: false, IsMinimized: false, HasClientArea: true)`，实时前台为模拟游戏窗口。
- 断言 `ComputeAllowedForegroundForTest` 返回 `allowed=true`、`ownForeground=false`、`gameForeground=true`；
- 断言 `SyncWindowVisibilityForTest(allowed)` 后地图仍可见、`IsVisibleChanged` 不增加、额外 Hide/Show 为 0、不重复写扩展样式、不重复 `SetWindowPos`。

### 测试 C：关闭 F6 保留 F7 交互（`TestWindowStabilityV22`）

- 双面板打开、地图前台时用 F6 快捷键关闭地图：F7 保持可见、焦点安全交接给 F7（激活 1 次）、不归还游戏焦点；F7 证据按钮点击改变三态、搜索框输入更新 `SearchText`；关闭 F7 后才归还游戏焦点。
- 地图前台时点击地图右上角关闭按钮：F7 保持可见、焦点交接给 F7（激活 1 次）、不提前归还游戏焦点。
- 鬼魂已在前台时关闭地图：不重复激活 F7、焦点保持不变。

### 测试 D：关闭 F7 保留 F10 交互（`TestWindowStabilityV22`）

- 地图 + F7 + F10 选图状态；鬼魂前台时点击 F7 关闭按钮：F7 隐藏，`MapPickerOpen`/`IsPickerOpen` 保持，地图保持可交互（不恢复穿透），焦点交接给地图（激活 1 次），不提前归还游戏焦点。
- F10 选图搜索框仍可输入“坦格”；最后再次 F10 退出选图：恢复地图穿透并归还游戏焦点（归还 1 次）。

### 测试 E：Alt+Tab 状态保留（`TestAltTabStatePreservationV22`）

- E1 普通地图显示：Alt+Tab 隐藏、保留打开意图、其他应用保持前台、不激活/不归还、无鼠标捕获；切回恢复同一实例、位置不变、不重复解码、不重建、不强制抢焦点。
- E2 F7 查询状态：证据确认（orb/box）、搜索文本“a”、已选鬼魂 `raiju`、详情展开、详情滚动位置 > 1；Alt+Tab 后全部保留；切回保留控件实例/搜索文本/详情/滚动位置，不重建窗口、不重复解码。
- E3 F10 选图 + 搜索文本“褐石” + 褐石高中限制区域布局选择步骤（3 个布局按钮、`_pendingLayoutMap`、搜索文本、地图拖动 Anchor、缩放/平移）：Alt+Tab 隐藏时保留 `MapPickerOpen`、`IsPickerOpen`、`PickerOverlay.Visibility=Visible`、布局步骤、标题、待选地图、列表按钮实例；切回后全部保持、地图仍可交互、拖动位置/缩放/平移保持、不重复解码/重建、不强制抢焦点。
- E3b 游戏最小化/恢复：同样保留 F10 选图/搜索/布局步骤，恢复后地图仍可交互、不重复解码。
- 最后关闭 F7（F10 仍交互）→ 退出 F10：覆盖层收起、地图恢复穿透、归还游戏焦点（1 次）。

### 测试 F：F7 延迟激活安全（`TestDelayedActivationSafetyV22`）

| 场景 | 首次失败后激活调用次数 | 结果 |
| --- | --- | --- |
| F0 游戏仍前台，正常重试 | 2（首次失败 + 重试成功） | 通过 |
| F1 重试前关闭 F7 | 1（旧任务不执行） | 通过 |
| F2 重试前 Alt+Tab 到其他应用 | 1（不抢其他应用前台） | 通过 |
| F3 设置窗口打开（`_dialogOpen=true`） | 1（不从模态设置窗口抢焦点） | 通过 |
| F4 重试前结束调查 | 1（窗口释放、旧任务失效） | 通过 |
| F5 重试前游戏退出 | 1（窗口释放、旧任务失效） | 通过 |
| F6 新一次 F7 打开替代旧任务 | 新打开 1 次；旧任务不追加激活 | 通过 |
| F7 F10 选图地图前台 | 1（不抢选图地图焦点） | 通过 |

### 测试 G：交互压力（`TestInteractionStressV22`）

- G1 F6/F7 交替开关 100 次：每次关闭 F7 地图 `IsVisibleChanged` 0、额外 Hide 0、额外 Show 0、归还游戏焦点；地图/鬼魂均不重建、图片不重复解码、无鼠标捕获残留。
- G2 双面板同时打开后分别关闭（先 F6 / 先 F7）：焦点交接正确、无提前归还。
- G3 F10 与 F7 交替进入/退出 30 次：F7 打开取得焦点、F10 进入地图取得焦点、F10 退出在 F7 仍打开时保持地图交互并把焦点交回 F7、F7 关闭归还游戏焦点；不重建窗口。
- G4 Alt+Tab 反复 30 次（F7 + F10 搜索文本 + 高中限制区域布局步骤）：每次隐藏/恢复状态保留，不抢焦点、不激活、不归还。
- G5 拖动窗口后关闭另一侧：位置与 Anchor 不漂移、不改写 Anchor，重开保持位置。
- G6 游戏最小化并恢复：双面板隐藏/恢复，按 Anchor 定位无漂移，不重建窗口、不重复解码。
- G7 游戏退出并重新启动：真正释放双窗口并清空调查状态；重启后重新打开双面板按需创建 1 次，F7 取得交互焦点。

## 三、资源保护与发布包验证

| 检查项 | 结果 |
| --- | --- |
| 62 项生产资源 SHA-256 对比 V1.2.1 基线（`Assets/**`、`Data/**`、`Integration/Casebook.xaml`、`Integration/PanelDock.cs`） | **62/62 一致，changed=0** |
| 正式发布目录 `Release\GhostOverlay\` | **326 文件 / 173,107,907 字节 / 165.09 MiB** |
| 正式 ZIP `GhostOverlay-v1.2.2-win-x64.zip` | **75,887,409 字节 / 72.37 MiB**；SHA-256 `D5E08B3C7EA4E8F01F5B063D7C88C2EEF7A8D0774F73E6A4FADBA7AB3121C49B` |
| 版本信息 | `GhostOverlay.dll` FileVersion `1.2.2.0`、ProductVersion `1.2.2`；`GhostOverlay.exe` FileVersion `1.2.2.0` |
| 卫星资源语言 | 仅 `zh-Hans`（17 文件），无其他语言目录 |
| 正式包禁止内容检查 | 无测试/报告/源码/旧 ZIP/Backups/samples/portable-settings.json/atlas-adjusted，`forbidden=0` |
| ZIP 解压验证 | 解压到全新临时目录 326 文件 / 173,107,907 字节；`GhostOverlay.exe`、`GhostOverlay.dll`、`Data\maps.json`、`Assets\Atlas\atlas.json` 与 Release 哈希一致 |
| 解压后启动冒烟 | 主程序静默、`--diagnostics`、`--ghost-query` 均正常启动并保持运行；启动前后文件数 326→326（无新增文件），无 `portable-settings.json` |
| 旧版 ZIP 未覆盖 | V1.2.1 `1136C19B638FF7FBB8DB2D2FFBED2FE828D1741298FF12644E24817796E4FA83`；V1.2.0 `CDF74B7659ACDBDBB922B734BF988B311BF49D3AAA865E67FF734007DD31B8E3`；V1.1.1 `10E7FA8DCB4BFF802977049FFA55A65C19C996219263C9A6F51D7CB42F6613D4` |

发布包逐文件体积见 `FILE_SIZES_V1.2.2.csv`（326 行；分类：DotNetRuntimeOrFramework 247 文件 / 161,467,752 字节；AtlasMapResource 51 / 5,501,119；Data 7 / 524,842；AppOwn 4 / 4,363,698；DotNetSatelliteResource 17 / 1,250,496）。

## 四、性能保持确认

- 轮询参数未变：`ActiveTickMs=50`、`UnfocusedTickMs=200`、`NoGameTickMs=1000`、`NoGameRediscoverMs=1000`、`GameRediscoverMs=4000`。
- 无新增定时器/持续重试/后台任务队列；延迟激活仅保留原有单次 `ApplicationIdle` 重试并增加保护条件。
- V2.1 窗口复用测试与 V2.2 测试 A/G 确认窗口复用、图片复用、状态/位置保持、无重复创建与无持续增长。
- `SetClickThrough` 幂等后相同样式状态不再调用 `SetWindowPos`，较 V1.2.1 减少无效样式刷新。
- 发布包仍为 326 文件 / 165.09 MiB / ZIP 72.37 MiB，较 V1.2.1 仅增加 4,096 字节（代码增长），无新增运行时文件。
- 本次未重复执行 V1.2.1 的长时间性能基准测试（F6/F7 时序、300/1000 次压力与资源采样），相关历史数据见 `PERFORMANCE_V1.2.1.md`；真实游戏内资源表现未实测。

## 五、尚未真实游戏验证的项目

1. 真实 Phasmophobia 内同时打开 F6/F7，反复关闭 F7 确认地图不闪烁。
2. 真实游戏内关闭 F6（快捷键/关闭按钮）后 F7 持续交互、不提前归还游戏焦点，再关闭 F7 恢复游戏鼠标控制。
3. 真实游戏内 Alt+Tab（含 F10 选图搜索文本与褐石高中限制区域布局步骤、F7 查询状态）切出/切回状态保留、不抢焦点。
4. 真实游戏内 F7 首次激活失败后立即 Alt+Tab/打开设置窗口，旧延迟任务不抢焦点。
5. 独占全屏/无边框全屏/窗口化、真实多分辨率/混合 DPI 多显示器下的焦点与位置表现。
6. 真实游戏内长时间运行资源占用与高频开关压力。
7. Atlas 点位仍为攻略示意（`schematic / gameVerified=false`），未实机复核。
