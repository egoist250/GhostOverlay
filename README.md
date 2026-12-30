# GhostOverlay V1.2.3（Atlas 2 纸面调查手册版 · 审计加固）

> 当前版本 **V1.2.3**（2026-12-31）。面向《Phasmophobia（恐鬼症）》的**离线、外部、免安装**资料查询工具；技术栈 **C# / .NET 10 / WPF**，目标平台 **Windows 10/11 x64**（win-x64 自包含发布，无需安装 .NET）。
>
> 上一版 V1.2.2 的 [`BUGFIX_REPORT_V1.2.2.md`](BUGFIX_REPORT_V1.2.2.md)、[`TEST_RESULTS_V1.2.2.md`](TEST_RESULTS_V1.2.2.md)、[`CHANGES_V1.2.2.diff`](CHANGES_V1.2.2.diff) 仅作**历史版本记录**，不代表 V1.2.3 的验证结果。

## 一、定位与安全边界

- **纯手动、离线、默认静默**：首次启动不显示任何面板；玩家主动按 F6/F7 或托盘菜单才打开。不自动推断本局鬼魂、鬼房或随机物品位置。
- **零游戏侵入**：不读取/修改游戏内存、不注入 DLL、不挂钩、不模拟输入、不修改游戏文件、不截图/OCR/模板识别/日志同步、不联网、不上传、不请求管理员权限、不常驻后台服务、不安装驱动/服务/启动项。此处的“零侵入”指上述禁用清单，**不是零窗口交互**：前台识别、焦点激活/归还与解除系统光标裁剪会调用 `SetForegroundWindow`/`AttachThreadInput`/`ShowWindow`/`ClipCursor(NULL)` 等标准 Win32 窗口 API；游戏窗口仅按进程名 `Phasmophobia` + 最大可见顶层窗口匹配，不校验路径/签名（本地同名进程误认属信任边界假设）。
- **只展示公开固定资料**：地图只显示 Atlas 2 的公开固定候选点位与地图笔记；鬼魂只做 7 项证据的三态筛选与中文速查资料。
- **写盘边界**：不写注册表、AppData 或系统目录；日志仅保存在进程内存（有数量上限）。默认设置与本次运行的面板位置仅在内存；只有用户在设置中勾选“记住设置”并保存时，才在 EXE 旁写入 `portable-settings.json`（面板 Anchor 不写盘）。写入采用临时文件 + 安全替换并校验路径（重解析点/硬链接拒绝），失败只警告并回退内存生效。
- **无遥测**：不包含统计、广告、自动更新或崩溃上报；随发布包分发 [`PRIVACY.txt`](PRIVACY.txt)。详见 [`LICENSE.md`](LICENSE.md) 与 [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)。

## 二、默认快捷键（设置中可自定义）

| 快捷键 | 功能 |
| --- | --- |
| **F6** | 打开/关闭地图面板；未选图时先弹出中文地图选择；平时地图鼠标穿透、不抢焦点 |
| **F7** | 打开/关闭鬼魂查询面板；每次打开进入可交互状态并取得指针/焦点；关闭保留全部证据与详情状态 |
| **F8** | 在当前入口方案内切换楼层（受限高中未选入口方案时不切层）；切层复位缩放/平移 |
| **F9** | 暂停/恢复全部显示；暂停只隐藏并保留状态，仅 F9/托盘可恢复 |
| **F10** | 进入/退出可操作的“选图状态”：地图单独开启时也临时解除穿透，可拖动标题栏、平移缩放地图并在面板内搜索选图；关闭后恢复穿透并归还游戏焦点 |
| **Ctrl+F12** | 结束调查：清空地图、鬼魂查询、证据筛选、详情展开/滚动与两侧 Anchor |

- 快捷键仅在**游戏前台**或**本应用交互窗口前台**（含搜索框聚焦、设置/选图对话框）时响应；切到其他软件/Alt+Tab 只隐藏不关闭，切回恢复此前可见面板且不抢焦点；长按不连跳。
- 仅轮询 `GetAsyncKeyState` 观察按下沿，不注册全局热键、不拦截/模拟输入。托盘状态栏的按住模式、静默、暂停提示均使用当前自定义快捷键文案。

## 三、核心行为

### 1. V1.2.3 增量：地图笔记（Field Notes）

- 数据源为 `Assets/Atlas/field-notes.json`，共 **22 条**：**7 条 `钥`**（钥匙/关键点位搜索区提示）+ **15 条 `A–D` 待验证社区线索**（A 6、B 5、C 3、D 1）。全部 `gameVerified=false`、`accuracy=区域示意`。
- 15 条 A–D 均带 `status="待验证"`、`checkedThrough="0.21.1.0"`、`episode`/`timestamp`，来源为抖音视频（6 个视频 URL，共 15 条引用）；7 条 `钥` 无 `status`/`checkedThrough` 字段，来源为 Wattle Wiki / dotesports / YouTube / destructoid。
- **版本双基线**：数据库与 Atlas 目标游戏版本 **0.21.0.1**（数据库版本 1.1.0，2026-12-17/18 核对）；地图笔记 `checkedThrough=0.21.1.0` 仅表示社区线索核验参考版本，**不代表官方确认或实机通过**。部分笔记备注“作者反馈雾影仍能击杀”“评论有已修反馈，优先排查”等，必须实机复核（详见 [`docs/地图核对.md`](docs/地图核对.md)）。
- 界面语义：`钥` 以“【钥】”展示；A–D 以“【A·待验证】/【B·待验证】/【C·待验证】/【D·待验证】”展示；地图笔记**不计入 7 件诅咒物品计数**；受限高中未选入口方案时不显示笔记/图例/点位。
- 绘制：在 24 步环形避让范围内偏移标签并画引线（目标不得覆盖圆号，圆号/笔记间距约束见测试）；默认视口 22/22 条全部可绘制、0 跳过。
- **旧 26 条笔记（钥/躲/藏/险）已废弃**，不属于当前数据；核对表由 `tools/generate_map_notes_doc.py` 从 JSON 重新生成，禁止手改。

### 2. V1.2.3 增量：切层、托盘、焦点与安全加固

- **切层复位**：`QuerySession.CycleFloor` / `SetFloor` 与 `MapPanelView.SwitchToPointFloor` 在跨层切换时复位地图内部缩放/平移，避免放大后查跨层物品看不到目标；同层开关不重置；点击图例自动切层仍保留对应高亮。
- **托盘文案**：状态栏的按住模式、静默、暂停提示改用用户自定义快捷键，不再写死默认键。
- **正确性修复（F-01…F-05）**：
  - **F-01** 无游戏时经托盘打开鬼魂窗→暂停→恢复后重新显示（复用已有窗口、不抢焦点、状态保留）。
  - **F-02** 设置/选图对话框打开期间 Alt+Tab 到其他应用：面板隐藏、对话框不再压住其他应用；回到对话框/游戏恢复实时预览与 Topmost。
  - **F-03** 游戏最小化/无客户区但本应用交互面板仍在前台时保留面板，不无条件隐藏；游戏恢复后再正常布局。
  - **F-04** 游戏已运行但最小化时从托盘打开鬼魂查询不再闪现/抢焦点，只保留打开意图，待恢复后显示。
  - **F-05** `--ghost-query` 独立模式改为持有并回写当前设置对象，二次打开设置不再显示旧值，取消也不会回退旧缩放。
- **安全修复（SEC-01/02/03/04/07）**：
  - **SEC-01** 畸形/缺字段/类型异常的 Atlas 不再导致崩溃：加载校验记录完整警告并安全降级/回退，主程序继续运行。
  - **SEC-02** 异常日志完整记录类型、消息、堆栈与内部异常（仅内存），并在诊断界面展示。
  - **SEC-03** 路径安全拒绝根内重解析点（junction/symlink 等），避免经根内链接逃逸到根外；便携配置写入另行拒绝链接目标。
  - **SEC-04** 便携配置临时文件采用安全替换；拒绝硬链接/重解析点等危险目标，失败回退内存。
  - **SEC-07** 设置校验补空值防御（如空 `Shortcuts` 集合），不再因 null 崩溃。

### 3. V1.2.0 基线核心行为（保留）

- **定位（PanelDock + 独立 Anchor）**：唯一布局入口 `Integration/PanelDock.cs` 的 `Arrange/Capture`；游戏客户区由 `GetClientRect + ClientToScreen` 取得屏幕物理像素，支持副屏负坐标与 PerMonitorV2。1920×1080、默认 50%：两框各 390×362 物理像素，地图 **(37,359)**、鬼魂 **(1493,359)**。两个独立可空 `Anchor` 初始为空，只有标题栏/拖动柄真实拖动超过系统阈值并完成捕获后才写回；整框限制在客户区内；双击拖动柄只复位对应一侧；设置“恢复默认位置”清空两侧 Anchor（不清调查状态）；每次打开复用 Anchor；游戏移动/改尺寸/换屏/DPI/缩放变化时重新 `Arrange`，不累加偏移。
- **地图面板（F6/F10）**：纸面“调查手册”外观（`Assets/Casebook/paper.png` + `Integration/Casebook.xaml`，暗黄旧纸只铺一次、暗红圈号/细墨线、宋体标题）；左下角标注“攻略示意，未实机复核”。运行时以 `Assets/Atlas/atlas.json` + `base/` 50 张透明 PNG 为唯一底图与点位来源（Data 的 `spawnPoints` 为空）。圆号画在 `displayX/displayY`（缺失回退 `x/y`），与真实落点不同时画细暗红引线和小实心点；坐标始终基于实际图像内容矩形（含留白、图内缩放与平移）。褐石高中受限版先选正门开放（lobby）/左侧楼梯（left）/右侧楼梯（right），未选前不画点；左右路线均为 F1 6 点 + F2 召唤阵 1 点。图内滚轮缩放 100%–400%、拖动平移、复位；右侧图例按 `pin` 升序并与圈号双向联动。地图默认鼠标穿透；F7、F10 或设置对话框打开时取消穿透。
- **鬼魂查询面板（F7）**：纸面外观；顶部 7 项证据三态循环 `○ 未处理 → ✓ 确认 → ✕ 排除`；搜索（中文名/旧称/隐藏英文别名）、候选计数、仅看候选、排除所选、重置筛选；5 列中文鬼魂名网格保留 30 只日志顺序；摘要按 核心特征 → 验证方法 → 猎杀理智/速度/熏香 → 待查证据 展示；名称行整行可点展开完整中文资料（面板内滚动、固定“↑ 收起详情”）。证据标记、手动排除、搜索词、仅看候选、已选鬼魂、列表/详情滚动、详情展开状态在 F7 关闭/隐藏/失焦/缩放/切图时保留；仅“重置筛选”与“结束调查”按语义清空。
- **焦点与状态**：每次 F7 打开重新进入前台交互状态；关闭时若 F10 选图或设置仍在操作，等待最后一个交互界面关闭；仅当焦点仍在本插件且由游戏交还时才归还游戏；独占全屏激活失败时仅日志提示改用无边框/窗口化；F9 暂停只隐藏并保留状态；`--ghost-query` 独立模式使用启动时选定显示器工作区定位并可正常退出。

## 四、数据统计与版本基线

| 指标 | 数值 / 说明 |
| --- | --- |
| 鬼魂 | **30**（26 已核对 + 4 部分核实：女妖、阿斯旺、界灵、加鲁）；7 种标准证据 |
| 地图 | **17**（13 普通 + 4 受限区域变体） |
| 图层 | **50**（46 主方案层 + 4 备用布局层，高中受限 left/right 各 2 层） |
| 布局 | **19 套，每套恰好 7 件**（17 主 + 高中受限 left/right；7 种诅咒物品不重复） |
| 点位 | **119 主点位 + 14 备用点位 = 133**（全部 `accuracy=schematic`、`gameVerified=false`） |
| 底图 PNG | **50 个路径 / 45 个唯一内容**；5 对字节级复用：`point_hope` F2/F3、`prison` F1、`brownstone_high_school` F1、`sunny_meadows_mental_institution` F1 的普通与受限图层 |
| 地图笔记 | **22 条**（7 `钥` + 15 条 A–D 待验证；`checkedThrough=0.21.1.0`；`gameVerified=false`） |
| 来源记录 | **151 条**（`Data/sources.json`；含补登记的 5 个 Phasmopedia 地图页、12 个 kgznmsl 图片 URL、2 个 Wattle Key/Car、4 个攻略/视频、6 个抖音视频等缺失 URL） |
| 数据库 | schema 2 / 数据库版本 **1.1.0**；数据库与 Atlas 目标游戏版本 **0.21.0.1**（`verification` 2026-12-17/18） |
| 地图笔记基线 | `checkedThrough=0.21.1.0`、`status=待验证`（仅 15 条 A–D）；**双基线**，见 [`docs/DATA_SCHEMA.md`](docs/DATA_SCHEMA.md) |
| 生产资源范围 | `Assets/Atlas/`（`atlas.json` + `field-notes.json` + `base/` 50 PNG + 维护说明 `README.md`）、`Data/` 7 个 JSON、`Integration/Casebook.xaml`、`Assets/Casebook/paper.png`、`Assets/GhostOverlay.ico`；`field-notes.json` 与 Casebook 资源编译嵌入 `GhostOverlay.dll` |

**数据修复（DATA-F1…F4）**：F1 补齐来源登记至 151 条并统一 URL 归一化；F2 文档/校验文案区分“50 个图层路径”与“45 个唯一内容”，列出 5 对复用；F3 鬼魂资料正文统一使用卡片新名（雷兽/达彦），`nameZh`（雷魂/达魇）与 `aliases` 保留旧称用于检索/兼容；F4 拟魂提示基于证据候选集合，不再因搜索词过滤误报“证据已排除”（搜索词只影响列表显示）。

## 五、构建、测试与发布

### 1. 构建与测试（不是 `dotnet test`）

- 环境：Windows x64；`.NET SDK **10.0.405**`（`global.json` 固定 `10.0.405`、`rollForward=latestFeature`）；**无 NuGet 包依赖**。
- 测试工程是**自定义控制台运行器**（`tests/GhostOverlay.SmokeTests/`），不是 VSTest；请运行：

```powershell
dotnet build GhostOverlay.csproj -c Debug
dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Debug
dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Release
```

- 或一键执行 `scripts/verify.ps1`（校验 SDK 版本与 `global.json` 完全一致；拒绝 `GHOSTOVERLAY_ONLY` 过滤模式；Debug/Release 构建 + 全量冒烟，要求“失败 0 项、跳过 0 项”）。CI 使用同一脚本：`.github/workflows/ci.yml`（`windows-latest`，`dotnet-version: 10.0.405`）。
- 运行器支持 `GHOSTOVERLAY_ONLY=<子串>` 做本地调试过滤，但会明确打印“过滤模式（非全量结果）；跳过 N 项”；`verify.ps1` 与发布门禁拒绝过滤模式，**不得把过滤结果当全量验收**。测试预览图默认输出到 `samples/previews-20261218/`（`GHOSTOVERLAY_PREVIEW_DIR` 可重定向；验证脚本重定向到临时目录）；仓库不含历史 `samples/` 预览图，运行测试即可重新生成。
- 当前测试共注册 **23 项**（20 项既有回归 + 3 项审计回归：`AuditSecurityTests.cs`、`AuditCorrectnessTests.cs`、`AuditDataTests.cs`，均已在 `Program.cs` 接入）；**2026-12-31 实测结果**：Debug 23/23、Release 23/23，失败 0、跳过 0（详见 [`TEST_RESULTS_V1.2.3.md`](TEST_RESULTS_V1.2.3.md)）。

### 2. 发布（`publish.bat` → `scripts/publish.ps1`）

- `publish.bat` 仅转发参数到 `scripts/publish.ps1`；版本单一来源为 `GhostOverlay.csproj` 的 `<Version>`（1.2.3）。
- 发布流程：① 默认先运行 `scripts/verify.ps1`（Debug/Release 构建 + 全量冒烟，全量通过才继续；`-SkipTests` 仅本地调试且会在清单中明确标记，不能作正式发布依据）；② `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=none -p:PathMap=<repo>=/_/` 到临时 staging；③ 复制 `PRIVACY.txt`；④ 校验必需文件与禁止内容（不含 `.pdb`、源码、测试、脚本、文档、便携配置、`portable-settings.json` 等）；⑤ 用 .NET `ZipArchive` 生成正斜杠（`/`）条目、顶层 `GhostOverlay/` 的 ZIP；⑥ 生成 `SHA256SUMS`、`release-manifest.json`（版本/提交/SDK/构建时间/逐文件大小与 SHA-256/测试摘要/工作区状态）、`release/README.md`；⑦ 暂存后替换 `release/`，可重复运行且不把旧 ZIP/staging 纳入压缩。
- **发布产物**（统一位于 `release/`）：`release/GhostOverlay/`（解压目录）、`release/GhostOverlay-v1.2.3-win-x64.zip`、`release/SHA256SUMS`、`release/release-manifest.json`、`release/README.md`。
- 本版发布记录（2026-12-31 实测）：

| 项目 | 值 |
| --- | --- |
| ZIP 名称 | `GhostOverlay-v1.2.3-win-x64.zip` |
| ZIP 大小 | `75,942,123 字节（72.42 MiB）` |
| ZIP SHA-256 | `565337CF90654B349C05AF357B0FA38AFDC37F0C62BB3CF0D9DDD5CC9B771CDF` |
| ZIP 文件数 | `327` |
| 发布前测试 | `Debug 与 Release 均通过 23 项、失败 0 项、跳过 0 项` |
| 校验 | `Get-FileHash .\release\GhostOverlay-v1.2.3-win-x64.zip -Algorithm SHA256` 或 `sha256sum -c release/SHA256SUMS` |

- 构建环境约定：`archive/`、`audit/`、`release/`、`tools/`、`scripts/`、`.github/`、`docs/` 已由 `GhostOverlay.csproj` 的 `DefaultItemExcludes` 排除出默认编译/发布项；仍建议在干净工作区（排除归档、审计、旧发布目录）构建与发布。
- 历史包说明：`archive/old-RC1/GhostOverlay-v1.2.3-win-x64-RC1.zip` 与审计前旧 `release/` 包仅为历史候选；当前交付物以本次重新发布后的 `release/SHA256SUMS`/`release/release-manifest.json` 为准，不再沿用旧哈希。

## 六、验证边界与未实机清单

**自动化通过 ≠ 实机通过。** V1.2.3 的 Debug/Release 冒烟测试运行在进程内/模拟窗口上，以下项必须明确列为**未实机验证**（最终勾选/结果以 [`TEST_RESULTS_V1.2.3.md`](TEST_RESULTS_V1.2.3.md) 为准）：

1. **真实 Phasmophobia 独占全屏**下的面板显示/激活/焦点归还在本版本未实机复测；激活失败仅日志提示改用无边框/窗口化。
2. **真实跨进程 Alt+Tab**（游戏、外部应用、本应用对话框之间）的前台许可与焦点回收未实机验证；自动化使用进程内/模拟前台钩子。
3. **真实系统托盘**（通知区域图标、菜单、按住模式/静默/暂停/恢复、最小化到托盘不闪现）未实机验证。
4. **多显示器/混合 DPI/负坐标副屏**（100%/150%/200% 缩放、1440p/4K/超宽屏）只在布局计算/模拟窗口层验证，未实机验收。
5. **ZIP 解压后的 GUI 启动**（`GhostOverlay.exe` 真实窗口、首次启动静默、托盘常驻）未在发布包内实机冒烟；自动化只验证文件/清单/数据与进程内窗口。
6. **15 条 A–D 待验证地图笔记**：0.21.1.0 热修后是否仍有效、坐标/遮挡/可读性（默认、最小缩放、150% DPI、环避让与图例跳转）均未实机复核；7 条 `钥` 同样未实机验证。
7. **F-01…F-05** 中依赖真实桌面/其他进程/托盘/独立模式关闭链路的交互，实机验收前不得宣称通过。
8. 地图点位全部为 `accuracy=schematic`、`gameVerified=false` 的示意图坐标，未实机核对与真实游戏位置的一致性。

## 七、文档索引

| 文档 | 用途 |
| --- | --- |
| [`CHANGELOG.md`](CHANGELOG.md) | V1.2.3 变更与 V1.2.2 及更早历史 |
| [`REQUIREMENTS.md`](REQUIREMENTS.md) | V1.2.3 需求/验收基线（纸面 Casebook、纯手动、F/SEC/DATA 验收） |
| [`TEST_RESULTS_V1.2.3.md`](TEST_RESULTS_V1.2.3.md) | V1.2.3 测试记录、审计修复验证项、未实机清单 |
| [`docs/先读我.md`](docs/先读我.md) | 可执行交接单（构建/测试/数据/发布/回退/不要用旧 diff） |
| [`docs/地图核对.md`](docs/地图核对.md) | 22 条地图笔记核对表（由 JSON 自动生成，勿手改） |
| [`docs/DEVELOPMENT.md`](docs/DEVELOPMENT.md) | 架构、模块、开发约束、构建/测试/发布维护 |
| [`docs/DATA_SCHEMA.md`](docs/DATA_SCHEMA.md) | 数据规范、FieldNotes 字段与嵌入、双版本基线 |
| [`docs/ATLAS_INTEGRATION.md`](docs/ATLAS_INTEGRATION.md) | Atlas 2 接入、50/45 唯一内容、布局/点位/笔记规则 |
| [`Assets/Atlas/README.md`](Assets/Atlas/README.md) | Atlas 2 资源结构、50 层/45 唯一内容/5 对复用、笔记数据说明 |
| [`docs/changes.diff`](docs/changes.diff) | V1.2.2 → V1.2.3 可应用 unified diff（已由 `tools/generate_changes_diff.py` 重新生成，`git apply --check` 通过） |
| [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) | 第三方来源、底图/游戏内容权利与分发提示 |
| [`LICENSE.md`](LICENSE.md) | 项目尚未声明开源许可；第三方内容归原权利方 |
| [`PRIVACY.txt`](PRIVACY.txt) | 离线/无遥测/仅可选便携配置（随 ZIP 分发） |
| [`BUGFIX_REPORT_V1.2.2.md`](BUGFIX_REPORT_V1.2.2.md)、[`TEST_RESULTS_V1.2.2.md`](TEST_RESULTS_V1.2.2.md)、[`CHANGES_V1.2.2.diff`](CHANGES_V1.2.2.diff) | 历史版本记录（仅适用于 V1.2.2） |
| [`AGENTS.md`](AGENTS.md) | 给协作代理的精简入口（构建/测试/发布/数据/文档/边界，细节链接到 docs） |

> 历史说明：旧文档曾引用的 `OPTIMIZATION_REPORT_V1.2.1.md`、`PERFORMANCE_V1.2.1.md`、`V1.2.0_ACCEPTANCE_REPORT.md`、`VERIFICATION.md`、`TESTING.md`、`F7_FIX_REPORT.md`、`Backups/`、`samples/` 不存在于当前仓库，已从当前交付依据中移除；`samples/` 预览图由测试运行时生成。

## 八、许可与第三方声明

- 项目**尚未声明开源许可，默认保留权利**；详见 [`LICENSE.md`](LICENSE.md)。
- 《Phasmophobia》名称、游戏内容与商标归 Kinetic Games 所有；本项目非官方、未获批准或背书。地图底图、Wattle Wiki、Phasmopedia、dotesports、YouTube、抖音、kgznmsl 等来源内容归各自权利方；对外分发前请确认再分发/署名授权，详见 [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)。
