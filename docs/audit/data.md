# GhostOverlay V1.2.3 · 数据与资源一致性审计（终稿）

| 项目 | 内容 |
| --- | --- |
| 审计身份 | 数据与资源一致性子代理（task-4 / tree-bf680f3a5df3b49b / leaf=data） |
| 审计时间 | 2026-12-31（Asia/Shanghai） |
| 工作目录 | `E:\GhostOverlay`（只读；除本文件 `audit/data.md` 外未修改工作区任何文件） |
| 审计对象 | `Data/` 7 个 JSON、`Assets/Atlas/atlas.json`、`Assets/Atlas/field-notes.json`、`Assets/Atlas/base/**/*.png`（50 张）、`Integration/Casebook.xaml`、`Assets/Casebook/paper.png`、加载/校验/渲染源码、`docs/` 三份文档、`release/GhostOverlay-v1.2.3-win-x64.zip` |
| 结论摘要 | **运行数据、Atlas、PNG、嵌入笔记与 release ZIP 的实测一致性通过；未发现会导致坐标/筛选/加载错误的阻断性数据缺陷。** 发现 4 项低/信息级数据质量或口径问题（来源登记缺口 29 个 URL、PNG 内容哈希仅 45 个、鬼魂新旧名混用、拟魂提示搜索边界），另有 3 项文档漂移（主项为 `docs/地图核对.md` 与 `docs/先读我.md` 仍是旧 26 条笔记，而运行数据为 22 条）。 |

> 说明：本报告严格区分“**实测**”（本次用脚本/二进制读取验证）与“**盘点/信息**”（统计或已判定为设计而非缺陷）；未实际启动 GUI、未运行 `publish.bat`、未重新构建或执行 `--preview`。

---

## 1. 范围、方法与复现

### 1.1 只读约束执行情况

- 只读检查了：`Data/*.json`（7 个）、`Assets/Atlas/atlas.json`、`Assets/Atlas/field-notes.json`、`Assets/Atlas/base/**/*.png`、`Assets/Casebook/paper.png`、`Assets/GhostOverlay.ico`、`Integration/Casebook.xaml`、`GhostOverlay.csproj`、`Services/GameDataRepository.cs`、`Services/AtlasOverlayLoader.cs`、`Services/EvidenceFilter.cs`、`Views/FieldNotes.cs`、`Views/FloorPlanView.cs`、`Views/MapPanelView.xaml(.cs)`、`Views/GhostCardView.xaml.cs`、`GhostQueryWindow.xaml.cs`、`PreviewWindow.xaml.cs`、`Models/*.cs`、`tests/GhostOverlay.SmokeTests/{Program,V2Tests}.cs`、`docs/{DATA_SCHEMA,地图核对,先读我,ATLAS_INTEGRATION}.md`、`docs/DEVELOPMENT.md` 相关段落、`README.md`、`CHANGELOG.md` 相关段落、`release/GhostOverlay-v1.2.3-win-x64.zip`。
- 未修改 `Data/`、`Assets/`、源码、`docs/`、`README.md`、`release/`、配置；未运行 `publish.bat`、未构建、未联网。
- 所有临时脚本、截图片与中间输出均写在 `%TEMP%\go_data_audit\`；工作区唯一写入为本文件 `E:\GhostOverlay\audit\data.md`。

### 1.2 复现命令（Windows / 捆绑 Python 3.12 + Pillow 12.3.0 + numpy 2.3.5）

系统默认 `python` 没有 Pillow；本次使用 DSH 捆绑 Python：

```powershell
$py = 'C:\Users\Egoist\.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe'
& $py "$env:TEMP\go_data_audit\audit_json.py"          # 结构/计数/外键/证据规则/笔记/文档行比对 → report_json.json
& $py "$env:TEMP\go_data_audit\audit_images.py"        # PNG IHDR/SHA/透明度/图像差分/ZIP/嵌入资源 → report_images.json
& $py "$env:TEMP\go_data_audit\audit_extra.py"         # 证据 3^7 全组合、URL 归一化、学校/灯塔细节、笔记避让模拟
& $py "$env:TEMP\go_data_audit\audit_urls.py"          # 来源 URL 覆盖与缺口
& $py "$env:TEMP\go_data_audit\audit_final_details.py" # 空值分布、核对表—笔记逐行匹配、PNG 统计、DLL 字节核对
& $py "$env:TEMP\go_data_audit\audit_ranges.py"        # 坐标范围、像素换算、42 号笔记到图钉距离
& $py "$env:TEMP\go_data_audit\make_crops.py"          # 生成临时对照图（未写入工作区）
```

- 脚本：`%TEMP%\go_data_audit\audit_json.py`、`audit_images.py`、`audit_extra.py`、`audit_urls.py`、`audit_final_details.py`、`audit_ranges.py`、`make_crops.py`、`make_view2.py`。
- 输出：`%TEMP%\go_data_audit\report_json.json`、`report_images.json`、`audit_json_out.txt`、`audit_images_out.txt`、`audit_extra_out.txt`、`audit_details_out.txt`。
- SHA-256 采用 Python `hashlib` / `sha256_file` 逐字节计算；PNG 用 Pillow `verify()+load()` 校验、`struct` 解析 IHDR，并用 numpy 统计 alpha 与像素差分；ZIP 用 `zipfile` 读取并 `testzip()` 校验 CRC；对 ZIP 内 `GhostOverlay.dll` 做只读解包到 `%TEMP%` 后做字节扫描和 `FileVersionInfo` 查询。

### 1.3 审计口径

- 普通记录校验脚本直接镜像 `GameDataRepository`、`AtlasOverlayLoader`、`EvidenceFilter` 的规则复算；因此“静态复算通过”不等同于实际运行 `.exe --preview`（见第 6 节限制）。
- 计数、字段、外键、哈希、像素、字节嵌入均为**本次实测**；仅“原盘点/历史声明”沿用文字比对，并在文档漂移章节指出差异。

---

## 2. 逐项核对结果

### 2.1 基线计数与结构

| 编号 | 核对项 | 声明/期望 | 本次实测 | 结果 | 证据 |
| --- | --- | --- | --- | --- | --- |
| B-01 | `Data/ghosts.json` 鬼魂数 | 30 | 30，id 唯一且全部符合 `^[a-z0-9_]+$` | ✅ 实测通过 | `audit_json.py` G-01/G-02；`report_json.json` |
| B-02 | 核实状态 | 26 已核对 + 4 部分核实 | 已核对 26；部分核实 4 = `banshee`（女妖）、`aswang`（阿斯旺）、`deildegast`（界灵）、`gallu`（加鲁） | ✅ 实测通过 | G-03；`database-version.json` counts |
| B-03 | `Data/evidence.json` 标准证据 | 7 种 | 7：`emf5/orb/box/freezing/uv/writing/dots`，id 唯一 | ✅ 实测通过 | `audit_json.py` 运行时断言；`audit_extra.py` |
| B-04 | `Data/maps.json` 地图 | 17（13 普通 + 4 受限） | 17；普通 13；受限 4 = `point_hope_restricted`、`prison_restricted`、`brownstone_high_school_restricted`、`sunny_meadows_restricted` | ✅ 实测通过 | M-01/M-04；A-03 |
| B-05 | Atlas 图层（楼层） | 50（主 46 + 备用 4） | main 46 + alternate 4 = 50；Data maps 原始主楼层 46 + 备用 4 = 50，逐层 id/顺序一致 | ✅ 实测通过 | A-05、A-11；M-07/M-08 |
| B-06 | 布局套数 | 19（17 主 + 高中受限 left/right） | 19；仅 `brownstone_high_school_restricted` 有 2 个备用布局（`left`/`right`） | ✅ 实测通过 | A-06、A-09、A-10 |
| B-07 | 每套布局物品 | 每套恰好 7 个唯一 itemKey（全部 7 种） | 19/19 套均 7 个 spawn、7 个唯一 itemKey，集合等于 7 种物品；pin 1..7 各出现 19 次 | ✅ 实测通过 | A-08；`report_json.json/per_layout`；`audit_ranges.py` |
| B-08 | 点位数 | 119 主点位 + 14 备用 = 133 | Atlas 主 119 + 备 14 = 133；Data `cursed-possessions.locations` 119（17×7，唯一）；备用 14 条仅存在于 Atlas `left`/`right` spawns，不并入主列表 | ✅ 实测通过 | A-07、A-09；P-01/P-03/P-05；`audit_ranges.py`（layout spans 合计 133） |
| B-09 | 来源记录 | 122 | `sources.json` 122，id 唯一；`databaseVersion=1.1.0` | ✅ 实测通过（登记缺口见 DATA-F1） | S-01、S-07 |
| B-10 | 底图 PNG | 50 张，存在且哈希匹配 | 磁盘 50 个 PNG，Atlas 引用 50 个唯一路径，无多余/缺失；50/50 文件存在且 SHA-256 与各自图层声明一致 | ✅ 实测通过 | `audit_images.py`；A-11/A-14 |
| B-11 | 地图附注 `field-notes.json` | 22 条：7 钥 + 15 条 A/B/C/D 待验证（A6/B5/C3/D1） | 22 条；glyph 计数 `钥=7, A=6, B=5, C=3, D=1`；15 条全部 `status=待验证`、`checkedThrough=0.21.1.0`、`gameVerified=false` | ✅ 实测通过 | FN-01/FN-02/FN-03/FN-04；`audit_details_out.txt` |
| B-12 | `database-version.json` 声明的全部计数 | 与观测一致 | 18 项计数逐项相等，无缺项/多项：`ghosts 30, ghostsVerified 26, ghostsPartial 4, maps 17, standardMaps 13, restrictedMaps 4, floors 50, cursedPossessionLocations 119, cursedLocationsWithCoordinates 119, cursedLocationsTextOnly 0, mapBaseImagesPresent 50, mapBaseImagesMissing 0, visualTemplatesPresent 0, mainFloorLayers 46, alternateLayoutFloorLayers 4, alternateLayoutLocations 14, cursedLocationsSchematic 119, cursedLocationsGameVerified 0` | ✅ 实测通过 | D-01；`report_json.json` |
| B-13 | 版本字段一致性 | 游戏版本 `0.21.0.1`、DB `1.1.0` | `ghosts/evidence/maps/cursed-possessions/database-version/atlas.targetGameVersion` 均为 `0.21.0.1`；`sources.databaseVersion` 与 `database-version.databaseVersion` 均为 `1.1.0`；`cursed_items.gameVersion` 为“通用种类目录（当前 7 类）”属种类目录文本 | ✅ 实测通过 | D-02、D-03；S-07 |
| B-14 | Atlas schema / 目标版本 | `GhostOverlay.Atlas/2` / `0.21.0.1` | schema=`GhostOverlay.Atlas/2`，targetGameVersion=`0.21.0.1`，compiledOn=`2026-12-18` | ✅ 实测通过 | A-02；`audit_json.py` |

### 2.2 字段、主键、外键、空值、重复与旧称

| 编号 | 核对项 | 实测结果 | 结果 | 证据 |
| --- | --- | --- | --- | --- |
| F-01 | `ghosts.json` 字段完整/长度/数值范围 | 30 只鬼魂的必填文本、`cardZh`、速度(>0 且 ≤20)、猎杀阈值(0..100)、熏香(0..3600)、`min≤standard≤max` 全部通过；9 个扩展字段（`summary/practicalTest/zeroEvidenceTest/similarGhostEn/speedDescription/caution/huntThresholds/incensePreventionSeconds/cardZh`）30/30 存在；`similarGhostEn` 全部指向现有 `nameEn` | ✅ 实测通过 | G-09、G-10、G-11；`audit_json.py` |
| F-02 | JSON null 盘点 | 仅 `ghosts.json` 有 24 个 null，全部是允许的可选数值：`huntSanityThreshold` 11、`standardSpeed` 6、`maxSpeed` 3、`minSpeed` 1、`baseSpeed` 1、`huntThresholds[0].percent` 1、`incensePreventionSeconds` 1；其余 8 个 JSON 0 个 null | ✅ 实测通过（合法空值） | N-01；`audit_details_out.txt` 空值路径清单 |
| F-03 | 鬼魂证据 → 7 种标准证据映射 | 顶层 `evidence/specialEvidence/additionalEvidence/nightmareForcedEvidence` 共 97 个证据名全部按 `nameZh` 精确解析；`cardZh` 96 个证据名全部解析（56 nameZh + 27 alias + 13 fallback，fallback 为“电磁场5级”，alias 如“点阵投影仪/鬼魂笔迹”）；30 只鬼魂的 `cardZh` 证据集合与顶层可能证据集合逐只相等 | ✅ 实测通过 | G-04、G-08、E-04；`audit_extra_out.txt` |
| F-04 | 30 只鬼魂可能证据集合 | 29 只 3 种；唯一 4 种为 `the_mimic`：标准 `通灵盒/紫外线/刺骨寒温` + `specialEvidence:[灵球]` + `additionalEvidence:[灵球]`（灵球不占 3 项标准名额）；强制证据：`moroi→box`、`obake→uv`、`deogen→box`、`goryo→dots`、`hantu→freezing` | ✅ 实测通过 | G-05/G-06/G-07；`report_json.json` extra rows |
| F-05 | Data 地图主键与下标 | 地图 id 均合法且唯一；显式保留 `nell_diner`（Atlas `nells_diner`）与 `sunny_meadows_restricted`（Atlas `sunny_meadows_mental_institution_restricted`）；Data 17 图按固定映射与 Atlas 17 key 一一对应，无按数组下标/英文名回退 | ✅ 实测通过 | M-01~M-05；`AtlasOverlayLoader.MapAtlasKeyToDataId` |
| F-06 | Data maps 与 Atlas 楼层镜像 | 50 个楼层逐个比对 `id/顺序/nameZh(=label)/image/baseImageId/sha256/width/height/pointCount/zones`：0 差异；`Data/maps.json` 主方案+备用方案全部 50 个楼层 `spawnPoints` 长度均为 0（Atlas spawns 为唯一绘制源）；`floorCount` 与实际展开一致；`atlasRestricted/parentKey/layoutId/layoutLabel/requiresLayoutChoice` 与 Atlas 一致 | ✅ 实测通过 | M-06~M-12；`audit_json.py` |
| F-07 | `cursed-possessions.json` 119 条主点位字段 | 119 id 唯一且合法；每条 `itemId/itemNameZh/En/mapId/floorId/roomZh/spotZh/tipZh/locationZh/areaZh/noteZh/baseImageId/coordinateStatus/verificationStatus/accuracy/zone/sources` 非空；`x,y,displayX,displayY` 有限且在 0..1；`displayX/Y` 全量存在；`accuracy=coordinateStatus=schematic`、`gameVerified=false`、`needsRecalibration=false`；每张图恰好 7 种主点位 | ✅ 实测通过 | P-01~P-05、P-08、P-09；`audit_json.py` |
| F-08 | Data 119 主点位 vs Atlas 主 spawns | 按 `(Data mapId, itemKey)` 匹配 119/119，无缺失/多余；逐字段一致：`floorId/x/y/displayX/displayY/pin/pixelX/pixelY/zone/roomZh/spotZh/tipZh/locationZh/noteZh/areaZh/itemNameZh/itemNameEn/baseImageId/verificationStatus`，0 处不一致；`locationZh` 全量符合 `楼层 · 房间｜详细位置` 公式 | ✅ 实测通过 | P-06；A-12；`audit_json.py` |
| F-09 | 主点位旧 ID 保留 | 119/119 的 `id` 均不是新生成式 `{mapId}_{floorId}_{itemId}`，而是旧式英文楼层名主键，例如 `6_tanglewood_drive_first_floor_haunted_mirror`、`..._basement_ouija_board`；与“沿用旧 ID”一致 | ✅ 实测通过（盘点） | P-07；`report_json.json/legacy_ids_sample` |
| F-10 | 坐标与像素换算范围 | 全 133 个 spawn：`x∈[0.0775, 0.88]`、`y∈[0.0775, 0.9166667]`、`displayX∈[0.0775, 0.88]`、`displayY∈[0.0775, 0.9166667]`；`pixelX=round-ish(x×1200)`、`pixelY=y×1200`，最大偏差 `≤0.00004 px`（`x=0.5775` 等四舍五入到 1e-7 精度导致）；`pixelX∈[93,1056]`、`pixelY∈[93,1100]`；`pin` 1..7 各 19 次 | ✅ 实测通过 | `audit_ranges.py`；A-12 |
| F-11 | atlas `spawns` 引用一致性 | 133 个 spawn 的 `floorId` 均存在于所属 map/layout 的 floors；`itemKey` 均在 7 种物品内；`pin` 与 legend 一致；`itemZh` 与 legend label 一致；`accuracy` 全为 `schematic`、`gameVerified` 全为 false（133/133）；`zone` 均在对应楼层 zones 标签中；`locationZh` 与 `floor/roomZh/detail` 公式一致；每布局 7 个不重复 itemKey | ✅ 实测通过 | A-08、A-12、A-13；`audit_json.py` |
| F-12 | Atlas `zones` 边界 | 所有楼层所有 zone 的 `boundsPx` 均为 4 整数且 `0 ≤ x1 < x2 ≤ 1200`、`0 ≤ y1 < y2 ≤ 1200`；0 异常；`atlas.json` 中地图 `restricted` 仅受限 4 图存在，普通图为缺省 false（C# bool 默认 false，无问题） | ✅ 实测通过 | A-13；`audit_json.py` |
| F-13 | `cursed_items.json` 与 legend | 7 种物品 id 集合完整；`pin` 1..7 唯一；`glyph` 均单字符（爪/板/镜/盒/牌/偶/阵）；颜色 `#AARRGGBB` 合法；与 `atlas.legend` 的 `pin/color(#RRGGBB→#FF 前缀后相等)/label==nameZh` 全部同步 | ✅ 实测通过 | I-01~I-05；`audit_json.py` |
| F-14 | `sources.json` 条目质量 | 122 条，id 唯一；必填字段均非空；URL 均 `http(s)` 且无空格；**4 对精确重复 URL**（见 DATA-F5）；**精确匹配未引用 27 条、归一化后未引用 28 条**（信息项）；**29 个被引用 URL 未登记（归一化后）**，见 DATA-F1 | ⚠️ 实测偏差：登记缺口 29 URL；其余通过 | S-01~S-08；`audit_urls.py`；DATA-F1/F5 |
| F-15 | 鬼魂旧称/泄漏检查 | `raiju`（nameZh=雷魂，cardZh.name=雷兽）与 `dayan`（nameZh=达魇，cardZh.name=达彦）存在新旧双名；两者 `aliases` 含新旧名；`cardZh` 其余字段无旧名；顶层长文字段仍含旧称（raiju：`quickIdentification`、`differencesFromSimilar`；dayan：`quickIdentification`、`noEvidenceTips`、`differencesFromSimilar`）。无旧地图主键泄漏到 Data key/Atlas key；`nell_diner` 仅出现在 `baseImageId`/图片路径，`nells_diner` 仅出现在 Atlas 资源路径/主键映射。规范允许旧称显示/检索，见 DATA-F3 | ⚠️ 实测偏差（口径/一致性，低） | `audit_extra.py` old/new 段；`Data/ghosts.json:1106-1107,1176,1790-1791,1866`；DATA-F3 |
| F-16 | `Atlas` 同层锚点/显示点重复与距离 | 同层 `(x,y)` 完全相同的点对只有 1 对：`point_hope_restricted/main/F1` 的 `tarot_cards` 与 `monkey_paw`（均 `0.7291667,0.7083333`），`display` 分别为 `(0.7291667,0.7083333)` 与 `(0.7941667,0.7733333)`（距离 0.09192 归一化）；全 133 点仅 2 个有 display 偏移（另一为 `6_tanglewood_drive/main/F1/voodoo_doll`，偏移 0.0251）；同层 display 中心距离 <0.03 的点对 0 对；262 宽视口下任意同层两 display 中心最小距离 22.8px，均 > 18px 圆号直径（无重叠） | ✅ 实测通过；锚点重复判定为正常设计（见 4.1） | A-16/A-17/A-18；`audit_extra_out.txt` 显示中心距离段 |

### 2.3 PNG、Atlas 资源与透明度（全部实测）

| 编号 | 核对项 | 实测结果 | 结果 | 证据 |
| --- | --- | --- | --- | --- |
| R-01 | PNG 文件集合 | `Assets/Atlas/base` 递归共 50 个 `.png`，无其他扩展名文件；Atlas 引用 50 个唯一路径；磁盘与 Atlas 集合完全相等（extra 0 / missing 0） | ✅ 实测通过 | `audit_images.py`；A-14 |
| R-02 | 逐张 SHA-256 | 50/50 实际 SHA-256 与 `atlas.json` 对应 floor 的 `sha256` 大小写不敏感匹配；0 不匹配 | ✅ 实测通过 | `audit_images.py`；A-11 |
| R-03 | PNG 格式/尺寸 | 50/50 通过 Pillow `verify()+load()`；签名与 IHDR 正确；全部为 PNG、`1200×1200`、8-bit、color type 6（RGBA）、非隔行、PIL mode `RGBA`；与 Atlas `width/height=1200` 一致；0 异常 | ✅ 实测通过 | `audit_images.py` IHDR 分布 `{(8,6,0,'RGBA'):50}` |
| R-04 | 透明度 | 全部 50 张均有 alpha 通道且 `alpha_min=0`；无全不透明图；全透明像素占比范围 `12.3458%`（`school_21/F2`）~`88.2981%`（`sunny_meadows_mental_institution/B1`）；全不透明像素占比 `2.1575%~10.0413%`；半透明像素（0<α<255）占比可观（最高 `81.9636%`，`sunny_meadows_mental_institution/F1`）；alpha 唯一值每张 229~256 种；`alpha>0` 外接框全部为 `[0,0,1199,1199]`。结论：确为带透明/半透明底的 RGBA 示意图，不是纯 RGB 或不透明图 | ✅ 实测通过（透明度正常，见 4.3） | `audit_details_out.txt` PNG alpha 段；`report_images.json` |
| R-05 | 文件体积 | 单张 `27,184 B`（`10_ridgeview_court/B1.png`）~`240,218 B`（`camp_woodwind/G.png`）；50 张合计 `5,300,167 B` | ℹ️ 实测盘点 | `audit_details_out.txt` |
| R-06 | 内容哈希唯一数 | 50 个文件仅 **45 个唯一 SHA-256**：5 对字节级完全相同（见 DATA-F2）：`point_hope/F2≡point_hope_restricted/F2`、`point_hope/F3≡point_hope_restricted/F3`、`prison/F1≡prison_restricted/F1`、`brownstone_high_school/F1≡brownstone_high_school_restricted/F1`、`sunny_meadows_mental_institution/F1≡sunny_meadows_mental_institution_restricted/F1` | ⚠️ 实测偏差（口径/文案，低） | `audit_images.py` hash dup groups；DATA-F2 |
| R-07 | 受限/普通对应图像差分 | `point_hope/F1` vs `point_hope_restricted/F1`：仅 1,924 像素不同，差分 bbox `[963,526,1006,569]`（44×44 位于上半部；人工对照为圆形→方框内圆+X 的符号差异），下半部相同；`point_hope F2/F3`、`prison F1`、`brownstone F1`、`sunny F1` 字节完全相同；`sunny L1`（普通 vs 受限）：684,070 像素不同，bbox `[25..1154]` 跨全图；`school_21/F1` vs `school_24/F1`：258,717 像素不同（全图 1,440,000 像素的 17.97%），其中上半部 209,903、下半部 48,814（6.78%，bbox `[45,600,1154,1179]`）；`school_21/F2` vs `school_24/F2`：483,567 像素不同 | ℹ️ 实测盘点（见 4.4） | `report_images.json/image_compare`；`audit_details_out.txt` school F1 段；人工查看临时对照图 |
| R-08 | `Assets/Atlas/README.md` 是否存在 | **不存在**（`Test-Path` False）；`Assets/Atlas` 下仅 `atlas.json`、`field-notes.json`、`base/`；`Assets/` 其余仅 `Atlas/`、`Casebook/paper.png`、`GhostOverlay.ico`；也不存在 `atlas-adjusted.json` | ⚠️ 文档漂移（DOC-F2） | 读取目录实测；`docs/DATA_SCHEMA.md:20`；`CHANGELOG.md:97` |
| R-09 | `Assets/Casebook/paper.png` 与 Casebook.xaml | `paper.png` 存在，2,600,334 B，`1254×1254` RGB（无 alpha），SHA-256 `1a968381f7bf6a37ea4a9e85864a29c5145b264eae7589c786b6efc2432fafaf`；`Integration/Casebook.xaml:6` 引用 `pack://application:,,,/GhostOverlay;component/Assets/Casebook/paper.png`；`GhostOverlay.csproj:49` 以 `<Resource Include="Assets\Casebook\paper.png" />` 编译嵌入；release DLL 内可逐字节找到该 PNG（`paper.png exact bytes in DLL: True`） | ✅ 实测通过（嵌入资源，不松散分发） | `audit_details_out.txt` embedded 段；`audit_images.py` paper 段 |

### 2.4 业务规则实测与静态复核

| 编号 | 核对项 | 实测/复核结果 | 结果 | 证据 |
| --- | --- | --- | --- | --- |
| E-01 | 三态证据筛选语义 | 代码：`Unknown` 不约束、`Confirmed` 要求鬼魂可能产生、`Excluded` 要求鬼魂不可能产生；可能证据 = `Evidence + SpecialEvidence + AdditionalEvidence + NightmareForcedEvidence` 映射到 7 个标准 id；手动排除鬼魂独立剔除。Python 独立复算 3^7=2,187 个标记组合：确认灵球不改变拟魂候选性（729 组合全真）；排除灵球必然剔除拟魂（729 组合全真）；每只鬼魂按自身可能证据确认后仍在候选、按其可能证据任一排除必被剔除（30/30）；无未解析证据名 | ✅ 实测通过 | `Services/EvidenceFilter.cs:36-127`；`Models/RoundStateModels.cs:4-9,55-65`；`audit_extra.py` 修正后证据段（combos 2187, anomalies 0） |
| E-02 | 7 种证据映射与 UI 标签 | `EvidenceFilter.ResolveEvidenceId` 支持 id/nameZh/nameEn/aliases/fallback 三级；97 个顶层名全部命中 nameZh；96 个 cardZh 名全部命中（含 13 次 fallback“电磁场5级”、27 次 alias）；`GhostQueryWindow.EvidenceLabelZh` 映射 7 个中文标签（电磁场5级/点阵投影仪/鬼魂笔迹/紫外线/刺骨寒温/通灵盒/灵球）；`GhostCardView.ResolveMark` 用同一解析器显示 ✓/○/✕；`RoundStateModels.CycleMark` 顺序 Unknown→Confirmed→Excluded→Unknown | ✅ 实测通过 | `Services/EvidenceFilter.cs:129-171`；`GhostQueryWindow.xaml.cs:616-662`；`GhostCardView.xaml.cs:58-128,420-436`；`F-03` |
| E-03 | 拟魂（Mimic）提示逻辑 | `BuildMimicHint` 在 orb 未处理时返回空；orb=Confirmed 且拟魂候选→“灵球已确认：拟魂的灵球属于额外证据，拟魂仍保留在候选中。”；orb=Confirmed 且非候选→“灵球已确认：拟魂不在当前候选中。”；orb=Excluded→“灵球已排除：拟魂会表现出额外灵球，当前已不在候选中。”。全 2,187 组合提示与候选集合自洽（0 例外）；典型场景：仅 orb 确认→13 只候选（含拟魂）；仅 orb 排除→17 只（不含拟魂）；orb+box 确认→6 只（含拟魂）；orb+emf5 确认→3 只（不含拟魂）；orb 确认+emf5 排除→10 只（含拟魂）；orb 排除+emf5 确认→10 只（不含拟魂）。**搜索词生效时提示用搜索后候选集合**，见 DATA-F4 | ✅ 证据逻辑通过；搜索交互见 DATA-F4 | `Services/EvidenceFilter.cs:174-210`；`GhostQueryWindow.xaml.cs:251-301`；`audit_extra_out.txt` |
| E-04 | `field-notes.json` 图层匹配规则 | 代码 `FieldNotes.For(floor)`：`floor.ImageStatus=="available"` 且 `floor.Image.Replace('\\','/') == "Assets/Atlas/"+note.image`（忽略大小写）且 `note.sha256 == floor.Sha256`（忽略大小写）；22/22 条笔记均按 `image` 唯一命中 Atlas 楼层，`mapKey/floorId/sha256` 与该楼层及磁盘 PNG 实际 SHA-256 一致；`x/y∈[0,1]`；字段完整；15 条 A-D 全部 `status=待验证`、`checkedThrough=0.21.1.0`；7 条钥无 `status` 字段；`gameVerified=false` 22/22；`sources` 均非空 | ✅ 实测通过 | `Views/FieldNotes.cs:11-22`；FN-01~FN-05；`audit_json.py` |
| E-05 | 笔记类别与图例标签 | 22 条 glyph：钥 7、A 6、B 5、C 3、D 1；`MapPanelView.RenderLegend` 对 `钥` 显示“【钥】…”，其余显示“【A·待验证】…/【B·待验证】…/…”，位于当前方案当前楼层图例最前；笔记不计入“points.Count 件”诅咒物品数；`待验证` 颜色为默认墨色（`FieldNotes.Draw` 仅 钥/险/藏 有专门色，当前数据无 险/藏）；`pending` 时图例提前返回，只显示“先选择入口方案…”提示，不显示笔记/点位（见 E-08） | ✅ 实测通过（代码静态复核 + 数据统计） | `Views/MapPanelView.xaml.cs:477-506`；`Views/FieldNotes.cs:44-46`；FN-02；`audit_details_out.txt` |
| E-06 | 笔记绘制避让/边界 | 独立复刻 `FieldNotes.Draw` 算法（24 步）× `ComputeContentRect`：默认 `MapPanelView` 设计尺寸 390×362 推导出 `PlanView` 视口约 `262×308`（左列 262、右图例 104；行余高，`MapPanelView.xaml:5,177-182,214-222`），在 `262×308`、`360×360`、`420×360`、zoom=1 下 **22/22 条全部可绘制、0 跳过**；`262×308` 时仅 `camp_woodwind/G/B:白帐篷外` 向东偏移 22.0px 并画引线，其余 21 条在目标点；全部在视口内；`360/420` 时 22/22 无需偏移。zoom=1.5/2/4 居中且不平移时，部分边缘笔记落在视口外（被裁剪，属缩放/平移的正常现象；`FieldNotes.Draw` 只要求位于图片内容矩形内，不保证在当前视口内）。所有笔记矩形均在 `imageRect` 内（`rect.Contains(q±9)` 通过）；与圆号中心保持 ≥21px、笔记之间 ≥22px | ✅ 实测通过（模拟） | `Views/FloorPlanView.cs:389-391,445-511,526-535`；`Views/FieldNotes.cs:24-54`；`audit_extra_out.txt` 避让段 |
| E-07 | 42 Edgefield 地下室钥匙与召唤阵“门锁”提示 | 42 号三层：F1 2 点、F2 4 点、B1 1 点；`field-notes.json` 42 号 2 条钥：F1 车钥匙（入户过道，仅标搜索区）+ F2 地下室钥匙（“书桌左侧黑保险箱上，找传家宝箱顶。拿到后去地下室开锁门找召唤阵。”）；F2 `music_box` 在“办公室/堆满杂物的书桌上”，坐标 `(0.7333333,0.4858333)`；召唤阵（B1）`spotZh="锁门内地面，先解决门锁"`、`tipZh="地下室 · 地下室锁门房｜锁门内地面，先解决门锁"`；`门锁` 字样在 `Data/cursed-possessions.json` 出现 4 次、`atlas.json` 2 次（detail/locationZh），`field-notes.json`/`maps.json` 为 0；F2 钥匙笔记点 `(0.6541667,0.3958333)` 到 F2 各圆号距离（262 视口）：music_box 31.4px、voodoo_doll 33.4px、haunted_mirror 140.8px、monkey_paw 168.0px，无重叠；视觉查看 42 F2 底图确认“办公室”房间位置与钥匙/音乐盒所在区 | ✅ 实测通过 | `audit_extra_out.txt` 42 段；`audit_ranges.py`；`field-notes.json:20-35,71-85`；`peek_42_F2.png` |
| E-08 | 四把车钥匙仅标入户搜索区 | 4 条 `车钥匙` 笔记，分别 `6_tanglewood_drive/F1`、`42_edgefield_road/F1`、`10_ridgeview_court/F1`、`13_willow_street/F1`；均 `glyph=钥`、文本含“仅标搜索区”；无其他“车钥匙”笔记；坐标：Tanglewood `(0.385,0.7125)`、42 号 `(0.4958333,0.6916667)`、Ridgeview `(0.475,0.6583333)`、Willow `(0.4791667,0.85)`；来源均 Wattle Key/Car | ✅ 实测通过 | FN-11；`audit_details_out.txt` KEY 清单；`field-notes.json:7-68` |
| E-09 | 枫林木屋钥匙位置与放大图 | `maple_lodge_campsite/G` 唯一钥笔记：`title=木屋钥匙`，`detail="看右下木屋放大图。钥匙在屋外门垫下，低头找。"`，坐标 `(0.6833333,0.7466667)`；来源 dotesports；视觉查看 `base/maple_lodge_campsite/G.png` 右下确实为“木屋一层 室内放大 →”虚线框（木屋起居区/木屋厨房），与“按室内放大图标识、实际屋外门垫”的说明一致 | ✅ 实测通过 | FN-12；`audit_details_out.txt`；`peek_maple_G.png` |
| E-10 | 希望角灯塔四楼钥匙与受限版无钥匙 | 普通 `point_hope/F4` 唯一钥笔记：`灯室柜钥匙`，`detail="按绿条、蓝条、纯橙顺序进球，再查球桌回球口。"`，坐标 `(0.4116667,0.4891667)`；`point_hope_restricted` 的 22 条笔记中 **0 条**（也无任何钥）；受限版 Atlas 三显示层 F1/F2/F3 共 7 点（3+1+3），无 F4 图层/无灯室柜钥匙点位；正常版 F4 1 点（`ouija_board` 位于游戏室，非钥匙；钥匙仅为 field-note） | ✅ 实测通过 | FN-13；A-09；`audit_extra_out.txt` point_hope 段；`field-notes.json:104-118` |
| E-11 | 学校受限版未选入口无标记 | `brownstone_high_school_restricted`：`requiresLayoutChoice=true`、`layoutId=lobby`、2 个备用布局 `left/right`；`MapPanelView.RenderAll` 在 `RequiresLayoutChoice && !IsLayoutChosen` 时 `pending=true`，`PlanView.SetScene(..., showPins: !pending=false, "请选择入口方案")`，`PendingLayoutOverlay.Visibility=Visible` 覆盖地图区；`RenderLegend` 在 pending 时仅添加“先选择入口方案…”提示即返回，不创建任何图例行；`FloorPlanView.OnRender` 只有 `_showPins` 为真才调用 `FieldNotes.Draw` 和绘制 pins。另：受限学校 5 个图层（lobby F1、school_21 F1/F2、school_24 F1/F2）均无 field-notes | ✅ 静态复核通过 | `Views/MapPanelView.xaml.cs:166-183,245-265,477-482`；`Views/FloorPlanView.cs:389-397,463-497`；A-09；FN-06；`audit_json.py` restricted notes 输出 |
| E-12 | 学校受限版左/右入口标记与坐标 | 选方案后：lobby F1=7 点；`left` = F1 6 点（`school_21/F1.png`）+ F2 1 点（`school_21/F2.png`，召唤阵）；`right` = F1 6 点（`school_24/F1.png`）+ F2 1 点（`school_24/F2.png`，召唤阵）；每套 7 个唯一物品；**left/right F1 六点按 itemKey 的 x/y、pin、detail 完全相同**：haunted_mirror (0.88,0.85)、music_box (0.7566667,0.8041667)、ouija_board (0.3833333,0.85)、tarot_cards (0.6358333,0.8041667)、voodoo_doll (0.5,0.8041667)、monkey_paw (0.2416667,0.8041667)；F2 召唤阵左右不同：left `(0.835,0.5525)` 教室21门外，right `(0.1725,0.5525)` 教室24门外（roomZh 分别为“左侧楼梯上方/右侧楼梯上方”）；lobby 与 left/right 共享 `(item,x,y)` 数为 0（正门不套用侧梯标记）；每套布局 7 件不混入其他方案 | ✅ 实测通过 | `audit_extra_out.txt` school 段；`audit_ranges.py`；A-08/A-09 |
| E-13 | 源码约束/两个方案的显示 | `MapPanelView` 在选方案后 `floors/layoutLabel` 取当前方案，图例只汇总当前方案所有楼层 spawns 并按 pin 排序；`FloorDisplayName` 对普通高中 F1 加“正门 · ”，受限版取 `NameZh` 中点号前段；`SwitchToPointFloor` 按 `point.FloorId` 在所属方案 floors 查找，跨层切换重置 zoom/pan；与文档交付说明一致 | ✅ 静态复核通过 | `Views/MapPanelView.xaml.cs:312-332,419-454,464-506,746-769` |

### 2.5 `docs/` 与真实数据/源码的核对

| 编号 | 文档/声明 | 文档要求或陈述 | 实测/复核结果 | 结论 |
| --- | --- | --- | --- | --- |
| D-01 | `docs/DATA_SCHEMA.md:10-16,18` 运行目录/数据计数 | 30 鬼魂、7 证据、17 图、119 主点位、122 来源、版本 1.1.0、50 张 1200×1200 PNG、Atlas 50 图层/119+14 | 全部与实测一致；`Atlas/README.md` 不存在（DOC-F2）；`sources.json` 登记缺口见 DATA-F1 | 大部分通过，1 处文件树漂移 |
| D-02 | `docs/DATA_SCHEMA.md:31` 主键保留 | 餐厅 `nell_diner`（Atlas `nells_diner`）、受限精神病院 `sunny_meadows_restricted`（Atlas `sunny_meadows_mental_institution_restricted`） | 实测一致（M-03；`audit_extra.py` key 统计：atlas 无 `nell_diner`/`sunny_meadows_restricted` 主键，只有对应 Atlas key） | ✅ 通过 |
| D-03 | `docs/DATA_SCHEMA.md:33-36` 坐标/卡片/三态证据/4 只部分核实 | 所有 Atlas 坐标 schematic/gameVerified=false；可能证据并集规则；拟魂额外灵球；4 只部分核实 | 与源码和实测一致（F-02/F-03/F-04；E-01；A-12/A-18；B-02） | ✅ 通过 |
| D-04 | `docs/DATA_SCHEMA.md:41` 数据库校验 | 30 鬼魂、17 地图、褐石受限 3 套、50 图层、119+14、50/50 底图、0 错误/0 警告 | 计数与 50/50 哈希实测一致；按加载器规则静态复算未发现应触发 issue/warning 的条件；**未实际运行 `--preview`**，0 错误/0 警告为静态复算结论而非程序观测 | ✅ 计数通过；运行态未测（限制） |
| D-05 | `docs/地图核对.md:7-32` 26 行核对表 | 表格应列出当前地图笔记（钥/躲/藏/险） | 26 行 = 7 钥 + 13 躲 + 2 藏 + 4 险；与当前 22 条（7 钥 + 15 A–D）仅 7 条钥行逐字匹配；15 条 A–D 无一入表；其余 19 行（13 躲+2 藏+4 险）无当前数据对应，去重后为 18 条旧独有行（第 25-26 行完全重复，4 险实际为 3 条唯一行） | ❌ 文档漂移（DOC-F1，High） |
| D-06 | `docs/先读我.md:18` 首条实测发现 | 42 号召唤阵仅有门锁提示，现二楼办公室有钥匙；四把车钥匙仅标入户搜索区；枫林木屋按室内放大图、实际屋外门垫；灯塔四楼需解谜、受限无该钥匙 | 全部实测一致（E-07~E-10）；42 号 F2 `music_box` 在办公室；召唤阵 spot/tip 保留“先解决门锁”；7 钥匙笔记文本/位置匹配 | ✅ 通过 |
| D-07 | `docs/先读我.md:21` 学校受限版说明 | 左右入口一楼六个圆号坐标相同、两图下半部都是长椅放大图；不能据此判断左右弄反；四个“险”指两处楼梯重复出现；正门不套用侧梯标记 | 六点坐标相同：实测通过；下半部均为“楼梯对面长椅·局部放大”副图：视觉/像素对照通过（但并非像素相同，下半部 48,814 像素不同，见 R-07/4.4）；左右 F2 召唤阵不同：通过；正门与侧梯无共享点：通过；**四个“险”：当前 `field-notes.json` 无任何 险/躲/藏，旧 4 险仅存在于 `docs/地图核对.md`（2 条重复）与旧 `changes.diff`** | 大部分通过；“四个险”为旧数据集陈述（归入 DOC-F1） |
| D-08 | `docs/先读我.md:23,27` | 0.21.1.0 修复的 42 号窗帘/音箱/客厅桌/洗手池/地下室柜门未列为躲点；验收先核对 42 号二楼钥匙与音乐盒、柳树街画室与猴爪 | 当前 22 条无“躲”类，0 条以这些物件为躲点（陈述不冲突但已无对照数据）；**当前 `13_willow_street` 笔记为“车钥匙”+“A 客厅猫箱”，无“画室”**；“画室画布”仅在 `docs/地图核对.md:14`/旧 diff 中；42 号二楼钥匙与音乐盒共存（E-07） | ⚠️ “柳树街画室”是旧 26 条残留（DOC-F1） |
| D-09 | `docs/先读我.md:30-31` | 独立检查 50 底图/19 套布局/133+26 计数/地图附注按相对路径和哈希匹配、编译嵌入 | 50/50、19/19、133 点位均实测通过；**26 stale**（应为 22 条）；按相对路径+底图哈希匹配、csproj 嵌入并在 DLL 存在，实测通过（E-04；ZIP 段） | ⚠️ 133/50/19/嵌入通过；26 漂移（DOC-F1） |
| D-10 | `docs/ATLAS_INTEGRATION.md:3,27,30,38-43,54-55` | 19 套×7、119+14、50 主 PNG 唯一、全部 schematic/gameVerified=false、高中受限 lobby/left/right 各 7 件、`V1.2.0_ACCEPTANCE_REPORT.md` 链接 | 计数/结构/坐标实测全部通过；`../V1.2.0_ACCEPTANCE_REPORT.md` 在工作区不存在；“唯一底图 PNG 50”按路径为 50、按内容 SHA 仅 45（DATA-F2/DOC-F3）；文档版本仅到 V1.2.0（DOC-F2） | 计数通过；链接/唯一性措辞/版本漂移 |
| D-11 | `docs/DATA_SCHEMA.md:20`、`CHANGELOG.md:97` | Atlas 目录有 `README.md 接入说明`；CHANGELOG 称已更新 `Assets/Atlas/README.md` | 文件不存在，`Assets/Atlas` 仅 `atlas.json/field-notes.json/base/` | ❌ 文档漂移（DOC-F2） |
| D-12 | `docs/DATA_SCHEMA.md` 未列入 `field-notes.json` / `DATA_SCHEMA.md:1` V1.1.1 | 文档应覆盖 1.2.3 新增的 22 条 field-notes 数据源、嵌入方式、待验证语义 | 字段/嵌入/标签/哈希匹配均在源码与数据中成立（E-04~E-06；ZIP 段），但 DATA_SCHEMA 全文 41 行无 `field-notes` 相关内容，仍称 V1.1.1/1.1.0 且未讲 22 条/15 待验证/0.21.1.0 | ⚠️ 文档滞后（DOC-F2） |

### 2.6 Release ZIP 一致性（只读实测）

| 编号 | 核对项 | 实测结果 | 结果 | 证据 |
| --- | --- | --- | --- | --- |
| Z-01 | ZIP 基本信息 | `release/GhostOverlay-v1.2.3-win-x64.zip`：75,893,428 B；SHA-256 `b7e949ca12d8d3c5bc60f06587f0d303e201eb1cfda8abf01904af23d5903c68`；328 条目 = 326 文件 + 2 目录；顶层 `GhostOverlay/`；`zipfile.testzip()` 返回 None（CRC 无坏条目） | ✅ 实测通过 | `audit_images.py` ZIP 段；`report_images.json` |
| Z-02 | ZIP 文件分类/禁止项 | 326 文件 = root 251（runtime DLL/exe 等）+ `zh-Hans` 17 + `Data` 7 + `Assets/Atlas/base` 50 + `Assets/other` 1（即 `Assets/Atlas/atlas.json`）；无 `docs/tests/samples/Backups/.md/.diff/.csv/.pdb/.bat/portable-settings/atlas-adjusted/field-notes.json`；无非预期多出 Data/Assets 文件 | ✅ 实测通过 | `report_images.json/zip`；`audit_images_out.txt` |
| Z-03 | ZIP Data/Assets 与工作区逐文件比对 | 工作区 60 个运行数据/资源（7 Data + atlas.json + 50 base PNG + paper.png + ico）：58 个以松散文件在 ZIP 中，**58/58 SHA-256 与工作区一致**（0 mismatch）；另 2 个（`paper.png`、`GhostOverlay.ico`）不松散分发但均以逐字节原文件嵌入 `GhostOverlay.dll`（实测 exact bytes True） | ✅ 实测通过 | `audit_images.py`；`audit_details_out.txt` embedded 段 |
| Z-04 | ZIP `GhostOverlay.dll` 内嵌 field-notes | `GhostOverlay.dll` 3,801,088 B，SHA-256 `1712f3996e4d6b6685d53a6c4930fd79166f4d1b21a6ad5409e74e32d203063f`；含 `GhostOverlay.FieldNotes.json`；**工作区 `Assets/Atlas/field-notes.json` 13,779 字节完整逐字节出现在 DLL 中（偏移 3,351,540）**；19 个唯一 title（22 条笔记，4 条“车钥匙”同名）与每条 detail 的 UTF-8 字节均命中；`checkedThrough`、`待验证` 命中；旧 26 条特征词 `画室画布/楼梯下方/入口岗亭/野餐桌/经理室货架/接待处/浴缸` 全部未命中 | ✅ 实测通过（嵌入的是当前 22 条，不是旧 26 条） | `audit_images.py` embedded_check；`audit_details_out.txt` |
| Z-05 | DLL 版本 | `FileVersion=1.2.3.0`、`ProductVersion=1.2.3`、`FileDescription/ProductName=GhostOverlay`；DLL 内含 `1.2.3` UTF-8/UTF-16 | ✅ 实测通过 | `GetVersionInfo` 输出；`audit_details_out.txt` |

---

## 3. 发现列表

### 3.1 数据质量问题（DATA）

#### DATA-F1（Low）29 个被引用的来源 URL 未登记在 `Data/sources.json`

- **证据**：`audit_urls.py` 只读统计：工作区实体（maps/locations/atlas/field-notes/ghosts）共引用 128 个唯一 URL；与 `sources.json` 122 条 URL 精确匹配 90 个；精确孤儿 38 个；把 `http/https`、`www.`、末尾 `/` 归一化后仍为 **29 个未登记**：
  - 5 个 Phasmopedia 地图页：`/maps/6-tanglewood-drive/`、`/maps/42-edgefield-road/`、`/maps/13-willow-street/`、`/maps/grafton-farmhouse/`、`/maps/bleasdale-farmhouse/`（同一批其他 8 个地图页已登记为 `phasmopedia_map_*`；地图/点位各引用 9 次）；
  - 12 个 `https://kgznmsl.icu/img/*.webp|png` 底图/来源图片 URL（每图引用 9 次；`sources.json` 只登记 `https://kgznmsl.icu/maps.html`）；
  - 2 个 `https://phasmophobia.wattle.wiki/wiki/Key`、`.../Car`（各被 4 条车钥匙笔记引用）；
  - 4 个攻略/视频 URL：`destructoid...how-to-unlock-the-basement-door-at-42-edgefield-road...`、`youtube.com/watch?v=aS-PHOv8lzs&t=41s`、`dotesports...maple-lodge-campsite-key...`、`dotesports...point-hope-key`；
  - 6 个抖音视频 URL（`douyin.com/video/7712710943264289714` 等）——15 条 A–D 待验证笔记的全部来源均在此列（`Assets/Atlas/field-notes.json:120-418`）。
  - 另有 9 个 URL 仅差归一化形式（8 个 Phasmopedia 末尾斜杠/`www.` 与 `official_hotfix_0_21_0_1` 的 `www.`）才匹配，说明登记表查询未做 URL 归一化。
- **影响**：`Data/sources.json` 不是被引用 URL 的完整登记表；15 条 A–D 笔记的抖音来源、5 张普通图地图页、12 个底图图片 URL 均无法从来源库追溯；对“122 条来源记录”的完整性/可追溯性审计构成缺口（不影响运行期筛选与绘制）。
- **修复建议**：把上述 29 个 URL 补入 `sources.json`（笔记来源可增加 `field_note_*` 记录），或明确 `field-notes.sources` 为自包含来源；在脚本/CI 中增加“所有实体 `sources[]` 归一化后 ⊆ sources.json URL 集合”检查，并统一 URL 归一化规则。
- **置信度**：高（脚本逐条枚举 URL）。

#### DATA-F2（Low）50 张底图只有 45 个不同内容哈希；5 对受限/普通图层字节级复用

- **证据**：`audit_images.py` 对 50 张 PNG 计算 SHA-256，`report_images.json/hash_dup_groups` 共 5 组重复（每组 2 文件、内容逐字节相同）：
  1. `base/point_hope/F2.png` ≡ `base/point_hope_restricted/F2.png`
  2. `base/point_hope/F3.png` ≡ `base/point_hope_restricted/F3.png`
  3. `base/prison/F1.png` ≡ `base/prison_restricted/F1.png`
  4. `base/brownstone_high_school/F1.png` ≡ `base/brownstone_high_school_restricted/F1.png`
  5. `base/sunny_meadows_mental_institution/F1.png` ≡ `base/sunny_meadows_mental_institution_restricted/F1.png`
  - 另有 `point_hope/F1` vs `point_hope_restricted/F1` 仅 44×44 符号区不同；`sunny.../L1` 两张不同；两个受限图的 `F1` 与普通版相同（除 point_hope F1 外）。
  - 代码/文案对照：`Services/GameDataRepository.cs:342` 的检查消息写“4 张受限版与普通版独立”；`docs/ATLAS_INTEGRATION.md:27` 写“唯一底图 PNG 50”。`docs/先读我.md:23` 已说明“监狱和精神病院受限版按相同底图复用”，但未列出灯塔 F2/F3 与高中受限 lobby F1 的复用。
- **影响**：Atlas 校验里的“UniqueImageCount=50”统计的是路径/图层数，不是内容唯一数（内容唯一 45）；对“50 张唯一底图”“4 张受限版独立”的说法会误导维护/验收（不是运行缺陷：每层 `sha256` 均与各自实际文件匹配，渲染/缓存按路径工作正常）。
- **修复建议**：文档/检查文案区分“50 图层/路径”与“45 个唯一内容哈希”，列出 5 对有意复用；若产品要求受限版为独立图，则重导这 5 张并同步 `atlas.json` 与 `Data/maps.json` 哈希。
- **置信度**：高（SHA-256 字节相等）。

#### DATA-F3（Low）鬼魂新旧名双轨：`raiju`/`dayan` 的 `nameZh` 与 `cardZh.name` 不一致，旧称仍在长详情/开发预览出现

- **证据**：
  - `Data/ghosts.json:1106-1107`：`id=raiju`、`nameZh=雷魂`；`:1176`：`cardZh.name=雷兽`；`aliases=["雷兽","雷魂"]`。
  - `Data/ghosts.json:1790-1791`：`id=dayan`、`nameZh=达魇`；`:1866`：`cardZh.name=达彦`；`aliases=["达彦（音译）","达扬（音译）","达彦","达魇"]`。
  - 30 只鬼魂仅此 2 只 `nameZh != cardZh.name`；其余 28 只一致。
  - 顶层长文字段仍用旧称：`raiju` 的 `quickIdentification`、`differencesFromSimilar` 含“雷魂”；`dayan` 的 `quickIdentification`、`noEvidenceTips`、`differencesFromSimilar` 含“达魇”；`cardZh` 其余字段均无旧称。
  - 渲染路径：`Views/GhostCardView.xaml.cs:44` 标题优先 `cardZh.name`；`:244` 长详情“与相似鬼魂的区别”直接输出 `ghost.DifferencesFromSimilar`；`:218-219` 零证据/少证据用 `ghost.NoEvidenceTips`；`:359-369` 相似鬼名称解析用 `match.CardZh?.Name`（显示新名）；而 `PreviewWindow.xaml.cs:156` 相似鬼名称直接用 `similar.NameZh`（显示旧名）。
  - 规范一致性：`tests/.../Program.cs:278,280` 明确断言保留 `NameZh=雷魂/达魇`；`docs/DATA_SCHEMA.md:34` 称新旧称呼均保留为检索别名；`REQUIREMENTS.md:57`/`CHANGELOG.md:118` 允许“中文旧称/别名（如雷魂、达魇）可显示/检索”。检索 `GhostQueryWindow.xaml.cs:692-696` 同时匹配 `DisplayNameZh/NameZh/Aliases`，新旧名均可搜到。
- **影响**：属于规范允许的“旧称保留”设计，不是数据错误；但同一资料卡/相似鬼提示存在新名标题 + 旧称正文混用（`--preview` 相似鬼与主卡不一致），可能造成术语混淆与测试/截图口径不一。
- **修复建议**：保留 `aliases` 旧称为检索别名；统一展示层使用 `DisplayNameZh`（含 `PreviewWindow` 相似鬼改为 card 名或 `DisplayNameZh`）；把 `quickIdentification/noEvidenceTips/differencesFromSimilar` 中旧称改为新名（或明确标注“旧称”）；加一条数据一致性检查。
- **置信度**：高（源码/数据逐行核对）。

#### DATA-F4（Low / 行为边界）拟魂提示使用搜索后的候选集合，搜索词生效时提示口径可能误导

- **证据**：`GhostQueryWindow.xaml.cs:251-269` 先按证据筛选再按搜索词过滤 `_candidateIds`；`:299-301` 把 `_candidateIds` 传给 `EvidenceFilter.BuildMimicHint`；`Services/EvidenceFilter.cs:181-207` 仅依据传入 `candidateIds` 判断“拟魂是否在候选中”。复现：仅 orb=Confirmed 且搜索词使候选仅剩 `['yurei']` 时（`audit_extra.py` 搜索交互演示），提示为“灵球已确认：拟魂不在当前候选中。”——虽然证据层面拟魂仍应保留（全组合测试中 orb Confirmed 不改拟魂候选性），只是被搜索词过滤。
- **影响**：不造成筛选结果错误（文本与实际显示候选一致），但用户可能误解为“证据已排除拟魂”；仅在有搜索词且拟魂不在搜索匹配集时触发。
- **修复建议**：提示改为使用不受搜索词影响的证据候选集合，或在文本中注明“（可能受搜索词影响）”；补充“orb 确认 + 搜索词”测试用例。
- **置信度**：高（代码路径 + 独立模拟）。

#### DATA-F5（Info）来源表的重复 URL 与未引用条目（非缺陷）

- **证据**：`audit_urls.py`：
  - 4 对 *完全相同 URL* 但不同 id/title：`https://phasmophobia.wattle.wiki/wiki/Brownstone_High_School`（`map_brownstone_high_school` 与 `..._restricted`）、`.../Sunny_Meadows_Mental_Institution`、`.../Prison`、`.../Point_Hope`——普通/受限各一条记录，共享同一 Wiki 页；属可理解的业务拆分。
  - 归一化后 28/122 条来源未被任何实体的 `sources[]` 引用（如 `official_0_18_0_0`、`wattle_ghost`、`map_*` 等）；精确匹配为 27 条。未引用不等于无效，多为背景/通用资料。
- **影响**：无功能影响；来源覆盖率统计口径需注意（`sources.json` 有 122 条 ≠ 被引用 122 个 URL）。
- **修复建议**：如保留普通/受限两条记录，在 title/usage 标注共享页面；增加 `used_by`/引用计数或在文档说明未引用背景来源。
- **置信度**：高。

### 3.2 文档漂移（DOC）

#### DOC-F1（High）地图笔记核对文档仍是旧 26 条（钥/躲/藏/险），当前数据是 22 条（钥 + A–D 待验证）

- **证据**：
  - 当前数据：`Assets/Atlas/field-notes.json` 共 22 条（419 行），`glyph` 计数 `钥=7, A=6, B=5, C=3, D=1`；15 条 A–D 全部 `status=待验证`、`checkedThrough=0.21.1.0`，来源全部为抖音视频（`douyin.com` 6 个视频 URL）；无任何 `躲/藏/险`。
  - `docs/地图核对.md:7-32` 共 **26 行数据**（`audit_json.py` DOC-01/02）：`钥=7, 躲=13, 藏=2, 险=4`；第 25-26 行“褐石高中/一楼·总览/险/楼梯下方…”**完全重复**（DOC-03）；第 14 行“柳树街13号/一楼/躲/画室画布…”。
  - 逐行匹配（mapKey+title+detail 精确）：26 行中仅 **7 行**（全部是 7 条钥）与当前 22 条匹配；**15 条 A–D 待验证笔记无一入表**；26 行中 19 行（13 躲+2 藏+4 险，去重后 18 条）无当前数据对应；A–D 中 `客厅猫箱`、`白帐篷内/外/门帘`、`二楼医务室`、`甲/乙监区牢房`、`右侧食堂/教室/厕所`、`客厅钢琴区/工作间·裁缝区/客厅钢琴/庭院后门` 等均未记录。
  - `docs/先读我.md:30` 写“预览脚本在 Node 模拟页面元素逐页计数 **133+26**”，其中 133 与 Atlas 点位一致，**26 为旧笔记套的计数**，当前应为 22。
  - `docs/先读我.md:27` 验收要求“先核对 42 号二楼钥匙与音乐盒、**柳树街画室**与猴爪”，当前 `13_willow_street` 笔记为 `车钥匙` + `A 客厅猫箱`，并无“画室”；“画室画布”只在 `docs/地图核对.md:14` 与旧 `docs/changes.diff` 中存在。
  - `docs/先读我.md:21` 所称“四个‘险’指两处楼梯在总览和分图重复出现”，当前数据 0 条“险”；`docs/先读我.md:23` 称“0.21.1.0 修复的…均未列为躲点”，当前数据也无“躲”类。
  - 旁证：旧 `docs/changes.diff` 是 26 条（7 钥/13 躲/2 藏/4 险）；当前测试 `tests/.../Program.cs:294-296` 断言 22/7 钥/15 A–D；ZIP 内 DLL 嵌入的是当前 22 条（Z-04）。
- **影响**：验收/回归人员若按 `docs/地图核对.md` 或 `docs/先读我.md:27,30` 核对，会查找已经不存在的“躲/藏/险/画室”标记，并完全漏验 15 条实际渲染的 A–D 待验证笔记；文档/运行数据形成两套事实源（High，文档正确性/验收导向；运行数据本身正确）。
- **修复建议**：以 `field-notes.json` 为唯一事实源重新生成 `docs/地图核对.md`（含 glyph、mapKey、image、floorId、x/y、sha256、status、checkedThrough、来源 URL）并归档旧 26 条；更新 `docs/先读我.md:27,30`（133+22、删除“柳树街画室”旧验收项）；在 CI 中断言文档计数=JSON 计数=22/7钥/15待验证。
- **置信度**：高（逐行脚本匹配 + 数据/测试/DLL 三方交叉）。

#### DOC-F2（Medium）`DATA_SCHEMA.md`/`ATLAS_INTEGRATION.md` 的运行目录、版本与链接漂移

- **证据**：
  - `docs/DATA_SCHEMA.md:20` 在运行时目录树列出 `Assets/Atlas/README.md 接入说明`；实测 `Test-Path Assets\Atlas\README.md = False`，该目录仅 `atlas.json`、`field-notes.json`、`base/`；`CHANGELOG.md:97` 也声称“更新 `Assets/Atlas/README.md`”，与事实不符。
  - `docs/DATA_SCHEMA.md` 标题 `:1` 为“V1.1.1 数据规范（数据库版本 1.1.0，V1.1.1 未改动数据/Atlas）”，运行时目录树 `:7-22` 无 `Assets/Atlas/field-notes.json`，全文无 1.2.3 新增的 22 条 field-notes、`status=待验证`、`checkedThrough=0.21.1.0`、嵌入 LogicalName `GhostOverlay.FieldNotes.json`、按相对路径+sha256 匹配等说明；而源码/数据已实际使用这些（E-04~E-06；Z-04）。
  - `docs/ATLAS_INTEGRATION.md:1,3` 仅更新到 V1.2.0，链接的 `../V1.2.0_ACCEPTANCE_REPORT.md` 在工作区根目录不存在（README.md:9 也链接同一缺失文件）；`docs/DATA_SCHEMA.md:3` 引用的 `Backups/legacy-*`、`samples/` 也不存在。
  - `docs/DATA_SCHEMA.md:41` 的“正式数据 0 错误/0 警告”无 1.2.3 重跑记录（本次只做静态复算；见第 6 节限制）。
- **影响**：新维护者按文档找不到 field-notes 数据源/嵌入方式/待验证语义，也无法按 `DATA_SCHEMA.md` 找到并不存在的 Atlas README；历史版本/失效链接降低交接可信度。
- **修复建议**：更新 `DATA_SCHEMA.md` 到 1.2.3 数据口径（加入 field-notes 小节、22 条/7 钥+15 待验证、`checkedThrough`、嵌入资源名、哈希匹配、重建要求）；删除或补建 `Assets/Atlas/README.md` 并修正 CHANGELOG；修复/移除失效报告链接或补交报告；更新版本号说明。
- **置信度**：高。

#### DOC-F3（Low）"50 唯一底图"/"4 张受限版与普通版独立"及学校“下半部都是长椅放大图”的措辞需要精确化

- **证据**：
  - `docs/ATLAS_INTEGRATION.md:27` “唯一底图 PNG 50”；`Services/GameDataRepository.cs:342` 检查消息“4 张受限版与普通版独立”；实际 50 个路径但仅 45 个唯一内容 SHA-256，5 对字节级相同（DATA-F2）。
  - `docs/先读我.md:21` “两张图下半部都是长椅放大图”：实测 `school_21/F1.png` 与 `school_24/F1.png` 下半部并非像素相同（下半部 48,814/720,000 像素不同，占 6.78%，bbox `[45,600,1154,1179]`）；两图下半部确实都包含“楼梯对面长椅 · 局部放大”副图（人工查看临时对照图 `cmp_school_f1_halves.png` 确认；整图其他区域为左梯/右梯走廊不同布局）。`docs/ATLAS_INTEGRATION.md:27` 的“50 张底图”/`docs/DATA_SCHEMA.md:19` 的“50 张 1200×1200”本身正确。
- **影响**：语义陈述“下半部都是长椅放大图”成立，但容易被理解成两图下半部相同/可复用；结合“唯一底图/受限版独立”措辞，验收时可能误判为资源冗余或认为左右图应完全一致。
- **修复建议**：改为“50 个图层/路径、45 个唯一内容（5 对受限版复用普通版底图，逐对列明）”；学校说明改为“两张图下半部都是同一主题（楼梯对面长椅）的局部放大，但布局/像素不同；一楼六个点位坐标相同、二楼召唤阵左右不同”。
- **置信度**：高（像素差分 + SHA-256）。

---

## 4. 原暂停会话疑点与判定

### 4.1 `point_hope_restricted` F1 的 `tarot_cards` 与 `monkey_paw` 锚点完全相同——判定：**正常密集避让/同桌设计，不是复制错误**

- 实测数据：两者在 `atlas.json`（`point_hope_restricted` main F1）与 `Data/cursed-possessions.json` 中均为 `x=0.7291667, y=0.7083333`；`display`：塔罗牌 `(0.7291667,0.7083333)`（未偏移，圆号在锚点），猴爪 `(0.7941667,0.7733333)`（偏移 0.0919239 归一化，需引线）。
- 语义自洽：`detail` 分别为“两张深绿色沙发之间的小边桌，与猴爪同桌”和“两张深绿色沙发之间的小边桌，与塔罗牌同桌”；`zone` 均为“共用边桌”；`pin` 分别为 5、7；`roomZh` 均为“客厅”。
- 全量核对：19 套布局 133 个点中，同层锚点完全相同的点对**仅此 1 对**；有 `display` 偏移的点**仅 2 个**（另一个为 `6_tanglewood_drive/F1/voodoo_doll`）；塔罗牌与猴爪的 display 中心距离：1200 逻辑像素约 110.3px、测试视口 360 宽约 33.1px、默认约 262 宽约 24.1px，均大于圆号直径 18px，且与同层其他圆号不重叠（全图无 <18px 对）。
- 测试旁证：`tests/GhostOverlay.SmokeTests/V2Tests.cs:386-403` 专门断言“灯塔受限一楼塔罗牌与猴爪同桌同坐标”“猴爪偏移并画引线”“塔罗牌无偏移在真实落点”。
- 结论：**正常设计**；若未来要求两者不同锚点，需要同时调整 PNG 底图上的共用边桌说明与 Data/Atlas 两处坐标，但不属于当前缺陷。

### 4.2 `Assets/Atlas/README.md` 是否存在

- **不存在**（实测）；`Assets/Atlas` 只有 `atlas.json`、`field-notes.json`、`base/`（50 PNG）。与 `docs/DATA_SCHEMA.md:20`、`CHANGELOG.md:97` 冲突，归入 DOC-F2。

### 4.3 PNG 尺寸与透明度

- 全部 50 张：PNG 合法、`1200×1200`、8-bit RGBA、非隔行、Pillow verify/load 成功；alpha 最小值均为 0（均含全透明区域）；全透明占比 `12.35%–88.30%`、全不透明占比 `2.16%–10.04%`、半透明占比最高 `81.96%`（其余为半透明平滑/网格底纹）；alpha 唯一值 229~256 种；`alpha>0` 外接框均为全画布。结论：不存在尺寸/格式故障，也不是“应当不透明却没有 alpha”的异常；底色为半透明纸纹/网格，UI 绘制在纸面背景上时显示正常（未做 GUI 视觉验收，见限制）。

### 4.4 学校左右入口两张图下半部是否相同 / 坐标关系

- 图像：`school_21/F1.png`（left 一楼）与 `school_24/F1.png`（right 一楼）**不相同**：全图 258,717 像素不同（17.97%）；上半部 209,903 像素不同；下半部 48,814 像素不同（6.78%，bbox `[45,600,1154,1179]`）；两张下半部都包含“楼梯对面长椅 · 局部放大”插图（人工对照图确认），但长椅旁楼梯门/走廊等细节不同。`school_21/F2.png` vs `school_24/F2.png` 483,567 像素不同（也是不同的左右翼二楼图）。
- 坐标：left/right 的 **F1 六个圆号坐标、pin、detail 完全一致**（见 E-12 列表）；left/right 的 **F2 召唤阵不同**：left `(0.835,0.5525)`（“左侧楼梯上方……教室21门外地面”），right `(0.1725,0.5525)`（“右侧楼梯上方……教室24门外地面”）。因此“一楼六点相同”不能用于判断左右是否弄反；区分左右必须依靠上层楼梯图与二楼召唤阵坐标/房间（数据支持：F2 x 相差 0.6625、房间/教室号不同，两幅 F1/F2 图像像素不同）。
- 学校受限 5 个图层（lobby F1、left F1/F2、right F1/F2）均无 field-notes；22 条笔记仅位于普通 `brownstone_high_school` 的 L1/F2 三张图。

### 4.5 其他“非缺陷”判定

- 鬼魂旧称可见：规范允许（DATA-F3），不按数据错误处理。
- 4 对来源重复 URL、28 条来源未被引用：信息项（DATA-F5）。
- 42 号 F2 的 `music_box` 与地下室钥匙笔记距离（262 视口 31.4px）>21px 避让阈值；模拟无偏移，无遮挡。
- 笔记中 A–D 的 15 条均为社区视频来源、`status=待验证`、`checkedThrough=0.21.1.0`；UI 图例显示 `A·待验证` 等，地图仅画单字符 `A/B/C/D` 方标（与代码/文本一致），不应当作已确认躲点。

---

## 5. 逐条实测覆盖表（摘要）

- `audit_json.py`：90 项检查中 5 项“FAIL”均为审计脚本口径/预期发现（G-12 新旧名差异=DATA-F3；E-01/E-03 为脚本初版对“其他证据组合也要保留拟魂”的错误断言，`audit_extra.py` 修正后 2,187 组合 0 异常；S-05=DATA-F1；DOC-03=DOC-F1 重复行）。其余结构/外键/范围/计数项全部通过。
- `audit_images.py`：50 PNG 的 IHDR/尺寸/哈希/透明度全部读取成功；floor_issues=0；extra/missing=0；ZIP 58/58 匹配、0 禁止项、嵌入字节匹配。
- `audit_extra.py`：修正后证据组合 2,187/2,187 自洽；学校/灯塔/42号/枫林/旧称/避让/距离实测输出见 `audit_extra_out.txt`。
- `audit_urls.py`：29 个归一化孤儿 URL 逐条列出；幽灵来源 0 孤儿。
- `audit_final_details.py` / `audit_ranges.py`：空值、核对表 26 vs 22 逐行匹配、坐标范围、PNG 统计、嵌入 `paper.png`/`ico`/field-notes 字节检查全部完成。

---

## 6. 未覆盖与限制

1. **未实际启动 GUI / `--preview` / 测试工程**：受只读约束不构建、不运行 `publish.bat`、不改写 `bin/obj`；因此未直接观测 `GhostOverlay.exe --preview` 的日志与 UI 视觉。第 2.2 的加载器规则为 Python 静态等价复算；`docs/DATA_SCHEMA.md:41` 的“0 错误 / 0 警告”仅按规则复算未见触发条件，不是程序运行输出。
2. **绘制模拟视口为推导值**：`262×308` 由 `MapPanelView.xaml` 的 390×362 设计尺寸、边距、右列 104、行高推导；未在真实 WPF 布局/DPI 缩放下测量 `PlanView.ActualWidth/Height`。已同时验证 `360×360`、`420×360`，结论一致（22/22 可绘制）。zoom>1 时未做逐组合平移遍历，仅说明居中放大时边缘笔记可被视口裁剪（属缩放平移可见性，不是数据缺失）。
3. **PNG 视觉语义**：仅对 `school_21/F1 vs school_24/F1`、`point_hope/F1 vs restricted/F1`、`maple G`、`42 F2` 做了临时截图人工查看；其余 50 张的视觉内容未逐张人工判读，仅验证格式/像素统计/哈希与 Atlas 元数据一致性。
4. **release 包**：未运行 ZIP 内 `GhostOverlay.exe`；仅做只读解包、哈希/CRC/字节嵌入与 DLL 版本查询，未验证运行时行为/外部依赖是否完整启动。
5. **文档历史链接**：`README.md:7-15` 等多个历史报告链接未逐一打开验证（非本子任务数据范围）；仅确认本任务涉及的 `Assets/Atlas/README.md`、`../V1.2.0_ACCEPTANCE_REPORT.md` 等缺失。
6. **临时脚本**：位于 `%TEMP%\go_data_audit\`，不随仓库交付；复现需保留该目录或在同环境重跑同样逻辑；本报告已给出关键算法与所有实测数字。

---

## 7. 结论

- **运行数据结论**：`Data/`、`atlas.json`、50 张 PNG、`field-notes.json` 与 release 包在当前提交上**自洽且可加载**：30 鬼魂/7 证据/17 地图（13+4）/50 图层（46+4）/19 套布局每套 7 唯一物品/119+14=133 点位/122 条来源记录/22 条笔记（7 钥+A6/B5/C3/D1）/50 张 1200×1200 RGBA PNG；`database-version.json` 18 项计数全部与实测相等；50/50 哈希匹配；release ZIP 的 58 个松散运行文件与工作区逐字节一致、2 个资源（paper.png/ico）与当前 22 条 field-notes 字节存在于 DLL 中，旧 26 条文本不存在。
- **未发现阻断性数据缺陷**：三态证据筛选（全 2,187 组合）、拟魂额外灵球与提示、42 号门锁/钥匙、四把车钥匙、枫林木屋、灯塔受限无钥匙、学校受限无标记/7 件/左右坐标关系均实测/静态复核通过；`point_hope_restricted` 同桌同锚点确认为正常密集避让设计。
- **需要跟进的不是数据错误，而是口径与文档**：优先修复 DOC-F1（旧 26 条核对表/先读我 vs 当前 22 条 A–D 数据）；同步处理 DOC-F2、DOC-F3 与 DATA-F1（29 个未登记来源 URL）、DATA-F2（45 个唯一内容 vs 50 路径）、DATA-F3（新旧名混用）、DATA-F4（搜索时拟魂提示边界）。
- **审计结论等级（仅数据与资源）**：通过（有低/中风险文档与口径问题）；建议在文档/口径修复后再做一次 GUI 实机验收。
