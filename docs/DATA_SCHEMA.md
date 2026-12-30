# GhostOverlay V1.1.1 数据规范（数据库版本 1.1.0，V1.1.1 未改动数据/Atlas）

运行时只读 `Data/` 与 `Assets/Atlas/`；不包含视觉/OCR/日志/键鼠推断配置与模板。历史文件位于 `Backups/legacy-*`，不参与编译/发布。

## 一、运行时目录

```text
程序根目录/
├─ Data/
│  ├─ ghosts.json                30 只鬼魂（含 9 个扩展字段与 cardZh 中文速查卡）
│  ├─ maps.json                  17 张地图元数据 + Atlas 主方案楼层镜像（按 id 合并 v1.1.0）
│  ├─ cursed-possessions.json    119 条主点位（按 id 合并 v1.1.0）
│  ├─ cursed_items.json          7 种诅咒物品（编号/颜色与 Atlas legend 同步）
│  ├─ evidence.json              7 种标准证据
│  ├─ sources.json               122 条来源记录
│  └─ database-version.json      版本 1.1.0、实际计数与范围说明
├─ Assets/
│  ├─ Atlas/atlas.json           17 图 / 50 图层 / 119 主点位 / 14 备用点位 / legend / sha256
│  ├─ Atlas/base/**/*.png        50 张 1200×1200 中文分区示意图底图（与 atlas.json 同步）
│  ├─ Atlas/README.md            接入说明
│  └─ GhostOverlay.ico           程序/托盘图标
├─ portable-settings.json        （可选）仅当用户勾选“记住设置”并保存时由程序写在 EXE 旁
```

`samples/`、`Backups/`、`tests/`、`docs/` 不进入 Release/ZIP。

## 二、关键规则

- 路径均为相对程序根目录；`PathSafety` 拒绝绝对路径/`..` 越界。
- 地图 ID 仅小写字母/数字/下划线；楼层 ID 允许大写（`F1`、`F2`、`B1`、`G`、`A`、`L1` 等），仅用于内部匹配，不显示在界面。
- Data 主键保留：餐厅 `nell_diner`（Atlas key `nells_diner`）、受限精神病院 `sunny_meadows_restricted`（Atlas key `sunny_meadows_mental_institution_restricted`）。
- Atlas 运行时默认读取 `atlas.json`；若存在 `atlas-adjusted.json`，先核对地图 key 集合、每层底图路径与 SHA-256、图例/图钉映射、实际 PNG 哈希，全部通过才采用修订，否则忽略修订并回退主资源包，记录警告。
- 所有 Atlas 坐标均为 `accuracy=schematic`、`gameVerified=false` 的按区定位示意图坐标，不是实机实测；不显示/推断本局随机生成物品。
- 鬼魂资料卡（`cardZh`）：`name`、`evidence`、`forcedEvidence`、`additionalEvidence`、`hunt`、`speed`、`incense`、`trait`、`test`、`note`。原数据库字段全部保留（雷兽/雷魂、达彦/达魇等新旧称呼均保留为检索别名）。
- 三态证据筛选（`Services/EvidenceFilter.cs`）：每项证据记录 `Unknown / Confirmed / Excluded`。`Confirmed` 要求鬼魂可能产生该证据；`Excluded` 要求鬼魂不可能产生该证据；`Unknown` 不产生约束。鬼魂可能证据集合 = `Evidence + SpecialEvidence + AdditionalEvidence + NightmareForcedEvidence` 规范化映射到 7 种证据 ID；拟魂额外灵球计入其可能证据，因此确认灵球保留拟魂、排除灵球排除拟魂；拟魂提示由实际候选集合生成，确保与候选一致。
- 4 只鬼魂（女妖、阿斯旺、界灵、加鲁）原数据标记“部分核实”；速度描述与旧数值字段差异并列保留，未编造数据。
- 便携配置（`portable-settings.json`）：默认不写盘；仅勾选“记住设置”并保存时写入 EXE 旁，内容为快捷键、面板模式、界面大小/联动/独立微调值；不写注册表、AppData、系统目录。写入失败仅警告并回退内存生效。取消勾选并保存会尽力删除旧便携配置。

## 三、数据库校验

`GhostOverlay.exe --preview` 显示 30 鬼魂、17 地图、褐石受限 3 套方案、50 图层、119 主点位 + 14 备用点位、来源与校验清单。正式数据 **0 错误 / 0 警告**，50/50 底图存在且哈希匹配。
