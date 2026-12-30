# GhostOverlay V1.1.1 架构与开发约束

> V1.1.1（2026-12-18 实机反馈修复）：F7 每次显式打开通过 `WindowFocusService` 取得标准 Windows 前台焦点/解除系统光标裁剪并归还游戏焦点；详细介绍使用面板内嵌 `DetailsToggle` 展开，`DetailsExpanded/CardScrollOffset/WindowX/WindowY` 外置到 `QuerySession` 状态，不随窗口重建/缩放/失焦丢失。

## 一、模块结构

```text
App.xaml.cs
  ├─ 单实例 Mutex（Local\GhostOverlay.SingleInstance）
  ├─ GameDataRepository.Load（只读 Data/ 与 Atlas，内存校验/降级/atlas-adjusted 核对）
  ├─ PortableSettingsStore（仅勾选记住设置时读写 EXE 旁配置；否则默认内存）
  ├─ --preview       → PreviewWindow（离线资料/地图/鬼魂/校验预览）
  ├─ --ghost-query   → GhostQueryWindow（独立鬼魂查询，无游戏也可用）
  ├─ --diagnostics   → DiagnosticsWindow（窗口/DPI/资料库只读诊断）
  └─ 正常模式 → OverlayController
        ├─ GameWindowTracker：仅按进程名 + Win32 窗口信息检测运行/前台/最小化/客户区
        ├─ KeyboardShortcutMonitor：GetAsyncKeyState 只读轮询并检测按下沿
        ├─ QuerySession：本局状态唯一来源（MapRoundState + GhostQueryState + 显示意图/暂停）
        ├─ MapQueryWindow → MapPanelView → FloorPlanView（左侧交互式地图，内部缩放/拖动/复位）
        ├─ GhostQueryWindow（右侧三态证据 + 三列日志 + 同窗短卡）
        ├─ MapSelectorWindow（F10：中文地图显示/搜索 + 结束调查入口）
        ├─ SettingsWindow（界面大小滑块/联动/独立微调/快捷键/便携保存）
        ├─ MonitorLayout（游戏所在显示器工作区 + 物理像素/DPI 排版）
        ├─ PanelUiMetrics（40%–120% 界面大小与矢量缩放倍率）
        ├─ TrayIconService（托盘状态/暂停/查询/结束/设置/退出）
        └─ AppLogger（纯内存日志）
```

## 二、核心不变量

- **无游戏侵入**：不读取游戏内存、不注入 DLL、不修改游戏文件、不模拟输入、不截图/OCR/日志同步、不联网；`GameWindowTracker` 只使用进程名与窗口只读信息；快捷键仅用 `GetAsyncKeyState` 观察按下沿，不注册全局热键、不挂钩。
- **默认静默**：启动后不显示任何面板；玩家主动按 F6/F7 或托盘操作才显示。
- **状态外置**：`GhostQueryState` 与 `MapRoundState` 由 `QuerySession` 持有，窗口只读写状态引用/回调。F7 开关、关闭按钮、切图、F8 切层、失焦、F9 暂停、界面缩放均不清空证据标记、排除、候选、搜索、仅看候选、已选鬼魂或地图缩放/方案/选中项。只有“重置筛选”、结束调查（按钮/Ctrl+F12/托盘）或退出程序清空相应内容（结束调查清空全部；重置筛选保留当前查看鬼魂）。
- **双窗口并存**：F6 地图窗口与 F7 鬼魂窗口独立开/关；关闭一个只关闭对应窗口并返回游戏焦点（若本应用窗口持有焦点），不影响另一个。
- **前台策略**：仅游戏前台或本应用地图/鬼魂交互窗口前台（含搜索框聚焦）时响应快捷键和保持显示；切到其他软件/游戏最小化仅隐藏不关闭，切回游戏只恢复此前开着的面板。窗口句柄仅通过 `WindowInteropHelper` 读取，不写入任何持久化配置。
- **F6/F7 切换**：各按一次开、再按一次关；`KeyboardShortcutMonitor` 只在 `down && !wasDown` 触发，长按不连跳；同步状态用于重新获得前台许可后避免粘键。
- **暂停**：F9 只允许 PauseResume 触发；暂停隐藏全部面板并返回焦点，保留开关意图与状态；恢复时恢复暂停前可见面板（仍受前台许可约束）。
- **地图交互**：`FloorPlanView` 以实际底图像素尺寸内接等比内容矩形，图钉锚点 = 内容矩形左上 + 归一化坐标 × 显示宽高；密集圆牌引线避让不改锚点；内部缩放/拖动/复位不改窗口大小。
- **学校规则**：褐石高中受限版首次选图后 `IsLayoutChosen=false`，不画点；入口方案按钮与楼层按钮分离；只显示/汇总当前方案 7 件；普通版默认正门门厅放大层。`MapPanelView` 显示 `正门 · 一楼·门厅放大`。
- **界面大小**：`PanelUiMetrics` 以旧版 100%（鬼魂窗 1140×840 DIP）为基准：50% 时鬼魂窗 570×420 DIP、地图窗 560×640 DIP；40%–120% 步进 5%。通过根 `LayoutTransform` 矢量缩放（40%–50% 倍率 1.0 保证正文 ≥13 DIP），不整窗位图缩放；窄/小尺寸由 ScrollViewer/换行处理，不裁切内容。地图/鬼魂默认联动，可取消联动独立微调；实时预览经设置回调应用到当前可见面板，取消恢复、保存提交。
- **显示器/DPI**：`MonitorLayout` 以游戏窗口所在显示器工作区物理像素 + DPI 计算左/右/垂直居中矩形（四周 12 DIP 边距，超界收进工作区），`SetWindowPos` 物理像素放置，不写死主屏或物理尺寸。设置/选图对话框居中并收进工作区。
- **便携配置**：`PortableSettingsStore` 仅在 `RememberSettings=true` 保存时写 `AppContext.BaseDirectory/portable-settings.json`；不写注册表/AppData/系统目录；失败只警告，设置仍内存生效。取消勾选并保存时尽力删除旧文件。
- **资源清理**：`publish.bat` 清空 `Release/` 与旧 ZIP 后重新自包含发布；源码发布目录不含视觉模板、`preview.html`、测试、样本、Backups、持久化配置。

## 三、快捷键（默认，可自定义）

| 键 | 行为 |
| --- | --- |
| F6 | 打开/关闭左侧地图窗口；未选图先弹出地图选择；关闭保留地图/方案/楼层/缩放/选中项 |
| F7 | 打开/关闭右侧鬼魂查询窗口；关闭保留全部查询状态；与 F6 独立可并存 |
| F8 | 在当前方案内切换楼层（未选入口方案的受限高中不切层） |
| F9 | 暂停/恢复全部辅助显示并保留状态 |
| F10 | 打开中文地图搜索选择窗口；可更换地图并开始/更新本局地图 |
| Ctrl+F12 | 手动结束调查并清空全部本局状态 |

## 四、发布与维护

- 发布：`publish.bat`（版本 1.1.1），win-x64 自包含、非单文件、不裁剪；解压后双击 `GhostOverlay.exe`。
- 数据维护：按主键合并 `Data/` JSON；同步更新 `Assets/Atlas/atlas.json` + `base` PNG 整套并校验哈希；不得重新引入视觉/OCR/日志/键鼠推断。
- 详细测试与实机待验收项见 [`../TESTING.md`](../TESTING.md) 与 [`../VERIFICATION.md`](../VERIFICATION.md)。
