# Assets/Atlas 资源说明（Atlas 2 · V1.2.3）

> 本目录是 GhostOverlay 的运行时图集与地图笔记数据源。`atlas.json` 与 `base/**/*.png` 随程序复制到运行目录；`field-notes.json` 编译嵌入 `GhostOverlay.dll`；本 `README.md` 是开发维护说明，**不复制到发布包**。
> 相关：[docs/DATA_SCHEMA.md](../../../../docs/DATA_SCHEMA.md) · [docs/ATLAS_INTEGRATION.md](../../../../docs/ATLAS_INTEGRATION.md) · [docs/地图核对.md](../../../../docs/地图核对.md) · [THIRD_PARTY_NOTICES.md](../../../../THIRD_PARTY_NOTICES.md)。

## 1. 目录

```text
Assets/Atlas/
├─ atlas.json          GhostOverlay.Atlas/2 图集元数据（17 图 / 50 图层 / 19 套布局 / 119 主 + 14 备 / legend / sha256）
├─ field-notes.json    地图笔记 22 条（7 钥 + 15 条 A–D 待验证）；EmbeddedResource，逻辑名 GhostOverlay.FieldNotes.json
├─ base/<mapKey>/<floorId>.png   50 个 PNG 路径（1200×1200 RGBA），与 atlas.json 逐层 sha256 匹配
└─ README.md           本文件（开发说明，不进发布包）
```

## 2. Atlas 2 结构（`atlas.json`）

- 顶层字段：`schema`（`GhostOverlay.Atlas/2`）、`targetGameVersion`（`0.21.0.1`）、`compiledOn`（`2026-12-18`）、`verification`、`versionSource`、`merge`、`scope`、`layoutReference`、`maps`、`coordinates`、`legend`。
- `maps[]`：`key`、`nameEn`、`nameZh`、`aliases`、`variant`、`sources`、`floors`、`spawns`（主方案）；受限地图另有 `restricted=true`、`parentKey`、`notes`；褐石高中受限另有 `layoutId=lobby`、`layoutLabel=正门开放`、`requiresLayoutChoice=true`、`alternateLayouts[]`（`layoutId=left/right`、`layoutLabel=左侧楼梯/右侧楼梯`、`floors[]`）。
- `floors[]`：`id`、`label`、`image`（相对 `Assets/Atlas/` 的路径）、`width=1200`、`height=1200`、`sha256`、`zones[]{label,boundsPx}`、`pointCount`。
- `spawns[]`：`itemKey`、`itemZh`、`floor`、`roomZh`、`detail`、`locationZh`、`x`、`y`、`floorId`、`pin`、`pixelX`、`pixelY`、`zone`、`accuracy`（全部 `schematic`）、`gameVerified`（全部 `false`）、`displayX`、`displayY`。
- `legend`：7 种诅咒物品（`pin` 1..7、`label`、`color`），与 `Data/cursed_items.json` 同步；`src/GhostOverlay/Data/maps.json` 的楼层 `spawnPoints` 为空，Atlas `spawns` 是唯一绘制源。
- 加载：`GameDataRepository` + `AtlasOverlayLoader` 校验计数/主键/哈希/图例；存在 `atlas-adjusted.json` 时须整套核对通过才采用，否则回退并记录警告；**SEC-01**：畸形/缺字段/类型异常的 Atlas 记录警告并安全降级，不崩溃。

## 3. 计数口径（V1.2.3）

| 指标 | 数值 | 口径 |
| --- | --- | --- |
| 地图 | 17 | 13 普通 + 4 受限区域变体 |
| 图层 | **50** | 46 主方案层（13 普通图 39 层 + 4 受限图 7 层）+ 4 备用布局层（高中受限 left/right 各 2 层） |
| 布局 | **19 套** | 17 个主方案 + 高中受限 left/right；每套恰好 7 个唯一 `itemKey` |
| 点位 | **119 主 + 14 备 = 133** | 119 = 17 图 × 7（含受限高中 lobby 7 件）；14 = 高中受限 left/right 各 7；全部 `accuracy=schematic`、`gameVerified=false` |
| PNG 路径 | **50** | `base/**/*.png` 共 50 张，全部存在、1200×1200 RGBA、逐层 `sha256` 匹配 |
| PNG 唯一内容 | **45** | 50 个文件只有 45 个唯一 SHA-256；5 对字节级复用（见 §4） |
| 来源记录 | **151** | `src/GhostOverlay/Data/sources.json`（V1.2.3 补登记 29 个缺失 URL；`atlas.json` 自身引用见 `sources`） |
| 地图笔记 | **22** | 7 `钥` + 15 条 A–D 待验证（见 §5） |
| 版本基线 | 0.21.0.1 / 1.1.0 | Atlas/数据库目标 0.21.0.1、数据库 1.1.0；笔记 `checkedThrough=0.21.1.0` 为独立双基线 |

### 3.1 褐石高中受限版

- 首次选图 `IsLayoutChosen=false`：只显示“正门开放 / 左侧楼梯 / 右侧楼梯”，不画点位/图例/地图笔记；
- 正门开放 `lobby`：一楼·正门门厅 7 件；左侧楼梯 `left`：一楼 6 件（`base/school_21/F1.png`）+ 二楼召唤阵 1 件（`base/school_21/F2.png`）；右侧楼梯 `right`：一楼 6 件（`base/school_24/F1.png`）+ 二楼召唤阵 1 件（`base/school_24/F2.png`）；任何时刻只汇总/显示当前方案 7 件。

## 4. 50 个路径 / 45 个唯一内容 / 5 对复用（DATA-F2）

以下 5 对普通/受限图层内容逐字节相同（同一 SHA-256），是**有意复用**而非缺图；文档与校验文案不得写成“50 张唯一底图”或“4 张受限版全部独立”：

| # | 普通图层 | 受限图层（内容相同） |
| --- | --- | --- |
| 1 | `base/point_hope/F2.png` | `base/point_hope_restricted/F2.png` |
| 2 | `base/point_hope/F3.png` | `base/point_hope_restricted/F3.png` |
| 3 | `base/prison/F1.png` | `base/prison_restricted/F1.png` |
| 4 | `base/brownstone_high_school/F1.png` | `base/brownstone_high_school_restricted/F1.png` |
| 5 | `base/sunny_meadows_mental_institution/F1.png` | `base/sunny_meadows_mental_institution_restricted/F1.png` |

- 相邻但不同的图层：`point_hope/F1` 与 `point_hope_restricted/F1` 仅 44×44 符号区不同；`sunny_meadows_mental_institution/L1` 普通/受限不同；`school_21` 与 `school_24` 的 F1/F2 不同（下半部同为长椅放大图但像素不同）。
- 每层 `atlas.json` 的 `sha256` 与各自路径文件匹配；渲染/缓存按路径工作，不按内容去重。修改/重导 PNG 时必须同步 `atlas.json` 与 `src/GhostOverlay/Data/maps.json` 哈希并重跑测试。

## 5. 地图笔记（`field-notes.json`，22 条）

**唯一事实源**：`field-notes.json`；逐条核对表见自动生成的 [`docs/地图核对.md`](../../../../docs/地图核对.md)（`python tools/generate_map_notes_doc.py`，勿手改）。

- 总计 **22 条**：**7 条 `钥`** + **15 条 `A–D` 待验证**（A 6 / B 5 / C 3 / D 1），覆盖 11 个 `mapKey`。
- 全部 `accuracy=区域示意`、`gameVerified=false`；`钥` 无 `status`/`checkedThrough` 字段；15 条 A–D 全部 `status=待验证`、`checkedThrough=0.21.1.0`、带 `episode`/`timestamp`，来源为抖音 6 个视频 URL（15 条引用）。
- 22 条来源共 27 个 URL 引用：Wattle Wiki 8、抖音 15、dotesports 2、YouTube 1、destructoid 1；均已补登记到 `src/GhostOverlay/Data/sources.json`（151 条）。
- 字段：`mapKey`、`image`（相对 `Assets/Atlas/`）、`floorId`、`sha256`、`glyph`、`title`、`detail`、`x`/`y`、`accuracy`、`gameVerified`、`sources`；A–D 另有 `status`、`episode`、`timestamp`、`checkedThrough`。详见 [docs/DATA_SCHEMA.md](../../../../docs/DATA_SCHEMA.md)。
- **嵌入方式**（`src/GhostOverlay/GhostOverlay.csproj`）：

```xml
<EmbeddedResource Include="Assets\Atlas\field-notes.json" LogicalName="GhostOverlay.FieldNotes.json" />
```

  运行时从 `GhostOverlay.dll` 读取，不以松散文件复制到发布包；修改 JSON 后必须重建。
- **匹配规则**（`Views/FieldNotes.cs`）：`floor.ImageStatus=="available"`、`floor.Image` 与 `"Assets/Atlas/" + note.image`（忽略大小写）相等、`note.sha256 == floor.Sha256`（忽略大小写）；22/22 条唯一命中 Atlas 楼层。
- **界面语义**：`钥` 显示“【钥】”，A–D 显示“【A·待验证】”等；位于当前方案当前楼层图例最前；**不计入 7 件诅咒物品计数**；未选入口方案的受限高中不显示笔记/图例/点位；`FieldNotes.Draw` 以 24 步环形避让 + 引线绘制，不覆盖圆号；默认 262×308 内容视口 22/22 可绘制、0 跳过。
- **旧 26 条（`钥/躲/藏/险`，含“柳树街画布”“楼梯下方”等）已废弃**；当前数据无 `躲`/`藏`/`险`。不得从旧 `docs/changes.diff` 或旧核对表恢复。
- **修改流程**：改 `field-notes.json` → 同步 `tests/GhostOverlay.SmokeTests/Program.cs` 的 22 / 7 钥 / 15 A–D 断言与 `docs/DATA_SCHEMA.md`/`docs/ATLAS_INTEGRATION.md`/`README.md` 计数 → 重建程序 → 运行 `python tools/generate_map_notes_doc.py` 覆盖核对表 → 运行 Debug/Release 测试。

## 6. 验证边界与权利提示

- 已由测试/审计验证（最终结果见 [docs/TEST_RESULTS_V1.2.3.md](../../../../docs/TEST_RESULTS_V1.2.3.md)）：17/50/19×7/133 计数、50 路径 PNG 存在且逐层哈希匹配、50 路径/45 唯一内容/5 对复用、22 条笔记匹配与 7/15 分类、笔记避让绘制、受限学校规则、`atlas-adjusted` 与畸形 Atlas 降级。
- 未实机：真实游戏内底图/坐标/笔记位置与可读性（默认/最小缩放/150% DPI）、0.21.1.0 热修后 15 条 A–D 是否仍有效、多屏/混合 DPI、真实游戏焦点/热键；全部坐标为示意图坐标，不得视为实机通过。
- 底图与第三方资料权利归原权利方（《Phasmophobia》/ Kinetic Games、kgznmsl、Wattle Wiki 等）；本项目采用 MIT + No Capture License（MITNC-1.1，Source-Available，非 OSI 开源）；对外分发前确认授权，详见 [THIRD_PARTY_NOTICES.md](../../../../THIRD_PARTY_NOTICES.md) 与 [LICENSE](../../../../LICENSE)。
