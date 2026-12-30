# AGENTS.md — GhostOverlay

GhostOverlay 是面向《Phasmophobia》的离线、外部、纯手动 WPF 资料查询工具（C# / .NET 10 / WPF，无 NuGet 包管理器；`global.json` 固定 .NET SDK `10.0.405`；测试不是 `dotnet test`，而是自定义控制台运行器 `dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Debug|Release`）。

## 入口（按需读，勿全量搬运）

- 总览/快捷键/数据口径：[README.md](README.md) · 交接单/回退/未实机清单：[docs/先读我.md](docs/先读我.md) · 架构/不变量：[docs/DEVELOPMENT.md](docs/DEVELOPMENT.md)
- 构建测试细则：[docs/agents/build-test.md](docs/agents/build-test.md) · 发布/清单细则：[docs/agents/release.md](docs/agents/release.md)
- 数据/Atlas：[docs/DATA_SCHEMA.md](docs/DATA_SCHEMA.md)、[docs/ATLAS_INTEGRATION.md](docs/ATLAS_INTEGRATION.md) · 需求：[docs/REQUIREMENTS.md](docs/REQUIREMENTS.md) · 实测：[docs/TEST_RESULTS_V1.2.3.md](docs/TEST_RESULTS_V1.2.3.md)
- 项目未定义子目录 `AGENTS.md` 或专属 Agent Skills；宿主技能按任务匹配使用。

## 硬边界

- 零游戏侵入：不读改游戏内存、不注入/挂钩/模拟输入、不改游戏文件、不截图/OCR、不联网/上传、不写注册表/AppData/系统目录、不请求管理员权限、不常驻后台。
- 纯手动、默认静默；仅展示公开固定资料与 7 项证据三态筛选，不推断本局鬼魂/鬼房/随机物品。
- 日志仅内存；仅用户勾选“记住设置”并保存时才写 EXE 旁 `portable-settings.json`（原子替换、拒绝链接目标），失败回退内存。
- `archive/` 是 V1.2.2 回退基线，已排除编译/发布；不要删除、改写，或用旧 26 条笔记/旧 `docs/changes.diff` 覆盖当前数据。
- 不删减验收项、不放宽断言、不伪造日志/完成证据；测试可补充覆盖、修正过期断言。

## 构建、测试与代码

- 门禁：`powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1`（SDK 校验、拒绝 `GHOSTOVERLAY_ONLY`、Debug/Release 全量构建+测试；当前 **23 项**，失败 0/跳过 0）。`GHOSTOVERLAY_ONLY` 仅本地调试并明确标注非全量，不得作验收结果。
- `net10.0-windows`、`Nullable=enable`、`ImplicitUsings=disable`、`TreatWarningsAsErrors=true`、无第三方包；保持现有分层（`OverlayController` 协调、`QuerySession` 状态、`PanelDock` 布局、`GameDataRepository`/`AtlasOverlayLoader` 数据、`EvidenceFilter` 规则）。
- 改交互/焦点/Alt+Tab/最小化/设置对话框前，先读 `docs/audit/correctness.md` 与 `AuditCorrectnessTests.cs`，保持 F6/F7/F8/F9/F10/Ctrl+F12 与状态保留语义。
- 异常不得静默吞掉：内存日志保留完整异常；UI 异常限频提示、连续异常有序退出。Atlas/路径/JSON 按不可信输入处理（降级记录、拒绝重解析点逃逸、空值防御）。

## 数据与文档

- 唯一事实源：`src/GhostOverlay/Assets/Atlas/field-notes.json` = **22 条**（7 `钥` + 15 条 A–D 待验证，`checkedThrough=0.21.1.0`、`gameVerified=false`）；`src/GhostOverlay/Data/sources.json` = **151 条**；Atlas 17 图/50 层（46 主+4 备）/19 套×7/133 点/50 PNG 路径、45 唯一内容（5 对复用）；数据库/Atlas `0.21.0.1` 与笔记 `0.21.1.0` 是双基线。
- 改 `field-notes.json`：更新测试断言 → 重建 → `python tools/generate_map_notes_doc.py` 覆盖 `docs/地图核对.md`（禁止手改）→ 同步文档计数。改 Atlas/Data：同步 PNG/SHA-256、`src/GhostOverlay/Data/*.json`、`database-version.json` 与测试。
- 改行为/版本/计数后同步 README、CHANGELOG、docs/REQUIREMENTS、docs/DEVELOPMENT、docs/DATA_SCHEMA、docs/ATLAS_INTEGRATION、docs/TEST_RESULTS_V1.2.3；不要引用不存在的旧报告、`Backups/`、预置 `samples/`。
- `docs/changes.diff` 只由 `python tools/generate_changes_diff.py --output docs/changes.diff` 生成（脚本会校验 `git apply --check`、应用与树哈希）；不要手拼。

## 发布与 Git

- 发布：`cmd /c publish.bat`（调用 `scripts/publish.ps1`，默认先跑 `verify.ps1`；`-SkipTests` 仅调试且清单标记，不能作正式发布依据）。产物：`release/GhostOverlay/`、`release/GhostOverlay-v1.2.3-win-x64.zip`、`release/SHA256SUMS`、`release/release-manifest.json`、`release/README.md`；不要手改产物或旧 ZIP。
- 版本单一来源：`src/GhostOverlay/GhostOverlay.csproj` 的 `<Version>`；发布用 `DebugType=none`、固定 `PathMap`、正斜杠 ZIP、顶层 `GhostOverlay/`、含 `PRIVACY.txt`、无 `.pdb`/源码/测试/便携配置/归档目录。
- **不要自动 `git commit` / `git push` / 打 tag**，除非用户明确要求。`release/*.zip` 与 `release/GhostOverlay/` 被忽略，`release/README.md`、`release/SHA256SUMS`、`release/release-manifest.json` 可跟踪；清单如实记录工作树是否干净，提交后重跑发布并打 tag 可得到 clean 清单。

## 已废弃/不要再引入

- 旧 26 条笔记（`钥/躲/藏/险`，含“柳树街画布”“楼梯下方”）及其核对表/旧 diff；暗色仪器风需求；旧 `publish.bat` 输出根目录 `Release-1.2.3/` 并拒绝覆盖的行为。
- 不存在的 `OPTIMIZATION_REPORT_V1.2.1.md`、`PERFORMANCE_V1.2.1.md`、`V1.2.0_ACCEPTANCE_REPORT.md`、`VERIFICATION.md`、`TESTING.md`、`F7_FIX_REPORT.md`、`Backups/`、预置 `samples/`。
