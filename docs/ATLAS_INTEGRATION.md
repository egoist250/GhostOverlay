# GhostOverlay V1.2.3 Atlas 2 接入说明

> 当前版本 **V1.2.3（2026-12-31 审计修复后）**。运行时图集为 `GhostOverlay.Atlas/2`：`schema=GhostOverlay.Atlas/2`、`targetGameVersion=0.21.0.1`、`compiledOn=2026-12-18`；数据库版本 1.1.0。地图笔记 `checkedThrough=0.21.1.0` 为独立双基线（见 §3/§6）。
> 相关文档：[README](../README.md) · [REQUIREMENTS](REQUIREMENTS.md) · [DATA_SCHEMA](DATA_SCHEMA.md) · [DEVELOPMENT](DEVELOPMENT.md) · [地图核对](地图核对.md) · [Assets/Atlas/README](../src/GhostOverlay/Assets/Atlas/README.md) · [TEST_RESULTS_V1.2.3](TEST_RESULTS_V1.2.3.md) · [CHANGELOG](../CHANGELOG.md)。
> 历史说明：V1.2.0 时期的 `V1.2.0_ACCEPTANCE_REPORT.md` 未随当前仓库保留；V1.2.0/V1.2.1 增量摘要见 `CHANGELOG.md` 历史条目。

## 1. 来源、保留与替换边界

- 来源：V1.2.0 接入的 `GhostOverlay-Atlas-v2.zip`（`atlas.json` + `base/` 50 透明 PNG）+ V1.1.0 数据合并；V1.2.3 不更换 Atlas 资源，只新增独立内嵌地图笔记 `field-notes.json`（22 条）。
- 运行资源：仓库源 `src/GhostOverlay/Assets/Atlas/atlas.json` + `src/GhostOverlay/Assets/Atlas/base/**/*.png`（50 个路径、45 个唯一内容），发布时随程序复制到 `AppContext.BaseDirectory/Assets/Atlas/`；`src/GhostOverlay/Assets/Atlas/field-notes.json` 与 `src/GhostOverlay/Assets/Atlas/README.md` **不**作为松散运行文件（前者嵌入 `GhostOverlay.dll`，后者是仓库维护说明）。
- 仓库没有 `Backups/` 目录；V1.2.2 归档位于 `archive/GhostOverlay-v1.2.2/`（仅作基线/回退，不参与编译发布）；旧 `preview.html` 已清理，预览校验请用 `--preview`、离线测试或测试生成的预览图。

| 内容 | 处理 |
| --- | --- |
| `Data/ghosts.json`（30 只鬼魂 + `cardZh`）、`evidence.json`、`cursed_items.json` | 保留；V1.2.3 仅按 DATA-F3 统一资料正文新旧名（`nameZh`/`aliases` 保留旧称） |
| `Data/maps.json`、`cursed-possessions.json`、`sources.json`、`database-version.json` | 按主键 `id` 维护；`sources.json` 在 V1.2.3 补登记至 151 条；`maps.json` 主楼层 `spawnPoints` 为空（Atlas `spawns` 为唯一绘制源）；`cursed-possessions.json` 同步 `displayX/displayY` |
| 地图主键 | 保留原 Data 主键：餐厅 `nell_diner`、受限精神病院 `sunny_meadows_restricted`；不按英文名重建 |
| Atlas key 与 Data ID 不同 | 加载器显式映射：`nells_diner → nell_diner`、`sunny_meadows_mental_institution_restricted → sunny_meadows_restricted`，并按 `restricted` 隔离普通/受限版 |
| 42 号 | 使用重制资料（`reworked=true`、重制状态/楼层/文字）；F2 地下室钥匙笔记与音乐盒提示见 `field-notes.json` |
| 地图楼层/底图/坐标/分区/方案 | 运行时以 Atlas 叠加到 Data；`atlas.json` 与 `base` 50 PNG 整套同步，逐层 `sha256` 匹配 |
| 刷新点主键 | 主点位沿用旧 ID 119 条；备用点位 14 条保留 `mapId_layoutId_floorId_itemKey` 唯一 ID，不并入主列表 |
| 地图笔记（V1.2.3） | 新增 `src/GhostOverlay/Assets/Atlas/field-notes.json` 22 条（7 `钥` + 15 条 A–D 待验证），以 `EmbeddedResource`（`GhostOverlay.FieldNotes.json`）进入 DLL；按 `image` 相对路径 + `sha256` 匹配楼层；旧 26 条废弃 |

## 2. 统计（实际载入 / 资源口径）

| 指标 | 数值 |
| --- | --- |
| 地图 | 17（13 普通 + 4 受限区域变体） |
| 图层/方案步骤 | **50**（46 主方案层 + 褐石高中受限 `left`/`right` 备用 4 层） |
| 布局 | **19 套**，每套恰好 7 个唯一 `itemKey`（7 种物品全集） |
| 底图 PNG（路径） | **50**，存在 50，缺失 0，SHA-256 不匹配 0 |
| 唯一底图内容（SHA-256） | **45**；5 对普通/受限字节级复用（见 §2.1） |
| 主点位 | **119**（17 图 × 7，含受限高中 `lobby` 7 件） |
| 备用点位 | **14**（仅褐石高中受限版 `left`/`right` 各 7 件） |
| 点位合计 | **133**（全部 `accuracy=schematic`、`gameVerified=false`） |
| 地图笔记 | **22**（7 `钥` + 15 条 A–D 待验证；A 6 / B 5 / C 3 / D 1；`gameVerified=false`） |
| 来源记录 | **151**（`src/GhostOverlay/Data/sources.json`，V1.2.3 补登记 29 个缺失 URL） |
| 数据库 / Atlas 版本 | 1.1.0 / `GhostOverlay.Atlas/2`；目标游戏版本 **0.21.0.1** |
| 地图笔记版本基线 | `checkedThrough=0.21.1.0`、`status=待验证`（仅 15 条 A–D，双基线） |

### 2.1 50 个路径 / 45 个唯一内容（DATA-F2 口径）

- 50 个 PNG 路径中只有 **45 个唯一 SHA-256**；以下 5 对普通/受限图层内容逐字节相同（不是“50 张唯一底图”，也不是“4 张受限版全部独立”）：
  1. `base/point_hope/F2.png` ≡ `base/point_hope_restricted/F2.png`
  2. `base/point_hope/F3.png` ≡ `base/point_hope_restricted/F3.png`
  3. `base/prison/F1.png` ≡ `base/prison_restricted/F1.png`
  4. `base/brownstone_high_school/F1.png` ≡ `base/brownstone_high_school_restricted/F1.png`
  5. `base/sunny_meadows_mental_institution/F1.png` ≡ `base/sunny_meadows_mental_institution_restricted/F1.png`
- 相邻但非完全相同的图层：`point_hope/F1` 与 `point_hope_restricted/F1` 仅 44×44 符号区不同；`sunny` 的 `L1` 普通/受限不同；`school_21` 与 `school_24` 的 F1/F2 为不同图（下半部同为长椅放大图但像素不同）。
- 每层 `atlas.json` 的 `sha256` 与各自路径文件匹配；渲染/缓存按路径工作，不按内容去重。文档、校验文案与测试不得把路径数写成内容唯一数。

## 3. 地图笔记（FieldNotes，V1.2.3 增量）

- 唯一事实源 `src/GhostOverlay/Assets/Atlas/field-notes.json`：**22 条**（7 `钥` + 15 条 `A–D` 待验证；全部 `accuracy=区域示意`、`gameVerified=false`）；字段、来源与匹配规则见 [DATA_SCHEMA §3](DATA_SCHEMA.md)；逐条核对见自动生成的 [`docs/地图核对.md`](地图核对.md)。
- 15 条 A–D 带 `status=待验证`、`checkedThrough=0.21.1.0`、`episode`/`timestamp`，来源全部为抖音视频（6 个 URL、15 条引用）；7 条 `钥` 无 `status`/`checkedThrough`，来源为 Wattle Wiki / dotesports / YouTube / destructoid（22 条共 27 个来源 URL 引用）。
- 嵌入方式：`<EmbeddedResource Include="Assets\Atlas\field-notes.json" LogicalName="GhostOverlay.FieldNotes.json" />`；不复制到发布包。
- 匹配方式：`floor.ImageStatus == "available"` 且 `floor.Image == "Assets/Atlas/" + note.image`（忽略大小写）且 `note.sha256 == floor.Sha256`（忽略大小写）→ 22/22 唯一命中。
- 绘制/图例：`钥` 显示“【钥】”，A–D 显示“【A·待验证】”等；位于当前方案当前楼层图例最前；**不计入 7 件诅咒物品计数**；未选入口方案的受限高中不显示笔记/图例/点位；`FieldNotes.Draw` 使用 24 步环形避让 + 引线，不覆盖圆号；默认 262×308 视口 22/22 可绘制、0 跳过（仅 `camp_woodwind/G/B 白帐篷外` 最小视口偏移并画引线）。
- **旧 26 条（钥/躲/藏/险，含“柳树街画布”“楼梯下方”等）已废弃**，不属于 `atlas.json`/`field-notes.json`/发布包；旧 `docs/changes.diff` 的 26 条数据段不得合入。
- 维护：改 JSON 后重建并 `python tools/generate_map_notes_doc.py`；同步测试断言 22/7/15 与 `DATA_SCHEMA`/`README`/本文件。

## 4. 褐石高中点位规则

- **普通版**：默认显示正门门厅放大层（一楼 7 件，含左右柱后、长椅、箱子、召唤阵、后墙长椅）；`brownstone_high_school` 有 3 层普通图层（F1 门厅放大/F2/L1 总览），另有 4 条地图笔记（L1 三条：右侧食堂、右后门旁教室、右侧第二间厕所；F2 一条：右侧第一间厕所，见核对表）。
- **受限版**（`brownstone_high_school_restricted`）：
  - 首次选择地图后 `IsLayoutChosen=false`：地图区只显示“正门开放 / 左侧楼梯 / 右侧楼梯”选择，**不绘制任何点位/图例/地图笔记**；
  - 入口方案与楼层分开选择；F8 只在当前方案内切换楼层，未选方案时不切层；切层复位地图内部缩放/平移；
  - 正门开放（`lobby`，正门开放）：一楼·正门门厅 7 件；
  - 左侧楼梯（`left`，左侧楼梯）：一楼·左楼梯 6 件（`school_21/F1.png`）+ 二楼·左翼 1 件召唤阵（`school_21/F2.png`）；
  - 右侧楼梯（`right`，右侧楼梯）：一楼·右楼梯 6 件（`school_24/F1.png`）+ 二楼·右翼 1 件召唤阵（`school_24/F2.png`）；
  - 任何时刻图例只汇总当前方案 7 件（含另一楼层条目），其他方案不混入；点击图例项自动切到对应楼层并突出图钉。

## 5. WPF 渲染与交互

- `FloorPlanView`：按实际底图像素尺寸计算内容矩形，等比完整显示并居中留白；图钉锚点 = 内容矩形左上 + 归一化 `x/y` × 内容矩形显示宽高；缩放/拖动后按变换后的内容矩形重算；坐标均为 WPF DIP，不重复乘 DPI。
- 圆号直径约 18 设计单位，绘于 `displayX/displayY`（缺失回退 `x/y`）；偏移时从真实落点 `x,y` 画细暗红引线 + 小实心点（灯塔 F1 同桌塔罗牌/猴爪共享真实 `x,y`，猴爪用 `displayX/displayY` 偏移不去重；坦格伍德 F1 巫毒娃娃有 display 偏移）。
- 地图内部交互：滚轮以光标为中心缩放、`+/-` 按钮、左键拖动、复位（100%–400%）；只写入 `MapRoundState`，不联动窗口尺寸、不影响鬼魂查询状态；**F8/图例跨层切换复位缩放/平移**，同层开关不重置。
- 图例按 `pin` 升序；图例/圈号双向联动高亮并展示 `roomZh` + `detail`；图例点击自动切层并保留高亮；底图底部“攻略示意，未实机复核”。
- `atlas-adjusted.json`：仅在“主资源包底图路径/SHA-256/图例一致 + 实际 PNG 哈希匹配”时采用；否则忽略并回退 `atlas.json` 并记录警告；离线测试覆盖兼容/不兼容两条路径。
- **SEC-01**：畸形/缺字段/类型异常的 Atlas 由加载校验捕获，记录完整警告并安全降级/回退，不崩溃、不退出；诊断/日志可见（SEC-02）。**SEC-03/04**：`PathSafety` 拒绝重解析点/越界路径，便携配置临时文件安全替换。
- 定位：`PanelDock` + 两个独立可空 `Anchor`（1920×1080@50% 两框 390×362 物理像素，地图 `(37,359)`、鬼魂 `(1493,359)`）；只有真实拖动完成捕获才写 Anchor，普通点击/Show/Hide/Tick/切层/缩放不写；切层不写 Anchor。

## 6. 版本双基线与验证边界

- **双版本基线**：Atlas/数据库目标 **0.21.0.1**（`verifiedAt` 2026-12-17、`compiledOn` 2026-12-18、数据库 1.1.0）；`field-notes.json` 15 条 A–D 的 `checkedThrough=0.21.1.0`、`status=待验证`。不得把笔记基线写成 Atlas/数据库已升到 0.21.1.0，也不得把待验证笔记当作官方确认。
- **已离线/自动化验证（结果以 [TEST_RESULTS_V1.2.3](TEST_RESULTS_V1.2.3.md) 为准）**：17 图/50 层/19 套×7/119+14 计数；50 路径 PNG 存在且哈希匹配；50 路径/45 唯一内容/5 对复用；22 条笔记按 `image`+`sha256` 唯一命中与 7/15 分类；逐层渲染/锚点数学关系、留白视口、缩放拖动后锚点、学校普通版/受限三方案/楼层切换/七件汇总、`atlas-adjusted` 兼容/回退、畸形 Atlas 降级（SEC-01）。
- **未实机验证**：真实 Phasmophobia 中底图显示、示意图坐标与实机位置差异；15 条 A–D 待验证笔记在 0.21.1.0 热修后是否仍有效；默认/最小缩放/150% DPI 下笔记可读性、遮挡与图例跳转；多屏/混合 DPI；真实游戏独占全屏与前台焦点/热键。全部坐标为示意图坐标，**不得视为实机复核通过**。
