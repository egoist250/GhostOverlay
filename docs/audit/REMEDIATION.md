# GhostOverlay V1.2.3 审计修复闭环记录

- 日期：2026-12-31
- 对应审计：[FINAL_REPORT.md](FINAL_REPORT.md)（42 条去重发现）
- 本次修复范围：V-01…V-06、SEC-01…SEC-07、F-01…F-05、DATA-F1…F-04、DOC-* / D-* 文档与交付项；另按用户要求在核对项目文档后新建精简 `AGENTS.md`。
- 边界：修复阶段未自动提交；用户明确授权后已提交/推送/打 tag 并发布 GitHub Release；未实机进入真实游戏/真实桌面/远端 CI；这些剩余项在 §3 明示。

## 1. 修复状态总表

| 编号 | 审计级别 | 修复/处置 | 主要证据 |
| --- | --- | --- | --- |
| V-01 | Blocker | 已修复：`src/GhostOverlay/GhostOverlay.csproj` 排除 `archive/audit/release/tools/scripts/.github/docs` 等目录；含 `archive/` 工作区可构建 | 当前工作区 Debug/Release 0 警告 0 错误；`verify.ps1` 23/23 |
| V-02 | High | 已修复：`publish.bat`→`scripts/publish.ps1`；发布前 verify、统一 `release/` 五件产物、原子替换、无旧产物混入 | 正式 `cmd /c publish.bat` 成功；327 文件；`release/SHA256SUMS`/manifest 一致 |
| V-03 | Low（原 Medium 降级） | 已修复：发布固定 `PathMap`、`DebugType=none`；清单记录 commit/SDK/逐文件哈希；发布包不含源码/PDB 路径 | 发布 ZIP 无 `.pdb`；DLL 无 `EmbeddedPortablePdb`/`Egoist` 路径；build-release 隔离验证跨路径 DLL/EXE/deps 哈希一致 |
| V-04 | Medium | 已修复：新增 `.github/workflows/ci.yml`（windows-latest + SDK 10.0.405 + `verify.ps1`）；主工程 `TreatWarningsAsErrors=true` | CI 配置已落盘；本地门禁通过；**远端 Actions 未运行** |
| V-05 | Low | 已修复：运行器统计并打印 `[跳过]`/“过滤模式（非全量结果）”；`GHOSTOVERLAY_PREVIEW_DIR` 可重定向；`.gitignore` 忽略 `samples/`；`verify.ps1` 拒绝过滤模式 | 正式门禁 0 跳过；build-release 隔离验证过滤输出/预览重定向 |
| V-06 | Low | 已修复：发布 `-p:DebugType=none`，DLL 不含嵌入 PDB/构建路径/用户名 | 发布 ZIP/DLL 实测扫描；`release-manifest.json` |
| SEC-01 | High | 已修复：`GameDataRepository.Load` 异常隔离/回退；`AtlasOverlayLoader` 空集合/空元素/重复 key/IO 防御 | `AuditSecurityTests.TestAuditAtlasMalformedCatalog` + 既有 Atlas 回归通过 |
| SEC-02 | Medium | 已修复：`AppLogger` 保存完整异常类型/消息/堆栈/内部异常（仅内存）；`DiagnosticsWindow` 展示最近 20 条并改“三列”；`App.xaml.cs` UI 异常限频提示、连续 10 次/60s 有序退出；`OverlayController` Tick 异常首次变化时托盘告警 | `TestAuditAppLoggerException` + 代码复核/构建；真实 WPF 弹窗视觉未实机 |
| SEC-03 | Low | 已修复：`PathSafety` 逐段拒绝重解析点/junction/符号链接逃逸，保留合法根内/不存在尾段 | `TestAuditPathSafetyJunction`（真实 junction）通过；符号链接未单独实测（无管理员权限） |
| SEC-04 | Low | 已修复：`PortableSettingsStore` 唯一随机临时文件 + `CreateNew`/`WriteThrough` + 原子替换 + finally 清理；拒绝链接目标 | `TestAuditPortableSettingsHardLink` + 便携配置回归通过 |
| SEC-05 | Low | 已修复（措辞/文档）：README/REQUIREMENTS/DEVELOPMENT 明确“零游戏侵入”是禁用清单，不排除 `ShowWindow`/`SetForegroundWindow`/`AttachThreadInput`/`ClipCursor(NULL)` 等标准窗口 API | 文档复核；真实 UIPI/独占全屏副作用未实机 |
| SEC-06 | Low | 已修复（文档/风险声明）：明确仅按进程名 `Phasmophobia` + 最大可见顶层窗口匹配，不校验路径/签名，属本地同名进程信任假设 | README/REQUIREMENTS/DEVELOPMENT；未引入会破坏 Fake Phasmophobia 测试的强制路径校验 |
| SEC-07 | Low | 已修复：`SettingsValidator` 对 `Shortcuts == null` 返回校验错误而非抛 NRE | `TestAuditSettingsValidatorNull` + 设置校验回归通过 |
| F-01 | Medium | 已修复：无游戏时托盘打开鬼魂窗→暂停→恢复后按工作区回退重新显示（复用已有实例、不抢焦点、状态保留） | `TestAuditF01NoGameTrayPauseResume` 通过；真实系统托盘未实机 |
| F-02 | Medium | 已修复：对话框打开期间按实时前台许可处理；外部应用前台时隐藏面板、对话框临时取消 Topmost/入任务栏并置后；回对话框/游戏恢复实时预览/Topmost | `TestAuditF02DialogForeground` 通过（真实 SettingsWindow + z-order）；真实模态循环/真实 Alt+Tab 未实机 |
| F-03 | Medium（条件性） | 已修复：游戏最小化/无客户区但本应用交互窗口在前台时保留面板；其他应用前台才隐藏；恢复后正常重排不抢焦点 | `TestAuditF03MinimizedOwnForeground` 通过；真实 Phasmophobia 独占全屏失焦最小化未实机 |
| F-04 | Low | 已修复：`OpenGhostQueryFromTray` 区分无游戏与游戏最小化/无客户区；最小化时不显示/不激活/不建窗，保留打开意图，恢复后显示 | `TestAuditF04TrayOpenWhileMinimized` 通过；真实托盘/进程发现未实机 |
| F-05 | Low–Medium | 已修复：`App.xaml.cs` 用 `_standaloneSettings` 字段持有并回写当前设置对象；二次打开显示新值，取消不回退旧缩放 | 代码修复 + 构建通过 + 静态复核；**无自动化 GUI 用例**，真实 `--ghost-query` 双开设置未实机（已在 TEST_RESULTS 披露） |
| DATA-F1 | Low | 已修复：`src/GhostOverlay/Data/sources.json` 122→151，补登记 29 个 URL；统一归一化 | `AuditDataTests` + 正式数据库回归（151 条、id 唯一、引用 URL 缺失 0） |
| DATA-F2 | Low | 已修复（口径/文案）：文档与 `GameDataRepository` 校验文案改为“50 路径/45 唯一内容/5 对复用”，不重导 PNG | README/DEVELOPMENT/DATA_SCHEMA/ATLAS；`GameDataRepository` 消息；数据脚本实测 45 唯一哈希 |
| DATA-F3 | Low | 已修复：鬼魂长文本 19 处旧称统一为新名（雷兽/达彦）；`nameZh`/`aliases` 保留旧称检索；`PreviewWindow` 相似鬼显示新名 | `AuditDataTests` + V2 检索回归通过 |
| DATA-F4 | Low | 已修复：拟魂提示改用搜索过滤前的证据候选集合；搜索仍只过滤显示候选 | `AuditDataTests` + `TestEvidenceFilter` 通过 |
| DATA-F5 | Info | 保持非缺陷：来源表 4 对普通/受限共享 URL、未引用背景来源属信息项；文档口径已说明 151 条≠151 个被引用 URL | README/DATA_SCHEMA 口径 + 数据脚本 |
| D-01 | Info/Low | 已并入 DOC-F1 修复：当前唯一事实源 22 条，旧 26 条废弃 | 文档/测试/地图核对表/DLL 嵌入一致 |
| D-02 | Info | 已修复：`DiagnosticsWindow` “五列”→“三列”；`PreviewWindow` 页脚改纯手动说明 | 源码/文档；测试覆盖 Preview 页脚（AuditDataTests） |
| DOC-F1 | High | 已修复：`docs/地图核对.md` 由 JSON 生成 22 条；README/先读我/REQUIREMENTS/DEVELOPMENT/DATA_SCHEMA/ATLAS 全部改为 22 条口径，旧 26 条标记废弃 | 生成器幂等 22 行（7 钥+A6/B5/C3/D1）；文档自检 0 死链 |
| DOC-F2 | High | 已修复：重新生成 `docs/changes.diff`（632,018 B / 47 文件：新增 20、修改 27），不再损坏 | `git apply --check` OK、`git apply` OK、临时基线树 150 文件 SHA-256 一致 |
| DOC-F3 | High | 已修复：新 diff 基于当前 V1.2.2 归档→当前工作树，包含当前 FieldNotes/测试/脚本/文档/AGENTS | 同上；旧 719 行候选 diff 已替换 |
| DOC-F4 | Medium | 已修复：DEVELOPMENT 按真实 `publish.bat`→`scripts/publish.ps1` 行为重写；新建 `src/GhostOverlay/Assets/Atlas/README.md` 并修正 DATA_SCHEMA/CHANGELOG 引用 | 文档复核；Atlas README 存在 |
| DOC-F5 | Medium | 已修复：README/DATA_SCHEMA/ATLAS/REQUIREMENTS/TEST_RESULTS 明确数据库/Atlas 0.21.0.1 与笔记 checkedThrough 0.21.1.0 双基线 | 文档复核 |
| DOC-V1 | High | 已修复：README 升 V1.2.3，记录新 ZIP 名称/大小/SHA-256/327 文件/测试 23/23/资源口径；旧 1.2.2 哈希清除 | README 实测值；`release/SHA256SUMS` |
| DOC-V2 | High | 已修复：CHANGELOG 顶部新增 V1.2.3 完整条目（FieldNotes/切层/托盘/安全/正确性/数据/构建发布/文档/未实机），保留历史条目 | CHANGELOG 复核 |
| DOC-V3 | Medium | 已修复：REQUIREMENTS 升 V1.2.3，纸面 Casebook 主题/纯手动/当前快捷键/验收/未实机/双基线；旧暗色仪器风列入废弃项 | REQUIREMENTS 复核 |
| DOC-V4 | Medium | 已修复：DEVELOPMENT/DATA_SCHEMA/ATLAS_INTEGRATION 升 V1.2.3，覆盖 FieldNotes/嵌入/哈希匹配/50/45/151/双基线/新发布流程 | 文档复核 |
| DOC-P1 | High | 已修复：新增 `docs/TEST_RESULTS_V1.2.3.md` 实测终稿（环境/命令/23 项/发布/审计验证/未实机/限制）；旧 1.2.2 20/20 仅作历史 | `verify.ps1` 实测输出、`release-manifest.json` |
| DOC-P2 | High | 已闭环：三份文档与发布元数据已提交；发布在 clean 工作树重跑，`release/README.md`/`SHA256SUMS`/manifest 纳入版本管理；本次推送创建 `v1.2.3` tag 并发布 GitHub Release | 提交 `d5740f4`（clean=true）；发布 manifest `clean=true`/0 modified/0 untracked；`.gitignore` 验证；tag/Release 见 GitHub |
| DOC-P3 | High | 已修复：发布输出统一 `release/` 五件产物；README/CHANGELOG 记录新哈希与旧 RC1/旧 release 历史说明；`publish.bat` 不再写根 `Release-1.2.3/` | 正式发布输出；README/CHANGELOG 历史说明 |
| DOC-P4 | Medium | 已修复：删除旧“两包 CRC/Node 133+26”不可复现声明；改为 `verify.ps1`、`tools/generate_map_notes_doc.py`、`tools/generate_changes_diff.py` 与 `docs/audit/logs` 可复现记录；计数 133+22 | `TEST_RESULTS` §七、`docs/先读我.md`、工具脚本自检 |
| DOC-P5 | Medium | 已修复：清理不存在报告/Backups/samples 死链；新建 Atlas README；预览图说明为运行测试生成；文档链接扫描 0 死链 | 相对链接扫描 19 份 MD / 140 链接 0 缺失 |
| DOC-S1 | Low | 已修复：新增 `LICENSE`（MIT + No Capture License（MITNC-1.1，Source-Available，非 OSI 开源））与 `THIRD_PARTY_NOTICES.md`（来源/底图/游戏内容权利与分发提示） | 文档；README 链接 |
| DOC-S2 | Low | 已修复：新增 `PRIVACY.txt` 并随 ZIP 分发（`GhostOverlay/PRIVACY.txt`） | ZIP 条目校验 |
| DOC-S3 | Info | 已修复：新发布脚本用 .NET `ZipArchive` 生成正斜杠条目 ZIP | ZIP 327 条目全部 `/`、0 反斜杠 |
| DOC-S4 | Info | 已修复：README 文档索引加入 AGENTS.md、docs/agents、TEST_RESULTS、先读我、地图核对等；新建 AGENTS.md 与 docs/agents 独立说明 | README §七；AGENTS.md |

## 2. 本轮实测证据摘要

- 构建/测试：`powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1` → Debug 23/23、Release 23/23，0 失败、0 跳过；当前工作区含 `archive/` 仍 0 警告 0 错误。
- 正式发布：`cmd /c publish.bat` → 先 verify 再 publish；`release/GhostOverlay-v1.2.3-win-x64.zip` 75,849,991 B / SHA-256 `D12B25D6AC4D79EF1A37E74E167797586A1921F96DE1B8D68445639915AFC9D4` / 327 文件；ZIP 条目全正斜杠、顶层 `GhostOverlay/`、含 `PRIVACY.txt`、无 `.pdb`/源码/测试/便携配置/归档目录；`release/SHA256SUMS` 与 manifest 一致。
- 数据：151 来源、id 唯一、引用 URL 归一化缺失 0；22 条笔记（7 钥 + A6/B5/C3/D1）；50 PNG 路径/45 唯一哈希；`docs/地图核对.md` 生成 22 行；`docs/changes.diff` 47 文件、`git apply --check`/应用/树哈希通过。
- 文档：19 份 Markdown、140 个相对链接、0 缺失；无遗留 `{{占位符}}`/“待回填”/“冻结前”等旧标记；AGENTS.md 17 行 / 5,355 字节（主入口）+ `docs/agents/build-test.md`、`release.md` 独立细则。
- 受限检查：`git diff --check` 对 CRLF 文件的 `CR` 报 trailing whitespace（原仓库 CRLF 基线导致，非真实尾随空格）；`release-manifest.json` 生成于 clean 提交 `d5740f4`（`sourceStatus.clean=true`）；后续仅文档/发布记录回填提交，不改变发布包内容。

## 3. 未闭环/残余风险（需用户或实机）

1. **Git 提交与 tag**：用户已明确授权提交/推送/发 Release；发布基于 clean 提交 `d5740f4`，最终文档回填提交与 `v1.2.3` tag 仅更新记录、不改变 ZIP 载荷。
2. **F-05 无自动化 GUI 用例**：代码修复+静态复核+构建通过，真实 `--ghost-query` 保存→再次打开→取消流程未实机。
3. **真实游戏/桌面未实机**：独占全屏失焦最小化（F-03 条件性）、真实跨进程 Alt+Tab（F-02）、真实系统托盘（F-01/F-04）、多屏/混合 DPI、ZIP 解压后 GUI 启动、15 条 A–D 笔记实机有效性；自动化仅为进程内/模拟窗口验证。
4. **CI 远端未运行**：`.github/workflows/ci.yml` 已落盘但未 push，GitHub Actions 结果未观察。
5. **符号链接未单独实测**：SEC-03/SEC-04 已测 junction/硬链接；当前环境无管理员权限，符号链接目标未单独验证。
6. **release manifest 快照**：清单记录发布当时工作树状态；后续文档/AGENTS 修改未重跑发布（避免哈希循环），交付以发布时清单和当前文档为准。
