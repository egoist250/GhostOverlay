# Atlas 17 图资源包接入说明（V1.1.0；V1.2.0 增量见验收报告）

> **V1.2.0 更新摘要**：运行时同步到 `GhostOverlay-Atlas-v2.zip` 的 `atlas.json`（`schema=GhostOverlay.Atlas/2`）+ `base/` 50 PNG；新增 `displayX/displayY/detail` 用于圆号偏移与引线；19 套布局（17 主 + 高中受限 left/right）×7 物、119 主 + 14 备用点；`Data/maps.json` 主楼层 `spawnPoints` 已清空（Atlas `spawns` 为唯一绘制源），`Data/cursed-possessions.json` 同步 `displayX/displayY`；其余 Data 文件与旧主键保持不变。详见 [`../V1.2.0_ACCEPTANCE_REPORT.md`](../V1.2.0_ACCEPTANCE_REPORT.md)。下文 V1.1.0 统计/渲染描述仅作历史参考（圆号避让/坐标规则以 V1.2.0 验收报告为准）。

- 来源：`GhostOverlay-Maps-ZH-1.1.0.zip`（2026-12-18 合并）；目标游戏版本 **v0.21.0.1**。
- 运行资源：`Assets/Atlas/atlas.json` + `Assets/Atlas/base/**/*.png`（50 张 1200×1200 简体中文示意图底图），随程序复制到 `AppContext.BaseDirectory/Assets/Atlas/`。
- 已清理旧版 `preview.html`；预览校验开发请使用 `--preview` 或离线测试。

## 1. 保留与替换边界

| 内容 | 处理 |
| --- | --- |
| 旧版 `Data/ghosts.json`（30 只鬼魂 + `cardZh` 中文速查卡）、`evidence.json`、`cursed_items.json` | **原样保留**（哈希未变，见 `Backups/merge-131-report.json`） |
| `Data/maps.json`、`cursed-possessions.json`、`sources.json`、`database-version.json` | 按主键 `id` 合并：新包字段覆盖同名旧字段，旧版无关字段/记录保留 |
| 地图主键 | **保留原 Data 主键**：餐厅 `nell_diner`、受限精神病院 `sunny_meadows_restricted`；不按英文名重建 |
| Atlas key 与 Data ID 不同 | 加载器显式映射：`nells_diner → nell_diner`、`sunny_meadows_mental_institution_restricted → sunny_meadows_restricted`，并按 `restricted` 隔离普通/受限版 |
| 42 号 | 使用新包重制资料（`reworked=true`、重制状态/楼层/文字） |
| 地图楼层/底图/坐标/分区/方案 | 运行时以 Atlas 叠加到 Data；`atlas.json` 与 `base` 50 PNG 整套同步 |
| 刷新点主键 | 主点位沿用旧 ID 119 条；备用点位生成 `mapId_layoutId_floorId_itemKey` 唯一 ID（14 条），不并入主列表 |

## 2. 统计（实际载入）

| 指标 | 数值 |
| --- | --- |
| 地图 | 17（13 普通 + 4 限制区域变体） |
| 图层/方案步骤 | 50（主方案 46 + 褐石高中受限备用 4） |
| 唯一底图 PNG | 50，存在 50，缺失 0，SHA-256 不匹配 0 |
| 主点位 | 119（每图 7 件） |
| 备用点位 | 14（仅褐石高中受限版 `left` / `right` 各 7 件） |
| 坐标精度 | 主点位 119 + 备用 14 全部 `accuracy=schematic`、`gameVerified=false` |
| 来源记录 | 122（新增 `kgznmsl_maps_zh` 中文百科地图来源） |
| 数据库版本 | 1.1.0 |

## 3. 褐石高中点位规则

- **普通版**：默认显示正门门厅放大层（一楼，7 件，含左右柱后、长椅、箱子、召唤阵、后墙长椅）。
- **限制区域版**（`brownstone_high_school_restricted`）：
  - 首次选择地图后 `IsLayoutChosen=false`，地图区只显示“正门开放 / 左侧楼梯 / 右侧楼梯”选择，**不绘制任何点位**，图例为空；
  - 入口方案与楼层分开选择；F8 只在当前方案内切换楼层，未选方案时不切层；
  - 正门开放（`lobby`，`正门开放`）：一楼·正门门厅 7 件；
  - 左侧楼梯（`left`，`左侧楼梯`）：一楼·左楼梯 6 件（长椅）+ 二楼·左翼 1 件（召唤阵）；
  - 右侧楼梯（`right`，`右侧楼梯`）：一楼·右楼梯 6 件（长椅）+ 二楼·右翼 1 件（召唤阵）；
  - 任何时刻图例只汇总当前方案 7 件（含另一楼层条目）；点击图例项自动切到对应楼层并突出图钉；其他方案点位不混入。

## 4. WPF 渲染与交互

- `FloorPlanView`：实际读取 PNG 的像素尺寸计算内容矩形 `ComputeBaseContentRect` → 居中留白、等比完整显示；图钉锚点严格按 `内容矩形左上角 + 归一化 x/y × 内容矩形显示宽高`，缩放/拖动后仍按变换后的内容矩形重算。全部坐标为 WPF DIP，不重复乘 DPI。
- 密集图钉：确定性环形避让圆牌，锚点固定且绘制引线；图例选中项圆牌高亮。
- 地图内部交互：滚轮以光标为中心缩放、+/- 按钮、左键拖动、复位（100%–400%）；只写入 `MapRoundState`，不联动窗口尺寸，不影响鬼魂查询状态。
- `atlas-adjusted.json`：仅在“主资源包底图路径/SHA-256/图例一致 + 实际 PNG 哈希匹配”时采用；否则忽略并回退 `atlas.json` 并记录警告。离线测试覆盖兼容/不兼容两条路径。

## 5. 实际验证边界

- 已离线自动化验证：50 图层逐层渲染/图钉锚点数学关系、留白视口、缩放拖动后锚点、密集引线错开与不重叠、学校普通版/受限三方案/楼层切换/七件汇总、50 张 PNG 哈希、`atlas-adjusted` 兼容与回退。
- 未实机验证：真实 Phasmophobia 中底图显示、坐标与实机位置差异、150% DPI 多显示器、游戏前台焦点切换与热键；全部坐标为示意图坐标，**不得视为实机复核通过**。
