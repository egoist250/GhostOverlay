# GhostOverlay V1.2.3 综合审计最终报告

- **报告日期**：2026-12-31（Asia/Shanghai）
- **续审来源**：接续 `session-48d9b0bb-38d4-4022-b746-ddf890642ee2`，原审计因安装插件暂停，本次由 lead 重新组建子代理团队完成五路收尾并综合。
- **审计对象**：`E:\GhostOverlay` 工作区，Git `HEAD = e1b4b649228d9794fca2b6d421e33ecb3aebeec0`（唯一提交 `Add GhostOverlay V1.2.3 source and tests`），以及未跟踪的 `archive/`、`release/` 与 `docs/` 下三份交接文档。
- **审计范围**：构建/测试/发布包、安全与稳定性、核心状态机与窗口交互、数据与地图资源、文档与交付一致性。
- **只读边界**：未修改任何业务源码、测试源码、`Data/`、`Assets/`、`README.md`、`docs/` 业务文档、`release/` 或配置，未在工作区运行 `publish.bat`。工作区新增内容仅为 `audit/` 审计报告与日志；动态验证、临时脚本和重建均在 `%TEMP%` 独立副本中完成。
- **团队分工**：lead（基线恢复、独立复核、综合）＋ `verify`、`security`、`correctness`、`data`、`docs` 五路子代理；五个共享任务 `task-1`…`task-5` 均已完成。

---

## 0. 执行摘要（先看结论）

**总体判定：当前工作区验收不通过；V1.2.3 候选发布物的内容与 HEAD 基本一致，但修复 P0 项前不建议对外正式交付。**

| 判定维度 | 结论 | 核心依据 |
| --- | --- | --- |
| 当前工作区构建/测试 | ❌ **不通过（Blocker）** | 4 条规定命令全部 exit 1；Debug/Release 各 856 个编译错误，0 个测试执行。根因是未跟踪的 `archive/GhostOverlay-v1.2.2/` 41 个旧 `.cs` 被 SDK 默认纳入编译（V-01） |
| 干净 HEAD 源码质量 | ✅ **可构建、可测试** | `git archive HEAD` 快照 Debug/Release 均 0 警告 0 错误，测试均 **20/20 通过、0 失败**；lead 与 `verify` 两套独立副本结果一致 |
| 发布包与 HEAD 一致性 | ✅ **载荷来源已证成** | 按 release 内嵌 PDB 的原始 RC3 路径用 HEAD 重建，`GhostOverlay.dll` 哈希逐字节相同；释放包 326/326 文件与重建产物一致，58/58 松散 Data/Assets 一致；**原 V-03“来源未证成”疑点已更正** |
| 发布工程/可追溯性 | ❌ **未达交付门槛（High）** | `publish.bat` 不写 `release/`、拒绝覆盖、不跑测试、无校验和/清单；文档/发布物未跟踪，无 tag（V-02、DOC-P2/P3） |
| 运行数据与规则 | ✅ **核心通过，低风险口径问题** | 30 鬼魂、7 证据、17 地图、50 层、19×7 布局、133 点、50 PNG 全部核对通过；三态证据 2,187 组合 0 例外；22 条笔记（7 钥 + 15 A–D 待验证）与 release 嵌入一致；4 条 Low、1 条 Info |
| 安全红线 | ✅ **红线守住，无 Blocker/Critical** | 无内存读写/注入/挂钩/输入模拟/截图/联网/注册表或系统目录写入；但存在 **1 项 High 稳定性缺陷**（畸形 Atlas 导致启动直接退出）与 1 项 Medium（异常被吞、日志仅内存） |
| 核心交互正确性 | ⚠️ **有可复现缺陷** | 3 项 Medium（F-01/F-02 动态复现，F-03 最小化场景条件性 Medium）、2 项 Low（F-04 动态、F-05 静态） |
| 文档与交付一致性 | ❌ **严重错位（8 项 High）** | 文档仍写旧 26 条笔记（实际 22 条）、`changes.diff` 损坏且过期、README/CHANGELOG 仍为 1.2.2、1.2.3 无仓库验收记录、交付路径/哈希三套叙事、断链与许可缺口 |

### 三项必须更正/澄清的判断

1. **当前工作区构建失败不等于 HEAD 源码不可用**：失败根因是工作区里的旧版归档 `archive/` 被默认 glob 编进主工程；干净 HEAD 快照 Debug/Release 构建 0 警告、测试 20/20 通过。
2. **release 的 `GhostOverlay.dll` 差异不是源码漂移**：旧报告发现 ZIP 内 DLL 与普通临时路径重建不同（同大小、50,884 字节差异）；本次 `verify` 从嵌入 Portable PDB 取出原始构建路径 `C:\Users\Egoist\AppData\Local\Temp\opencode\GhostOverlay-1.2.3-RC3-publish\GhostOverlay\`，按该路径重建 HEAD 得到**完全相同**的 SHA-256 `1712F399…063F`；1817/1817 方法 IL 一致、60/60 PDB 文档哈希一致。根因是 `DebugType=embedded` + `Deterministic=true` 但未固定 `PathMap`；剩余风险降为 Low（路径可复现性与 PDB 路径/用户名暴露）。
3. **运行数据是 22 条，不是 26 条**：当前 `field-notes.json` 为 7 条`钥` + 15 条 `A–D 待验证`（A6/B5/C3/D1）；release DLL 逐字节嵌入当前 22 条 JSON，不含旧 26 条特征词。`docs/地图核对.md`、`docs/先读我.md`、`docs/changes.diff` 的 26 条口径均过期。

### 风险统计（按分报告编号去重后）

| 级别 | 数量 | 编号 |
| --- | ---: | --- |
| Blocker | 1 | V-01 |
| High | 10 | V-02；SEC-01；DOC-F1、DOC-F2、DOC-F3、DOC-V1、DOC-V2、DOC-P1、DOC-P2、DOC-P3 |
| Medium | 11 | V-04；F-01、F-02、F-03；SEC-02；DOC-F4、DOC-F5、DOC-V3、DOC-V4、DOC-P4、DOC-P5 |
| Low | 16 | V-03（降级）、V-05、V-06；F-04、F-05（Low–Medium 计此档）；SEC-03、SEC-04、SEC-05、SEC-06、SEC-07；DOC-S1、DOC-S2；DATA-F1、DATA-F2、DATA-F3、DATA-F4 |
| Info | 4 | D-02；DOC-S3、DOC-S4；DATA-F5 |
| **合计** | **42** | 跨报告完全重复项只计一次：D-01 并入 DOC-F1；数据报告中的 DOC-F1 并入 DOC-F1，DOC-F2 并入文档线 DOC-F4/V4/P5，DOC-F3 并入 DATA-F2。相关但视角不同的条目（如 V-02 与 DOC-P3）保留各自编号，在修复路线图中合并处理。 |

---

## 1. 团队分工与证据等级

| 工作流 | 子代理 | 共享任务 | 终稿 | 本报告采用 | 证据方式 |
| --- | --- | --- | --- | --- | --- |
| 构建/测试/发布包 | verify | task-1 | [verification.md](verification.md)（383 行） | 6 条（V-01…V-06） | 工作区/干净快照实际命令、ZIP 解包、PE/PDB/IL 元数据对比、临时副本执行 `publish.bat` 副本 |
| 安全与稳定性 | security | task-2 | [security.md](security.md)（443 行） | 7 条（SEC-01…SEC-07） | 全量静态阅读 + API 扫描 + 隔离编译的仓库源码副本对畸形 Atlas/junction/硬链接做实证 |
| 核心正确性 | correctness | task-3 | [correctness.md](correctness.md) | 6 条（F-01…F-05、D-02；D-01 并入 DOC-F1） | 中期/续审临时副本跑 20/20 既有测试 + 临时 `AuditProbe.cs` 探针调用真实 `OverlayController`/WPF 窗口，模拟游戏窗口 |
| 数据与资源 | data | task-4 | [data.md](data.md)（309 行） | 5 条（DATA-F1…F5；文档漂移并入 DOC-*） | Python/Pillow/numpy 脚本全量校验、ZIP CRC/字节嵌入、人工查看临时对照图 |
| 文档与交付 | docs | task-5 | [docs.md](docs.md)（697 行） | 18 条（DOC-*） | 只读重取文件/哈希/链接/计数，逐项复核并修正首批 7 处细节 |

所有子代理均已标记对应共享任务完成，且 `git diff` 为空（tracked 业务文件零改动）；`git status` 新增仅为 `?? audit/`。

---

## 2. Lead 独立交叉复核

在等待子代理期间，lead 在**不同临时目录**独立执行了关键验证，结果与 `verify`/`data`/`docs` 一致：

| 复核项 | 结果 | 证据 |
| --- | --- | --- |
| 编译项污染 | `Compile` 共 79 项，其中 `archive/` 41 项（如 `archive\GhostOverlay-v1.2.2\App.xaml.cs`） | `dotnet msbuild GhostOverlay.csproj -getItem:Compile` |
| 干净 HEAD 构建与测试 | Debug 构建 0 警告 0 错误；Debug 测试 20/20、Release 测试 20/20（exit 0），生成 16 张预览 PNG 于临时目录 | `%TEMP%\go-lead-v123` 快照（`git archive HEAD`）；日志存 [lead-clean-verification.log](logs/lead-clean-verification.log) |
| 文档补丁可用性 | `git apply --check docs/changes.diff` exit 128：`patch fragment without header at docs/changes.diff:438` | 直接命令 |
| 地图笔记计数 | `field-notes.json` 22 条：`钥=7, A=6, B=5, C=3, D=1` | Python 解析（控制台展示中文乱码不影响 UTF-8 数据；详见 docs/data 报告） |
| release 包 | 75,893,428 B；SHA-256 `B7E949CA12D8D3C5BC60F06587F0D303E201EB1CFDA8ABF01904AF23D5903C68` | `Get-FileHash` |
| 预览图抽检 | 查看 4 张离线预览（正常高中 F1、受限高中左侧 F1/右侧 F2、1920×1080 布局），编号/图例/高亮无明显截断或压盖 | 临时快照 `samples/previews-20261218/`；不替代实机与全量视觉验收 |
| V-03 复核 | 阅读 `verify` 的 PDB/IL 证据与日志：原始 RC3 路径重建 DLL 与 release 哈希相同、326/326 文件一致 | `audit/logs/v03-*`、[verification.md](verification.md) §4.4 |
| 业务文件只读 | `git diff` 为空；未修改 `archive/`、`release/`、`Data/`、`Assets/`、源码或文档 | `git status --short` |

---

## 3. 综合发现（按严重级别排序）

> 说明：以下为去重后的统一编号视图，保留各分报告原始 ID；完整触发条件、行号与复现命令见对应分报告。修复建议均为审计建议，本次未实施。

### 3.1 Blocker（1）

**V-01｜当前工作区 `archive/` 污染编译，4 条规定命令全部失败（工作区级）**
- **证据**：当前工作区 `dotnet build` Debug/Release 均 0 警告 **856 个错误**、冒烟测试 0 用例执行（exit 1）；`GhostOverlay.csproj:43` 的 `DefaultItemExcludes` 仅排除 `tests/samples/Backups`，未排除 `archive`；`Compile` 79 项中 41 项来自 `archive/GhostOverlay-v1.2.2/`；`git archive HEAD` 快照不含 `archive/`，构建与 20/20 测试通过。
- **影响**：开发者按 [`docs/先读我.md`](../docs/先读我.md) 在本工作区运行命令先撞 856 个错误；`publish.bat` 在工作区会在第 15 行失败；干净 clone 不受影响。
- **修复**：`DefaultItemExcludes` 增加 `archive\**`（或把归档移出工程根目录）；发布/CI 前以干净导出目录构建并检查 `git status`。
- **详情**：[verification.md](verification.md) §2、§7 V-01；日志 `audit/logs/build-debug.log`、`recheck-workspace-*.log`。

### 3.2 High（10）

**V-02｜`publish.bat` 输出与已交付 `release/` 脱节，无测试门禁/校验和/清单**
- **证据**：脚本输出到仓库根 `Release-1.2.3\GhostOverlay\` 与根目录 ZIP；已存在即 `exit /b 1`；**无任何删除/移动命令**（不会清空 `release/`）；不跑测试、不生成 SHA-256/清单；版本号在脚本与 csproj 双写。临时干净副本实测：首次生成 326 文件/328 条目 ZIP，二次运行 exit 1 且 ZIP mtime 不变；现有 `release/` 包不被脚本刷新，且被 `.gitignore:4` 的 `Release/` 忽略。
- **影响**：修复源码后可能交付仍是旧包；同版本号多二进制；下载者无法校验包与提交对应关系。
- **修复**：统一发布输出目录与命名并原子更新 `release/`；发布前强制 Debug/Release 测试；生成 `SHA256SUMS`/发布清单（版本、commit、SDK、时间、文件数/大小）；版本单一来源。
- **详情**：[verification.md](verification.md) §5.1、§7 V-02；日志 `audit/logs/recheck-publish-bat-copy.log`。

**SEC-01｜畸形 Atlas / atlas-adjusted 结构触发启动期未处理异常，所有模式整体退出**
- **证据**：隔离工程用仓库源码副本实测，仅改一处 JSON 即触发：`atlas.json` 的 `legend:null` → `AtlasOverlayLoader.cs:89`；`maps:null` → `:131`；`maps[0]=null` → `:133`；`aliases/sources/alternateLayouts:null` → `:297/:312/:342`。adjusted 路径 `maps[0]=null` → `:708`、`legend[0]=null` → `:716`、`alternateLayouts[0]=null` → `:846`、`spawns[0]=null` → `:848`；主包重复 key + adjusted → `:688` `ArgumentException`；adjusted 图片被占用 → `:804` `IOException`。`GameDataRepository.cs:245/270` 未捕获，`App.xaml.cs:45` 在模式分支前调用 `Load`，故 `--preview`/`--ghost-query`/`--diagnostics` 一并启动失败。相邻正常项：纯语法错误、仅主包重复 key、主包 legend/floor/spawn 元素 null 等已有防御并正常降级；原“重复 map key 全部崩溃”候选已驳回。
- **影响**：本地数据文件写坏/冲突/第三方打包即可让整个应用（含只读查询与诊断）无法启动，只弹通用“启动失败”；无提权/代码执行/数据外传，安全利用面 Low，稳定性 High。
- **修复**：`GameDataRepository.Load` 对 `Apply`/`ValidateAdjustedCompatibility` 异常隔离并回退；加载器入口 `??=` 归一化集合、循环跳过/拒绝 null 元素；`ValidateAdjustedCompatibility` 用显式循环替代 `ToDictionary`；`ComputeSha256` 捕获 IO/权限异常；补畸形夹具回归测试。
- **详情**：[security.md](security.md) SEC-01（含 15 个变体实测表）。

**DOC-F1｜地图笔记/核对表写 26 条旧分类，当前数据与 release 是 22 条（7 钥 + 15 A–D 待验证）**
- **证据**：当前数据 22 条（419 行；`A6/B5/C3/D1`，15 条全部 `status=待验证`、`checkedThrough=0.21.1.0`、`gameVerified=false`）；测试断言 22/7/15；release DLL 逐字节含当前 22 条 JSON、旧 26 条特征词全不命中。旧文档：`docs/地图核对.md:7-32` 26 行（7 钥/13 躲/2 藏/4 险，含重复行、仅 7 条钥与当前匹配、15 条 A–D 无一入表）；`docs/先读我.md:21/27/30` 仍描述“四个险”“柳树街画室”“133+26”；`docs/changes.diff` 旧 JSON 为 26 条。
- **影响**：按文档验收会去核对不存在的“躲/藏/险/画室/楼梯下方”，完全漏验实际渲染的 15 条 A–D 待验证笔记；文档/数据两套事实源。归并 D-01 与数据线 DOC-F1。
- **修复**：以 `field-notes.json` 为唯一事实源重生成 `地图核对.md`（含坐标/哈希/状态/来源），更新 `先读我.md` 删除旧 26 条验收项；加“文档计数=JSON 计数=22/7钥/15待验证”CI 检查。
- **详情**：[docs.md](docs.md) DOC-F1；[data.md](data.md) DOC-F1/E-04…E-12；[correctness.md](correctness.md) D-01。

**DOC-F2｜`docs/changes.diff` 文件头损坏，`git apply --check` 失败，不可应用**
- **证据**：719 行 diff 第 436 行把 `--- a/DiagnosticsWindow.xaml.cs` 粘在 `+]` 后；`git apply --check` exit 128（`patch fragment without header at :438`）。
- **修复**：从干净的 1.2.2 → 1.2.3 基线重新生成 diff 并纳入 CI `git apply --check`；旧候选 diff 归档并标注废弃。
- **详情**：[docs.md](docs.md) DOC-F2。

**DOC-F3｜`docs/changes.diff` 的代码/测试 hunk 落后于当前 1.2.3 源码与断言**
- **证据**：diff 中 `FieldNotes.cs` 为旧 43 行（仅简单跳过，无避让/引线），当前实现 55 行（24 步避让、引线、边界检查）；旧测试断言 26/7/4 险，当前 `Program.cs:292-296` 断言 22/7/15；图例标签/`MapPanelView` 也不同。
- **影响**：按 diff 合并/评审会把数据与实现回退到旧 26 条候选，与当前 HEAD、测试、release 全部冲突。
- **修复**：重生成并逐段校验 diff；明确旧 26 条是否废弃并归档，禁止新旧并存。
- **详情**：[docs.md](docs.md) DOC-F3；[correctness.md](correctness.md) D-01。

**DOC-V1｜README 标题/交付摘要仍停留 V1.2.2，所述 ZIP 哈希实为旧归档包**
- **证据**：`README.md:1,71-79` 写版本 1.2.2、ZIP 名/大小/SHA-256 `D5E0…C49B`、20/20、62 项资源基线；该哈希实测与 `archive/GhostOverlay-v1.2.2/` 内旧 ZIP 一致。当前 1.2.3 包（75,893,428 B / `B7E949…3C68`）无记录；资源基线已为 63 项（新增 `field-notes.json`）。
- **影响**：用户按 README 下载/校验对不上包；维护者误以为当前是 1.2.2。
- **修复**：README 升 1.2.3，写真实包路径/大小/哈希、22 条笔记、63 项资源、实测基线及未实机清单。
- **详情**：[docs.md](docs.md) DOC-V1。

**DOC-V2｜CHANGELOG 最新只到 V1.2.2，完全没有 V1.2.3 条目**
- **证据**：`CHANGELOG.md:1` 起最新版本仍 1.2.2；未记录 field-notes、切层复位、托盘提示、发布参数等 1.2.3 变更。
- **修复**：补 1.2.3 条目并说明 22 条 A–D 待验证语义、已知问题与验证记录。
- **详情**：[docs.md](docs.md) DOC-V2。

**DOC-P1｜仓库仍无 1.2.3 可核验测试/验收记录与未实机清单；旧 1.2.2 的 20/20 被当作当前依据**
- **证据**：`docs/先读我.md:30` 自述“新增测试尚未在 Windows 执行”，旧 `TEST_RESULTS_V1.2.2.md` 仅适用旧版；仓库无 1.2.3 测试结果文件；15 条抖音待验证笔记不在任何未实机清单。**本次审计补充**：干净 HEAD 快照 Debug/Release 各 20/20 通过（lead/verify 独立复跑），当前工作区因 V-01 无法运行；但仓库内仍缺正式验收记录，release 构建早于本次验证。
- **修复**：提交 `TEST_RESULTS_V1.2.3.md`（命令、环境、20/20 摘要、16 预览图说明、未实机项含独占全屏/真实 Alt+Tab/托盘/多屏 DPI/真实游戏；15 条 A–D 待验证及版本 0.21.1.0）；同步更新验收清单。
- **详情**：[docs.md](docs.md) DOC-P1；[verification.md](verification.md) §3。

**DOC-P2｜三份 1.2.3 文档与 `archive/` 未跟踪，`release/` 被忽略，唯一 ZIP 不在 Git，无 tag/校验清单**
- **证据**：`git ls-files archive`、`git ls-files release` 为空；`.gitignore:4` 的 `Release/` 在 Windows 大小写不敏感匹配 `release/`；`docs/changes.diff`、`docs/先读我.md`、`docs/地图核对.md` 未跟踪；HEAD 仅单提交，无 tag、无 `SHA256SUMS`。`audit/` 为本次新增未跟踪目录。
- **影响**：clone/CI 拿不到 1.2.3 文档与发布包；版本与二进制无绑定，无法审计/回滚。
- **修复**：治理归档与发布物（track 文档/清单/校验和，发布包走 Release 资产或受控存储并记录 SHA-256），打 tag，记录 commit/构建号。
- **详情**：[docs.md](docs.md) DOC-P2；[verification.md](verification.md) §1/§4。

**DOC-P3｜交付路径/哈希三套叙事；1.2.3 ZIP 无正式记录，`publish.bat` 不能复现 `release/`；RC1 与 final 同版本双哈希无说明**
- **证据**：README 写 `Release\GhostOverlay` + v1.2.2 ZIP；脚本实际输出根目录 `Release-1.2.3` 与根 ZIP；实际交付只有 `release\GhostOverlay-v1.2.3-win-x64.zip`（SHA `B7E949…3C68`）；`archive/old-RC1/…RC1.zip` 同为 326 文件但哈希不同（`DF60E2…A206`，75,893,039 B）无说明。PE 版本 1.2.3.0/ProductVersion 1.2.3 已核实。
- **修复**：统一发布位置/命名/哈希清单，明确 RC1 与 final 差异并归档；发布说明记录真实路径与 SHA-256。
- **详情**：[docs.md](docs.md) DOC-P3；[verification.md](verification.md) §4.1/§5.1。

### 3.3 Medium（11）

| 编号 | 综合发现与证据 | 影响/修复要点 |
| --- | --- | --- |
| **V-04** | 仓库无 CI、无 `Directory.Build.*`/`.editorconfig`/静态分析、无 `TreatWarningsAsErrors`；clean build 0 警告仅 SDK 默认分析。 | V-01 这类工作区污染与发布脱节无法自动拦截；建议最小 CI：干净检出→SDK 校验→Debug/Release 构建与冒烟→clean publish→内容/哈希清单。 |
| **F-01** | 无游戏时托盘打开鬼魂窗→暂停（隐藏）→恢复后窗口仍隐藏，再点托盘才重现（动态探针 6 步）；根因 `OverlayController.cs:1490-1498` 恢复分支仅在有快照时 `SyncWindowVisibility`，`:236-239` 无游戏分支只隐藏不恢复；既有测试只测有游戏快照。 | Medium；恢复时按工作区回退 `ShowGhostWindow(..., activateForInteraction:false)` 或让无游戏 Tick 恢复已创建窗口；补“无游戏托盘+暂停/恢复”测试。 |
| **F-02** | 设置/选图模态对话框打开期间 `_dialogOpen` 分支不计算前台许可；Alt+Tab 到其他应用时 Topmost 鬼魂/地图面板仍可见并压在其它应用之上（真实 WPF 探针：其它应用前台时 ghostVisible=True/mapVisible=True，关闭对话框后立刻 False；z-order panel=13/dialog=14/other=56，均在其他应用之上）。 | Medium；对话框/面板前台时允许实时预览，其它应用前台时调用 `SyncWindowVisibility(false)` 并保留状态；Topmost 对话框 `ShowInTaskbar=False` 也需处理；补“对话框打开+Alt+Tab”测试。 |
| **F-03** | 游戏最小化（含独占全屏失焦被最小化）且本应用面板在前台时，`Tick:247-258` 因 `clientBox==null` 无条件 `HidePanels()`；与 `IsForegroundAllowed:409-413`、`Program.cs:600-606` 单测断言矛盾；动态模拟最小化窗口复现隐藏、恢复后重现但不重新取得焦点。 | 条件性 Medium；若真实游戏独占全屏触发最小化则 F7 主功能失效，应升 High。修复 Tick 顺序：先判前台归属，本应用窗口前台时保留可见（不重排/不写回异常尺寸）；补 Tick 级最小化用例。 |
| **SEC-02** | `App.xaml.cs:195-199` 对所有 Dispatcher 异常无条件 `e.Handled=true`；`AppLogger.cs:19-20,41-53` 只存 `ex.Message`、无堆栈/内部异常、退出即丢；`DiagnosticsWindow` 不展示；`OverlayController.cs:164-192` 按消息字符串去重并在任意 Tick 异常时隐藏两侧面板。 | Medium；异常被静默化，状态可能半更新后持续失败、用户无提示。修复：记录完整异常与堆栈、限频提示/持续失败显式报错或有序退出、诊断窗口展示日志、补 UI 异常测试。 |
| **DOC-F4** | `DEVELOPMENT.md` 称 `publish.bat` 清空旧 Release/ZIP，与脚本“已存在即 exit 1、无删除”相反；`DATA_SCHEMA.md:20` 列出的 `Assets/Atlas/README.md` 不存在。 | Medium；更新文档与发布说明；删除/补建 Atlas README 并核对 CHANGELOG:97。 |
| **DOC-F5** | 目标游戏版本双基线未说明：数据库/图集统一 `0.21.0.1`，15 条笔记 `checkedThrough=0.21.1.0`；`database-version.json` 仍写最新官方版本 0.21.0.1。 | Medium；在数据规范/README/未实机清单明确“数据库 0.21.0.1；社区笔记截至 0.21.1.0、待验证”，或统一升级版本基线并重验。 |
| **DOC-V3** | `REQUIREMENTS.md` 仍为 V1.1.1，暗色仪器风要求与现行纸面 Casebook 主题冲突；交付物/未实机清单要求未落地。 | Medium；需求文档升版或明确历史声明，补 1.2.3 终验口径，避免验收依据自相矛盾。 |
| **DOC-V4** | `DEVELOPMENT/DATA_SCHEMA/ATLAS_INTEGRATION` 停在 1.1.x/1.2.0，未覆盖 1.2.3 `FieldNotes`、`field-notes.json` 的 22 条/嵌入/待验证语义及版本。 | Medium；同步架构/数据/图集文档到 1.2.3；新增 field-notes 小节与维护规则。 |
| **DOC-P4** | `先读我` 声称的“两包 CRC、共用工程文件比对、Node 预览逐页计数 133+26”无脚本/日志可复现，且 26 与 22 不符。 | Medium；补可复现脚本与日志，计数改为 133+22；或将声明降级为历史说明。 |
| **DOC-P5** | 批量失效链接：README 7 处（`:7/8/9/11/12/13/15`）及 CHANGELOG/DEVELOPMENT/ATLAS 若干引用；`Backups/`、`samples/`、历史报告缺失；旧报告不在归档 ZIP 内。 | Medium；修复/移除死链，补交报告或说明历史不可得；预览图目录说明清楚。 |

### 3.4 Low（16）

| 编号 | 综合发现与证据 | 修复建议 |
| --- | --- | --- |
| **V-03** | 原 Medium → **已定位降级**：release DLL 与普通临时路径重建不同仅因绝对源码路径进入嵌入 PDB；按原始 RC3 路径重建 HEAD 字节相同（1712F399…），1817/1817 IL、60/60 文档哈希一致。剩余 Low 为可复现性依赖绝对路径、无 commit/构建标识。 | 固定 `PathMap`/CI 路径，记录 commit 与构建清单，重新从干净环境发布；不要再用“来源未证成”描述该包。 |
| **V-05** | 测试为桌面耦合自定义控制台运行器（非 xUnit/TRX），写 `<项目根>/samples/previews-20261218` 16 张 PNG；`GHOSTOVERLAY_ONLY` 会静默跳过未匹配用例且仍打印“通过 N 项，失败 0 项”。 | 输出改临时/受控目录并加入 `.gitignore`；过滤模式明确打印跳过数/非零退出；分层纯逻辑测试与桌面测试，输出机器可读结果。 |
| **V-06** | 发布 DLL 含 51,111 B 嵌入 Portable PDB（包内无独立 `.pdb`），暴露用户名 `Egoist`、`Temp\opencode`、`GhostOverlay-1.2.3-RC3-publish` 与 13 个 obj 生成路径；无 SourceLink/commit 标识。 | 对外发布改 `DebugType=none/portable` 并控制 PDB；若保留诊断符号则固定 PathMap、去除本地用户名路径并声明。 |
| **F-04** | 游戏运行但最小化时从托盘打开鬼魂查询：窗口立即显示并尝试激活（show=3），下一次 Tick 因 `clientBox==null` 立即隐藏（hide=3），状态保留；与 F-03 同源。 | `OpenGhostQueryFromTray` 区分“无游戏”和“游戏最小化/无客户区”；后者不显示/不抢焦点，待恢复后由可见性同步显示。 |
| **F-05** | `--ghost-query` 独立模式 `OpenStandaloneSettings` 保存后只重赋形参 `settings`，调用方闭包仍持旧对象；同次运行二次打开设置显示旧值，取消会回退旧缩放（静态高置信，未动态启动 App）。 | 把设置保存为字段或由调用方回写捕获变量；补“保存→再次打开→取消”离线测试。 |
| **SEC-03** | `PathSafety.cs:16-39` 仅词法前缀；实测根内 junction 指向根外时 `TryResolveUnderRoot` 返回 True 并可读外部文件；`..`/绝对路径已正确拒绝。 | 解析最终真实路径并拒绝重解析点/链接，或限定允许根；纵深防御，前置条件为本地可写目录。 |
| **SEC-04** | `PortableSettingsStore.cs:107-110` 固定 `.tmp` 名 `File.WriteAllText` 跟随链接；实测硬链接可覆盖外部 `victim.txt` 内容为配置 JSON；`Local\` 互斥不覆盖跨会话/并发保存。 | 唯一临时文件 + `CreateNew` + 拒绝链接/重解析点；写前校验目标；并发时合理失败回退。 |
| **SEC-05** | `WindowFocusService` 实际调用 `AttachThreadInput`、`ShowWindow(SW_RESTORE/SW_SHOW)`、`BringWindowToTop/SetForegroundWindow/SetFocus`、`ClipCursor(NULL)`；不违反需求枚举禁令，但“零游戏侵入/不修改游戏窗口”措辞过宽；焦点归还检查与调用间窄竞态。 | 文档精确表述“仅只读按键/窗口查询与焦点归还”；核对焦点操作竞态并加注释/测试。 |
| **SEC-06** | `GameWindowTracker` 仅按进程名 `Phasmophobia` + 最大可见顶层窗口选择，无路径/签名校验；缓存 `IsWindow+PID` 能防常见句柄复用，但同名本地进程可误认。 | 增加可执行路径/签名校验或可配置白名单；至少记录匹配到的进程路径供诊断。 |
| **SEC-07** | `SettingsValidator.Validate` 对 `Shortcuts==null` 在 `UserSettings.Clone()` 抛 NRE（隔离工程实测）；当前便携配置加载经 `ToSettings` 已安全回退，属潜在 API 缺陷。 | 校验入口先判空并返回明确校验错误，不抛异常；补空对象测试。 |
| **DOC-S1** | 仓库与运行 ZIP 无 LICENSE/NOTICE/THIRD_PARTY_NOTICES；含 50 张游戏派生底图、122 条来源资料与抖音来源笔记。 | 对外分发前确认再分发许可，补许可/第三方声明/数据来源署名。 |
| **DOC-S2** | 离线/不联网隐私声明仅存在于仓库 README，未随 ZIP 分发。 | 在包内/发布页加入隐私与离线说明（纯建议）。 |
| **DATA-F1** | 实体共引用 128 个唯一 URL，29 个归一化后未登记在 `sources.json`：5 个 Phasmopedia 地图页、12 个 kgznmsl 图片 URL、2 个 wattle Key/Car、4 个攻略/视频 URL、6 个抖音视频（覆盖全部 15 条 A–D 笔记来源）；另有 9 个仅归一化后匹配。 | 补登记来源并统一 URL 归一化；加“实体 sources ⊆ sources.json”校验；不影响筛选/绘制。 |
| **DATA-F2** | 50 张底图仅 45 个唯一内容哈希：5 对受限/普通图层字节级相同（point_hope F2/F3、prison F1、brownstone F1、sunny F1）；`GameDataRepository.cs:342` 仍写“4 张受限版与普通版独立”。 | 文档/校验文案区分“50 图层/路径”与“45 唯一内容”并列出复用对，或重导独立图并同步哈希；归并数据线 DOC-F3。 |
| **DATA-F3** | `raiju`/`dayan` 新旧名双轨：`nameZh=雷魂/达魇` vs `cardZh.name=雷兽/达彦`；旧称仍在长详情/`PreviewWindow` 相似鬼名称出现；规范允许旧称作别名，不是数据错误。 | 展示层统一用新名/`DisplayNameZh`，旧名保留在 `aliases` 与检索；长详情改新名或标注旧称。 |
| **DATA-F4** | 拟魂提示使用搜索过滤后的 `_candidateIds`；如 orb 确认+搜索词使候选仅剩 Yurei 时提示“拟魂不在当前候选中”，易误解为证据排除（证据逻辑本身正确）。 | 提示使用不受搜索影响的证据候选集合，或文案注明“可能受搜索词影响”；补“orb+搜索词”测试。 |

### 3.5 Info（4）

| 编号 | 发现 | 说明/建议 |
| --- | --- | --- |
| **D-02** | `DiagnosticsWindow.xaml.cs:117` 写“五列日志顺序”（实际三列）；`PreviewWindow.xaml:97` 页脚仍写旧“进入调查卡车后激活”语义。 | 仅开发者/预览文案，改“三列”与纯手动说明。 |
| **DOC-S3** | ZIP 条目使用反斜杠分隔符（PowerShell `Compress-Archive`），跨平台解压工具兼容性有限。 | 可改 `ZipArchive` 正斜杠条目或说明仅 Windows 解压。 |
| **DOC-S4** | 新文档不可发现：README/CHANGELOG 未索引 `docs/先读我.md`/`docs/地图核对.md`。 | 加链接/版本/校验清单，纳入维护流程。 |
| **DATA-F5** | `sources.json` 有 4 对相同 URL（普通/受限各一条）与 28 条归一化后未被实体引用的背景来源；非缺陷。 | 标注共享页面/未引用背景，避免“122 条=122 个被引用 URL”误读。 |

---

## 4. 修复路线图

### P0 — 下次发布前必须完成并重新验收

1. **解除工作区构建阻断（V-01）**：`csproj` 排除 `archive\**` 并把归档移出工程根目录；确认当前工作区 4 条规定命令全部通过；提交前以干净导出/CI 构建。
2. **建立 22 条笔记唯一事实源（DOC-F1/F2/F3、V1/V2、P1/P2/P3/P4、D-01）**：重生成 `docs/地图核对.md`（22 条完整字段/来源/状态）、更新 `docs/先读我.md`（133+22、删旧“柳树街画室/四个险”）、重生成可 `git apply --check` 的 `docs/changes.diff`；README/CHANGELOG 升 1.2.3 并写入真实 ZIP SHA/大小/326 文件/63 项资源/测试与未实机清单；提交 1.2.3 测试验收记录。
3. **统一发布流水线与可追溯性（V-02/V-03/V-06、DOC-P2/P3）**：`publish.bat` 输出与 `release/` 统一并原子替换、发布前跑测试、固定 `PathMap`/去敏感 PDB 路径、生成 `SHA256SUMS` 与版本/commit 清单；版本号单一来源；文档与发布物纳入版本管理/发布流程；打 tag 并说明 RC1 与 final。
4. **加固启动路径（SEC-01，连带 SEC-02）**：`Load` 异常隔离/回退、加载器空值防御、`ToDictionary` 替换、哈希 IO 捕获、补畸形夹具测试；同时修异常处理与日志可观测性，避免故障静默和面板无提示隐藏。
5. **修复交互缺陷（F-01、F-02、F-03，连带 F-04）**：先修 `_dialogOpen` 前台许可、无游戏恢复显示、最小化/Tick 隐藏顺序、托盘在游戏最小化时的激活路径，并补对应自动化测试。F-03 需在真实游戏独占全屏下复测，若复现则按 High 处理。
6. **文档与质量门禁补齐（V-04、DOC-F4/F5/V3/V4/P4/P5）**：最小 CI（干净检出→构建→Debug/Release 测试→clean publish→清单校验）、同步 REQUIREMENTS/DEVELOPMENT/DATA_SCHEMA/ATLAS 至 1.2.3、说明 0.21.0.1 vs 0.21.1.0 双基线、修断链/缺失回退路径、提供可复现验证脚本与日志。

### P1 — 发布后尽快/下一补丁

- 修 F-05（`--ghost-query` 设置闭包旧值）与 F-04 体验问题；
- 路径/便携配置加固（SEC-03、SEC-04）、数据来源登记（DATA-F1）、搜索态拟魂提示（DATA-F4）；
- 测试运行器副作用/静默跳过治理（V-05）、文档许可/隐私声明（DOC-S1/S2）、S1/S2 与交付物完整性。

### P2 — 质量与维护

- 术语统一（DATA-F3）、底图唯一性口径（DATA-F2/文档）、进程匹配与措辞精确化（SEC-05/06）、空 `Shortcuts` 防御（SEC-07）、旧文案（D-02）、ZIP 分隔符/文档索引（DOC-S3/S4）、来源未引用说明（DATA-F5）。

---

## 5. 未实测与证据边界

1. **未进入真实游戏**：所有动态正确性验证使用真实 WPF 窗口 + 模拟游戏窗口（`FocusSimulator`/临时 `Phasmophobia.exe` 假窗口），未验证真实 Phasmophobia 的独占全屏失焦最小化（F-03 条件性）、真实跨进程 Alt+Tab、真实托盘点击、真实鼠标/键盘焦点与 ClipCursor；F-03 若实机复现应从条件性 Medium 升级为 High。
2. **未启动 release ZIP 内程序**：仅做只读解包、哈希/CRC、嵌入资源/版本/PE-PDB/IL 对比；未运行 ZIP 内 `GhostOverlay.exe` 做真实 GUI/游戏内验收。
3. **F-05 仅静态高置信**：未真实启动 `--ghost-query` 双开设置；未启动 `--preview`/`--diagnostics` 做视觉/文案实机验收。
4. **视觉验收有限**：lead 仅抽检 4 张离线预览图，数据线仅人工查看学校左右/灯塔/枫林/42 号临时对照图；未逐张审阅 50 底图/16 预览图，未在 150% DPI、最小缩放、多显示器实机核验遮挡。
5. **release 来源边界**：已证明 release 载荷与按原始 RC3 路径重建的 HEAD 产物 326/326 一致、DLL 字节相同；**不能证明**原始构建者、构建墙钟时间、构建机镜像，也不能证明 `release/` ZIP 的压缩字节历史上由当前 `publish.bat` 生成（原始 RC3 目录审计开始时不存在，本轮按 HEAD 新建复现路径）。`release/` 与 `archive/` 的来源仅能由仓库外流程确认。
6. **环境/安全边界**：未做 headless/CI、断网 restore、真实管理员权限/UIPI、符号链接（本机无管理员权限，未单独实测）、大型资源 DoS、第三方安全扫描；H1–H4 仅为待验证假设，不冒充漏洞。
7. **未修复任何问题**：本报告是审计交付，所有修复建议待负责人排期与授权后实施；实施后需按本文复现命令回归并更新 `audit/` 报告。

---

## 6. 交付物与复现入口

### 报告与日志

- 综合报告（本文件）：[FINAL_REPORT.md](FINAL_REPORT.md)
- 构建/发布终稿：[verification.md](verification.md)；原始及续审日志：[logs/](logs/)（含 `recheck-*`、`v03-*`、`lead-clean-verification.log`）
- 安全终稿：[security.md](security.md)
- 正确性终稿：[correctness.md](correctness.md)
- 数据终稿：[data.md](data.md)
- 文档终稿：[docs.md](docs.md)

### 关键复现命令（均已在审计中执行；修复后应重新运行）

```powershell
# 1) 工作区编译项核对（确认 archive 是否仍被纳入）
dotnet msbuild GhostOverlay.csproj -getItem:Compile

# 2) 干净 HEAD 快照构建与测试（避免工作区 archive/ 污染）
$snap = Join-Path $env:TEMP 'go-recheck-clean'
git archive --format=zip HEAD -o (Join-Path $env:TEMP 'go-recheck-clean.zip')
Expand-Archive -LiteralPath (Join-Path $env:TEMP 'go-recheck-clean.zip') -DestinationPath $snap -Force
Push-Location $snap
dotnet build GhostOverlay.csproj -c Debug
dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Debug
dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Release
Pop-Location

# 3) 文档 diff 可用性
git apply --check docs/changes.diff

# 4) 发布包 SHA-256
Get-FileHash release\GhostOverlay-v1.2.3-win-x64.zip -Algorithm SHA256
```

- 数据/安全/正确性的临时脚本与中间产物在 `%TEMP%\go_data_audit\`、`%TEMP%\go-sec-audit\`、`%TEMP%\go-audit-final\`；`verify` 的复现分别在 `%TEMP%\go-verify-20261231\`，lead 的独立快照在 `%TEMP%\go-lead-v123\`。这些临时目录不随交付，复现逻辑与结果已写入各分报告。

---

## 7. 最终结论

- **当前工作区**：**不通过验收**（Blockers：V-01 工作区构建阻断；修复 P0 前不可按交接单发布）。
- **V1.2.3 源码与数据本身**：在干净 HEAD 快照中**可构建、20/20 测试通过、核心数据与规则校验通过**；未发现阻断性数据缺陷或游戏安全红线违规。
- **release 包**：载荷内容已被证成来自当前 HEAD（326/326 文件、DLL 字节级复现、22 条笔记嵌入一致），**此前“发布包来源未证成”的怀疑已排除**；但交付流程、版本/清单/文档与启动健壮性仍不达正式交付门槛。
- **建议**：按 §4 的 P0 顺序完成修复（优先 V-01、DOC-F1/F2/F3、V-02/发布治理、SEC-01、F-01/F-02/F-03），重新运行干净构建/测试/数据/探针验收并更新发布说明后，再对外交付。

（综合报告完）
