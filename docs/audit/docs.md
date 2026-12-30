# GhostOverlay V1.2.3 文档与交付一致性审计

## 终稿复核（2026-12-31 续审）

- **复核范围**：在原会话 `audit/docs.md`（18 条发现，DOC-F1…DOC-S4）基础上做只读终稿复核：不改写全文、不修改任何业务文档/源码/数据/配置/发布物、不运行 `publish.bat`；唯一写入为本文件。续审归属共享任务 `task-5`、Timeline leaf `docs`（本次分配 tree `tree-bf680f3a5df3b49b`；原稿元数据中的 tree `tree-728b99a0de18fad0` 为原会话 ID，保留作历史记录）。
- **复核方法**：在 `E:\GhostOverlay` 用只读命令逐项重取当前事实：`git status/log/ls-files/check-ignore/apply --check`；`ConvertFrom-Json` 解析 `field-notes.json`/`atlas.json`/`Data/*.json`；`Get-FileHash` + `ZipArchive.OpenRead` 重算三枚 ZIP 的哈希/大小/条目并做 DLL 字符串扫描；逐行读取 `README.md`/`CHANGELOG.md`/`REQUIREMENTS.md`/`docs/*.md`/`publish.bat`/`GhostOverlay.csproj` 与关键源码/测试行号；`Test-Path` 逐条核对链接、`Backups/`、`samples/`、许可文件；只读比对同期 `audit/verification.md` 与 `audit/correctness.md`。
- **复核结果**：18 条发现全部仍成立；核心数字复核一致——`field-notes.json` 22 条/419 行（7`钥` + A6/B5/C3/D1；15 条 `status=待验证`、`checkedThrough=0.21.1.0`、`gameVerified=false`，覆盖 11 个 mapKey）、`docs/地图核对.md` 26 行（7钥/13躲/2藏/4险）、`docs/changes.diff` 719 行且第 436 行损坏、`git apply --check` exit 128、README/CHANGELOG 仍为 V1.2.2、1.2.3 无仓库内测试/未实机记录、缺失链接/`Backups`/`samples`/许可文件均无变化。
- **复核修正的旧稿事实/行号（保留原发现编号，不新增发现）**：
  1. DOC-F5：15 条 `checkedThrough` 行号原稿漏 `:334`，已补全为 `:134,154,174,194,214,234,254,274,294,314,334,354,374,394,414`（共 15 处）。
  2. DOC-S1：旧稿称 field-notes 其余来源含 Reddit/steamcommunity，实测 27 条来源为 抖音 15、wattle.wiki 8、dotesports 2、YouTube 1、destructoid 1，**无 Reddit/steamcommunity**，已更正；另 `Casebook.xaml`/`paper.png` 是编译/嵌入 `GhostOverlay.dll` 的资源，不是 ZIP 松散文件（ZIP 内 50 张 PNG 全部是 Atlas 底图），已更正。
  3. DOC-P3/§7.2：RC1 旧稿写“326 条目”，实测三枚 ZIP 均为 **326 文件条目 + 2 目录条目 = 328 总条目**，已注明口径。
  4. DOC-P3/DOC-P5：`Test-Path Release` 在 Windows 大小写不敏感下命中 `release/` 本身，但不存在 `Release\GhostOverlay\` 或 `Release-1.2.3\`；已改为精确表述。
  5. DOC-F1：`fields-notes.json:135-137` 文件名笔误改为 `field-notes.json`；DOC-F3 将 `FieldNotes.cs` 旧 diff 位置细化为 `:549-592`（43 行新增，内容行 `:550-592`）。
  6. DOC-P1/P2/P4：`git status` 新增 `?? audit/`（本轮审计产物）；`audit/logs/` 已有 verify 写入的构建/测试日志，`audit/` 下现有 `verification.md`、`correctness.md`、`docs.md`；已同步相关表述，不改变原结论。
  7. DOC-S4：`git grep` 只搜跟踪文件，实测跟踪文件中仅 `GhostOverlay.csproj:48` 命中；`docs/先读我.md:31` 与 `docs/changes.diff` 为未跟踪文件另行命中；已更正措辞。
- **复核后结论**：文档/交付一致性缺陷仍是原 **18 条**（High 8 条：DOC-F1、F2、F3、V1、V2、P1、P2、P3；Medium 6 条：F4、F5、V3、V4、P4、P5；Low 2 条：S1、S2；Info 2 条：S3、S4）。同期 verify 实测把 DOC-P1 的“1.2.3 是否通过测试”从“无法判断”推进为：**干净 HEAD 快照 Debug/Release 均 20/20 通过、0 警告 0 错误；当前工作区因 `archive/` 污染 4 条规定命令全部 exit 1、0 个用例执行；release ZIP 的数据/底图/嵌入资源/exe/运行时依赖与 HEAD 一致，但 `GhostOverlay.dll` 与干净重建不等价（同大小、50,884 字节差异）**（见 §9）。因此最终口径不是“1.2.3 没有可用测试”，而是：**仓库仍无 1.2.3 测试/未实机记录，交接单“尚未在 Windows 执行”已滞后，当前工作区按交接单步骤无法构建/发布，README/CHANGELOG 仍停留在 V1.2.2，且发布包二进制来源未被证成**；修复优先级见 §10。

- 审计角色：docs（文档与交付一致性子代理），共享任务 `task-5`，Timeline leaf `docs`（tree `tree-728b99a0de18fad0`）。
- 审计日期：2026-12-31（Asia/Shanghai）。
- 审计对象：`E:\GhostOverlay` 工作区当前内容（Git `HEAD = e1b4b64`，唯一提交“Add GhostOverlay V1.2.3 source and tests”），以及其中未跟踪的 `archive/`、`release/` 与三份 `docs/` 新文档。
- 审计边界：**只读**。本代理未修改任何源码/文档/数据，未运行 `publish.bat`、未构建、未运行测试、未解压覆盖 `release/`；ZIP 仅以 `ZipArchive.OpenRead` 只读打开，DLL 仅在内存中扫描字符串。唯一写入文件为本报告 `audit/docs.md`。构建与测试实测由 verify 子代理负责，本报告只判断“文档声明是否有当前证据”。
- 核心结论：**源码、csproj、publish.bat、release ZIP 已经是 V1.2.3；README、CHANGELOG、REQUIREMENTS、DEVELOPMENT、DATA_SCHEMA、ATLAS_INTEGRATION 仍停留在 V1.2.2 / V1.1.1 / V1.1.0；唯一描述 1.2.3 的三份 untracked 文档（`docs/先读我.md`、`docs/地图核对.md`、`docs/changes.diff`）描述的又是一套已被替换的 26 条笔记候选增量，而不是当前提交与 release ZIP 中的 22 条 A–D 待验证笔记。** 交付叙事在“版本、数据、补丁、验证、产物路径/哈希”五个层面同时错位。

## 0. 最高价值问题（给 lead 的摘要）

1. **地图笔记文档与运行数据不是同一套**：实际 `Assets/Atlas/field-notes.json` 为 22 条（7 条`钥` + 15 条 `A–D` 待验证，来源为抖音视频，`checkedThrough=0.21.1.0`）；`docs/changes.diff`、`docs/先读我.md`、`docs/地图核对.md` 写的是 26 条（7`钥`/13`躲`/2`藏`/4`险`）。`release/` 的 1.2.3 ZIP 内 DLL 实测包含 22 条那套的文字（`白帐篷内`、`客厅猫箱`、`待验证`、`0.21.1.0`），不含旧 26 条套的 `画室画布`、`楼梯下方`。文档会把验收导向错误的数据集（DOC-F1）。
2. **`docs/changes.diff` 既损坏又过期**：第 436 行把 `--- a/DiagnosticsWindow.xaml.cs` 粘在 `+]` 后面，`git apply --check docs/changes.diff` 以 exit 128 失败；且其中 `FieldNotes.cs` 是 43 行旧实现、测试断言是 26/7/4险，与当前 55 行 `FieldNotes.cs`、22/7/15 断言不一致（DOC-F2、DOC-F3）。
3. **README 与 CHANGELOG 把 1.2.2 报告当作当前交付依据**：README 标题、版本、ZIP 名/大小/SHA-256、20/20、62 项资源基线全是 V1.2.2；其所述 ZIP 的 SHA-256 实测与 `archive/GhostOverlay-v1.2.2/` 里的旧 ZIP 完全一致。当前 `release/GhostOverlay-v1.2.3-win-x64.zip`（75,893,428 字节，SHA-256 `B7E949CA…3C68`）在 README/CHANGELOG 中没有任何记录（DOC-V1、DOC-V2、DOC-P3）。
4. **1.2.3 没有可核验的测试/验收记录**：旧 20/20 是 1.2.2 的结果且自述使用内部前台模拟钩子；`docs/先读我.md:30` 自述“新增测试尚未在 Windows 执行”“未做浏览器视觉验收”，但 `release/` 中的 1.2.3 ZIP 已于 2026-12-26 产出。15 条来自抖音、`status=待验证` 的隐藏点提示不在任何“未实机/未复核”清单里（DOC-P1）。
5. **交付物不在版本控制里**：`docs/changes.diff`、`docs/先读我.md`、`docs/地图核对.md`、`archive/` 均 untracked；`release/` 被 `.gitignore:4` 的 `Release/` 在 Windows 大小写不敏感匹配下静默忽略，唯一 1.2.3 ZIP 不会被 clone/CI 拿到，也没有校验清单或 tag（DOC-P2）。
6. **publish.bat 不能复现当前产物位置**：README 说 `Release\GhostOverlay` + `GhostOverlay-v1.2.2-win-x64.zip`；脚本实际拒绝覆盖并输出 `Release-1.2.3\GhostOverlay` 与仓库根 ZIP；实际交付只有 `release\GhostOverlay-v1.2.3-win-x64.zip`；另有 `archive/old-RC1/…RC1.zip` 同样 326 文件但哈希不同，无文档区分（DOC-P3）。
7. **多处文档链接/回退路径指向不存在的文件**（7 个 README 链接、若干 CHANGELOG/DEVELOPMENT/ATLAS/DATA_SCHEMA/TEST_RESULTS 引用，旧报告也不在归档 ZIP 内），回退备份 `Backups\…` 整个目录不存在（DOC-P5）。
8. **许可/第三方声明缺失**：仓库与运行 ZIP 均无 LICENSE/NOTICE/THIRD_PARTY_NOTICES；运行包含 50 张游戏派生底图、122 条来源的地图/鬼魂资料及抖音来源笔记。对外分发前需确认再分发与署名（DOC-S1，Low，非功能缺陷）。

## 1. 发现索引

| ID | 严重级别 | 分类 | 标题 |
| --- | --- | --- | --- |
| DOC-F1 | High | 事实错误 | 地图笔记/核对表写 26 条`钥/躲/藏/险`，当前数据与 release 为 22 条`钥/A–D 待验证` |
| DOC-F2 | High | 事实错误 | `docs/changes.diff` 文件头损坏，`git apply --check` 失败，不可应用 |
| DOC-F3 | High | 事实错误 | `docs/changes.diff` 的代码/测试 hunk 已落后于当前 1.2.3 源码与断言 |
| DOC-F4 | Medium | 事实错误 | `DEVELOPMENT.md` 称 publish.bat 会清空旧 Release/ZIP（实际拒绝并退出）；`DATA_SCHEMA.md` 列出的 `Assets/Atlas/README.md` 不存在 |
| DOC-F5 | Medium | 事实错误 | 目标游戏版本双基线未说明：数据库 `0.21.0.1` vs 笔记 `checkedThrough=0.21.1.0`；`database-version.json` 的“最新官方版本”仍写 0.21.0.1 |
| DOC-V1 | High | 版本过期 | README 标题/交付摘要仍为 V1.2.2；所述 ZIP 哈希实测是归档的 v1.2.2；无 1.2.3 增量与 63 项资源基线 |
| DOC-V2 | High | 版本过期 | CHANGELOG 最新只到 V1.2.2，完全没有 V1.2.3 条目，也未记录 field-notes/切层/托盘/发布变更 |
| DOC-V3 | Medium | 版本过期 | REQUIREMENTS 仍为 V1.1.1，暗色仪器风要求与现行纸面 Casebook 主题冲突，交付物/未实机清单要求落空 |
| DOC-V4 | Medium | 版本过期 | DEVELOPMENT/DATA_SCHEMA/ATLAS_INTEGRATION 停留在 1.1.x/1.2.0，未覆盖 1.2.3 的 FieldNotes 与 `field-notes.json` |
| DOC-P1 | High | 流程/可追溯性缺口 | 1.2.3 无可核验测试/验收记录与未实机清单；旧 1.2.2 的 20/20 被当作当前验证依据 |
| DOC-P2 | High | 流程/可追溯性缺口 | 三份 1.2.3 文档与 archive 未跟踪，release/ 被忽略；唯一 ZIP 不在 Git，无 tag/校验清单 |
| DOC-P3 | High | 流程/可追溯性缺口 | 交付路径/哈希三套叙事；1.2.3 ZIP 无正式记录；publish.bat 不能复现 `release/`；RC1 与 final 同版本双哈希无说明 |
| DOC-P4 | Medium | 流程/可追溯性缺口 | `先读我` 声称的两包 CRC、共用工程比对、Node 预览计数 133+26 无脚本/日志可复现，且 26 与 22 不符 |
| DOC-P5 | Medium | 流程/可追溯性缺口 | 批量失效链接、缺失历史报告、缺失回退备份 Backups/、缺失预览图目录 |
| DOC-S1 | Low | 纯建议 | 仓库与运行 ZIP 缺 LICENSE / 第三方声明 / 数据来源署名 |
| DOC-S2 | Low | 纯建议 | 离线/不联网隐私声明经静态抽查有支持，但仅存在于仓库 README，未随 ZIP 分发 |
| DOC-S3 | Info | 纯建议 | ZIP 条目使用反斜杠分隔符（Windows PowerShell Compress-Archive），跨平台解压工具兼容性有限 |
| DOC-S4 | Info | 纯建议 | 新文档不可发现：README/CHANGELOG 未索引 `docs/先读我.md`、`docs/地图核对.md`；建议加版本/链接/校验清单 CI |

---

## 2. 事实错误

### DOC-F1 [High] 地图笔记/核对表写 26 条`钥/躲/藏/险`，当前数据与 release 为 22 条`钥/A–D 待验证`

**证据（当前真实状态）**

- `Assets/Atlas/field-notes.json:1-419`（共 419 行；JSON 解析 22 个对象，`"mapKey"` 出现 22 次，`"glyph"` 出现 22 次）：
  - 7 条 `钥`：`:2-118`（车钥匙×4、42 号地下室钥匙、枫林木屋钥匙、灯塔灯室柜钥匙）。
  - 15 条 `A–D`：`:120-418`，其中 `A=6、B=5、C=3、D=1`；每条带 `"status": "待验证"`、`"episode"`、`"timestamp"`、`"checkedThrough": "0.21.1.0"`、抖音视频 `sources`。例：`:120-138`（grafton 客厅钢琴区 `glyph:"A"`，`:131` 待验证，`:134` checkedThrough）、`:300-318`（brownstone 右侧食堂，`:306` “评论有已修反馈，优先排查”）、`:380-398`（bleasdale 客厅钢琴）。
  - 文件内**不存在** `"glyph": "躲"`、`"藏"`、`"险"`。
- 当前测试断言与数据一致：`tests/GhostOverlay.SmokeTests/Program.cs:292-296` 断言 22 条、7 条`钥`、15 条 `A/B/C/D`（“待验证区域”）。当前源码没有“4 条险”的断言。
- 当前 UI 也按 22 条 A–D 渲染：`Views/FieldNotes.cs:24-54`（`Draw` 含 `used` 列表、24 步环形避让与引线，`:44-46` 的颜色分支仍保留`钥/险/藏`但数据中只用`钥`与默认色）；`Views/MapPanelView.xaml.cs:498-501` 图例标签为 `钥` 或 `$"{glyph}·待验证"`，`:248-252` 的提示文案已改为“正门能进就选正门…”，不再是旧 diff 的“正门开放 → 正门门厅（lobby）…”。
- `release/GhostOverlay-v1.2.3-win-x64.zip` 内 `GhostOverlay/GhostOverlay.dll` 只读内存扫描（UTF-8）：包含 `白帐篷内`、`客厅猫箱`、`二楼医务室`、`庭院后门`、`待验证`、`checkedThrough`、`0.21.1.0`；**不包含** `画室画布`、`楼梯下方`。说明 release 是按 22 条这版源码构建，而非文档的 26 条旧候选版。

**证据（过期文档）**

- `docs/先读我.md:21`：“四个‘险’指两处楼梯在总览和分图重复出现”；`:30`：“预览脚本…逐页计数 133+26”；`:31` 仍称地图附注源为 `Assets/Atlas/field-notes.json` 并要求同步核对表，但未描述 A–D/待验证。
- `docs/地图核对.md:7-32`：26 行数据（解析计数 26）。例：`:14`“画室画布 · 躲”、`:21/:28`“藏”、`:25-26/:30-31`“险”、`:17` 枫林木屋钥匙；**没有一行是 A–D 待验证隐藏点**。
- `docs/changes.diff:4-436` 新增的 `field-notes.json` 为 26 条（7`钥`、13`躲`、2`藏`、4`险`）；`:581-583` 仅按 `钥/险/藏` 着色；`:699-701` 断言 26 条、7`钥`、4`险`。

**影响**

- 验收/审计若按 `docs/地图核对.md` 或 `docs/先读我.md` 核对，会检查 26 个旧的钥匙/躲藏/风险点，而运行程序实际画的是 22 个点（7 钥匙 + 15 条待验证的社区视频躲藏点）；**实际发布的 15 条待验证笔记完全没有进入核对表、README 或未实机清单**。
- 按 `changes.diff` 合并/评审会把数据集回退成 26 条旧版，与当前测试断言（22/7/15）和 release ZIP 不一致；改动者会误以为 `画室画布`、`楼梯下方` 等仍在产品中。
- `地图核对.md` 声称“链接用于追溯攻略，坐标来自本项目底图”，但实际 A–D 点的依据是抖音视频（`field-notes.json:135-137` 等），表中无对应来源，追溯链断裂。
- 误导风险具体可见：A 类点中已有“作者反馈雾影仍能击杀”（`:166`）、“评论有已修反馈，优先排查”（`:306`）等不确定性描述，却不在任何对外风险说明里。

**修复建议**

1. 以当前已提交的 `Assets/Atlas/field-notes.json` 为唯一事实源，重新生成 `docs/先读我.md`、`docs/地图核对.md` 与 `docs/changes.diff` 的数据段；明确说明旧 26 条（`躲/藏/险`）是否已废弃并归档。
2. 在 README 的“核心行为/验证边界”和 DATA_SCHEMA 中新增“地图附注（field notes）”小节：22 条 = 7 钥匙区域 + 15 条 A–D 待验证隐藏点；来源（抖音视频集数/时间点）、`status=待验证`、`checkedThrough=0.21.1.0`、`gameVerified=false`；UI 以“A·待验证”展示且不进 7 件诅咒物品计数。
3. 地图核对表改为由 JSON/脚本生成（含 glyph、mapKey、image、floorId、x/y、sha256、来源链接、核验状态），避免手工表格再次漂移。
4. 若保留旧 26 条数据，则需回滚当前 `field-notes.json`、`FieldNotes.cs`、`MapPanelView` 标签、`Program.cs` 断言与 release ZIP，并重新跑测试；二选一，不能文档 26、代码/ZIP 22 并存。

**置信度**：高（JSON 计数、测试断言、源码标签、release DLL 字符串四处相互印证；未解析 PE 版本资源，仅内存字符串扫描，版本字段由 verify 复核）。

---

### DOC-F2 [High] `docs/changes.diff` 文件头损坏，`git apply --check` 失败，不可应用

**证据**

- `docs/changes.diff:436` 实为 `+]--- a/DiagnosticsWindow.xaml.cs`（`+]` 是该新增文件最后一行，下一文件的 `--- a/...` 头被粘在同一行）；`:437` 为 `+++ b/DiagnosticsWindow.xaml.cs`；`:438` 为 `@@ -87,7 +87,7 @@`。
- 只读执行 `git apply --check --verbose docs/changes.diff`：`error: patch fragment without header at docs/changes.diff:438: @@ -87,7 +87,7 @@`，**exit 128**。
- 该 diff 第 3 行 hunk 头声明 `@@ -0,0 +1,433 @@`（433 行），但当前 `Assets/Atlas/field-notes.json` 实际 419 行；`git show --stat HEAD` 也显示 `Assets/Atlas/field-notes.json | 419 +`。说明该 diff 不是由当前文件树生成的。
- 只有 `docs/changes.diff` 这一处文件头异常（其余 9 个文件头成对出现）；第 1-2 行 `--- /dev/null` / `+++ b/Assets/Atlas/field-notes.json` 正常。

**影响**

- `docs/先读我.md:7` 要求“先比对 changes.diff，仅合并增量”，但该补丁无法被 `git apply`/常规 `patch` 消费；任何依赖它的合并/评审流程直接失败或静默不完整。
- 由于 `changes.diff` 是唯一记录 1.2.3 相对 1.2.2 增量的文件，且源码已提交，一旦文件丢失（untracked，见 DOC-P2）就无法从仓库重建“候选到最终”的演进说明。

**修复建议**

- 丢弃当前文件，从 `archive/GhostOverlay-v1.2.2/`（V1.2.2 基线）与当前 1.2.3 提交重新生成 unified diff（`git diff --no-index --binary` 或临时 worktree 的 `git diff`），确保每个新增文件最后一行后有换行再接下一条 `--- a/...`；生成后执行 `git apply --check`（针对基线副本）验证。
- 在交接文档中记录 diff 的基线（V1.2.2 归档哈希/commit）与目标（1.2.3 提交哈希），并附 `--stat` 与文件行数对照。

**置信度**：高（命令输出直接证实）。

---

### DOC-F3 [High] `docs/changes.diff` 的代码/测试 hunk 已落后于当前 1.2.3 源码与断言

**证据**

| 文件 | `docs/changes.diff` 所述 | 当前源码实际 |
| --- | --- | --- |
| `Views/FieldNotes.cs` | `:549-592` hunk 新增 43 行（内容行 `:550-592`）；`Draw` 仅 `if (scene.Pins.Any(... < 21)) continue;`（`:580`），无避让循环、无引线 | `Views/FieldNotes.cs:1-55` 共 55 行；`Draw`（`:24-54`）有 `used` 列表、`for (int step=0; !Clear(p) && step<24; step++)` 环形偏移（`:36-40`）、`dc.DrawLine` 引线（`:43`） |
| `Views/MapPanelView.xaml.cs` | `:624-628` 图例标签映射 `钥`→“钥”、`躲`→“躲·玩家分享”、`藏`→“藏·条件点”、默认→“险·慎用” | `:498-501` 实际为 `"钥" => "钥", _ => $"{n.glyph}·待验证"` |
| `tests/GhostOverlay.SmokeTests/Program.cs` | `:697-701` 断言 `Equal(26, notes.Count)`、`7 钥`、`Equal(4, … "险")` | `:292-296` 断言 `Equal(22, …)`、`7 钥`、`Equal(15, … A/B/C/D)` |
| `Assets/Atlas/field-notes.json` | `:4-436` 26 条`钥/躲/藏/险` | 实际 22 条 `钥/A–D`，见 DOC-F1 |

- 其余 hunk（`GhostOverlay.csproj:17-20`、`DiagnosticsWindow.xaml.cs:90/113`、`OverlayController.cs:11/135/1859/1869/1880`、`Services/QuerySession.cs:154-180`、`Views/FloorPlanView.cs:391`、`Views/MapPanelView.xaml.cs:248-252/764`、`publish.bat:6-12`）与当前源码要点一致（详见“已核对一致项”），说明 diff 是**同一文件集合的旧版本快照**，不是完全无关的另一分支。

**影响**

- 若按该 diff 对 V1.2.2 基线打补丁，会得到旧的 26 条数据 + 无避让的 FieldNotes 绘制 + 旧图例标签 + 断言 26/4险 的测试；这与已提交的 1.2.3 源码和 `release/` ZIP 均不同，构建产物将不等于交付包，测试按旧断言可能与 26 条数据“自洽”但产品行为已非最终版。
- 评审者无法据此判断最终交付到底包含哪些改动；后续若在该补丁基础上继续开发，会把旧数据/旧绘制逻辑带回来。

**修复建议**

- 与 DOC-F2 一并重生成 diff，并增加三方一致性检查：`archive/GhostOverlay-v1.2.2` + `changes.diff` == `HEAD` 源码（逐文件哈希），且 `HEAD` 构建出的 DLL 与 `release/` ZIP 内 DLL 一致（可用 IL/字符串/文件哈希辅助）。
- 在交接单中写明“候选增量（26 条）已被最终提交（22 条 A–D）替代”，避免旧候选被误合并。

**置信度**：高（逐文件读源码比对）。

---

### DOC-F4 [Medium] `DEVELOPMENT.md` 对 publish.bat 的描述与脚本相反；`DATA_SCHEMA.md` 列出的 `Assets/Atlas/README.md` 不存在

**证据**

- `docs/DEVELOPMENT.md:43`：“`publish.bat` 清空 `Release/` 与旧 ZIP 后重新自包含发布”。实际 `publish.bat:11-12`：`if exist "%RELEASE_ROOT%" (echo 已有发布目录，请先另存。 & exit /b 1)`、`if exist "%ZIP_PATH%" (… exit /b 1)`——**不清理，直接拒绝并退出**；脚本中无 `rmdir`/`del`。该“清空重建”行为属于 V1.2.2 的 `CHANGES_V1.2.2.diff`/旧报告，已被 1.2.3 的 `changes.diff:640-680` 替换。
- `docs/DATA_SCHEMA.md:20` 运行时目录列出 `Assets/Atlas/README.md 接入说明`；工作区 `Test-Path Assets/Atlas/README.md` 为 `False`，`git ls-files` 无此文件，`archive/GhostOverlay-v1.2.2/Assets/Atlas/` 清单中也无此文件（仅 `atlas.json` 与 `base/`）。
- 同文件 `:3` 称历史文件位于 `Backups/legacy-*`；工作区无 `Backups/` 目录（`Test-Path Backups` = False）。

**影响**

- 维护者按 DEVELOPMENT 运行带旧 `Release-1.2.3` 目录或旧根 ZIP 的发布时会意外失败，或误以为脚本会重新生成；但脚本实际输出路径也不同（见 DOC-P3）。
- 数据规范列出的文件不存在，新接手者无法按图索骥；`Backups/legacy-*` 引用的历史证据无法访问。

**修复建议**

- 将 DEVELOPMENT 的发布说明改为当前行为：拒绝覆盖、输出 `Release-1.2.3\GhostOverlay` 与根目录 ZIP，或同步修改 publish.bat 恢复“清理重建”并确保 `release/` 产物可复现；二者择一并写清。
- 删除/修正 `Assets/Atlas/README.md`、`Backups/legacy-*` 引用；若确需保留，补入仓库或在归档中注明实际位置。

**置信度**：高。

---

### DOC-F5 [Medium] 目标游戏版本双基线未说明：数据库 `0.21.0.1` vs 笔记 `checkedThrough=0.21.1.0`

**证据**

- 文档/数据库侧：`README.md:73`“目标游戏版本 **v0.21.0.1**”；`REQUIREMENTS.md:4`、`docs/ATLAS_INTEGRATION.md:5` 同；`Data/database-version.json:5` `"gameVersion": "0.21.0.1"`、`:6` `verifiedAt 2026-12-17`、`:11` `"officialLatestVersionCheck"` 写“最新条目为 2026-12-09 的 Hotfix v0.21.0.1…未发现更新版本”。
- 地图笔记侧：`Assets/Atlas/field-notes.json` 15 条 A–D 均写 `"checkedThrough": "0.21.1.0"`（行号 `:134`、`:154`、`:174`、`:194`、`:214`、`:234`、`:254`、`:274`、`:294`、`:314`、`:334`、`:354`、`:374`、`:394`、`:414`，共 15 处）；`docs/先读我.md:23` 直接引用官方 **v0.21.1.0** 补丁说明，并称“官方 0.21.1.0 修复的 42 号窗帘、音箱、客厅桌、洗手池及地下室柜门均未列为躲点”。
- release DLL 内存扫描：含 `0.21.1.0`，不含 `0.21.0.1`（`0.21.0.1` 只存在于运行包的 `Data/database-version.json` 文本中，不在嵌入的 field-notes 里）。

**影响**

- 同一 1.2.3 运行包实际携带两套游戏版本基线：资料库/Atlas 针对 0.21.0.1，地图附注针对 0.21.1.0（且为待验证）；README 仅声明 0.21.0.1，用户/审计无法知道哪些内容核对于哪个版本。
- `database-version.json:11` 的“最新版本 0.21.0.1”若被当作当前事实，与 0.21.1.0 补丁及笔记核验版本矛盾；这是运行时数据，更新它需要同步测试计数/哈希（本轮只读，不建议直接改）。

**修复建议**

- 在 README/DATA_SCHEMA/ATLAS_INTEGRATION 增加版本矩阵：“数据库与 Atlas：v0.21.0.1（2026-12-17 核对）；地图附注 field-notes：核验至 v0.21.1.0，15 条仍为待验证，不代表官方确认”；如需更新数据库版本，同步 `Data/database-version.json` 的 `officialLatestVersionCheck`/`verifiedDate` 与相关测试/哈希。
- 在 release notes 与未实机清单中注明 0.21.1.0 相关笔记未实机复核。

**置信度**：高（字段值直接读取；对“最新版本”陈述仅指出其快照已过时，不判断 0.21.1.0 官方补丁真伪）。

---

## 3. 版本过期

### DOC-V1 [High] README 标题/交付摘要仍为 V1.2.2；所述 ZIP 哈希实测是归档的 v1.2.2

**证据**

- `README.md:1`：`# GhostOverlay V1.2.2（Atlas 2 纸面调查手册版 · 窗口稳定性与焦点管理修复）`。
- `README.md:71-79`“四、交付与验证摘要（V1.2.2）”：
  - `:73`“版本 **1.2.2**；目标游戏版本 v0.21.0.1；…62 项生产资源哈希与 V1.2.1 基线逐字节一致。”
  - `:75`“发布目录：`Release\GhostOverlay\`（326 文件，173,107,907 字节 / 165.09 MiB）。”
  - `:76`“免安装 ZIP：`GhostOverlay-v1.2.2-win-x64.zip`（75,887,409 字节），SHA-256 `D5E08B3C7EA4E8F01F5B063D7C88C2EEF7A8D0774F73E6A4FADBA7AB3121C49B`”。
  - `:77`“自动测试：Debug 与 Release 均 20/20 通过…”。
  - `:78`“未实机项”仅列 1.2.2 的四项（关闭 F7 地图闪烁复测等）。
  - `:79` 回退备份 `Backups\before-V1.2.2-20261219\`。
- 当前实际版本标记：
  - `GhostOverlay.csproj:17-20`：`Version 1.2.3`、`AssemblyVersion 1.2.3.0`、`FileVersion 1.2.3.0`、`InformationalVersion 1.2.3`。
  - `publish.bat:6`：`set "VERSION=1.2.3"`。
  - `DiagnosticsWindow.xaml.cs:90`、`:113`：`GhostOverlay V1.2.3 手动查询诊断`、`【V1.2.3 手动查询功能】`。
  - `OverlayController.cs:11`、`:135`：注释与启动日志均为 `V1.2.3`。
  - `tests/GhostOverlay.SmokeTests/Program.cs:62` 横幅 `GhostOverlay V1.2.3 …`。
- 归档/实测核对：
  - `archive/GhostOverlay-v1.2.2/GhostOverlay-v1.2.2-win-x64.zip` 只读实测：大小 **75,887,409** 字节，SHA-256 **`D5E08B3C7EA4E8F01F5B063D7C88C2EEF7A8D0774F73E6A4FADBA7AB3121C49B`**——与 README:76 完全一致。即 README 描述的 ZIP 是归档中的 V1.2.2，不是 `release/` 的 V1.2.3。
  - 当前 `release/GhostOverlay-v1.2.3-win-x64.zip` 实测：**75,893,428** 字节，SHA-256 **`B7E949CA12D8D3C5BC60F06587F0D303E201EB1CFDA8ABF01904AF23D5903C68`**，326 文件，解压后总长 **173,127,875** 字节（详见 DOC-P3）。
- 资源基线“62 项与 V1.2.1 完全一致”对 1.2.3 不成立：`GhostOverlay.csproj:48` 新增 `<EmbeddedResource Include="Assets\Atlas\field-notes.json" … />`；当前生产资源清点为 `Assets/**` 54 文件 + `Data/**` 7 文件 + `Integration/Casebook.xaml` + `Integration/PanelDock.cs` = **63 项**（V1.2.2 归档为 62 项）。`README.md:73` 的 62 项是旧基线。
- README 正文（§三）只讲 V1.2.0 核心行为，没有 1.2.3 的新内容：地图附注 22 条（7 钥 + 15 A–D 待验证）、F8/图例切层复位缩放平移、托盘按住/静默/暂停文案改用自定义快捷键、publish.bat 改为拒绝覆盖并改输出目录。

**影响**

- README 是用户与审查者第一入口：会被告知当前版本是 1.2.2、ZIP 哈希 `D5E0…`、交付物是 `Release\GhostOverlay`；若拿它校验 `release/` 的 1.2.3 ZIP 会得出“哈希不符/被篡改”的错误结论，或反向误用旧 ZIP。
- README 把 1.2.2 的 `20/20` 与“未实机项”置于“交付与验证摘要”，读者会自然理解为当前版本的验证结果；当前版本没有任何同等摘要。
- 资源哈希基线已因 `field-notes.json` 增加而变更，README 的“全部资源未变”与事实相反，影响供应链/篡改审计。

**修复建议**

- 把 README 更新到 V1.2.3：标题/版本号；新增“V1.2.3 增量”摘要（地图附注 22 条及 A–D 待验证含义、切层复位、托盘快捷键文案、publish.bat 行为变化）；更新交付表为当前实际 ZIP（大小、SHA-256、文件数、解压字节数、路径）；把资源基线改为 1.2.3 的 63 项（或明确“不含新增 field-notes.json”）；把“未实机项”换成 1.2.3 的清单。
- 将 V1.2.2 的 BUGFIX/TEST_RESULTS 明确标注为“历史版本报告，仅适用于 V1.2.2”；如需保留 20/20 叙述，移到历史段落并写清版本。

**置信度**：高。

---

### DOC-V2 [High] CHANGELOG 最新只到 V1.2.2，完全没有 V1.2.3 条目

**证据**

- `CHANGELOG.md:1`：“# GhostOverlay 变更清单（最新 V1.2.2，2026-12-19）”；`:3`：“最新版本 **V1.2.2（窗口稳定性、焦点管理及闪烁专项修复）**”；`:4` 只链接 `BUGFIX_REPORT_V1.2.2.md`、`TEST_RESULTS_V1.2.2.md`、`CHANGES_V1.2.2.diff`。
- 全文无 `1.2.3`、`field-notes`、`待验证`、`0.21.1.0`、`Video`/`抖音` 等字样（对 README/REQUIREMENTS/CHANGELOG/BUGFIX/TEST_RESULTS/DEVELOPMENT/DATA_SCHEMA/ATLAS 的 `1.2.3|0.21.1.0|待验证|field-notes` 扫描无命中）。
- 因此 1.2.3 的以下改动均未进入变更清单：`Assets/Atlas/field-notes.json` 新增（22 条）、`Views/FieldNotes.cs` 新增、csproj 内嵌资源、`QuerySession.CycleFloor/SetFloor` 切层复位、`MapPanelView.SwitchToPointFloor` 复位、`OverlayController` 托盘状态文案使用自定义快捷键、`MapPanelView` 待验证标签/提示、`publish.bat` 改拒绝覆盖与输出目录、测试断言 22/7/15。
- 历史链接中 `:35` 的 `V1.2.0_ACCEPTANCE_REPORT.md`、`:85` 的 `F7_FIX_REPORT.md`、`:145` 的 `TESTING.md`/`VERIFICATION.md` 又均不存在（见 DOC-P5）。

**影响**

- 变更历史“最新”停在 2026-12-19，而当前源码/发布物为 1.2.3（release ZIP 时间 2026-12-26）；用户无法从 CHANGELOG 知道 1.2.3 改了什么、为什么升版本、是否兼容 1.2.2、如何回退。
- 与 DOC-V1 叠加，使“当前是哪个版本”在仓库主文档中完全无解，只有 `csproj`/`publish.bat`/二进制字符串与实际 ZIP 名能证明是 1.2.3。

**修复建议**

- 在 CHANGELOG 顶部新增 V1.2.3 条目（日期、基线 V1.2.2、改动文件清单、数据 22 条/15 待验证、测试命令与结果、发布包大小/哈希、未实机项/回退方法），并把 V1.2.2 段落明确标记历史版本。
- 修正或移除指向不存在报告的链接；对 `CHANGES_V1.2.2.diff` 可保留为历史增量，不要再把它当作当前增量。

**置信度**：高。

---

### DOC-V3 [Medium] REQUIREMENTS 仍为 V1.1.1，暗色仪器风要求与现行纸面主题冲突

**证据**

- `REQUIREMENTS.md:1`：“# GhostOverlay V1.1.1 最终统一需求（纯手动查询版）”；`:3`“记录日期：2026-12-18…覆盖此前…V1.0 旧说明中的冲突内容”；`:6`“零、V1.1.1 实机反馈修复要求（2026-12-18 追加）”。
- `REQUIREMENTS.md:74`（六.1）：“**紧凑暗色仪器风格**：主背景 `#090F12`，深黑灰面板…薄荷绿 `#78F5AA`…微软雅黑…”；而现行版本是纸面调查手册：`README.md:51`“纸面‘调查手册’外观：`Assets/Casebook/paper.png` + `Integration/Casebook.xaml`”，`CHANGELOG.md:55`“纸面视觉…暗黄旧纸只铺一次、暗红圈号/细墨线、宋体标题”，仓库存在 `Themes/PaperScrollBars.xaml`、`Integration/Casebook.xaml`；`Assets/Casebook/paper.png` 与 `Casebook.xaml` 作为 WPF 资源/编译产物嵌入 `GhostOverlay.dll`（release ZIP 无松散 `.xaml`/`paper.png`，verify 对 ZIP 内 DLL 的内存扫描确认含 `paper.png`/`casebook` 字样，见 `audit/verification.md` §4.3）。即 REQUIREMENTS 的视觉基线是两次大改（V1.2.0 纸面、V1.2.1/V1.2.2 交互）之前的 V1.1.1。
- `REQUIREMENTS.md:82-85`（七、发布与验收）：`:82` 要求发布包不含 tests/Backups/samples/previews/便携配置（这点仍成立）；`:84` 要求未实机项必须在 `TESTING.md` 列出；`:85` 交付物包括 `VERIFICATION.md`、更新后的 `TESTING.md`、预览图等——这些文件/目录当前均不存在（见 DOC-P5），且 1.2.3 的未实机项也没有 `TESTING.md` 可列。
- `REQUIREMENTS.md:28` 的 17 图/13 普通+4 受限/50 图层/119 主+14 备/122 来源等计数仍与当前数据一致（已核验，见“已核对一致项”）；`:75` 的界面大小 40%–120% 步进 5% 默认 50% 也与 `Models/SettingsModels.cs:16-19` 一致。因此问题是**需求基线未随 1.2.x 更新**，不是所有需求都过期。

**影响**

- 以 REQUIREMENTS 为验收依据会要求暗色主题与#78F5AA 等，和当前纸面 UI 相反；或让维护者误以为纸面改造未经需求批准。
- 需求要求的 `VERIFICATION.md`/`TESTING.md` 交付物缺失，验收清单无法闭环；1.2.3 新功能（地图附注、切层复位、托盘快捷键文案）没有对应需求条目。

**修复建议**

- 将 REQUIREMENTS 版本/日期升到当前基线并把 §六.1 更新为纸面 Casebook 主题（或把 V1.1.1 的暗色要求明确标为“历史，已被 V1.2.0 纸面主题取代”）；新增 1.2.3 需求条目（地图附注 7 钥 + 15 A–D 待验证、只在图例显示、不参与 7 件计数；切层复位；托盘自定义键文案；publish.bat 拒绝覆盖）。
- 修复 §七.3/7.4：明确当前未实机清单文件（1.2.3 TEST_RESULTS 或 TESTING.md），恢复交付物清单中的 `VERIFICATION.md`/`TESTING.md`/预览图或删去已不再交付的项并说明。

**置信度**：高（视觉冲突有 README/CHANGELOG/资源文件三重证据；对需求文本的“过期”判断基于版本号与内容）。

---

### DOC-V4 [Medium] DEVELOPMENT/DATA_SCHEMA/ATLAS_INTEGRATION 停留在 1.1.x/1.2.0，未覆盖 1.2.3 的 FieldNotes 与 field-notes.json

**证据**

- `docs/DEVELOPMENT.md:1` 标题 V1.1.1；`:3` 仍把 `DetailsExpanded/CardScrollOffset/WindowX/WindowY` 作为外置状态；`:24`/`:40` 仍列 `PanelUiMetrics` 负责 40%–120% 缩放；`:58`“发布：`publish.bat`（版本 1.1.1）”。而 `CHANGELOG.md:27` 明列 V1.2.1 已“删除 `PanelUiMetrics.cs`、`WindowX/WindowY`…”（当前 `git ls-files` 也无 `Services/PanelUiMetrics.cs`）。模块图 `:8-26` 无 `Views/FieldNotes.cs`，也没有 `field-notes.json` 内嵌资源。
- `docs/DATA_SCHEMA.md:1` 标题 V1.1.1、数据库 1.1.0、“V1.1.1 未改动数据/Atlas”；`:10-22` 运行目录树无 `Assets/Atlas/field-notes.json`（实际 1.2.3 新增，`csproj:48` 以 EmbeddedResource 编入 DLL，不单独复制到 ZIP）；`:33` 只讲 Atlas 坐标 schematic/gameVerified=false，未讲 field notes 的 `status=待验证`、`checkedThrough`；`:41`“正式数据 0 错误 / 0 警告”仍是 V1.1.1 的校验陈述，未见 1.2.3 复跑记录。
- `docs/ATLAS_INTEGRATION.md:1` 标题“V1.1.0；V1.2.0 增量见验收报告”；`:3` 只更新到 V1.2.0；`:54-55` 验证边界只列 Atlas 50 图层/坐标，不涉及 field notes 的 22 条（或旧文档的 26 条）与 0.21.1.0；其 `:3` 引用的 `../V1.2.0_ACCEPTANCE_REPORT.md` 不存在。
- 已核对仍正确的部分：`docs/ATLAS_INTEGRATION.md:25-31` 的 17/50/50/119/14/122/1.1.0 计数与当前数据一致（见“已核对一致项”）；`DATA_SCHEMA.md:34` 的 cardZh 字段描述未被本轮证伪。

**影响**

- 新维护者按 DATA_SCHEMA 找不到 `field-notes.json` 的来源/嵌入方式/字段（`status`、`episode`、`timestamp`、`checkedThrough`、`sources`），也不知道它不落入运行目录文件列表（而是编进 DLL）；按 DEVELOPMENT 找不到 FieldNotes 模块，会误以为地图附注不存在。
- 文档把 V1.1.1 的“0 错误/0 警告”当作当前数据状态，与 1.2.3 未复跑测试的事实混淆（与 DOC-P1 呼应）。

**修复建议**

- DATA_SCHEMA 增加 `field-notes.json` 小节（字段表、22 条计数/分类、嵌入为 `GhostOverlay.FieldNotes.json`、按 `image` 相对路径 + `sha256` 与图层匹配、`待验证`/`checkedThrough` 语义、修改后需重建）；把“0 错误/0 警告”改为带版本/日期的测试记录引用。
- DEVELOPMENT 升级版本，删除已移除的 PanelUiMetrics/WindowX/WindowY 描述，加入 `Views/FieldNotes.cs`、`publish.bat` 当前行为、1.2.3 数据流（field-notes → 内嵌 → MapPanelView 图例/FloorPlanView 绘制）。
- ATLAS_INTEGRATION 加 1.2.3 增量说明或明确“Atlas 资源本身未变，地图附注为独立内嵌资源，另见 DATA_SCHEMA/1.2.3 报告”，并修正缺失报告链接。

**置信度**：高。

---

## 4. 流程 / 可追溯性缺口

### DOC-P1 [High] 1.2.3 无可核验测试/验收记录与未实机清单；旧 1.2.2 的 20/20 被当作当前验证依据

**证据**

- `docs/先读我.md:3`：“此包未编译。GhostOverlay 下旧报告、文件大小和测试结果只描述 1.2.2。新改动看 changes.diff。”；`:14`：“通过后…运行 publish.bat，交付独立便携 ZIP…没有进游戏请明确写未测。”；`:30`：“原报告 20/20 属于旧版，部分前台决策使用模拟钩子。新增测试尚未在 Windows 执行。”；`:30` 又写“预览脚本…逐页计数 133+26，未做浏览器视觉验收”。
- 旧报告自述其边界：`TEST_RESULTS_V1.2.2.md:4` 测试对象为 V1.2.2 源码与 `Release\GhostOverlay\` / `GhostOverlay-v1.2.2-win-x64.zip`；`:7` 因桌面存在 Edge 等真实前台应用，V1.2.2 通过 `OverlayController` 的 `internal` 内存测试钩子模拟前台窗口身份/激活/归还调用，真实 OS 前台切换仍需实机确认；`:13-14` Debug/Release 20/20；`:134-142` 尚未真实游戏验证 7 项。`BUGFIX_REPORT_V1.2.2.md:128-135` 同样只列 V1.2.2 的 6 项未实机。
- 当前测试注册数仍是 20 项：`tests/GhostOverlay.SmokeTests/Program.cs:65-84` 为 20 个 `Run(...)`，名称与 `TEST_RESULTS_V1.2.2.md:22-41` 的 20 项一致；1.2.3 的改动是对既有测试的断言/辅助更新（`Program.cs:292-296` 22/7/15 笔记断言；`changes.diff:705-719`/实际 `Services/QuerySession.cs:154-180` 对应切层复位断言），没有看到 1.2.3 新增的独立测试名。
- 工作区**没有** `TEST_RESULTS_V1.2.3.md`、`VERIFICATION.md`、`TESTING.md` 或任何 1.2.3 测试日志（原稿撰写时 `audit/` 仅有空 `logs/`、本代理未写入；终稿复核时 `audit/logs/` 已有 verify 的构建/测试日志，`audit/` 下有 `verification.md`、`correctness.md`，见 §9）。而 `release/GhostOverlay-v1.2.3-win-x64.zip` 已存在（mtime 2026-12-26 03:04:48，size 75,893,428）。
- 15 条 A–D 待验证笔记（`Assets/Atlas/field-notes.json:120-418`，`status=待验证`、来源抖音、`checkedThrough=0.21.1.0`）**不在任何**未实机/未复核清单：旧报告只列 F6/F7 焦点闪烁等 1.2.2 项；README:78 也只列 1.2.2 的四项。

**影响**

- 无法从仓库判断 1.2.3 是否通过 Debug/Release 测试、是否 0 警告、是否验证过 22 条笔记的图例/避让/待验证标签与切层复位；任何“1.2.3 已测试”的说法目前无记录支持。
- 旧 20/20 是真实但仅属于 1.2.2 且依赖前台模拟钩子的结果；把它当当前证据会高估 1.2.3 的验证覆盖。
- 发布流程要求“通过后再 publish”，但 release ZIP 已产出而交接单说“新增测试尚未在 Windows 执行”，存在**门禁绕过或文档滞后**二者之一，无法从现有材料区分；这是发布治理缺口。
- 用户实际会看到 15 条来自抖音、待验证的躲藏点提示（部分备注“雾影仍能击杀”“评论有已修反馈”），却没有任何 1.2.3 的“未实机复核/待验证/可能已被 0.21.1.0 修复”对外声明与验收记录，风险信息只在 JSON/图例标签里。

**修复建议**

1. 由 verify 子代理在当前 Windows 环境跑 `dotnet run --project tests\GhostOverlay.SmokeTests\GhostOverlay.SmokeTests.csproj -c Debug` 与 `-c Release`，记录完整日志、SDK/运行时、提交哈希、退出码、通过/失败项；若失败先修复再发布。
2. 新增 `TEST_RESULTS_V1.2.3.md`（或 `VERIFICATION.md`）：列出 20 项测试逐项结果、1.2.3 断言变更、release ZIP 大小/SHA-256/文件清单校验、解压后启动冒烟（若做）、明确“自动化通过 ≠ 实机通过”。
3. 新增 1.2.3 未实机清单：至少包括 A–D 待验证笔记在默认/最小缩放/150% DPI 下的可读性与避让、0.21.1.0 补丁后这些隐藏点是否仍有效、F8/图例切层复位、托盘自定义快捷键文案、真实游戏前台/焦点（沿用 1.2.2 未实机项）。
4. 在交付说明中写明：`先读我.md:30` 的“尚未在 Windows 执行”是交接时状态；若 release 是在未跑测试的情况下构建，应标记为预发布/候选而非正式交付，或补跑后再发布。

**置信度**：高（缺失与自述为直接观察；1.2.3 测试是否实际通过、哪些失败由 verify 实测确定，本报告不预判）。

---

### DOC-P2 [High] 三份 1.2.3 文档与 archive 未跟踪，release/ 被忽略；唯一 ZIP 不在 Git，无 tag/校验清单

**证据**

- `git status --short --branch`：`## main...origin/main` 与
  - `?? archive/`
  - `?? audit/`（终稿复核时新增，本轮审计产物；原稿撰写时不存在）
  - `?? docs/changes.diff`
  - `?? "docs/\345\205\210\350\257\273\346\210\221.md"`（docs/先读我.md）
  - `?? "docs/\345\234\260\345\233\276\346\240\270\345\257\271.md"`（docs/地图核对.md）
- `git ls-files`（HEAD 跟踪 132 文件）不包含上述三份 docs、`archive/`、`release/`；`git show --stat --oneline HEAD` 为单提交 `e1b4b64 Add GhostOverlay V1.2.3 source and tests`，该提交已含 1.2.3 源码与旧版 README/CHANGELOG/REQUIREMENTS/docs 以及 `Assets/Atlas/field-notes.json`、`Views/FieldNotes.cs`，但不含 `docs/先读我.md`、`docs/地图核对.md`、`docs/changes.diff`。
- `.gitignore:1-5`：`bin/`、`obj/`、`Release/`、`GhostOverlay-v*-win-x64.zip`。在 Windows 上 `Release/` 大小写不敏感，`git check-ignore -v release/GhostOverlay-v1.2.3-win-x64.zip` 实测命中 `.gitignore:4:Release/ release/GhostOverlay-v1.2.3-win-x64.zip`；因此整个 `release/` 目录（含唯一 1.2.3 ZIP）被静默忽略。`archive/` 未命中任何忽略规则，是未跟踪的普通目录（含旧 v1.2.2 源码/Release/旧 ZIP 等大量文件）。
- 仓库无 tag（只读 `git tag` 未列，`git log` 仅一条提交）；无 `SHA256SUMS`/checksums 清单；`publish.bat` 也不输出哈希清单。

**影响**

- 全新 clone / CI / `git archive HEAD` 得到的是：1.2.3 源码 + 旧版文档（README 说 1.2.2）+ 无 `先读我/地图核对/changes.diff` + 无 `release/` ZIP + 无 `archive/`。即“可交付的 1.2.3”无法从版本库复现；`docs/changes.diff` 这种唯一增量说明在 clean 环境中不存在。
- `git clean -xfd` 会删除 `release/`（ignored）与 `archive/`、`docs/` 新增文件（untracked），存在丢失唯一交付 ZIP/回退副本/交接单的风险；`archive/` 体量大（旧源码、Release、两枚旧 ZIP），误 `git add .` 会膨胀仓库或提交不应发布的旧二进制。
- 没有 tag 或 commit↔ZIP 哈希绑定，无法审计 `release/GhostOverlay-v1.2.3-win-x64.zip` 是否由 `e1b4b64` 构建（目前仅能通过 DLL 字符串与源码特征间接推断，见“已核对一致项”）。

**修复建议**

- 明确交付策略并写入 README/发布文档：
  - 若 ZIP 应随仓库交付：将 `release/` 改名/显式加入版本控制（如 `release/` 并在 `.gitignore` 用 `!release/` 或改用不冲突的 `Release-1.2.3/` + 忽略规则），同时提交 `SHA256SUMS`；把 `release/` 从 `Release/` 忽略误命中中解救出来（给 `.gitignore` 加 `!release/` 并验证 `git check-ignore`）。
  - 若 ZIP 走外部制品库/Release 附件：在仓库提交校验清单（文件名、大小、SHA-256、构建 commit、构建时间）与下载说明，并确保 `archive/` 不入库（加入 `.gitignore` 或移出工作区）。
- 将 `docs/先读我.md`、`docs/地图核对.md`、重新生成的 `docs/changes.diff` 纳入版本控制（它们是 1.2.3 唯一说明）；若 `先读我` 只是内部交接单，重命名/标注为 `docs/handoff-1.2.3.md` 并在 README 历史说明中引用。
- 打 tag（如 `v1.2.3`）并在 release notes 记录提交哈希、构建命令、ZIP 哈希与测试日志位置。

**置信度**：高（Git 命令直接输出）。

---

### DOC-P3 [High] 交付路径/哈希三套叙事；1.2.3 ZIP 无正式记录；publish.bat 不能复现 `release/`

**证据（文档 vs 脚本 vs 实际）**

| 来源 | 发布目录 | ZIP 路径/名称 | 版本/数据 |
| --- | --- | --- | --- |
| `README.md:75-76` | `Release\GhostOverlay\`（326 文件，173,107,907 字节） | `GhostOverlay-v1.2.2-win-x64.zip`（75,887,409 字节，SHA `D5E0…C49B`） | V1.2.2 |
| `docs/DEVELOPMENT.md:43,58` | 称清空 `Release/` 后重建（版本 1.1.1） | 未写 ZIP 名 | V1.1.1 旧行为 |
| `publish.bat:6-9,11-12,15,29,43-44` | `Release-1.2.3\GhostOverlay`；若已存在则 `exit /b 1` 不覆盖 | `%~dp0GhostOverlay-v1.2.3-win-x64.zip`（仓库根）；若已存在则 `exit /b 1`；`Compress-Archive -LiteralPath $src` | V1.2.3 |
| 实际 `release/`（只读清单） | 无 `Release-1.2.3\`、无 `Release\GhostOverlay\`（`Test-Path Release` 仅大小写不敏感命中 `release/` 本身）；只有 `release\GhostOverlay-v1.2.3-win-x64.zip` | 75,893,428 字节；SHA-256 `B7E949CA12D8D3C5BC60F06587F0D303E201EB1CFDA8ABF01904AF23D5903C68`；326 文件条目；解压总长 173,127,875 字节 | V1.2.3 + 22 条 A–D 笔记（DLL 含 1.2.3/FieldNotes/待验证/0.21.1.0） |

- `archive/old-RC1/GhostOverlay-v1.2.3-win-x64-RC1.zip` 只读实测：75,893,039 字节，SHA-256 `DF60E2B8801DB2B86DBBC8691DD5AC0DE9F495073FFD93A8C96D14EF5DB1A206`，326 文件条目（+2 目录条目，共 328 总条目）、解压总长同为 173,127,875 字节。即同内容（至少同未压缩规模）的 RC1 与 final 两个不同哈希的 1.2.3 ZIP 并存，无文档说明哪个是最终交付、差异是什么。
- 归档 v1.2.2 ZIP 实测哈希与 README 完全一致（见 DOC-V1），说明 README 的交付摘要是 V1.2.2 的真实记录（不是编造），只是被留在 1.2.3 工作区中当作当前。
- 全文扫描：README/CHANGELOG/REQUIREMENTS/DEVELOPMENT/DATA_SCHEMA/ATLAS 中无 `1.2.3` 字样；只有 `docs/先读我.md:1` 标题出现 1.2.3。`release/` 的 ZIP 名称/SHA 未出现在任何跟踪文档中。

**影响**

- 用户/审查者按 README 找 `Release\GhostOverlay` 或 `GhostOverlay-v1.2.2-win-x64.zip` 找不到；按 `publish.bat` 运行得到根目录 `GhostOverlay-v1.2.3-win-x64.zip` 与 `Release-1.2.3\GhostOverlay`，与交付的 `release\GhostOverlay-v1.2.3-win-x64.zip` 不是同一路径，且若已有旧 `Release-1.2.3`/旧根 ZIP 会直接失败；重打包 `Compress-Archive` 的容器字节（时间戳/压缩流）不保证与已交付 ZIP 同哈希，故 `release/` 产物**不可由 publish.bat 原样复现**（可复现的是文件树内容，不是 ZIP 字节）。
- `archive/old-RC1` 的 RC1 与 `release/` 同版本号、同条目数但哈希不同，易误发 RC1 或误比对哈希；无 provenance 说明。
- 1.2.3 ZIP 没有当前有效的 SHA-256 参照（README 的 `D5E0…` 是 1.2.2），分发完整性无法校验。

**修复建议**

- 选定唯一发布约定并同步三处：
  - 建议保持 `publish.bat` 的 `Release-1.2.3\GhostOverlay` + 根 ZIP（或反过来统一到 `release/`），在脚本中输出/ZIP 旁生成 `SHA256SUMS.txt`（含文件名、大小、SHA-256、文件数、构建时间）；README/CHANGELOG 按实际输出写。
  - 若保留 `release/` 作为最终交付目录，脚本也应输出到 `release/`（或提供一步移动/重命名说明），并确保 `.gitignore` 不再误忽略（见 DOC-P2）。
- 在 release notes/README 记录最终 1.2.3 ZIP：`75,893,428 字节 / SHA-256 B7E949…3C68 / 326 文件 / 解压 173,127,875 字节`；把 RC1 标注为“候选，不交付”或移出可分发目录并记录其哈希 `DF60E2…A206` 与差异说明。
- 用 verify 实测确认 `release/` ZIP 与当前 `HEAD` 构建产物一致（至少 exe/dll/Data/Atlas 哈希）。

**置信度**：高（路径/哈希/大小均为只读实测；原稿留待 verify 复核的 PE 版本资源已由 `audit/verification.md` §4.3 解压后 `FileVersionInfo` 证实：`GhostOverlay.exe`/`GhostOverlay.dll` 均为 FileVersion 1.2.3.0、ProductVersion 1.2.3；同时 verify 发现该 ZIP 的 `GhostOverlay.dll` 与干净 HEAD 重建产物哈希不同，见 §9 X-3）。

---

### DOC-P4 [Medium] `先读我` 声称的独立核验不可复现：两包 CRC、共用工程比对、Node 预览计数 133+26 无脚本/日志，且 26 与 22 不符

**证据**

- `docs/先读我.md:30`：“独立检查已完成两包 CRC、共用工程文件比对、50 张底图 SHA-256、19 套布局各七件、原 PNG/JSON/XAML 字节不变。预览脚本在 Node 模拟页面元素逐页计数 133+26，未做浏览器视觉验收。”
- 仓库内无预览脚本/CRC 日志/比对报告：`git ls-files` 与根目录清单中只有测试工程（`tests/GhostOverlay.SmokeTests/`）与 `docs/changes.diff`；`docs/先读我.md:31` 只说“编辑坐标与版本记录后同步维护核对表”，未提供脚本路径/命令/输出位置。原稿撰写时 `audit/` 仅有空 `logs/`；终稿复核时 `audit/logs/` 已有 verify 生成的构建/测试日志（其中无“两包 CRC/133+26 预览”记录），本代理未写入任何业务文件。
- 数字核对：**133** 与 Atlas 实测一致（119 主点位 + 14 备用点位，`Assets/Atlas/atlas.json` 解析）；**26** 与当前 `field-notes.json` 的 22 条不符（见 DOC-F1），也不等于旧 26 条套在当前 release 中的实际数量。50 张底图、19 套布局每套 7 个唯一 itemKey 已实测成立（见“已核对一致项”）。
- “两包”所指的候选源码包/比对对象未在 `docs/先读我.md:30-31` 或 `docs/changes.diff` 中命名/附哈希；`archive/` 中能看到 v1.2.2 源码/审查/运行包与 `old-RC1`，但无 1.2.3 候选源码包或 CRC 记录。
- “未做浏览器视觉验收”本身是诚实的范围说明；问题在于同一句中的数量已过期且无产物可复核。

**影响**

- “独立检查已完成”给读者以已验证 133+26 的印象，但其中 26 是旧数据，且脚本/日志不可得；审计无法复现这些检查，也无法判断预览计数对应的是哪个版本。
- 若后续以该句作为验收签字依据，会与当前 22 条数据/测试断言冲突（与 DOC-F1/DOC-P1 叠加）。

**修复建议**

- 将核验脚本/命令/输出日志（或可复现的测试断言）纳入 `tests/` 或 `docs/verification/`，并在 `先读我`/1.2.3 测试报告中写明可执行的命令与基线哈希；把预览计数更新为实际（133 主+备点位 + 22 条笔记，必要时按页拆分）。
- 明确“两包”的标识（文件名/SHA-256/来源），或删去无法复核的表述，改为“待 verify 实测”。

**置信度**：高（对缺失/数字不符直接可验证；对“两包”具体所指仅指出未定义）。

---

### DOC-P5 [Medium] 批量失效链接、缺失历史报告、缺失回退备份 Backups/、缺失预览图目录

**证据（逐条 `Test-Path` 结果均为 False）**

- `README.md:7` → `OPTIMIZATION_REPORT_V1.2.1.md`；`:8` → `PERFORMANCE_V1.2.1.md`；`:9` → `V1.2.0_ACCEPTANCE_REPORT.md`；`:11` → `VERIFICATION.md`；`:12` → `TESTING.md`；`:13` → `F7_FIX_REPORT.md`；`:15` → `samples/previews-20261218/`；`:79` → `Backups\before-V1.2.2-20261219\`。
- `CHANGELOG.md:35` → `V1.2.0_ACCEPTANCE_REPORT.md`；`:85` → `F7_FIX_REPORT.md`；`:145` → `TESTING.md`、`VERIFICATION.md`。
- `docs/DEVELOPMENT.md:60` → `../TESTING.md`、`../VERIFICATION.md`。
- `docs/ATLAS_INTEGRATION.md:3` → `../V1.2.0_ACCEPTANCE_REPORT.md`。
- `TEST_RESULTS_V1.2.2.md:4` → `Release\GhostOverlay\`、`GhostOverlay-v1.2.2-win-x64.zip`（工作区均无：不存在 `Release\GhostOverlay\` 目录，`Test-Path Release` 仅大小写不敏感命中 `release/` 本身；`GhostOverlay-v1.2.2-win-x64.zip` 只在 `archive/GhostOverlay-v1.2.2/` 下）；`:5` → `Backups\before-V1.2.2-20261219\`；`:132` → `PERFORMANCE_V1.2.1.md`。
- `DATA_SCHEMA.md:3` → `Backups/legacy-*`；`:20` → `Assets/Atlas/README.md`（另见 DOC-F4）。
- 工作区根目录无 `Backups/`、`samples/`、`VERIFICATION.md`、`TESTING.md`、`F7_FIX_REPORT.md`、`OPTIMIZATION_REPORT_V1.2.1.md`、`PERFORMANCE_V1.2.1.md`、`V1.2.0_ACCEPTANCE_REPORT.md`、`CHANGES_V1.2.1.diff`、`FILE_SIZES_V1.2.1.csv`。
- 归档内核对：`archive/GhostOverlay-v1.2.2/Archive/GhostOverlay-Source-v1.2.2.zip`（132 条目）、`GhostOverlay_Review_V1.2.2.zip`（131 条目）、`GhostOverlay-v1.2.2-win-x64.zip`（328 条目含目录）中均未找到上述 8 个缺失报告/目录名（仅 v1.2.2 归档含 `CLEANUP_REPORT.md`）。因此这些报告/备份在本工作区与归档中都无法恢复引用。

**影响**

- 断链使读者无法读到 CHANGELOG/README 所依赖的历史验收、性能、F7 修复与测试边界说明；这些链接出现在当前入口文档中，不是纯历史脚注。
- 回退方法（README:79 指向 `Backups\before-V1.2.2-20261219\`）不存在；虽然 `archive/GhostOverlay-v1.2.2/` 存有 V1.2.2 源码与 ZIP（实测 SHA `D5E0…`），但没有文档说明它就是回退备份，且缺少 V1.2.1 旧备份。用户按 README 无法执行回退。
- 预览图目录缺失，README 承诺的离线渲染预览无法查看；测试 20（`Program.cs:84` V2 截图输出）与 `Program.cs:61` 的 `_previewDir = samples/previews-20261218` 依赖该目录（由测试运行时创建/或失败，需 verify 确认，本代理未运行）。

**修复建议**

- 二选一：把仍应交付的历史报告/预览/备份纳入仓库或 `archive/` 可访问路径，并把链接改到真实位置；或删去/改写链接为“历史文件未随本包提供（仅存在于 V1.2.2 归档）”并给出归档路径。对 `Backups` 回退说明：改为指向实际存在的 `archive/GhostOverlay-v1.2.2/`（并写清其包含源码/旧 ZIP，不含 V1.2.1 备份），或补交 V1.2.1 备份。
- 建立链接检查（CI 或测试）扫描 `*.md` 中相对链接与 `Backups\…` 路径；发布前运行。

**置信度**：高。

---

## 5. 纯建议 / 低风险

### DOC-S1 [Low] 仓库与运行 ZIP 缺 LICENSE / 第三方声明 / 数据来源署名

**证据**

- 根目录与 `git ls-files` 无 `LICENSE`、`LICENSE.md`、`NOTICE`、`THIRD_PARTY_NOTICES*`；运行 ZIP 326 条目仅运行时/`GhostOverlay`/`Data`/`Assets`/`zh-Hans`，无任何 `.md/.txt` 许可或说明（只读清单实测；禁止内容检查 `forbidden=0` 只针对 docs/tests/portable 等，不含许可）。
- 项目对外分发物 `GhostOverlay-v1.2.3-win-x64.zip` 含：50 张 `Assets/Atlas/base/**/*.png` 中文分区图（游戏地图/房间名派生——README:52/54、ATLAS_INTEGRATION:6 自述来源为 Atlas 包/GhostOverlay-Maps-ZH-1.1.0.zip）、`Data/ghosts.json`（30 只鬼魂 + cardZh 中文资料）、`Data/sources.json` 122 条来源；视觉资源 `Integration/Casebook.xaml`（编译进程序集 BAML）与 `Assets/Casebook/paper.png`（作为 WPF 资源嵌入 `GhostOverlay.dll`，非 ZIP 松散文件）；以及内嵌 DLL 的 22 条 field-notes（其中 15 条 A–D 的来源全部为抖音视频，如 `Assets/Atlas/field-notes.json:135-137`、`:155-157`、`:175-177` 等；其余 7 条`钥`的 12 条来源实测为 wattle.wiki 8、dotesports 2、YouTube 1、destructoid 1；`field-notes.json` 内无 Reddit/steamcommunity 链接）。
- README:19-22 只讲功能与隐私边界，未提素材/数据许可或第三方署名；`Data/sources.json` 是机器可读来源列表，不是面向用户的许可/署名声明。

**影响**

- 若仅个人本地使用，风险有限；一旦对外分发 ZIP（README:76 称“免安装 ZIP”，先读我:14 要求“交付独立便携 ZIP”），再分发游戏派生底图/中文资料/抖音视频笔记的授权与署名义务不清晰，可能违反素材/平台条款并引发下架/索赔；也给下游用户造成“可自由再分发”的错误预期。
- 对开源/内部复用者，缺少代码许可意味着默认保留所有权利，无法合法复用（即使仓库公开可见）。

**修复建议**

- 增加 `LICENSE`（明确项目自有代码的许可/私有声明）、`THIRD_PARTY_NOTICES.md`（列出 GhostOverlay-Maps-ZH/Atlas 包、Phasmophobia/ Kinetic Games 商标与素材归属、wiki/Reddit/YouTube/抖音等来源及适用条款，说明仅引用事实性攻略信息/示意底图，不包含游戏程序/提取资源），并在 README 增加“许可与第三方声明”链接。
- 分发前确认 50 张底图与 15 条抖音笔记的再分发/引用许可；若不能确认，至少不要把来源不明确的媒体内容直接打包，或改为可点击外链/仅文字摘要并注明“待确认”。运行 ZIP 旁附 `README.txt`/`THIRD_PARTY_NOTICES.txt`（即使开发文档不入包）。

**置信度**：高（文件缺失与来源构成直接可证）；**法律必要性为中等**（取决于是否对外分发及素材实际授权，本报告不作法律结论）。

---

### DOC-S2 [Low] 离线/不联网隐私声明经静态抽查有支持，但仅存在于仓库 README，未随 ZIP 分发

**证据**

- `README.md:19-22`：首次启动不显示面板；不读/改内存、不注入、不挂钩、不模拟输入、不改游戏文件、不截图/OCR/模板/日志推断、不联网、不上传、不请求管理员、不常驻服务；不写注册表/AppData/系统目录；日志仅内存；仅当勾选“记住设置”并保存时写 EXE 旁 `portable-settings.json`。
- 对应用源码（排除 tests/archive）`git grep` 未发现 `HttpClient|WebClient|WebRequest|System.Net|Socket|Dns.|Ping|Registry.|RegistryKey|OpenSubKey|CreateSubKey|Process.Start|SendInput|OpenProcess|Write/ReadProcessMemory|SetWindowsHookEx` 等；仅发现 `DiagnosticsWindow.xaml.cs:159` `Clipboard.SetText`（用户点击复制诊断文本）和 `Services/PortableSettingsStore.cs:109-110` `File.WriteAllText/Move`（写入 `GetConfigPath` = `AppContext.BaseDirectory/portable-settings.json`，`:30-31`）。`Services/AppLogger.cs:13,41-52` 为内存 `Queue<LogEntry>` + `Debug.WriteLine`，无磁盘日志。
- 运行 ZIP 清单中无任何 README/PRIVACY/许可文本；用户解压后看不到上述隐私承诺。

**影响**

- 静态抽查支持“不联网/不写注册表/日志仅内存”的主要声明（不是运行时网络抓包/进程监控的完整证明，运行时行为仍以实测为准）；没有发现 README 隐私描述与实际源码明显矛盾。
- 但作为对外分发的 ZIP，缺少随包隐私/离线声明，用户无法在无仓库 README 的情况下获知数据流（仅便携配置写盘、剪贴板诊断复制）；若未来加入更新检查/遥测将无声明承接。

**修复建议**

- 在运行 ZIP 内放一份简短 `README.txt`（启动/快捷键/配置位置/卸载=删除目录）与 `PRIVACY.txt`（不联网、不收集、仅用户主动保存时写 EXE 旁配置、诊断复制到剪贴板）；或发布页显著位置放同一声明。保持声明与源码行为一致，并在发布检查中验证 ZIP 不含遥测/网络调用。

**置信度**：高（源码静态抽查与 README 对照）；**不构成运行时安全认证**。

---

### DOC-S3 [Info] ZIP 条目使用反斜杠分隔符，跨平台解压工具兼容性有限

**证据**

- 只读 `ZipArchive` 清单显示条目名为 `GhostOverlay\GhostOverlay.exe`、`GhostOverlay\Assets\Atlas\base\...`（反斜杠），而非 ZIP 规范的 `/`。这来自 `publish.bat:29` 调用的 Windows PowerShell `Compress-Archive`（5.1 的已知路径分隔行为；本机脚本 `powershell` 而非 `pwsh`）。
- 326 个文件条目、50 张 PNG、7 个 Data、17 个 zh-Hans 等均能在 Windows 资源管理器/7-Zip 下正常解压；目标平台 Windows 10/11 x64（README:3）时兼容性风险低。

**影响**

- 非 Windows 工具、部分跨平台解压器/CI 工具可能把 `GhostOverlay\...` 当作含反斜杠的扁平文件名，导致解压目录错误；当前目标 Windows 用户基本不受影响，故为 Info/Low。

**修复建议**

- 若希望 ZIP 可移植，改用 `System.IO.Compression.ZipArchive` 显式以 `/` 创建条目（或 PowerShell 7 的 `Compress-Archive`，其使用 `/`），或在 README 标注“仅 Windows 资源管理器/7-Zip 解压”；发布脚本可加一条 ZIP 条目名不得含 `\` 的自检。

**置信度**：中（ZIP 清单与脚本直接可见；未逐一测试非 Windows 解压器）。

---

### DOC-S4 [Info] 新文档不可发现与维护建议

**证据**

- 在 `*.md/*.cs/*.csproj/*.bat` 中搜索 `先读我|地图核对|changes.diff|field-notes`：跟踪文件中只有 `GhostOverlay.csproj:48` 命中（`git grep` 不搜索未跟踪文件）；未跟踪的 `docs/先读我.md:31` 与 `docs/changes.diff` 自身另行命中；README/CHANGELOG 没有指向 `docs/先读我.md`、`docs/地图核对.md` 的链接。README:14 只链接 `docs/ATLAS_INTEGRATION.md`（且称其 V1.1.0 历史文档）。
- README:15 的预览图目录、:5-13 的报告链接多处失效（DOC-P5）；版本/计数/哈希在 README、CHANGELOG、TEST_RESULTS_V1.2.2、FILE_SIZES、publish.bat、csproj 多处手工重复，已发生漂移（DOC-V1/V2、DOC-P3）。

**影响**

- 新接手者从 README/CHANGELOG 出发看不到 1.2.3 的真实交接信息（它们 untracked 且未链接），只能看到“V1.2.2 最新”；这解释了为何旧报告会被当作当前状态。
- 手工维护多处数字/哈希极易再次漂移（本次已出现 26/22、62/63、V1.2.2/1.2.3、Release/ 路径三套）。

**修复建议**

- README 顶部加“当前版本与交接”链接到 1.2.3 交接单/核对表/测试报告；版本号只从 `GhostOverlay.csproj` 单点定义（或脚本生成 docs 表格）。
- 增加轻量 CI/脚本检查：`git apply --check` diff；README/CHANGELOG 版本与 csproj 一致；相对链接存在；`release/` 校验清单（文件数/大小/SHA-256）；`field-notes.json` 计数与文档/测试一致。

**置信度**：高（grep 与文件状态直接可见）。

---

## 6. 已核对且与文档一致（非缺陷，供 lead 判断“哪些声明仍可信”）

1. **版本/发布参数（1.2.3 源码侧一致）**
   - `GhostOverlay.csproj:17-20` 1.2.3/1.2.3.0/1.2.3.0/1.2.3；`publish.bat:6` `VERSION=1.2.3`；`DiagnosticsWindow.xaml.cs:90,113`、`OverlayController.cs:11,135`、`tests/.../Program.cs:62` 均 1.2.3。
   - `publish.bat:15` 的 `-c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=embedded` 与 `csproj:28-33` 的 `RuntimeIdentifier win-x64`、`SelfContained true`、`PublishSingleFile false`、`PublishTrimmed false`、`DebugType embedded`、`Deterministic true` 一致；`global.json:2-6` 要求 SDK 10.0.405/rollForward latestFeature/allowPrerelease false，与旧报告环境 10.0.405 一致（本代理未跑构建）。
   - `GhostOverlay.csproj:43` 排除 `tests/**;samples/**;Backups/**`；`:48` 内嵌 field-notes；`:55-57` 复制 Data/Atlas 到输出/发布目录。
2. **数据计数（与 README:52-57、ATLAS_INTEGRATION:25-32、database-version.json 一致）**
   - `Assets/Atlas/atlas.json` 解析：17 张地图；主楼层 46 + `alternateLayouts` 4 = 50 层；布局 19 套（17 主 + 2 替代），每套恰好 7 个不同 `itemKey`；主 `spawns` 119 + 替代 `spawns` 14 = 133 个点位；`Data/maps.json` 17 图、46 主楼层、4 替代楼层、`spawnPoints` 合计 0（与“Atlas spawns 为唯一绘制源”一致）；`Assets/Atlas/base/**/*.png` 50 张；`Data/ghosts.json` 30 只、`evidence.json` 7 项、`sources.json` 122 条、`cursed-possessions.json` `locations` 119 条；`Data/database-version.json:14-31` 的 ghosts 30/verified 26/partial 4、maps 17/13+4、floors 50、119、14、50 等与解析一致（`cursed_items.json` 结构本轮未按其键解析，未作为核验项）。
   - `field-notes.json` 实际 22 条（7`钥` + 15 `A–D`，覆盖 11 个 mapKey，全部 `gameVerified=false`，A–D 全部 `status=待验证`）；与当前测试 `Program.cs:292-296` 一致（与旧文档 26 条不一致，见 DOC-F1）。
3. **默认值/开关（与 README §二、REQUIREMENTS 默认项一致）**
   - `Models/SettingsModels.cs:38-52` 默认快捷键：`MapPanel=F6`、`GhostQuery=F7`、`NextFloor=F8`、`PauseResume=F9`、`ManualMapSelect=F10`、`ManualEndRound=Ctrl+F12`；`:16-19` `MinPercent 0.40/MaxPercent 1.20/StepPercent 0.05/DefaultPercent 0.50`；`:73` `MapPanelMode=Toggle`；`:79` `LinkPanelScale=true`；`:86` `RememberSettings=false`（默认不勾选、不写盘）。与 README:24-35、REQUIREMENTS:75、DEVELOPMENT:40 的默认值描述相符（DEVELOPMENT 的类名已过期，但数值相符）。
   - 推断：`README.md:19-22` 的离线/不写盘声明经静态抽查无相反 API（DOC-S2），运行时行为不在本报告证明范围。
4. **release ZIP 内容与运行包排除项**
   - `release/GhostOverlay-v1.2.3-win-x64.zip` 326 文件条目（1 个顶层 `GhostOverlay`；含 `GhostOverlay.exe/.dll/.deps.json/.runtimeconfig.json`、Assets、Data、zh-Hans 17 个卫星资源、50 张 base PNG、7 个 Data JSON）；无 `.md/.bat/.diff/.csv/.pdb`、tests/samples/Backups/portable-settings/atlas-adjusted/field-notes 独立文件（`forbidden=0` 匹配 README:76“运行包不含 Vector/网页/核对表/测试截图/开发文档/atlas-adjusted”的意图；README:76 的“开发文档”排除仍成立）。
   - ZIP 内 `GhostOverlay.dll` 内存扫描含 `1.2.3`、`V1.2.3`、`GhostOverlay.FieldNotes.json`、`FieldNotes`、`待验证`、`checkedThrough`、`0.21.1.0` 及 22 条笔记的标题文本；不含 `1.2.2`/`V1.2.2`、`画室画布`、`楼梯下方`。说明 release 更可能来自当前提交（最终 22 条版）而非 1.2.2 或旧 26 条候选；PE FileVersion 未解码，建议 verify 用 `FileVersionInfo` 对解压后的 exe/dll 复核。
5. **其他源码增量与 `changes.diff` 一致的要点（这些 hunk 没有过期）**
   - `OverlayController.cs:1859` 暂停文案用 `_settings.Shortcuts.PauseResume`；`:1869` 默认静默文案用 `MapPanel`/`GhostQuery`；`:1880` `mapPanel` 判断包含 `_session.MapPickerOpen`；`:674` `mapWanted` 同样包含 `MapPickerOpen`；与 `changes.diff:481-527` 对应。
   - `Services/QuerySession.cs:154-180`：`CycleFloor` 改为 `_ = SetFloor(...)`，`SetFloor` 在层变化时 `Map.ResetViewport()`（`:178`），同层直接返回 false（`:173-176`）；与 `changes.diff:528-546` 一致。
   - `Views/FloorPlanView.cs:391` 调用 `FieldNotes.Draw(...)`；`Views/MapPanelView.xaml.cs:248-252` 的空层提示/未选方案提示、`:764` `SwitchToPointFloor` 换层重置 `Zoom/Pan`；与 `changes.diff` 对应（但图例标签与 FieldNotes 绘制已升级，见 DOC-F3）。
   - `DiagnosticsWindow.xaml.cs:90,113`、`csproj:17-20,48`、`publish.bat:6-12` 与 `changes.diff` 对应。
6. **免责声明在 UI 中存在**：`Views/MapPanelView.xaml:332` 仍显示“攻略示意，未实机复核”；`Views/MapPanelView.xaml.cs:500` 对 A–D 显示“`glyph·待验证`”；`Services/AtlasOverlayLoader.cs:471,601` 仍标注 Atlas `accuracy=schematic, gameVerified=false, 未实机复核`。因此“程序内已弱化实机确定性”这点成立；缺失的是文档/验收层面对 15 条抖音待验证笔记的说明与未实机清单。

---

## 7. 实测数据与复现命令（只读）

> 以下均为本代理在 `E:\GhostOverlay` 只读执行的结果；未写入任何缓存/构建产物。PowerShell 的 `Get-FileHash` / `ZipFile.OpenRead` / `ConvertFrom-Json` / `git` 只读命令。

### 7.1 版本控制状态

```text
git status --short --branch
## main...origin/main
?? archive/
?? docs/changes.diff
?? "docs/\345\205\210\350\257\273\346\210\221.md"     # docs/先读我.md（八进制转义）
?? "docs/\345\234\260\345\233\276\346\240\270\345\257\271.md"  # docs/地图核对.md

git ls-files | Measure-Object          # 132 个跟踪文件
git log --oneline                      # e1b4b64 Add GhostOverlay V1.2.3 source and tests（唯一提交）
git check-ignore -v release/GhostOverlay-v1.2.3-win-x64.zip
  -> .gitignore:4:Release/    release/GhostOverlay-v1.2.3-win-x64.zip
git apply --check --verbose docs/changes.diff
  -> error: patch fragment without header at docs/changes.diff:438: @@ -87,7 +87,7 @@   (exit 128)
```

### 7.2 归档/交付 ZIP 哈希（Get-FileHash SHA256）

| 文件 | 字节数 | SHA-256 | 备注 |
| --- | ---: | --- | --- |
| `release/GhostOverlay-v1.2.3-win-x64.zip` | 75,893,428 | `B7E949CA12D8D3C5BC60F06587F0D303E201EB1CFDA8ABF01904AF23D5903C68` | 当前交付；326 文件条目；解压总长 173,127,875；DLL 含 22 条 A–D 文本 |
| `archive/old-RC1/GhostOverlay-v1.2.3-win-x64-RC1.zip` | 75,893,039 | `DF60E2B8801DB2B86DBBC8691DD5AC0DE9F495073FFD93A8C96D14EF5DB1A206` | RC1；326 文件条目（+2 目录，共 328 总条目）；解压总长同为 173,127,875；无文档说明 |
| `archive/GhostOverlay-v1.2.2/GhostOverlay-v1.2.2-win-x64.zip` | 75,887,409 | `D5E08B3C7EA4E8F01F5B063D7C88C2EEF7A8D0774F73E6A4FADBA7AB3121C49B` | 与 README:76 完全一致（V1.2.2） |

- ZIP 清单读取方式：`[System.IO.Compression.ZipFile]::OpenRead(path)`；条目名以 `\` 为分隔符；统计排除目录条目后 326 个文件。三枚 ZIP 总条目均为 328（326 文件 + 2 目录，目录为 `GhostOverlay\Assets\` 与 `GhostOverlay\Assets\Atlas\base\`）。`release/` 目录实际只有该 ZIP 一个文件（无解压后的 `GhostOverlay` 文件夹）。
- `DLL` 字符串为内存中 `GhostOverlay/GhostOverlay.dll`（3,801,088 字节）的 ASCII/UTF-16/UTF-8 扫描结果：`1.2.3`、`V1.2.3`、`GhostOverlay.FieldNotes.json`、`FieldNotes`、`白帐篷内`、`客厅猫箱`、`二楼医务室`、`庭院后门`、`待验证`、`checkedThrough`、`0.21.1.0` = True；`1.2.2`、`V1.2.2`、`画室画布`、`楼梯下方`、`0.21.0.1` = False。**仅字符串证据，非 PE 版本资源解析**。

### 7.3 数据计数（ConvertFrom-Json）

```text
atlas.maps                          = 17
atlas 主 floors                     = 46
atlas alternateLayouts floors       = 4      （合计 50 层）
atlas layouts                       = 19     （17 主 + 2 alternate；每个 layout 恰好 7 个唯一 itemKey）
atlas 主 spawns                     = 119
atlas 替代 spawns                    = 14     （合计 133 = 先读我:30 的 133）
Assets/Atlas/base/**/*.png          = 50
Data/maps.json maps                 = 17；floors = 46；alternate floors = 4；spawnPoints 合计 = 0
Data/ghosts.json                    = 30
Data/evidence.json                  = 7
Data/sources.json                   = 122
Data/cursed-possessions.json locations = 119
Assets/Atlas/field-notes.json       = 22 条（419 行；mapKey 出现 22 次）
  glyph: 钥=7，A=6，B=5，C=3，D=1；A–D 合计 15 条，全部 status=待验证
  涉及 mapKey 11 个
  15 条 A–D 的 checkedThrough 均为 0.21.1.0
docs/地图核对.md 数据行             = 26（钥/躲/藏/险 旧 26 条；不含 A–D）
生产资源清点（Assets 54 + Data 7 + Casebook.xaml + PanelDock.cs）= 63（V1.2.2 归档 62）
```

### 7.4 源码/测试关键行号索引

| 事实 | 位置 |
| --- | --- |
| 版本 1.2.3 | `GhostOverlay.csproj:17-20`；`publish.bat:6`；`DiagnosticsWindow.xaml.cs:90,113`；`OverlayController.cs:11,135`；`tests/.../Program.cs:62` |
| 发布参数一致 | `publish.bat:15`；`GhostOverlay.csproj:28-33`；`global.json:2-6` |
| field-notes 内嵌 | `GhostOverlay.csproj:48`；`Views/FieldNotes.cs:15-16`；`Views/FieldNotes.cs:19-22` |
| 实际 22 条断言 | `tests/.../Program.cs:292-296`（22 / 7 钥 / 15 A–D） |
| 旧 26 条断言（仅 diff） | `docs/changes.diff:697-701`（26 / 7 钥 / 4 险） |
| 实际绘制/避让/待验证标签 | `Views/FieldNotes.cs:24-54`（避让 :36-40、引线 :43）；`Views/MapPanelView.xaml.cs:498-501`（标签）；`:248-252`（提示） |
| 切层复位 | `Services/QuerySession.cs:154-180`；`Views/MapPanelView.xaml.cs:764` |
| 托盘状态文案自定义键 | `OverlayController.cs:1859,1869,1880` |
| 默认快捷键/缩放/开关 | `Models/SettingsModels.cs:16-19,38-52,73,79,86` |
| 离线/写盘边界静态抽查 | `Services/AppLogger.cs:13,41-52`；`Services/PortableSettingsStore.cs:30-31,109-110`；`DiagnosticsWindow.xaml.cs:159` |
| 已移除类仍被文档引用 | `CHANGELOG.md:27`（删 PanelUiMetrics/WindowX/Y） vs `docs/DEVELOPMENT.md:3,24,40` |
| 旧报告边界自述 | `TEST_RESULTS_V1.2.2.md:4-7,13-14,132,134-142`；`BUGFIX_REPORT_V1.2.2.md:128-135` |

### 7.5 本轮未覆盖/限制

- 未构建、未跑测试：1.2.3 的 Debug/Release 通过数与警告数、`release/` ZIP 与当前 `HEAD` 产物的字节级一致性、PE `FileVersion/ProductVersion` 的权威值，均由 verify 子代理实测确认；本报告仅指出“缺少记录、旧记录不适用、文档/源码/产物互相矛盾”。
- 未做运行时网络抓包/注册表监控/进程写入监控：DOC-S2 仅为源码静态抽查，不构成运行时安全认证。
- 未逐一验证 50 张 PNG 的 SHA-256 与 `atlas.json` 的逐张匹配（仅核对数量 50 与测试/文档声明；verify/测试可覆盖）；未解析 `cursed_items.json` 结构。
- 未对 15 条 A–D 抖音笔记的事实正确性/是否为有效躲藏点做游戏内验证（本轮也不应做）；只确认其元数据、待验证标记及与文档不一致。
- 未打开 `archive/GhostOverlay_Review_V1.2.2.zip` 等旧归档内部源码逐字节核对（仅列条目名以确认缺失报告不在其中）；未对 `release/` ZIP 做解压落地校验（只读清单 + 内存 DLL 扫描）。

---

## 8. 结论

当前工作区是一个“**源码/构建配置已升到 1.2.3，主文档停留在 1.2.2/1.1.1，唯一 1.2.3 增量说明是过期且损坏的未跟踪候选补丁，交付 ZIP 不在版本控制且与文档哈希不符，且 1.2.3 没有测试/验收/未实机记录**”的状态。最优先处理顺序建议：

1. **先确认事实源**：以 `HEAD` 的 22 条 A–D 数据 + release ZIP（DLL 已含其文本）为最终版，还是回退到旧 26 条版；同步数据/测试/文档/发布物，禁止 26/22 并存（DOC-F1/F2/F3）。
2. **重生成并验证 `docs/changes.diff`**（`git apply --check` 通过、与 `HEAD`/归档一致），并把它与 `先读我/地图核对` 一起纳入 Git；把旧报告移入历史/归档目录，修复链接与回退路径（DOC-F2/F3/P2/P5）。
3. **更新 README/CHANGELOG/REQUIREMENTS/DEVELOPMENT/DATA_SCHEMA/ATLAS_INTEGRATION 到 1.2.3**，写入当前 ZIP 的路径/大小/SHA-256（`75,893,428` / `B7E949…3C68`）与 63 项资源基线；明确 V1.2.2 报告仅历史适用（DOC-V1–V4、DOC-P3）。
4. **补 1.2.3 测试与未实机清单**（含 15 条待验证笔记的缩放/DPI/补丁有效性），并明确 release 是否在测试前构建、是否需要撤销/重发（DOC-P1）。
5. **处理交付治理**：`release/` 忽略规则、`archive/`/untracked 文档、tag、`SHA256SUMS`、RC1 与 final 区分；随后再考虑许可/第三方声明与隐私说明随包分发（DOC-P2/P3、DOC-S1/S2）。

> 终稿复核（2026-12-31）：上述结论经只读复核仍成立；DOC-P1/P3 的验证状态更新、与其他审计线的交叉印证见 §9，按优先级的修复清单见 §10。

---

## 9. 与其他审计线交叉印证（终稿复核新增，2026-12-31）

> 依据：同工作区 `audit/verification.md`（构建与发布验证，task-1，2026-12-31 已完成稿）与 `audit/correctness.md`（核心正确性，task-3，2026-12-31 文件头自标“中期保存/尚未完成最终复核”）。截至本次终稿复核，`audit/data.md`、`audit/security.md` 尚未出现，未引用。以下为对两报告结论的引用及对文档一致性的增量含义；原始命令输出见 `audit/logs/`。

| 交叉编号 | 来源（报告位置） | 对方已实证事实 | 对 docs.md 的印证/增量 |
| --- | --- | --- | --- |
| X-1 | verification.md §2.1/§2.2、V-01（:42-67、:200-207） | 当前工作区 4 条规定命令全部 exit 1：build Debug/Release 0 警告 **856 错误**（`archive/` 下 41 个旧 `.cs` 被 SDK 默认编译纳入，`csproj:43` 未排除 archive）；`git archive HEAD` 干净快照 Debug/Release 构建 0 警告 0 错误，冒烟测试 **20/20 通过**（Debug 32.5s / Release 21.2s）。 | 为 DOC-F4（csproj/发布行为描述）提供旁证并细化 DOC-P1：1.2.3 源码在干净快照上已独立实测通过，但**仓库内仍无 `TEST_RESULTS_V1.2.3.md`/未实机清单**。新增文档矛盾：`docs/先读我.md:30`“新增测试尚未在 Windows 执行”截至 2026-12-31 已与实测不符（交接单滞后）；`docs/先读我.md:7、10-11、14` 要求在“现有工程/项目根目录”直接运行测试与 `publish.bat`，按 V-01 在当前工作区会先构建失败——交接单缺“使用干净检出/移出 archive”的前提。README:77 的 20/20 仍是 V1.2.2 报告，不能直接挪作 1.2.3 记录。 |
| X-2 | verification.md V-02（:154-163、:209-213） | `publish.bat` 无任何删除/移动命令；输出到根目录 `Release-1.2.3\GhostOverlay` 与根 ZIP；已存在则 `exit /b 1`；不运行测试、不生成 SHA-256 清单；当前工作区会在 `:15` `dotnet publish` 失败；`release/` 由 `.gitignore:4` 忽略、未被跟踪。 | 完全印证 DOC-F4/DOC-P3，并把 DOC-P1 的“发布门禁”问题坐实为脚本层面无测试/校验门禁。`release/` 交付物无法由脚本刷新到同路径；脚本重打包的 ZIP 容器字节（时间戳/压缩流）也不保证与现有 `release/` 同哈希，文档不应承诺“脚本可字节复现 release/”。 |
| X-3 | verification.md §4.3/§4.4、V-03（:131-143、:215-219） | 解压后 PE：`GhostOverlay.exe`、`GhostOverlay.dll` 均 FileVersion 1.2.3.0 / ProductVersion 1.2.3；ZIP 328 总条目 = 326 文件 + 2 目录（264 dll/50 png/10 json/2 exe，17 zh-Hans）；Data/Assets 58/58 与源码哈希一致；干净 publish 326 文件集合相同、249 个 exe/dll 中 248 个哈希相同，唯 `GhostOverlay.dll` 不同（ZIP `1712F399…063F` vs clean `2200FAAA…7308`，同 3,801,088 B，50,884 字节差异；加 `PathMap` 重发布仍为 `0B114B65…6F52`）。 | 闭合 DOC-P3 原“PE 版本待 verify 复核”的悬念：release ZIP 确为 V1.2.3 构建，且数据/底图/嵌入资源/exe/运行时依赖与 HEAD 一致；同时**新增交付一致性风险**：不能证明该 ZIP 与当前 `HEAD` 逐字节等价。README/CHANGELOG/发布说明应写“数据与资源已核对/版本号 1.2.3”，不得写“与 HEAD 可复现构建一致”；需按 V-03 从干净 HEAD 重建并附校验清单。 |
| X-4 | verification.md §3.4、V-05（:102-105、:227-231） | 测试运行会在 `<projectRoot>/samples/previews-20261218` 生成 16 张 PNG；当前工作区不存在 `samples/`（verify 在临时快照中生成）；`.gitignore` 未忽略 `samples/`。 | 印证 DOC-P5：README:15 链接的预览图目录不随仓库交付，只有跑测试才生成（且会在工作区留下未跟踪文件）；文档若引用预览图需说明来源或改为交付产物。 |
| X-5 | correctness.md D-01（:20-35）与 §0（:8-16） | 独立复核 `field-notes.json` 22 条（钥7+A6+B5+C3+D1）、测试断言 `Program.cs:292-296`、旧 `changes.diff` 为 26 条（7钥+13躲+2藏+4险）；在 `%TEMP%` 副本中 Debug/Release 测试均 20/20 通过。 | 独立印证 DOC-F1/F3 与 X-1 的“干净副本 20/20”；该报告为中期稿，最终结论以其后续版本为准，本报告只引用上述已复核事实。 |

- **交叉后的 DOC-P1 状态（复核后口径）**：原文“无法从仓库判断 1.2.3 是否通过测试/无记录”仍成立（指仓库内无 1.2.3 测试报告与未实机清单）；但“1.2.3 是否通过”已有独立实测答案——**干净 HEAD 快照 Debug/Release 均 20/20、0 警告 0 错误；当前工作区因 `archive/` 污染 0 个用例执行；release ZIP 与 HEAD 的 DLL 不等价**。因此对外文档不能写“1.2.3 已由 20/20 验证并发布”而不附条件，也不能继续沿用“新增测试尚未在 Windows 执行”。
- **未纳入的线**：`audit/data.md`、`audit/security.md` 截至复核时不存在；其若后续出现，涉及数据/许可/隐私的结论可在最终汇总时与本报告 DOC-S1/S2 合并。

---

## 10. 终稿修复清单（按优先级；均为建议，本轮只读未改事实）

> 说明：以下全部是修复建议。本轮复核未改动任何 `README.md`/`CHANGELOG.md`/`REQUIREMENTS.md`/`docs/*.md`/源码/`Data`/`Assets`/`release`/配置，也未运行 `publish.bat`；清单不改变原始 18 条发现的编号与事实。

### P0 — 交付/验收前必须收口（阻断“V1.2.3 已完成”的对外表述）
1. **统一事实源为 22 条 A–D（DOC-F1/F3）**：以 `Assets/Atlas/field-notes.json`（22 条 = 7`钥` + 15 条 A–D 待验证）为准，废弃/归档旧 26 条候选；同步重生成 `docs/先读我.md`、`docs/地图核对.md`（含抖音来源链接、`status=待验证` 与 `checkedThrough=0.21.1.0`）。
2. **重生成 `docs/changes.diff` 并纳入 Git（DOC-F2/F3/P2）**：从 V1.2.2 归档到当前 HEAD 重新生成 unified diff，验证 `git apply --check` 通过，补基线哈希/commit 说明。
3. **更新 README 与 CHANGELOG 到 V1.2.3（DOC-V1/V2/P3）**：写入真实交付 ZIP `release/GhostOverlay-v1.2.3-win-x64.zip`（75,893,428 B、SHA-256 `B7E949CA…3C68`、326 文件条目/328 总条目、解压 173,127,875 B）；写明资源基线 63 项（含新增 `field-notes.json`）；写入独立实测结果（干净 HEAD Debug/Release 20/20、当前工作区因 `archive/` 失败、1.2.3 未实机清单）；把 V1.2.2 的 20/20 与报告明确标为历史。
4. **补齐 1.2.3 测试/验收与未实机清单（DOC-P1）**：提交 `TEST_RESULTS_V1.2.3.md`（或 `VERIFICATION.md`+`TESTING.md`）并引用 `audit/logs/` 证据，单列 15 条抖音待验证笔记在默认/最小缩放/150% DPI 下的可读性、避让与 0.21.1.0 补丁后有效性等未实机项；修正 `docs/先读我.md:30` 的“尚未在 Windows 执行”与 `:7/:14` 的复现步骤（注明须干净检出/移出 `archive/`）。
5. **修复发布入口与构建污染（DOC-F4/P3 + verification V-01/V-02）**：csproj 排除 `archive/**` 或将归档移出工程根；统一 `publish.bat` 输出与 `release/` 交付路径；脚本增加测试门禁与 `SHA256SUMS.txt`（版本/文件数/大小/哈希/构建时间/SDK）；按 V-03 从干净 HEAD 重建 ZIP 以消除 DLL 差异。
6. **收口交付物可追溯性（DOC-P2/P3）**：明确 `release/` 是否随仓库交付（修正 `.gitignore` 的 `Release/` 大小写误命中，或改用外部制品库+提交校验清单）；打 `v1.2.3` tag；把 `docs/先读我.md`、`docs/地图核对.md`、新 `changes.diff` 纳入版本控制；把 `archive/old-RC1/…RC1.zip` 标注为“候选，不交付”（或移出可分发表述）；不要把整个 `archive/` 提交入库。

### P1 — 文档基线/一致性修复（随 P0 同批）
7. **REQUIREMENTS 升版（DOC-V3）**：从 V1.1.1 更新到当前纸面 Casebook 主题基线，新增 1.2.3 需求条目（22 条地图附注及“不进 7 件诅咒物品计数”、切层复位、托盘自定义键、publish.bat 行为）；修正 §七 交付物/`TESTING.md` 要求与现状的差距。
8. **DEVELOPMENT / DATA_SCHEMA / ATLAS_INTEGRATION 升级（DOC-V4）**：删除已移除的 `PanelUiMetrics`/`WindowX/WindowY` 描述；补充 `Views/FieldNotes.cs`、`field-notes.json` 字段（`status/episode/timestamp/checkedThrough/sources`）、嵌入方式 `GhostOverlay.FieldNotes.json` 与“修改后需重建”要求；更新 publish.bat 描述为“拒绝覆盖、输出 `Release-1.2.3`+根 ZIP”（或按 P0 统一后的行为）；升级版本标题与日期。
9. **统一游戏版本基线说明（DOC-F5）**：在 README/DATA_SCHEMA/ATLAS_INTEGRATION 写版本矩阵：数据库/Atlas `0.21.0.1`（2026-12-17 核对），地图附注核验至 `0.21.1.0` 且 15 条仍为待验证；如更新 `Data/database-version.json` 的 `officialLatestVersionCheck`，须同步相关测试/哈希（本轮未改）。
10. **修复链接、回退路径与预览说明（DOC-P5）**：逐个处理 README:7/8/9/11/12/13/15、CHANGELOG:35/85/145、DEVELOPMENT:60、ATLAS_INTEGRATION:3、TEST_RESULTS_V1.2.2:4/5/132、DATA_SCHEMA:3/20 的断链/缺失引用；回退说明改指实际存在的 `archive/GhostOverlay-v1.2.2/`（写明不含 V1.2.1 备份）；对 `Backups\before-V1.2.2-20261219`、`samples/previews-20261218` 要么补交，要么标注“仅历史/运行测试时生成”。
11. **补可复现记录并说明构建差异（DOC-P4 + X-3）**：`先读我:30` 的“两包 CRC/共用工程比对/Node 模拟页面计数 133+26”应附脚本、对象标识与日志，计数改为实际 133 点 + 22 条笔记（或删去不可复核表述）；在 README/发布说明中说明 release ZIP 与 HEAD 的关系（数据/底图/exe/运行时一致，`GhostOverlay.dll` 未证成字节等价）。

### P2 — 建议性治理（不改变已核事实）
12. **许可与第三方声明（DOC-S1，建议）**：增加 `LICENSE`/`THIRD_PARTY_NOTICES.md` 并在 README 链接；对 50 张 Atlas 派生底图、中文资料及攻略来源（field-notes 实际来源：抖音 15、wattle.wiki 8、dotesports 2、YouTube 1、destructoid 1）确认再分发/署名义务；ZIP 旁附 `THIRD_PARTY_NOTICES.txt`。是否/如何分发由项目所有者决定，非功能缺陷。
13. **隐私/离线声明随包（DOC-S2，建议）**：在 ZIP 内加 `README.txt`/`PRIVACY.txt`（不联网、不写注册表/AppData、仅用户主动保存时写 EXE 旁 `portable-settings.json`、诊断文本仅复制到剪贴板）；放置后再做一次运行时抽查。
14. **ZIP 可移植性与可发现性（DOC-S3/S4，建议）**：如需跨平台解压，改用 `/` 分隔条目并加条目名校验；README/CHANGELOG 索引 `docs/` 下的 1.2.3 文档/交接单；增加轻量 CI/脚本检查版本号一致、相对链接存在、`git apply --check`、field-notes 计数（22/7/15）与 ZIP 校验清单、csproj 排除 `archive/`。

（报告完 · 终稿复核 2026-12-31）
