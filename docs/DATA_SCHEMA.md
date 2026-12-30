# GhostOverlay V1.2.3 数据规范（数据库版本 1.1.0）

> 当前版本 **V1.2.3**。数据库 schema 2 / 数据库版本 **1.1.0**；**双版本基线**：`src/GhostOverlay/Data/` 与 `src/GhostOverlay/Assets/Atlas/atlas.json` 的目标游戏版本为 **0.21.0.1**（2026-12-17 核对 / `compiledOn=2026-12-18`），`src/GhostOverlay/Assets/Atlas/field-notes.json` 的 15 条 A–D 待验证笔记 `checkedThrough=0.21.1.0`（仅表示社区线索核验参考版本，不代表官方确认或数据库整体升级）。
>
> 相关文档：[README](../README.md) · [ATLAS_INTEGRATION](ATLAS_INTEGRATION.md) · [DEVELOPMENT](DEVELOPMENT.md) · [地图核对](地图核对.md) · [Assets/Atlas/README](../src/GhostOverlay/Assets/Atlas/README.md) · [TEST_RESULTS_V1.2.3](TEST_RESULTS_V1.2.3.md)。

## 一、运行时目录

> 仓库源码路径：`src/GhostOverlay/Data/`、`src/GhostOverlay/Assets/Atlas/`（下方为发布/运行目录布局）。

```text
程序根目录/（发布包解压后的 GhostOverlay/）
├─ GhostOverlay.exe / GhostOverlay.dll / .NET 运行时文件
├─ PRIVACY.txt                   离线/无遥测/仅可选便携配置说明（发布脚本复制；随 ZIP 分发）
├─ Data/
│  ├─ ghosts.json                30 只鬼魂（含 9 个扩展字段与 cardZh 中文速查卡；26 已核对 + 4 部分核实）
│  ├─ maps.json                  17 张地图元数据 + Atlas 主方案楼层镜像（楼层 spawnPoints 全空）
│  ├─ cursed-possessions.json    119 条主点位（按 id 合并，保留旧式主键）
│  ├─ cursed_items.json          7 种诅咒物品（编号/颜色与 Atlas legend 同步）
│  ├─ evidence.json              7 种标准证据
│  ├─ sources.json               151 条来源记录（V1.2.3 由 122 补登记至 151）
│  └─ database-version.json      版本 1.1.0、目标游戏版本 0.21.0.1、实际计数与范围说明
├─ Assets/
│  └─ Atlas/
│     ├─ atlas.json              GhostOverlay.Atlas/2：17 图 / 50 图层 / 19 套布局 / 119 主 + 14 备 / legend / sha256
│     ├─ field-notes.json        22 条地图笔记（开发唯一事实源；EmbeddedResource 编入 DLL，不松散分发）
│     ├─ base/**/*.png           50 个 PNG 路径（1200×1200 RGBA），45 个唯一内容（5 对复用）
│     └─ README.md               Atlas 2 结构/50-45 口径/笔记维护说明（仓库开发文档，不随包分发）
├─ portable-settings.json        （可选）仅当用户勾选“记住设置”并保存时由程序写在 EXE 旁
└─ （编译嵌入，不以松散文件分发）
   ├─ Assets/Casebook/paper.png      WPF Resource（纸面纹理）
   ├─ Integration/Casebook.xaml      编译为 WPF 资源/BAML
   └─ Assets/GhostOverlay.ico        程序/托盘图标
```

**不进入 Release/ZIP**：`tests/`、`docs/`、`tools/`、`scripts/`、`samples/`、`Backups/`（当前仓库无此目录）、`archive/`、`docs/audit/`、`release/`、`.github/`、`README.md`、`CHANGELOG.md` 等 Markdown/脚本/批处理/`.pdb`、`portable-settings.json`、`src/GhostOverlay/Assets/Atlas/README.md`（开发维护说明）。`src/GhostOverlay/GhostOverlay.csproj` 的 `DefaultItemExcludes` 已排除 `archive/audit/release/tools/scripts/.github/docs` 等目录（V-01）。

## 二、数据计数与口径

| 指标 | 数值 | 说明 / 口径 |
| --- | --- | --- |
| 鬼魂 | 30 | 26 已核对 + 4 部分核实（女妖、阿斯旺、界灵、加鲁）；7 种标准证据；可能证据并集规则见 §四 |
| 地图 | 17 | 13 普通 + 4 受限区域变体 |
| 图层 | 50 | 46 主方案层 + 4 备用布局层（褐石高中受限 `left`/`right` 各 2 层）；`Data/maps.json` 与 Atlas 逐层镜像 |
| 布局 | 19 套 × 7 件 | 17 主 + 高中受限 `left`/`right`；每套恰好 7 个唯一 `itemKey`（7 种物品全集） |
| 点位 | 119 主 + 14 备 = **133** | 119 = 17 图 × 7（含受限高中 lobby 7 件）；14 = 高中受限 left/right 各 7；全部 `accuracy=schematic`、`gameVerified=false` |
| 底图 PNG | **50 个路径 / 45 个唯一内容** | 5 对字节级复用：`point_hope/F2 ≡ point_hope_restricted/F2`、`point_hope/F3 ≡ point_hope_restricted/F3`、`prison/F1 ≡ prison_restricted/F1`、`brownstone_high_school/F1 ≡ brownstone_high_school_restricted/F1`、`sunny_meadows_mental_institution/F1 ≡ sunny_meadows_mental_institution_restricted/F1`；每层 `sha256` 与各自路径文件匹配（DATA-F2） |
| 地图笔记 | **22 条** | 7 `钥` + 15 条 A–D 待验证（A 6 / B 5 / C 3 / D 1）；覆盖 11 个 mapKey；全部 `gameVerified=false`、`accuracy=区域示意` |
| 来源记录 | **151 条** | `src/GhostOverlay/Data/sources.json`；含补登记的 5 个 Phasmopedia 地图页、12 个 kgznmsl 图片 URL、2 个 Wattle Key/Car、4 个攻略/视频、6 个抖音视频；URL 归一化（DATA-F1） |
| 数据库 / Atlas 版本 | 1.1.0 / schema 2 | 目标游戏版本 **0.21.0.1** |
| 笔记版本基线 | `checkedThrough=0.21.1.0` | 仅 15 条 A–D；`status=待验证`；7 条 `钥` 无 `status`/`checkedThrough` 字段 |

## 三、地图笔记（FieldNotes / `field-notes.json`）

**唯一事实源**：`src/GhostOverlay/Assets/Atlas/field-notes.json`（当前 22 条、419 行）；核对表 `docs/地图核对.md` 由 `tools/generate_map_notes_doc.py` 从该 JSON 生成，**禁止手改核对表**。旧 26 条`钥/躲/藏/险`（含“柳树街画布”“楼梯下方”等）已废弃，不属于当前数据。

### 3.1 字段

| 字段 | 类型 | 必填 | 说明 |
| --- | --- | --- | --- |
| `mapKey` | string | 是 | Atlas 地图 key（如 `42_edgefield_road`、`brownstone_high_school`）；与 `Data/maps.json` 的 `id` 对应 |
| `image` | string | 是 | 相对 `Assets/Atlas/` 的底图路径（如 `base/42_edgefield_road/F2.png`） |
| `floorId` | string | 是 | 楼层 ID（`F1`/`F2`/`F4`/`G`/`L1` 等） |
| `sha256` | string | 是 | 对应底图文件 SHA-256（与 `atlas.json` 该楼层 `sha256` 一致） |
| `glyph` | string | 是 | `钥` 或 `A`/`B`/`C`/`D`（当前无 `躲`/`藏`/`险`） |
| `title` | string | 是 | 笔记标题（如“车钥匙”“客厅钢琴区”“客厅猫箱”） |
| `detail` | string | 是 | 完整说明；A–D 末尾含 `〔N集 mm:ss〕` 集数/时间点 |
| `x` / `y` | number | 是 | 归一化坐标（0–1），以实际图像内容矩形计算 |
| `accuracy` | string | 是 | 全部为 `区域示意` |
| `gameVerified` | boolean | 是 | 全部 `false`（未实机复核） |
| `status` | string | 仅 A–D | 15 条均为 `待验证`；7 条 `钥` 无此字段 |
| `episode` / `timestamp` | number / string | 仅 A–D | 来源视频集数与时间点（与 `detail` 括注对应） |
| `checkedThrough` | string | 仅 A–D | 15 条均为 `0.21.1.0`；表示核验参考至该游戏版本 |
| `sources` | string[] | 是 | 来源 URL 数组（非空）；A–D 全部为抖音视频（6 个 URL、15 条引用）；`钥` 来源为 Wattle Wiki / dotesports / YouTube / destructoid |

- 22 条共 27 个来源 URL 引用：Wattle Wiki 8、抖音 15、dotesports 2、YouTube 1、destructoid 1。`src/GhostOverlay/Data/sources.json` 151 条已补登记这些 URL（DATA-F1）。
- 实际示例（A–D）：`grafton_farmhouse` F1 `A`“客厅钢琴区”（`status=待验证`、`checkedThrough=0.21.1.0`、`episode=2`、`timestamp=00:00`）；`13_willow_street` F1 `A`“客厅猫箱”（备注“作者反馈雾影仍能击杀”）；`brownstone_high_school` L1 `A`“右侧食堂”（备注“评论有已修反馈，优先排查”）。

### 3.2 嵌入与匹配

```xml
<EmbeddedResource Include="Assets\Atlas\field-notes.json" LogicalName="GhostOverlay.FieldNotes.json" />
```

- `field-notes.json` 编译嵌入 `GhostOverlay.dll`（逻辑资源名 `GhostOverlay.FieldNotes.json`），**不**以松散文件复制到发布包；修改 JSON 后必须重新构建。
- 运行时 `FieldNotes.For(floor)` 匹配规则（全部满足）：`floor.ImageStatus == "available"`；`floor.Image.Replace('\\','/') == "Assets/Atlas/" + note.image`（忽略大小写）；`note.sha256 == floor.Sha256`（忽略大小写）。22/22 条均可唯一命中 Atlas 楼层。
- 绘制/图例：`MapPanelView` 图例将 `钥` 显示为“【钥】”，其余显示“【A·待验证】/【B·待验证】/【C·待验证】/【D·待验证】”，位于当前方案当前楼层图例最前，**不计入 7 件诅咒物品计数**；受限高中 `pending`（未选入口方案）时不显示笔记/图例/点位。`FieldNotes.Draw` 以 24 步环形避让 + 引线绘制标签，不遮圆号；当前默认 262×308 内容视口下 22/22 可绘制、0 跳过（仅 `camp_woodwind/G/B 白帐篷外` 在最小视口偏移并画引线）。`待验证` 使用默认墨色（数据中无 `险`/`藏`）。
- 测试断言：`tests/GhostOverlay.SmokeTests/Program.cs` 断言 22 条笔记、7 条 `钥`、15 条 A/B/C/D 待验证；修改数据时必须同步断言与本文档、`README`、`ATLAS_INTEGRATION` 和 `docs/地图核对.md`。
- 维护流程：改 `field-notes.json` → 重建（嵌入资源生效）→ `python tools/generate_map_notes_doc.py` → 运行 Debug/Release 测试。**旧 26 条废弃，不要从旧 `docs/changes.diff` 或旧核对表恢复。**

## 四、关键规则

- **路径安全（SEC-03/04）**：路径均相对程序根目录；`PathSafety` 拒绝绝对路径、`..` 越界、重解析点（junction/symlink 等）；便携配置采用临时文件 + 安全替换并拒绝硬链接等危险目标；失败只警告并回退内存。
- 地图 ID 仅小写字母/数字/下划线；楼层 ID 允许大写（`F1`、`F2`、`B1`、`G`、`A`、`L1` 等），仅用于内部匹配，不显示在界面。
- Data 主键保留：餐厅 `nell_diner`（Atlas key `nells_diner`）、受限精神病院 `sunny_meadows_restricted`（Atlas key `sunny_meadows_mental_institution_restricted`），按 `restricted` 隔离普通/受限版；不按数组下标或英文名回退。
- **Atlas 加载/降级（SEC-01）**：运行时默认读取 `atlas.json`；若存在 `atlas-adjusted.json`，先核对地图 key 集合、每层底图路径与 SHA-256、图例/图钉映射、实际 PNG 哈希，全部通过才采用修订，否则忽略并回退主资源包，记录警告。畸形/缺字段/类型异常的 Atlas 必须被校验捕获并记录完整警告后安全降级/回退，主程序不崩溃、不退出。
- **坐标**：所有 Atlas 坐标均为 `accuracy=schematic`、`gameVerified=false` 的按区定位示意图坐标，不是实机实测；不显示/推断本局随机生成物品。
- **鬼魂资料卡（`cardZh`）**：`name`、`evidence`、`forcedEvidence`、`additionalEvidence`、`hunt`、`speed`、`incense`、`trait`、`test`、`note`。原数据库字段全部保留；**DATA-F3**：长详情/零证据提示/相似鬼区别等正文统一使用卡片新名（雷兽、达彦），`nameZh`（雷魂、达魇）与 `aliases` 保留旧称用于检索/兼容（`raiju`/`dayan` 两只；其余 28 只新名一致）。
- **三态证据筛选**（`Services/EvidenceFilter.cs`）：每项证据记录 `Unknown / Confirmed / Excluded`。`Confirmed` 要求鬼魂可能产生该证据；`Excluded` 要求鬼魂不可能产生；`Unknown` 不约束。可能证据集合 = `Evidence + SpecialEvidence + AdditionalEvidence + NightmareForcedEvidence` 规范化映射到 7 种证据 ID；拟魂额外灵球计入可能证据（确认灵球保留拟魂、排除灵球排除拟魂）。
- **拟魂提示（DATA-F4）**：提示基于证据候选集合，不被搜索词过滤误判为“证据已排除/不在候选”；搜索词只影响列表显示。`BuildMimicHint` 与全 3^7 组合和搜索交互自洽。
- 4 只鬼魂（女妖、阿斯旺、界灵、加鲁）标记“部分核实”；速度描述与旧数值字段差异并列保留，未编造数据。
- **合法空值**：`ghosts.json` 中 24 个 null 均为可选数值字段（猎杀理智阈值、速度、熏香等）；其余 JSON 无 null。**SEC-07**：设置校验对 null/空集合（如空 `Shortcuts`）做防御。
- **便携配置**：仅勾选“记住设置”并保存时写 EXE 旁 `portable-settings.json`（快捷键、面板显示模式、界面大小/联动/独立微调；Anchor 不写盘）；不写注册表、AppData、系统目录；取消勾选并保存会尽力删除旧配置。
- **异常日志（SEC-02）**：`AppLogger` 仅在内存记录（含异常类型、消息、堆栈、内部异常，字段有长度上限）；诊断窗口展示完整异常；不落盘、不上传。

## 五、数据库校验

- 自动化校验：`GhostOverlay.exe --preview` 展示 30 鬼魂、17 地图、褐石受限 3 套方案、50 图层、119 主点位 + 14 备用点位、来源与校验清单；`tests/GhostOverlay.SmokeTests` 的正式数据库/Atlas 测试核对计数、50 张 PNG SHA-256、19 套×7、119+14、22 条笔记与 151 条来源登记；`tools/generate_map_notes_doc.py` 回读核对表 22 行。
- V1.2.3 的 Debug/Release 实测结果、审计修复验证项与未实机清单统一以 [`TEST_RESULTS_V1.2.3.md`](TEST_RESULTS_V1.2.3.md) 为准（2026-12-31 实测：Debug 23/23、Release 23/23，失败 0、跳过 0）；历史上“正式数据 0 错误 / 0 警告”的 V1.1.1 陈述不再单独作为当前证据。
- 已确认的数据口径结论（审计实测）：50/50 底图存在且哈希匹配；50 路径对应 45 个唯一内容；22/22 笔记按 `image`+`sha256` 唯一命中；29 个归一化后未登记的来源 URL 缺口已在 V1.2.3 补登记至 151 条。
