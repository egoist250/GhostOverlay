# GhostOverlay

[![License: MITNC-1.1](https://img.shields.io/badge/License-MITNC--1.1-red.svg)](https://github.com/the-shop/mitnc/blob/v1.1/LICENSE)

面向《Phasmophobia（恐鬼症）》的**离线、外部、纯手动** WPF 资料查询工具。它不读取游戏内存、不注入、不联网，只在你需要时以纸面调查手册的样式显示地图点位、地图笔记与鬼魂证据筛选。

<p align="center">
  <img src="docs/images/ghost-query.png" alt="鬼魂查询面板" width="420" />
  <img src="docs/images/map-school.png" alt="地图面板" width="320" />
</p>

<p align="center">
  <img src="docs/images/overlay-layout.png" alt="1920×1080 双面板布局示意" width="820" />
</p>

> 截图来自程序内置的离线预览/测试渲染，用于展示界面样式；实际显示以游戏内运行为准。

## 功能特性

- **地图面板（F6）**：17 张地图、19 套位置方案、50 个图层；纸面调查手册风格，支持图内滚轮缩放、拖动平移、图例与圈号联动、跨层跳转复位。
- **鬼魂查询（F7）**：30 只鬼魂、7 项证据三态筛选（未处理 / 确认 / 排除）、中文/旧称/别名搜索、仅看候选、手动排除、拟魂额外灵球提示、内嵌完整中文详情。
- **地图笔记（Field Notes）**：22 条附注，包含 7 条钥匙/关键搜索区提示与 15 条 A–D 社区待验证线索；自动避让圆号并绘制引线。
- **纯手动、默认静默**：启动不自动显示任何面板；通过 F6/F7 或托盘菜单主动打开。不推断本局鬼魂、鬼房或随机物品位置。
- **状态保留**：证据标记、手动排除、搜索词、已选鬼魂、详情展开/滚动位置、地图缩放/方案/选中项在关闭、切图、切层、Alt+Tab、暂停后保留；仅在“重置筛选/结束调查/退出”时按语义清空。
- **便携与离线**：win-x64 自包含，无需安装 .NET；只有勾选“记住设置”并保存时才在 EXE 旁写入 `portable-settings.json`；日志仅保存在内存。
- **安全边界**：不读取/修改游戏内存、不注入 DLL、不挂钩、不模拟输入、不修改游戏文件、不截图/OCR、不联网/上传、不写注册表/AppData/系统目录、不请求管理员权限、不常驻后台服务。

## 下载与运行

1. 前往 [GitHub Releases](https://github.com/egoist250/GhostOverlay/releases) 下载最新的 `GhostOverlay-v1.2.3-win-x64.zip`。
2. 解压到任意目录，双击 `GhostOverlay.exe` 即可运行（Windows 10/11 x64，自包含发布，无需额外安装 .NET）。
3. 校验下载包：将 Release 页面的 `SHA256SUMS` 与本地 `Get-FileHash .\GhostOverlay-v1.2.3-win-x64.zip -Algorithm SHA256` 结果对照。

也可以下载 Release 附带的 `release-manifest.json` 查看逐文件哈希、测试摘要与构建信息。当前版本的详细测试与未实机清单见 [`docs/TEST_RESULTS_V1.2.3.md`](docs/TEST_RESULTS_V1.2.3.md)。

## 使用说明

启动后程序常驻系统托盘并默认静默。默认快捷键如下（可在设置中自定义）：

| 快捷键 | 功能 |
| --- | --- |
| `F6` | 打开/关闭左侧地图面板；未选图时先弹出中文地图选择；平时鼠标穿透、不抢焦点 |
| `F7` | 打开/关闭右侧鬼魂查询面板；打开时进入可交互状态并取得鼠标/焦点 |
| `F8` | 在当前入口方案内切换楼层；跨层切换时复位地图缩放/平移 |
| `F9` | 暂停/恢复全部辅助显示；暂停只隐藏并保留状态 |
| `F10` | 进入/退出“选图状态”：地图可拖动、平移缩放并在面板内搜索选图 |
| `Ctrl+F12` | 结束调查：清空地图、鬼魂查询、证据筛选、展开/滚动状态与两侧面板位置 |

**地图面板**：顶部选择地图/入口方案/楼层；右侧图例按编号列出当前方案 7 件诅咒物品，点击图例或圈号可联动高亮并显示房间/位置说明。褐石高中受限版需先选择“正门开放 / 左侧楼梯 / 右侧楼梯”，未选前不绘制点位与笔记。

**鬼魂查询**：点击证据条目循环切换 `○ 未处理 → ✓ 确认 → ✕ 排除`；搜索框支持中文名、旧称与别名；点击鬼魂名称展开/收起完整资料；`重置` 清空当前筛选，`结束` 清空本局调查状态。

**快捷键与焦点**：快捷键仅在游戏前台或本应用交互窗口前台时响应；切到其他软件或最小化时只隐藏不关闭，切回恢复此前可见面板且不抢焦点；长按不连跳。仅轮询 `GetAsyncKeyState` 观察按下沿，不注册全局热键、不模拟输入。

**设置**：托盘菜单或面板齿轮可打开设置，调整界面缩放（40%–120%，默认 50%）、快捷键、显示模式与“记住设置”。仅勾选“记住设置”并保存时写入 EXE 旁 `portable-settings.json`；否则仅本次运行有效。

## 数据说明

| 项目 | 当前口径 |
| --- | --- |
| 鬼魂 | 30 只（26 已核对 + 4 部分核实：女妖、阿斯旺、界灵、加鲁）；7 种标准证据 |
| 地图 / 图层 | 17 张（13 普通 + 4 受限区域变体）；50 图层（46 主 + 4 备用） |
| 位置方案 | 19 套，每套 7 件诅咒物品；119 主点位 + 14 备用点位 = 133 点 |
| 底图 | 50 张 1200×1200 RGBA PNG 路径；45 个唯一内容哈希（5 对受限/普通复用） |
| 地图笔记 | 22 条：7 条 `钥` + 15 条 A–D 待验证（A6 / B5 / C3 / D1）；`gameVerified=false` |
| 来源记录 | 151 条（`src/GhostOverlay/Data/sources.json`，已补登记被引用来源） |
| 版本基线 | 数据库/Atlas 目标游戏版本 `0.21.0.1`；地图笔记 `checkedThrough=0.21.1.0`（社区线索参考版本） |

- 15 条 A–D 笔记来自社区视频，均标记 `status=待验证`，可能因游戏热修失效；界面以“A·待验证”等展示，不计入 7 件诅咒物品，也不能当作已确认躲点。
- 所有地图点位均为 `accuracy=schematic`、`gameVerified=false` 的示意图坐标，不代表实机精确位置；请以实际游戏与官方信息为准。
- 地图核对表由脚本从 [`src/GhostOverlay/Assets/Atlas/field-notes.json`](src/GhostOverlay/Assets/Atlas/field-notes.json) 自动生成，详见 [`docs/地图核对.md`](docs/地图核对.md)；数据规范见 [`docs/DATA_SCHEMA.md`](docs/DATA_SCHEMA.md)。

## 从源码构建与测试

环境要求：Windows x64、[.NET SDK 10.0.405](https://dotnet.microsoft.com/)（由 [`global.json`](global.json) 固定；无第三方 NuGet 包）。

> 测试**不是** `dotnet test`，而是项目自带的自定义控制台验收运行器。

```powershell
# 构建主工程
dotnet build src/GhostOverlay/GhostOverlay.csproj -c Debug

# 运行全量冒烟/验收测试（Debug / Release）
dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Debug
dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Release

# 一键门禁（校验 SDK、拒绝过滤模式、Debug/Release 全量 23 项）
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1
```

- 调试时可设 `GHOSTOVERLAY_ONLY=<子串>` 只跑部分测试；运行器会明确提示“过滤模式（非全量结果）”，不得作为验收结果。
- 预览图默认输出到 `samples/previews-20261218/`（已被 `.gitignore` 忽略），可用 `GHOSTOVERLAY_PREVIEW_DIR` 重定向。
- 测试在临时副本/模拟窗口上运行，不访问真实游戏、不联网。

### 发布

```powershell
cmd /c publish.bat
```

`publish.bat` 调用 [`scripts/publish.ps1`](scripts/publish.ps1)：默认先跑全量门禁，再自包含发布到 `release/GhostOverlay/`，生成正斜杠条目 ZIP、`release/SHA256SUMS`、`release/release-manifest.json` 与 `release/README.md`。版本单一来源为 [`src/GhostOverlay/GhostOverlay.csproj`](src/GhostOverlay/GhostOverlay.csproj) 的 `<Version>`。`-SkipTests` 仅用于本地调试，不可作为正式发布依据。

## 项目结构

```text
GhostOverlay/
├─ src/GhostOverlay/            # 应用源码、XAML、Assets、Data、Themes、Views 等
│  ├─ GhostOverlay.csproj
│  ├─ Assets/                   # Atlas 2 图集、地图笔记、Casebook 纸面资源
│  ├─ Data/                     # 鬼魂、证据、地图、点位、来源数据
│  └─ ...
├─ tests/GhostOverlay.SmokeTests/  # 自定义控制台冒烟/审计回归测试
├─ scripts/                     # verify.ps1、publish.ps1
├─ tools/                       # 地图核对表 / changes.diff 生成器
├─ docs/                        # 交接单、开发/数据文档、测试记录、审计与历史归档
│  ├─ agents/                   # 构建测试/发布代理细则
│  ├─ audit/                    # 审计报告与闭环记录
│  ├─ history/                  # V1.2.2 历史报告与补丁
│  ├─ images/                   # README 截图
│  └─ changes.diff              # V1.2.2 → V1.2.3 可应用补丁
├─ release/                     # 发布元数据（ZIP/解压目录由脚本生成并忽略）
├─ archive/                     # 本地 V1.2.2 回退基线（不参与编译/发布）
├─ publish.bat                  # 发布入口（调用 scripts/publish.ps1）
├─ AGENTS.md                    # 协作代理精简入口
├─ CHANGELOG.md                 # 版本变更记录
├─ LICENSE                      # MIT + No Capture License (MITNC-1.1)
├─ THIRD_PARTY_NOTICES.md       # 第三方来源与权利声明
└─ PRIVACY.txt                  # 离线/隐私说明（随包分发）
```

## 文档

- [交接单与未实机清单](docs/先读我.md)
- [架构与开发约束](docs/DEVELOPMENT.md)
- [需求与验收基线](docs/REQUIREMENTS.md)
- [测试与验收记录](docs/TEST_RESULTS_V1.2.3.md)
- [数据规范](docs/DATA_SCHEMA.md) · [Atlas 接入说明](docs/ATLAS_INTEGRATION.md) · [地图笔记核对表](docs/地图核对.md)
- [V1.2.2 → V1.2.3 补丁](docs/changes.diff) · [历史版本记录](docs/history/TEST_RESULTS_V1.2.2.md) · [变更日志](CHANGELOG.md)
- [审计报告](docs/audit/FINAL_REPORT.md) · [审计修复闭环记录](docs/audit/REMEDIATION.md)
- [协作代理入口](AGENTS.md) · [构建/测试细则](docs/agents/build-test.md) · [发布细则](docs/agents/release.md)

## 许可与第三方声明

- 本项目采用 **MIT + No Capture License（MITNC-1.1）**：对非 Excluded Party 授予使用、复制、修改、合并、发布、分发、再许可与销售等 MIT 式权利；对实施不对称研究限制或 VIP 门控的 AI 实验室及其关联方保留权利（`NC` = No Capture，**不是** NonCommercial，普通商业使用不受限）。该协议属于 source-available，不是 OSI 认可的开源许可。完整条款见 [`LICENSE`](LICENSE)，上游协议见 [the-shop/mitnc](https://github.com/the-shop/mitnc)。
- 《Phasmophobia》名称、游戏内容与商标归 **Kinetic Games** 所有；本项目非官方、未获批准或背书。
- 地图底图、Wattle Wiki、Phasmopedia、dotesports、YouTube、抖音、kgznmsl 等第三方内容与资料归各自权利人所有，不适用本项目 MITNC-1.1；对外分发前请确认再分发/署名授权，详见 [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)。
- 隐私与离线说明见 [`PRIVACY.txt`](PRIVACY.txt)（随发布包分发）。
