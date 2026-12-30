# GhostOverlay 变更清单（最新 V1.2.3，2026-12-31）

> 最新版本 **V1.2.3（地图笔记、切层/托盘与审计加固）**；其后保留 V1.2.2 / V1.2.1 / V1.2.0 / V1.1.1 / V1.1.0 / V1.0 历史记录。
> 当前版本说明：[`README.md`](README.md)、[`REQUIREMENTS.md`](docs/REQUIREMENTS.md)、[`docs/TEST_RESULTS_V1.2.3.md`](docs/TEST_RESULTS_V1.2.3.md)、[`docs/先读我.md`](docs/先读我.md)、[`docs/地图核对.md`](docs/地图核对.md)。
>
> 历史说明：以下历史条目里提到的 `OPTIMIZATION_REPORT_V1.2.1.md`、`PERFORMANCE_V1.2.1.md`、`V1.2.0_ACCEPTANCE_REPORT.md`、`F7_FIX_REPORT.md`、`TESTING.md`、`VERIFICATION.md` 与 `Backups/` 未随当前仓库保留，仅作历史记录，不作为当前交付依据；V1.2.2 的 [`BUGFIX_REPORT_V1.2.2.md`](docs/history/BUGFIX_REPORT_V1.2.2.md)、[`TEST_RESULTS_V1.2.2.md`](docs/history/TEST_RESULTS_V1.2.2.md)、[`CHANGES_V1.2.2.diff`](docs/history/CHANGES_V1.2.2.diff) 仍在仓库，仅适用于 V1.2.2。

## V1.2.3 — 地图笔记 / 切层与托盘 / 审计加固（2026-12-31）

- **基线**：基于 V1.2.2（`archive/GhostOverlay-v1.2.2`）；数据库 schema 2 / 数据库版本 1.1.0，数据库与 Atlas 目标游戏版本仍为 **0.21.0.1**；地图笔记 `checkedThrough=0.21.1.0`（仅 15 条 A–D 待验证笔记，双版本基线，详见 [`docs/DATA_SCHEMA.md`](docs/DATA_SCHEMA.md)）。数据口径保持 30 鬼魂 / 7 证据 / 17 地图（13 普通 + 4 受限）/ 50 图层（46 主 + 4 备用）/ 19 套布局每套 7 件 / **119 主 + 14 备 = 133 点位** / 50 个 PNG 路径、45 个唯一内容。
- **地图笔记（FieldNotes）**：
  - 新增 `src/GhostOverlay/Assets/Atlas/field-notes.json` 与 `Views/FieldNotes.cs`，随 `GhostOverlay.dll` 以嵌入资源 `GhostOverlay.FieldNotes.json` 分发；共 **22 条**：**7 条 `钥`** + **15 条 A–D 待验证社区线索**（A 6 / B 5 / C 3 / D 1，`status=待验证`、`checkedThrough=0.21.1.0`、`gameVerified=false`，来源抖音 6 个视频 URL），覆盖 11 个 mapKey。
  - 图例按 `钥` / `A·待验证` 等展示，笔记不计入 7 件诅咒物品计数；24 步环形避让 + 引线；默认视口 22/22 条可绘制、0 跳过；未选入口方案的受限高中不显示笔记/图例/点位。
  - 旧 **26 条**`钥/躲/藏/险`（含“柳树街画布”“楼梯下方”等）已废弃；测试断言更新为 22 条 / 7 钥 / 15 条 A–D；核对表由 `tools/generate_map_notes_doc.py` 从 JSON 生成，禁止手改。
- **切层复位**：`QuerySession.CycleFloor`/`SetFloor` 与 `MapPanelView.SwitchToPointFloor` 跨层切换时重置缩放/平移，避免放大后查跨层物品不可见；同层开关不重置；图例跨层跳转保留对应高亮。
- **托盘**：状态栏按住模式、静默、暂停提示改用当前自定义快捷键文案。
- **安全修复**：
  - **SEC-01** 畸形/缺字段/类型异常的 Atlas 不再崩溃：校验记录警告并降级/回退 `atlas.json`，主程序继续运行。
  - **SEC-02** 异常日志完整记录类型/消息/堆栈/内部异常（仅内存），诊断窗口展示完整异常信息。
  - **SEC-03** 路径安全拒绝根内重解析点（junction/symlink），避免经根内链接逃逸到根外；便携配置写入另行拒绝链接目标。
  - **SEC-04** 便携配置临时文件安全替换；拒绝硬链接/重解析点等危险目标，失败回退内存并警告。
  - **SEC-07** 设置校验补空值防御（如空 `Shortcuts`），不因 null 崩溃。
- **正确性修复（F-01…F-05）**：
  - **F-01** 无游戏时经托盘打开鬼魂窗→暂停→恢复后重新显示（复用已有窗口、不抢焦点、状态保留）。
  - **F-02** 设置/选图对话框打开期间 Alt+Tab 到其他应用：面板隐藏、对话框不再压住其他应用；回到对话框/游戏恢复实时预览与 Topmost。
  - **F-03** 游戏最小化/无客户区但本应用交互面板仍在前台时保留面板，不无条件隐藏；恢复后正常布局。
  - **F-04** 游戏已运行但最小化时从托盘打开鬼魂查询不再闪现/抢焦点，只保留打开意图，待恢复后显示。
  - **F-05** `--ghost-query` 独立模式改为持有并回写当前设置对象，二次打开设置不再显示旧值，取消也不回退旧缩放。
- **数据修复（DATA-F1…F4）**：
  - **DATA-F1** `src/GhostOverlay/Data/sources.json` 来源登记 **122 → 151 条**：补登记 5 个 Phasmopedia 地图页、12 个 kgznmsl 图片 URL、2 个 Wattle Key/Car、4 个攻略/视频、6 个抖音视频（覆盖全部 15 条 A–D 笔记来源），统一 URL 归一化。
  - **DATA-F2** 文档与校验口径区分“50 个图层路径”与“45 个唯一内容”，列出 5 对受限/普通字节级复用（`point_hope` F2/F3、`prison` F1、`brownstone_high_school` F1、`sunny_meadows_mental_institution` F1），不重导 PNG。
  - **DATA-F3** 鬼魂长详情/零证据提示/相似鬼区别等正文统一使用卡片新名（雷兽、达彦）；`nameZh`（雷魂、达魇）与 `aliases` 保留旧称用于检索/兼容。
  - **DATA-F4** 拟魂提示基于不受搜索词影响的证据候选集合，不再因搜索词过滤误报“证据已排除”；搜索词只影响列表显示。
- **构建与测试治理**：
  - **V-01** `src/GhostOverlay/GhostOverlay.csproj` 的 `DefaultItemExcludes` 排除 `archive/`、`audit/`、`release/`、`tools/`、`scripts/`、`.github/`、`docs/` 等非生产目录，避免归档/审计产物进入编译与发布。
  - 测试运行器仍为自定义控制台工程，不是 `dotnet test`；新增 `GHOSTOVERLAY_ONLY` 过滤时的明确提示（“过滤模式（非全量结果）；跳过 N 项”）与跳过计数；`scripts/verify.ps1` 拒绝过滤模式并校验 Debug/Release 全量结果、SDK 与 `global.json` 完全一致、预览图输出到临时目录。
  - 新增 `tests/GhostOverlay.SmokeTests/AuditSecurityTests.cs`（畸形 Atlas、路径重解析点、便携配置硬链接/安全替换、设置空值、异常日志）、`AuditCorrectnessTests.cs`（F-01…F-04 焦点/托盘/最小化回归）、`AuditDataTests.cs`（151 来源、DATA-F3 新旧称、DATA-F4 拟魂提示搜索交互）审计回归用例；已在 `Program.cs` 注册，Debug/Release 全量均 **23/23 通过、0 失败、0 跳过**（2026-12-31）。
  - 新增 CI：`.github/workflows/ci.yml`（Windows，`.NET SDK 10.0.405`，运行 `scripts/verify.ps1`）。
- **发布治理**：
  - `publish.bat` 改为转发到 `scripts/publish.ps1`；版本号单一来源为 `src/GhostOverlay/GhostOverlay.csproj` 的 `<Version>`（1.2.3）。
  - 发布默认先运行 `scripts/verify.ps1`（`-SkipTests` 仅本地调试并在清单标记，不能作正式发布依据）；`dotnet publish` 使用 `-p:DebugType=none` 去除 PDB、固定 `PathMap`；复制 `PRIVACY.txt`；校验必需文件与禁止内容；用 .NET `ZipArchive` 生成正斜杠（`/`）条目、顶层 `GhostOverlay/` 的 ZIP；暂存后原子替换 `release/`，不再使用旧 `Release-<版本>` 目录或拒绝覆盖行为。
  - 统一产物：`release/GhostOverlay/`、`release/GhostOverlay-v1.2.3-win-x64.zip`、`release/SHA256SUMS`、`release/release-manifest.json`（版本/提交/SDK/构建时间/逐文件哈希/测试摘要/工作区状态）、`release/README.md`。
  - 历史候选包 `archive/old-RC1/GhostOverlay-v1.2.3-win-x64-RC1.zip` 与审计前旧 `release/` 包不再作为当前交付物；当前交付以 2026-12-31 重新发布后的 `release/SHA256SUMS`/`release/release-manifest.json` 为准。
  - 发布包不含源码、测试、`.pdb`、脚本、文档、归档/审计目录、便携配置；含 `PRIVACY.txt`。
- **文档与交付**：
  - 重写 [`README.md`](README.md)、[`REQUIREMENTS.md`](docs/REQUIREMENTS.md)（纸面 Casebook 主题、纯手动、F/SEC/DATA 验收、双版本基线），升级 [`CHANGELOG.md`](CHANGELOG.md)、[`docs/DEVELOPMENT.md`](docs/DEVELOPMENT.md)、[`docs/DATA_SCHEMA.md`](docs/DATA_SCHEMA.md)、[`docs/ATLAS_INTEGRATION.md`](docs/ATLAS_INTEGRATION.md)；重写 [`docs/先读我.md`](docs/先读我.md) 为当前可执行交接单；清理死链（不再引用不存在的 1.2.1/1.2.0/V1.1 报告、`Backups/`、`samples/` 作为当前交付物）。
  - 新增 [`src/GhostOverlay/Assets/Atlas/README.md`](src/GhostOverlay/Assets/Atlas/README.md)、[`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)、[`LICENSE`](LICENSE)（MIT + No Capture License（MITNC-1.1，Source-Available，非 OSI 开源）；第三方内容归原权利方）、[`PRIVACY.txt`](PRIVACY.txt)、[`docs/TEST_RESULTS_V1.2.3.md`](docs/TEST_RESULTS_V1.2.3.md)，并新建精简入口 [`AGENTS.md`](AGENTS.md)（含 `docs/agents/` 独立说明）。
  - 新增 `tools/generate_map_notes_doc.py`（由 `field-notes.json` 生成 [`docs/地图核对.md`](docs/地图核对.md)，22 条）与 `tools/generate_changes_diff.py`（从 `archive/GhostOverlay-v1.2.2` 到当前工作树生成可 `git apply` 的 `docs/changes.diff`；已重新生成并通过 `git apply --check`）。
- **测试与发布记录（2026-12-31 实测）**：测试摘要 `Debug 与 Release 均通过 23 项、失败 0 项、跳过 0 项`（`Debug 23 通过 / 0 失败 / 0 跳过；Release 23 通过 / 0 失败 / 0 跳过`）；发布包 `GhostOverlay-v1.2.3-win-x64.zip`、大小 `75,849,991 字节（72.34 MiB）`、SHA-256 `D12B25D6AC4D79EF1A37E74E167797586A1921F96DE1B8D68445639915AFC9D4`、文件数 `327`；详见 [`docs/TEST_RESULTS_V1.2.3.md`](docs/TEST_RESULTS_V1.2.3.md)。
- **未实机验证**：真实 Phasmophobia 独占全屏、真实跨进程 Alt+Tab、真实系统托盘、多屏/混合 DPI、ZIP 解压后 GUI 启动；15 条 A–D 待验证笔记（0.21.1.0 热修后有效性/遮挡/可读性）与 7 条钥、F-01…F-05 的真实桌面交互、真实点位坐标均未实机验收；自动化通过不等于实机通过。
- **回退**：V1.2.2 归档基线位于 `archive/GhostOverlay-v1.2.2/`（旧报告/旧包只作历史）；当前仓库不存在 `Backups/` 目录。旧 `docs/changes.diff`（26 条旧笔记、文件头损坏）已废弃，不得用于合并；请使用重新生成的补丁。

---

## V1.2.2 — 窗口稳定性、焦点管理及闪烁专项修复（2026-12-19；历史版本）

- **BUG-01 关闭 F7 导致 F6 地图闪烁**：`ComputeAllowedForeground` 统一使用同一次实时 `GetForegroundWindow()` 判断游戏与插件窗口，不再混用旧快照 `current.IsForeground`；`PanelWindowPlacement.SetClickThrough` 在扩展样式未变化时提前返回，不重复写样式/`SetWindowPos(SWP_FRAMECHANGED)`；`MapQueryWindow.SetInteractive`、`FloorPlanView.IsInteractive` 幂等，避免重复取消拖动/写状态。
- **BUG-02 关闭 F6 提前归还游戏焦点**：新增 `FinalizePanelClose` 统一 F6/F7 快捷键、地图/鬼魂关闭按钮、Esc、F10 关闭、窗口意外关闭与暂停的焦点决策；仍有 F7/F10/对话框时绝不提前归还游戏焦点，若刚关闭的面板原为前台且前台安全则交接给剩余交互面板，其他应用在前台时不抢焦点。
- **BUG-03 Alt+Tab 清空 F10 选图状态**：`HideMapWindow` 仅取消拖动、释放本窗口捕获并隐藏，不再清除 `MapPickerOpen` 或调用 `SetPickerOpen(false)`；清理选图状态移至 F6 关闭、关闭按钮、F10 退出、选图提交、暂停、结束调查、游戏退出等明确路径；临时隐藏重开保留搜索文本、布局选择步骤、待选方案、列表控件与滚动位置。
- **BUG-04 F7 延迟激活抢焦点**：延迟重试执行前重新校验未退出、代次、逻辑打开、当前实例、可见、非模态对话框、游戏窗口有效，且实时前台必须是游戏或允许的本应用交互窗口；`_ghostActivationGeneration` 在关闭/隐藏/结束调查/游戏退出/程序退出时递增失效；F10 选图或设置窗口在前台时放弃重试。
- **测试与交付**：保留原 16 项并新增 4 项（窗口稳定性、Alt+Tab 状态保留、F7 延迟激活安全、交互压力），共 **20/20 通过**（Debug + Release）；62 项生产资源哈希与 V1.2.1 完全一致；版本 1.2.2；发布 326 文件 / 173,107,907 字节 / 165.09 MiB，ZIP 75,887,409 字节 / 72.37 MiB。

---

## 历史版本（V1.2.1 及更早）

# GhostOverlay 变更清单（最新 V1.2.1，2026-12-19）

## V1.2.1 — 窗口复用 / 刷新与图片优化 / 轮询精简 / 发布瘦身（2026-12-19）

- **窗口复用**：F6/F7 普通关闭（快捷键、关闭按钮、Esc）改为 `Hide` 复用同一窗口实例；仅退出/结束调查/游戏失效/窗口重建真正销毁并释放；修复窗口存在与显示状态混用；隐藏时取消未提交拖动、关闭未完成选图状态、释放本窗口捕获、使过期延迟任务失效；新增 `ReturnGameFocusIfBorrowedAfterHide` 按隐藏前/后实际前台判断归还；修复 `ShowActivated=true` 提前激活导致 F7 焦点借用标记丢失的问题。
- **刷新优化**：去除鬼魂窗口首次重复 `RefreshAll`；隐藏重开按状态签名刷新；复用候选集合与证据按钮缓存、卡片渲染签名缓存；滚动恢复合并排队并带代次防过期；地图面板按结构/选择/视口签名按需刷新，仅高亮变化原地更新图例与圈号；移除窗口内重复 Casebook 资源合并，改由 App 全局共享。
- **图片生命周期**：`FloorPlanView` 规范化完整路径复用已解码冻结图片，`FileStream+OnLoad+Freeze` 确保关闭流；新增 `ImageLoadCount` 测试/性能计数；不缓存上一楼层、不缓存 50 张图。
- **轮询/分配**：`NoGameTickMs=1000`；无游戏重新发现 1000 ms、有游戏 4000 ms；`GameWindowTracker` 缓存窗口 PID，`IsWindow`+PID 校验防 HWND 复用，失效立即重发现；`KeyboardShortcutMonitor.Poll` 触发集合延迟分配；托盘 Enabled 变化缓存；诊断窗口轮询同步。
- **发布瘦身**：`SatelliteResourceLanguages=zh-Hans` 仅保留简体中文卫星资源（-204 文件 / -15.82 MiB）；发布 530→326 文件、180.91→165.08 MiB；ZIP 77.77→72.37 MiB；保持自包含/非单文件/不裁剪/未启用 R2R；`DebugType` 对比无收益保留 embedded。
- **清理**：删除 `PanelUiMetrics.cs`、`WindowX/WindowY`、`TemplateAnchorsPresent`、`MonitorLayout` 旧定位方法、`MapPanelView` 未绑定回调/`SelectMapById`、`GhostQueryWindow.SetEvidenceSelected`、6 个未执行的旧测试方法及 10 个失效测试辅助方法；更新诊断窗口 V1.2.1 文案。
- **测试与交付**：测试 15→16 项（新增 `TestWindowReuseV21`：F6/F7 各 100 次、交替 100 次、图片不重复解码、状态/位置保留、快速开关、无重复事件、真正释放）；Debug/Release 均 16/16 通过；62 项生产资源哈希与 V1.2.0 完全一致；产出 `GhostOverlay-v1.2.1-win-x64.zip`、`GhostOverlay-Source-v1.2.1.zip`、`OPTIMIZATION_REPORT_V1.2.1.md`、`PERFORMANCE_V1.2.1.md`、`FILE_SIZES_V1.2.1.csv`、`CHANGES_V1.2.1.diff`、`GhostOverlay_Review_V1.2.1.zip`。

---

## 历史版本（V1.2.0 及更早）

# GhostOverlay 变更清单（最新 V1.2.0，2026-12-19）
> 完整验收、数据逐项核对、截图清单、未实机项与回退：历史报告 `V1.2.0_ACCEPTANCE_REPORT.md` 未随当前仓库保留（仅作历史记录）。

## V1.2.0 — Atlas 2 增量接入 / PanelDock 定位 / 纸面视觉 / F6-F7-F10 交互（2026-12-18 ～ 2026-12-19）

- **资源接入（增量、先备份）**：
  - 先完整备份 V1.1.1 到 `Backups\before-Atlas-v2-20261218\`（含源码、Data、Assets、`Release-before-Atlas-v2\`、旧 ZIP `GhostOverlay-v1.1.1-win-x64-before-Atlas-v2.zip`）。
  - 从 `GhostOverlay-Atlas-v2.zip` 临时解压检查后，仅合入运行时所需：`src/GhostOverlay/Assets/Atlas/atlas.json` + `base/` 50 透明 PNG、`Data/maps.json`、`Data/cursed-possessions.json`、`Assets/Casebook/paper.png`、`Integration/Casebook.xaml`、`Integration/PanelDock.cs`。
  - `src/GhostOverlay/Data/ghosts.json`、`evidence.json`、`cursed_items.json`、`sources.json`、`database-version.json` 与备份逐字节一致；保留旧 Data 主键（`nell_diner` ↔ Atlas `nells_diner`，`sunny_meadows_restricted` ↔ Atlas `sunny_meadows_mental_institution_restricted`）。
  - 17 地图、50 图层（主 46 + 备用 4）、19 套布局每套 7 种物品、119 主点位 + 14 备用点位；50/50 PNG SHA-256 逐张匹配；全部 `accuracy=schematic`、`gameVerified=false`；`Data/maps.json` 主楼层 `spawnPoints` 全空（Atlas `spawns` 为唯一绘制源）；`cursed-possessions.json` 同步 `displayX/displayY`；无 `atlas-adjusted.json`/旧缓存；Vector/网页/核对表/截图/开发文档不进入运行包。
- **定位与拖动重构（消除旧坐标/每 Tick 重排冲突）**：
  - 新增 `Services/GameClientArea.cs`（`GetClientRect + ClientToScreen` 物理像素客户区，支持副屏负坐标与 PerMonitorV2）、`Services/PanelWindowPlacement.cs`（`SetWindowPos(SWP_NOZORDER|SWP_NOACTIVATE|…)` 不抢焦点/不改层级，点击穿透样式）、`Services/PanelDragController.cs`。
  - 唯一布局入口 `PanelDock.Arrange/Capture`：1920×1080@50% 两框 390×362，地图 `(37,359)`、鬼魂 `(1493,359)`；40%–120% 与可用空间钳制；内部 390×362 设计视图由 `Viewbox` 适配物理框。
  - 两个独立可空 `Anchor` 初始为空；仅真实拖动标题栏空白/拖动柄超过系统阈值并捕获后，松开对当前侧 `Capture` 写入 `U,V`；整框限制游戏客户区；失去捕获/切出取消未提交拖动并释放捕获；两侧不互相避让/挤动。
  - 移除 `LocationChanged`/DragMove/旧 `WindowX/Y` 定位读写（字段标注永不读写）；双击拖动柄只复位该侧；设置新增“恢复默认位置”同时清空两侧（只重置位置）；每次打开复用 Anchor；客户区/DPI/缩放变化按新范围重排不累加；游戏最小化/客户区无效先隐藏且不保存异常尺寸/位置。
- **F6/F7/F10 交互**：
  - F6 地图默认鼠标穿透（`WS_EX_TRANSPARENT|WS_EX_NOACTIVATE`）；F7 每次打开进入前台交互并可操作/拖动已打开的地图；F7 关闭时若 F10 选图或设置仍打开则等待最后交互界面关闭后再恢复穿透与归还焦点；仅当焦点仍在本插件且由游戏交还时归还，Alt+Tab 后不抢回。
  - F10 改为面板内选图状态（可搜索、可经 `SelectPickerMapForTest`/点击提交地图或受限高中入口方案）：地图单独开启时也临时可交互、可拖动、可缩放平移；关闭/提交后恢复穿透并归还焦点。
  - `WindowFocusService` 仅激活成功后解除系统光标裁剪，激活失败只记录“改用无边框/窗口化”提示，不强行解锁系统鼠标。
  - 独立查询模式 `--ghost-query` 使用启动时选定显示器的工作区按 PanelDock 摆放。
- **纸面视觉与地图**：
  - 地图/鬼魂窗口采用 `Casebook.Paper` 暗黄旧纸只铺一次、暗红圈号/细墨线、宋体标题、清晰正文与 `PaperScrollBars.xaml` 细滚动条；`Casebook.xaml` 资源改为绝对 pack URI；App 级合并资源。
  - 圆号直径 18 设计单位，绘于 `displayX/displayY`（缺失回退 `x,y`），偏移时从真实落点 `x,y` 画细暗红引线+小实心点；坐标基于实际图像矩形（留白/图内缩放/平移）；移除自动圆牌避让。
  - 图例按 `pin` 升序；图例/圈号双向联动高亮并展示 `roomZh`+`detail`；点图例自动切层；地图底注“攻略示意，未实机复核”；图内缩放/平移/复位不改外框。
  - 高中受限版未选方案不绘点、先选正门开放/左侧/右侧；左右 6+1；灯塔同桌猴爪 `displayX/displayY` 引线不去重；监狱 7 点；枫林 G 7 点/F2 0 点。
- **鬼魂面板**：
  - 7 项证据改为简体中文标签（电磁场5级/点阵投影仪/鬼魂笔迹/紫外线/刺骨寒温/通灵盒/灵球）并补全速查卡中文证据名到标准 ID 的解析映射；5 列中文名日志。
  - 摘要优先核心特征/验证方法/猎杀条件/待查证据；名称行整行可点展开完整中文资料（优先 核心特征/猎杀条件/验证方法/待查证据，并保留全部原有栏目）；展开后详情区滚动，新增固定“↑ 收起详情”返回入口；关闭重开 10 次保留证据/排除/搜索/仅看候选/选中/展开/滚动；重置筛选与结束调查边界保持。
- **测试与发布**：
  - 测试工程声明 PerMonitorV2 清单；新增 `V2Tests.cs` 5 项综合测试（PanelDock/Atlas/纸面面板/交互回归/截图），总计 15 项，Debug 与 Release 均 **15/15 通过**（0 警告 0 错误）；新增 13 张 `v2-*.png` 预览/截图与 2 份日志。
  - 版本升至 **1.2.0**（csproj 与 `publish.bat`）；Release 530 文件 / 189,693,523 字节；ZIP `GhostOverlay-v1.2.0-win-x64.zip` 81,544,915 字节 / SHA-256 `CDF74B7659ACDBDBB922B734BF988B311BF49D3AAA865E67FF734007DD31B8E3`。
  - 新 ZIP 已解压到 `C:\Users\Egoist\AppData\Local\Temp\opencode\GhostOverlay-v1.2.0-unzipped\GhostOverlay\`，主程序与 `--diagnostics` 启动冒烟通过、无额外写入、无禁止文件。
  - **未实机项**：真实 Phasmophobia 热键/焦点/鼠标/拖动/独占全屏/混合 DPI 多屏需实机验收；并且本轮外部前台程序占用导致离线焦点等式断言自动降级为“不抢外部前台”模式（详见报告）。

---

## 历史版本（V1.1.1 及更早）

# GhostOverlay V1.1.1 变更清单（2026-12-18）

> 本文件先列 **V1.1.1 实机反馈修复（F7 焦点 / 详细介绍）**，其后保留 V1.1.0 地图包接入与界面重做记录。数据库/地图资源在 V1.1.1 中未改动（仍为 1.1.0）。

## 零、V1.1.1 实机反馈修复（2026-12-18）

- **修复 F7 鼠标交互失效**：`GhostQueryWindow` 改为每次显式打开都 `ShowActivated=true` + 标准 Win32 前台激活（新增 `WindowFocusService`：`AttachThreadInput` + `SetForegroundWindow` + `SetFocus` + `ClipCursor(NULL)` 解除光标裁剪）；F7 关闭/关闭按钮只在鬼魂窗口原为前台时归还游戏焦点；游戏被最小化时先 `SW_RESTORE` 再置前；独占全屏失焦导致游戏最小化时仍允许已取得焦点的鬼魂窗口交互。
- **修复窗口位置每 Tick 被重置**：`ShowMapWindow/ShowGhostWindow` 仅在窗口从不可见变可见时定位；新增窗口物理位置记录（`GhostQueryState/MapRoundState.WindowX/WindowY`），F6/F7 重开、关闭按钮、UI 缩放预览均保留窗口位置；无保存位置时仍默认地图靠左/鬼魂靠右垂直居中。
- **修复详细介绍无法展开**：`GhostQueryWindow.RefreshAll` 不再强制收起；新增 `GhostQueryState.DetailsExpanded/CardScrollOffset` 外部状态，展开/收起、滚动位置跨 F7 开关、关闭按钮、切换地图、失焦、UI 缩放保持；切换鬼魂重建详细内容并滚动回顶、无旧资料残留。
- **修复详细介绍按钮视觉**：`GhostCardView` 默认精简卡顺序调整为名称→关键特征→猎杀条件→快速验证方法→剩余证据；新增暗色 `DetailsToggle` 模板（薄荷绿选中边框、`▸/▾` 箭头与“展开/收起详细介绍”），嵌入式展开不创建独立 Popup；补全简体中文栏目（完整习性、特殊能力、优势/弱点、猎杀速度与变化、理智阈值、熏香防猎机制、零证据判断、易混淆鬼魂中文名、与相似鬼魂区别、注意事项等）。
- **其他快捷键/焦点**：F6 继续非激活显示不抢焦点；F6 关闭不影响鬼魂焦点，F7 关闭不影响地图显示；Alt+Tab/失焦只隐藏不关闭、切回恢复可见但不抢焦点；长按防重复沿用按下沿检测；无游戏时托盘显式打开的鬼魂窗口不再被 Tick 隐藏；设置/选图对话框关闭后恢复原前台窗口（鬼魂/地图/游戏）。
- **测试**：新增 2 项回归测试（`F7 交互回归`、`详细介绍回归`），总数 **16 项**；Debug/Release 均 16/16 通过；新增预览图 `19-ghost-details-expanded-50.png`、`20-ghost-details-scrolled-50.png`（共 21 张）。
- **版本与发布**：版本 **1.1.1**；Release 531 文件 / 183,532,977 字节 / 175.03 MiB；ZIP `GhostOverlay-v1.1.1-win-x64.zip` 75,585,455 字节 / 72.08 MiB，SHA-256 `10E7FA8DCB4BFF802977049FFA55A65C19C996219263C9A6F51D7CB42F6613D4`。
- **详细根因、修改文件、测试 01–10 对照、限制与回退**：历史报告 `F7_FIX_REPORT.md` 未随当前仓库保留。

---

## 一、V1.1.0 数据与资源

- 接入 `C:\Users\Egoist\Downloads\GhostOverlay-Maps-ZH-1.1.0.zip`，先解压临时目录再按主键 `id` 合并到源码根；完整备份在 `Backups\before-MapsZH-1.1.0-20261218\`。
- 保留 `src/GhostOverlay/Data/ghosts.json`（30 只鬼魂 + `cardZh` 中文速查卡）、`Data/evidence.json`、`Data/cursed_items.json`，与合并前逐字节一致（SHA-256 见 `Backups/merge-131-report.json`）。
- 按 ID 合并 `Data/maps.json`、`Data/cursed-possessions.json`、`src/GhostOverlay/Data/sources.json`、`Data/database-version.json`：
  - 地图 17 张（13 普通 + 4 限制区域），保留旧主键；餐厅 `nell_diner` ↔ Atlas `nells_diner`，受限精神病院 `sunny_meadows_restricted` ↔ Atlas `sunny_meadows_mental_institution_restricted` 由加载器显式映射，不按英文名重建主键。
  - 主点位 119 条（沿用旧 ID）+ 备用点位 14 条（褐石高中受限版 `left` / `right`）；来源 122 条（新增 `kgznmsl_maps_zh`）；数据库版本更新为 **1.1.0**。
  - 42 号地图使用新版重制资料（`reworked=true`）；全部主/备点位保持 `accuracy=schematic`、`gameVerified=false`。
- 整套同步 `src/GhostOverlay/Assets/Atlas/atlas.json` 与 `base/**/*.png`（50 张）：50/50 实际文件 SHA-256 匹配；删除过期 `Assets/Atlas/preview.html`；更新 `src/GhostOverlay/Assets/Atlas/README.md`。
- `GameDataRepository` + `AtlasOverlayLoader` 新增 `atlas-adjusted.json` 双重核对：地图 key/图层路径/哈希/图例须与主 `atlas.json` 一致且实际 PNG 哈希匹配才采用；否则忽略并回退 `atlas.json` 并记录警告。本次未发现 `atlas-adjusted.json`。
- 清理旧根目录产物：`GhostOverlay-v1.0.0-win-x64.zip` 与旧审查包移入 `Backups\before-MapsZH-1.1.0-20261218\`；旧 `Release\` 由 `publish.bat` 完整重建。

## 二、地图窗口与点位交互

- 新增 `MapQueryWindow`（F6，左侧、垂直居中、可拖动、标题栏热键提示/设置齿轮/关闭按钮）；移除旧的纯穿透 `OverlayWindow` 及 `MapPanelViewModel`。
- 重写 `MapPanelView`/`FloorPlanView`：
  - 中文地图下拉（仅中文名）+ 搜索选图入口；只显示中文地图名、楼层、房间/位置与编号图例；隐藏英文名/内部 ID/楼层代码；普通褐石高中明确显示“正门 · 一楼·门厅放大”。
  - 入口方案与楼层分开选择；受限褐石高中未选方案时覆盖“正门开放 / 左侧楼梯 / 右侧楼梯”选择且不绘点、图例为空；三套方案各汇总 7 件（左/右路线一楼 6 件 + 二楼召唤阵 1 件），点击图例自动切层并突出图钉；不混入其他方案点位。
  - 图钉严格按“实际图片内容矩形左上角 + 归一化坐标 × 显示宽高”定位，底图等比完整显示居中留白；滚轮以光标为中心缩放（100%–400%）、左键拖动、`+/-` 与复位；缩放/平移写回会话状态，不联动窗口大小。
  - 密集图钉（如坦格伍德一楼相邻点位及重叠测试）采用确定性环形引线避让，圆牌不重叠、真实坐标锚点不动。
  - 两列编号图例：编号/颜色对应 7 种物品；图例始终汇总当前方案/全图 7 件固定点；点选选中/展开/收起中文位置短句，点击任意楼层条目自动切到所属楼层并突出对应图钉；条目随展开自动增高，空间不足滚动。
  - 深色主题覆盖 ComboBox 下拉、滚动条等控件。

## 三、鬼魂查询窗口（F7）

- 重写 `GhostQueryWindow`：默认 570×420 DIP（旧版 1140×840 的 50%），右侧、垂直居中、可拖动、紧凑暗色仪器风；标题栏含 F7 提示、排除所选、结束调查、设置齿轮、关闭按钮。
- 顶部 7 项证据改为三态：`○ 未处理 → ✓ 确认 → ✕ 排除`，符号/薄荷绿确认/暗红排除区分。
- 候选数量实时显示；鬼魂日志保留游戏原生日志三列顺序（英文名字母序）与 30 格，界面仅中文名，未命中置灰；新增“仅看候选”开关；搜索支持隐藏英文/旧称但界面只显中文；选中项自动滚动可见。
- 三态筛选算法重写 `EvidenceFilter`：确认=鬼魂可能产生；排除=鬼魂不可能产生；未处理不约束；拟魂额外灵球计入可能证据；拟魂提示由实际候选集合生成，确保“在候选/不在候选”与提示一致。
- 同窗中文速查短卡（`GhostCardView`）重排优先级：关键特征 → 验证方法 → 猎杀条件（理智/速度/熏香）→ 剩余证据（带 ✓/○/✕ 当前标记）；长资料（注意事项/介绍/行为/能力/优劣势/猎杀条件/速度/排查等）默认折叠、按需展开；隐藏英文别名与 ID，保留中文旧称（雷魂/达魇）。
- “重置筛选”清空证据标记/手动排除/搜索/仅看候选但保留当前查看鬼魂；结束调查/退出/游戏退出清空全部本局内容。
- 状态移出窗口：`GhostQueryState` 与 `MapRoundState` 保存在 `QuerySession`；窗口关闭重建时从外部状态恢复。

## 四、快捷键、焦点与状态持久化

- 重写 `OverlayController`：
  - F6/F7 各自按一次开、再按一次关，互不影响、可并存；关闭只关对应窗口并返回游戏焦点；F7 开关十次重建窗口后证据/排除/候选/搜索/仅看候选/已选鬼魂全部保留。
  - F6/F7/F8/F9/F10/Ctrl+F12 在游戏前台或本应用地图/鬼魂窗口前台（含搜索框聚焦）均响应；切到其他软件/最小化仅隐藏不关闭且不响应，切回游戏只恢复此前可见面板。
  - F9 暂停仅允许恢复键；暂停隐藏并保留开关意图/状态，恢复后还原；F8 只在当前方案内切层；F10 更换地图只重置地图视图，不清空鬼魂状态。
  - `KeyboardShortcutMonitor` 仍为只读 `GetAsyncKeyState` 观察按下沿，无全局热键/钩子/输入模拟。
- 新增 `OverlayController.IsForegroundAllowed` 纯策略函数与单元测试。

## 五、界面缩放、设置、便携配置与显示器适配

- 新增 `PanelUiMetrics`：40%–120% 步进 5%、默认 50%；旧版 100%（鬼魂窗 1140×840）基准；50% 时鬼魂窗 570×420、地图窗 560×640 DIP；采用根节点矢量 `LayoutTransform`（40%–50% 保持 1.0 确保正文 ≥13 DIP），不整窗位图缩小。
- 重写 `SettingsWindow`：界面大小滑块（实时百分比/实时预览/恢复默认 50%）、地图与鬼魂面板联动（默认）与独立微调、快捷键、显示模式、“记住设置”便携开关；滑块/滚动/换行在最小尺寸（520×460）可操作；对话框收进工作区。
- 新增 `PortableSettingsStore`：默认不写盘；仅勾选记住并保存写 EXE 旁 `portable-settings.json`（宽松转义、UTF-8、可读）；不兼容/损坏/写入失败回退默认或内存并记录警告；取消勾选并保存删除旧配置。
- 新增 `MonitorLayout`：按游戏窗口所在显示器工作区物理像素 + DPI 换算左右/居中矩形（12 DIP 安全边距、超界收进工作区），支持负坐标副屏与 100%/150% DPI；设置/选图对话框居中收进工作区。
- 重写 `MapSelectorWindow`：暗色紧凑中文地图列表（不重复追加“限制区域”）、16:9 适配、搜索/结束调查入口。
- 新增统一暗色滚动条资源 `Themes/DarkScrollBars.xaml`；设置滑块改为暗色薄荷滑轨；移除旧面板区域校准字段（窗口可拖动 + 默认左右/垂直居中布局）。
- 应用版本升至 **1.1.0**；`publish.bat` 版本 1.1.0；更新 `--diagnostics` 文案。

## 六、V1.1.0 测试与交付（历史记录）

- V1.1.0 当时冒烟测试为 **14 项**，Debug/Release 均 14/14 通过；当时输出 19 张离线渲染预览图（V1.1.1 已扩展为 16 项 / 21 张）。
- V1.1.0 历史发布包：`Release\GhostOverlay\`（531 文件 / 183,519,153 字节 / 175.02 MiB）；`GhostOverlay-v1.1.0-win-x64.zip`（75,578,382 字节 / 72.08 MiB，SHA-256 `D145A81CFB7DB69E4FC8378A0E41D630D12E600AD879A24A733233D39095F099`）。
- 实机未验证项、回退方法分别见历史文档 `TESTING.md`、`VERIFICATION.md`、`README.md` 与 `F7_FIX_REPORT.md`（均未随当前仓库保留，仅作 V1.1.0 历史记录）。
