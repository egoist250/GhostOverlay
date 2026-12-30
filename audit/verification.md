# GhostOverlay V1.2.3 构建与发布验证报告（续审终稿）

- **复核日期：2026-12-31（Asia/Shanghai）**
- **续审状态：续审完成（本文件为最终版，覆盖首轮同名报告）**
- 审计角色：构建/测试/发布包验证（共享任务 `task-1`；Timeline `tree-bf680f3a5df3b49b` / leaf `verify-build`）
- 被审对象：`E:\GhostOverlay` 工作区，git `HEAD = e1b4b649228d9794fca2b6d421e33ecb3aebeec0`（唯一提交 `Add GhostOverlay V1.2.3 source and tests`）
- 结论标注口径：**已实测**＝本轮或首轮有命令输出/日志；**静态判断**＝源码/二进制/配置只读分析；**未能证明**＝证据边界，不当作结论。

## 0. 续审摘要（先看结论）

1. **当前工作区仍不能通过验收（已实测）**：4 条规定命令全部退出码 1；Debug/Release 构建均为 **0 警告、856 个错误**，测试工程在构建 ProjectReference 阶段失败，**0 个测试用例执行**。根因是未跟踪的 `archive/GhostOverlay-v1.2.2/` 下 41 个旧 `.cs` 被 SDK 默认编译项纳入，与项目 38 个主 `.cs` 冲突；`DefaultItemExcludes`（`GhostOverlay.csproj:43`）未排除 `archive`。
2. **HEAD 干净快照本身可构建可测试（已实测）**：`git archive HEAD`（不含 `archive/`）在临时目录重新导出后，Debug/Release 构建均 0 警告 0 错误；Debug 与 Release 测试均 **20/20 通过、0 失败**，各生成 16 张预览图。
3. **V-03 根因已查明并字节级复现（已实测）**：`release/GhostOverlay-v1.2.3-win-x64.zip` 内 `GhostOverlay.dll`（SHA-256 `1712F3996E4D6B6685D53A6C4930FD79166F4D1B21A6AD5409E74E32D203063F`）的嵌入 PDB 文档路径指向 `C:\Users\Egoist\AppData\Local\Temp\opencode\GhostOverlay-1.2.3-RC3-publish\GhostOverlay\`。把 `git archive HEAD` 快照放到该原始路径并用同参数 `dotnet publish` 重建，得到**完全相同的 SHA-256**；其 1817/1817 个方法 IL 哈希与普通干净发布完全一致，60/60 个 PDB 文档哈希与 HEAD 重建产物一致。**结论：release DLL 与当前 HEAD 源码内容一致，哈希差异来自未归一化的绝对源码路径被嵌入 Portable PDB（构建路径差异），不是源码快照不同。**
4. **现有 ZIP 与 HEAD 的关系（已实测）**：ZIP 解压 326 个文件；与在原始 RC3 路径重建的发布输出 **326/326 文件哈希全部相同**；与普通临时路径干净发布为 325/326 相同，唯一不同是 `GhostOverlay.dll`。ZIP 内 Data/Assets 58 个文件（7 Data + atlas.json + 50 底图）与 HEAD **58/58 一致**；`GhostOverlay.exe` 与重建产物哈希相同；exe/dll 版本均为 `1.2.3.0` / ProductVersion `1.2.3`。
5. **`publish.bat` 实际行为（临时副本已实测 + 静态判断）**：在干净临时快照中执行该脚本副本，输出到**快照根目录**的 `Release-1.2.3\GhostOverlay\` 与 `GhostOverlay-v1.2.3-win-x64.zip`，不写 `release\`；第二次运行提示“已有发布目录，请先另存。”退出码 1，已有 ZIP 修改时间不变；脚本无任何删除/移动命令，**不会清空 `release/`**（与首轮任务简报前提不符，首轮报告此点正确）。
6. **遗留缺口未变化**：`publish.bat` 不写 `release/`、不跑测试、不生成校验和/发布清单（V-02）；无 CI 与静态分析配置（V-04）；测试为桌面耦合自定义控制台运行器，`GHOSTOVERLAY_ONLY` 可静默跳过（V-05）；发布 DLL 内嵌 PDB 暴露构建路径/用户名/RC3 目录名（V-06）。

---

## 1. 范围、环境、约束与未验证项

| 项 | 值 |
|---|---|
| 工作目录 | `E:\GhostOverlay` |
| 操作系统 / 架构 | Microsoft Windows NT 10.0.26300.0，x64 |
| Shell | Windows PowerShell 5.1.26100.10248（本轮工具环境实际为 Windows PowerShell 5.1） |
| .NET SDK | `dotnet --version` = **10.0.405**（与 `global.json` 一致：`rollForward: latestFeature`, `allowPrerelease: false`） |
| 运行时 | `Microsoft.NETCore.App 10.0.16`、`Microsoft.WindowsDesktop.App 10.0.16`、`Microsoft.AspNetCore.App 10.0.16` |
| 被测主工程 | `GhostOverlay.csproj`（`net10.0-windows`，WPF+WinForms，`win-x64`，自包含，非单文件，不裁剪） |
| 测试工程 | `tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj`（`OutputType=Exe`，自定义控制台测试运行器） |
| 现有发布包 | `release/GhostOverlay-v1.2.3-win-x64.zip`，75,893,428 字节，SHA-256 `B7E949CA12D8D3C5BC60F06587F0D303E201EB1CFDA8ABF01904AF23D5903C68`，mtime `2026-12-26T03:04:48.9039632+08:00` |
| 工作区状态 | tracked 文件 132 个；untracked：`archive/`、`release/`（`.gitignore:4` 的 `Release/` 忽略）、`audit/`、`docs/changes.diff`、`docs/先读我.md`、`docs/地图核对.md`。`git ls-files archive`、`git ls-files release` 均为空（已实测） |

**本轮临时目录（全部位于 `%TEMP%`，未写入工作区业务文件）**：`C:\Users\Egoist\AppData\Local\Temp\go-verify-20261231\`
- `snap`：`git archive HEAD` 新导出的干净快照（本轮所有常规重建的源码）
- `publish-clean` / `publish-pathmap`：HEAD 快照的普通发布 / 加 `PathMap` 发布输出
- `snap-bat`：另一份全新 HEAD 快照，用于执行 `publish.bat` 副本
- `repro-publish`：在原始 RC3 源码路径重建的发布输出
- `release-x` / `rc1-x` / `v122-x`：release ZIP、RC1 ZIP、v1.2.2 ZIP 解压目录
- `tool`：本轮编写的临时 C# 元数据检查工具（无第三方包，仅用 System.Reflection.Metadata / PEReader），输出转存于 `audit/logs/v03-*`
- `ws-artifacts`：当前工作区重跑构建/测试时通过 `--artifacts-path` 指定的临时产物目录
- 另在 `C:\Users\Egoist\AppData\Local\Temp\opencode\GhostOverlay-1.2.3-RC3-publish\GhostOverlay` 重建目录用于字节级复现（该路径在审计开始时**不存在**，由本轮用 HEAD 快照新建，不是原始遗留源码；原构建目录/原构建机状态已不可得）。

**约束遵守（已实测核对）**：
- 未修改任何业务源码、Data、Assets、docs、README、release；未运行工作区 `publish.bat`；未删除工作区 `archive/` 或任何文件。
- 工作区复跑 4 条规定命令时使用 `--artifacts-path <TEMP>` 将输出/中间产物定向到临时目录，编译输入仍来自当前工作区（含 `archive/`）；执行前后 `git diff` 为空、`git status --porcelain` 保持一致。
- 写入工作区的文件仅：`audit/verification.md`、`audit/logs/*`。其余构建/发布均在 `%TEMP%`。
- `publish.bat` 的行为测试是在 `%TEMP%\go-verify-20261231\snap-bat` 中对脚本副本执行的，不是工作区原脚本。

**本轮未验证 / 未能证明**：
- 未在真实游戏中启动验证覆盖层、快捷键、焦点、窗口交互；测试声明不访问游戏。
- 未在无交互桌面/CI/服务账户/断网环境实测；未做安全扫描或额外静态分析器（仓库无此配置）。
- `publish.bat` 未在工作区运行；“当前工作区运行它会在 publish 失败”由静态参数等价与当前工作区构建失败推得（**静态判断**），不是直接执行观测。
- 未证明 release ZIP 的原始构建者、构建墙钟时间与原始构建机环境；但已证明相同 SDK/参数/原始路径下当前环境可从 HEAD 逐字节重现其 `GhostOverlay.dll`。
- 未证明该 ZIP 的压缩字节由 `publish.bat` 的 `Compress-Archive` 在历史时刻生成；仅证明其解压后的 326 个文件载荷与在 RC3 路径重建的发布输出完全一致（**已实测**）。`publish.bat` 副本新生成的 ZIP 字节/大小与现有 `release/` ZIP 不同（见 5.1）。
- 未验证 `archive/` 与 `release/` 的来源/出现时间；`archive/GhostOverlay-v1.2.2` 与本轮解压出的 ZIP 解压副本可能由前序审计操作产生，无法从 git 判定。

---

## 2. 命令与结果

耗时为本轮对整条命令（含进程启动）的墙钟测量；日志均为 UTF-8。

### 2.1 规定命令（当前工作区 `E:\GhostOverlay`）

首轮原样执行日志保留：`audit/logs/build-debug.log`、`build-release.log`、`test-debug.log`、`test-release.log`。

| # | 命令 | 退出码 | 关键输出 | 日志 |
|---|---|---|---|---|
| W1 | `dotnet build GhostOverlay.csproj -c Debug` | **1** | `生成失败。`；0 个警告，**856 个错误**；首条 `Integration\PanelDock.cs(5,23): error CS0101: 命名空间“GhostOverlay”已经包含“PanelDock”的定义` | `audit/logs/build-debug.log`（首轮原样） |
| W2 | `dotnet build GhostOverlay.csproj -c Release` | **1** | 同上，0 个警告，**856 个错误** | `audit/logs/build-release.log`（首轮原样） |
| W3 | `dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Debug` | **1** | 测试工程构建 ProjectReference 失败：`生成失败。请修复生成错误并重新运行。`；**0 个测试用例执行**（无 `[通过]/[失败]` 行与统计） | `audit/logs/test-debug.log`（首轮原样） |
| W4 | 同上 `-c Release` | **1** | 同上，**0 个测试用例执行** | `audit/logs/test-release.log`（首轮原样） |

**续审复核（已实测，避免写入工作区，增加 `--artifacts-path <TEMP>` 重定向产物）**：

| # | 命令（工作区 `E:\GhostOverlay`） | 退出码 | 实测结果 | 日志 |
|---|---|---|---|---|
| W1' | `dotnet build GhostOverlay.csproj -c Debug --artifacts-path %TEMP%\go-verify-20261231\ws-artifacts` | **1** | `生成失败。`；0 个警告，**856 个错误**；首条 `E:\GhostOverlay\Integration\PanelDock.cs(5,23): error CS0101` | `recheck-workspace-build-debug.log` |
| W2' | 同上 `-c Release` | **1** | 同上，**856 个错误** | `recheck-workspace-build-release.log` |
| W3' | `dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Debug --artifacts-path ...` | **1** | `生成失败。请修复生成错误并重新运行。`；编译输出含 856 个 `error CS`（主工程同因）；无测试执行 | `recheck-workspace-test-debug.log` |
| W4' | 同上 `-c Release` | **1** | 同上 | `recheck-workspace-test-release.log` |

- 说明：`--artifacts-path` 只改变输出/中间目录位置，不改变当前工作区 `Compile` 项来源；两轮（原样命令与重定向产物）结果一致——退出 1、856 个错误、测试 0 执行（**已实测**）。
- 首轮报告耗时（Debug 4.2s、Release 1.7s、测试 1.9s/1.8s）为前序会话记录；本轮未重复测原样耗时不改变退出码/错误数事实。

**根因定位（已实测/静态）**：
- `dotnet msbuild GhostOverlay.csproj -getItem:Compile`（本轮只读查询，日志 `recheck-workspace-compile-items.log`）：`Compile` 共 **79** 项，其中 `archive\*` **41** 项、非归档主源码 **38** 项。`archive/` 下 `*.cs` 实测 **41** 个（`archive\GhostOverlay-v1.2.2\`）。
- `GhostOverlay.csproj:43`：`<DefaultItemExcludes>$(DefaultItemExcludes);tests\**;samples\**;Backups\**</DefaultItemExcludes>` —— 排除 tests/samples/Backups，**未排除 archive**。SDK 默认 `**/*.cs` 把 `archive\GhostOverlay-v1.2.2\**` 下的旧版同名类型/成员与 V1.2.3 源码一起编译，产生 CS0101/CS0111/CS0102/CS0579 等 856 个错误。
- 首轮报告称“根目录 38 个主源码”措辞不准确：正确为**项目参与编译的非归档主源码共 38 个 `.cs`（分布在根目录与 Models/Services/Views/Integration/Interop 等子目录）**，另 41 个来自 `archive/`，合计 79；根目录直系 `.cs` 实为 9 个。
- `git archive HEAD` 导出的 `head.zip` 共 165 个条目、`archive/` 条目 0；解压快照不含 `archive/`。干净快照构建/测试全部通过（见 2.2），因此缺陷不是 git 跟踪的 V1.2.3 源码逻辑错误，而是工程默认 glob 对工作区归档目录无免疫。

### 2.2 干净 HEAD 快照对照（`%TEMP%\go-verify-20261231\snap`，来自 `git archive HEAD`）

| # | 命令（工作目录 `snap`） | 退出码 | 耗时 | 关键输出 | 日志 |
|---|---|---|---|---|---|
| C1 | `dotnet build GhostOverlay.csproj -c Debug` | **0** | 2.11s | `已成功生成。 0 个警告 0 个错误` | `audit/logs/recheck-clean-build-debug.log` |
| C2 | `dotnet build GhostOverlay.csproj -c Release` | **0** | 2.00s | 同上 | `recheck-clean-build-release.log` |
| C3 | `dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Debug` | **0** | 32.21s | `通过 20 项，失败 0 项。`；`预览图 16 张：...\snap\samples\previews-20261218`（实测该目录 16 张 PNG） | `recheck-clean-test-debug.log` |
| C4 | 同上 `-c Release` | **0** | 30.72s | `通过 20 项，失败 0 项。`；预览图 16 张（同一临时 samples 目录） | `recheck-clean-test-release.log` |
| C5 | `dotnet publish GhostOverlay.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=embedded -o %TEMP%\go-verify-20261231\publish-clean` | **0** | 0.97s | 输出 326 个文件；DLL SHA-256 `0225BAEFDAD8C4D8DAC32DAA7EC2A17DDC248B140C3657271787434B23B4EDA2`，3,801,088 B | `recheck-clean-publish.log` |
| C6 | 同 C5 另加 `-p:PathMap="C:\Users\Egoist\AppData\Local\Temp\go-verify-20261231\snap=E:\GhostOverlay\"`，输出到 `publish-pathmap` | **0** | 1.29s | DLL SHA-256 `0B114B65A44AEECAD2957FB2C0D11CFEBB6A15A64D846D6F6020FDB1F0EF6F52`，3,800,576 B | `recheck-clean-publish-pathmap.log` |
| C7 | 在原始 RC3 路径重建（见 §4.4 命令） | **0** | — | DLL SHA-256 **`1712F3996E4D6B6685D53A6C4930FD79166F4D1B21A6AD5409E74E32D203063F`**，3,801,088 B，与 release ZIP 内 DLL 逐字节相同 | `recheck-rc3-path-repro.log`；`v03-repro-summary.txt` |

- **首轮报告哈希口径纠正**：首轮 C5 的 `2200FAAA0276D2DB71CA9C18DE25A3A9166B6B3BB6384800641A694ABE4E7308` 是旧快照路径 `%TEMP%\go-clean-v123` 下的结果（首轮日志 `clean-publish.log` 可对应）；本轮新快照路径得到 `0225BAEF...`。**普通干净发布的 DLL 哈希本身依赖源码根路径**，不是固定常量；只有固定 `PathMap` 后才会跨临时路径稳定（首轮 `go-clean-v123` 与本轮 `go-verify-20261231\snap` 的 PathMap 输出均为 `0B114B65...`，两轮独立实测）。
- 干净快照文件来自 `HEAD` 单提交，132 个 tracked 文件；快照内构建/测试期间生成 `bin/obj/samples` 仅在临时目录。

---

## 3. 测试有效性评估

### 3.1 运行方式与统计口径
- 测试工程是自包含控制台程序，`Main` 直接调用 20 个 `Run("名称", TestXxx)`（`tests/GhostOverlay.SmokeTests/Program.cs:56-94`），**不是** xUnit/NUnit/MSTest，不能用 `dotnet test` 运行，也不产出 TRX/覆盖率/机器可读结果。
- 断言库 `tests/GhostOverlay.SmokeTests/TestAssert.cs:7-41`：`Check.True/False/Equal/Contains/SequenceEqual`，失败即 `throw new Exception("断言失败：...")`。
- 运行器 `Program.cs:96-120`：捕获异常 → `_failed++` 并打印 `[失败] 名称` 与消息；成功 `_passed++` 打印 `[通过] 名称`；`Main` 返回 `_failed == 0 ? 0 : 1`（`Program.cs:93`）。退出码与统计可信。
- 静态统计（本轮复核数量）：`Program.cs` 中 `Check.` **273** 处、`V2Tests.cs` **686** 处，合计 **959** 处（循环内断言实际执行次数更多）。20 个 `Run("` 注册点。每个测试组都有多断言，不存在只渲染不校验的空测试组（首轮逐组统计保留：9–150 处/组）。

| 测试组 | Check 调用点 | 测试组 | Check 调用点 |
|---|---:|---|---:|
| TestHotkeyParser | 9 | TestPanelDockV2 | 59 |
| TestSettingsValidator | 30 | TestAtlasV2Content | 70 |
| TestKeyboardShortcutMonitor | 12 | TestPaperPanelsV2 | 150 |
| TestDataRepository | 50 | TestWindowReuseV21 | 66 |
| TestAdjustedAtlasHandling | 9 | TestWindowStabilityV22 | 75 |
| TestEvidenceFilter | 19 | TestAltTabStatePreservationV22 | 85 |
| TestQuerySession | 55 | TestDelayedActivationSafetyV22 | 27 |
| TestFocusPolicy | 11 | TestInteractionStressV22 | 49 |
| TestMapSelectorWindow | 13 | TestInteractionAndLayoutV2 | 99 |
| TestSettingsAndPortableStore | 65 | TestPreviewsV2 | 6 |

### 3.2 本次真实结果
- 当前工作区：W3/W4 与 W3'/W4' 均在构建阶段失败，**执行 0 组、通过 0、失败 0、跳过 0**（无用例运行，不能记为“测试失败条目”）。
- 干净 HEAD 快照：Debug 与 Release 均执行 20 组、通过 20、失败 0、跳过 0；输出 `通过 20 项，失败 0 项。`，退出码 0。相关环境变量 `GHOSTOVERLAY_ONLY`、`GHOSTOVERLAY_TEST_TRACE` 本轮实测为空。
- 测试只证明仓库自身逻辑和内置数据；不证明 release ZIP 运行时行为，也不替代真实游戏内验收。

### 3.3 断言是否真正有效
- 首轮扫描未发现恒真断言（`Check.True(true` / `Check.False(false` / `Check.Equal(x, x)` 形式）或包住断言的 `catch {}`；本轮复核 `catch` 出现次数：`Program.cs` 2 处、`V2Tests.cs` 4 处，合计 6 处，与首轮结论一致（逐行语义沿用首轮静态检查，本轮未逐行重读全部测试文件）。
- 首轮静态定位：`Program.cs:110` 运行器统计失败；`Program.cs:1140` 预览目录清理；`V2Tests.cs:153/184/195` 期望 `PanelDock` 非法参数抛 `ArgumentOutOfRangeException` 并置标志位供后续断言；`V2Tests.cs:2584` 位于 `finally` 清理路径。未发现吞掉断言异常导致假通过。
- 测试内容有实质覆盖：热键解析、设置校验、真实数据/Atlas 50 底图哈希与点位、证据筛选、会话状态机、焦点策略、真实 WPF 窗口创建与交互压力（F6/F7 各 100 次、Alt+Tab、延迟激活、窗口复用/释放）、预览图渲染。数据类测试通过 `repo.Checks.All(c => c.Passed)`（`Program.cs:314`）串联校验清单。
- 限制：**自证式内部测试**，只验证仓库逻辑与内置数据，不验证发布 ZIP 是否由当前源码构建；本轮通过 DLL 字节级复现另行补上了 ZIP 与 HEAD 的一致性证据（见 §4.4），但仍不替代游戏内验收。

### 3.4 环境依赖与副作用（有效性限制）
- 强依赖 Windows + WPF + 可用桌面会话：测试中实例化/展示真实 WPF 窗口（`Program.cs:626,659,668,870,880,1023,1109`；`V2Tests.cs:219,231,519,564,608,687,838,859,957,972`），并使用 16 张预览图渲染/合成。本轮桌面会话两次 20/20 通过；**无交互桌面/服务会话/CI 下未验证**，预计会失败或挂起。
- 写副作用：测试固定向 `<projectRoot>/samples/previews-20261218` 写 16 张 PNG（`Program.cs:61,90,1072-1073,1109-1127`）；本轮仅在临时快照写入（实测 16 张）。若在原工作区成功运行会生成未跟踪 `samples/`；`.gitignore` 未忽略 `samples/`。
- 无休眠式 wait：静态扫描 `Thread.Sleep|Task.Delay` 命中 0（本轮复核）；依赖 WPF Dispatcher/消息循环，本轮耗时 Debug 32.21s、Release 30.72s，CI 下可能受桌面与负载影响。

### 3.5 跳过/过滤机制风险
- `Program.cs:98-101`：若环境变量 `GHOSTOVERLAY_ONLY` 非空，名称不包含该子串的测试直接 `return`，不打印 `[跳过]`，最终仅输出 `通过 N 项，失败 0 项` 并以 0 退出。本次实测两个环境变量均为空，20 组全部执行。
- `Program.cs:115`：`GHOSTOVERLAY_TEST_TRACE=1` 仅增加堆栈输出，不影响执行。

---

## 4. 现有发布包核验与 V-03 根因实证

### 4.1 包体与条目（已实测，日志 `recheck-release-verification.log`）
- ZIP 大小 75,893,428 字节；SHA-256 `B7E949CA12D8D3C5BC60F06587F0D303E201EB1CFDA8ABF01904AF23D5903C68`；mtime `2026-12-26T03:04:48.9039632+08:00`。
- ZIP 条目 **328** = 326 个文件 + 2 个目录；解压后 326 个文件；顶层均为 `GhostOverlay\`；越界/含 `..` 条目 0；`Expand-Archive` 成功。
- 文件类型：264 个 `.dll`、50 个 `.png`、10 个 `.json`、2 个 `.exe`（`GhostOverlay.exe`、运行时调试辅助 `createdump.exe`）。
- 合计未压缩大小 173,127,875 字节（约 165.11 MiB），与 326 文件发布输出一致。

### 4.2 不应分发内容检查（已实测）
- 危险扩展名扫描 `.pdb/.cs/.xaml/.csproj/.sln/.md/.bat/.ps1/.zip/.log/.bak/.tmp/.diff/.csv/.config`：**0 个命中**。
- 路径扫描 `tests|archive|samples|docs` 目录：**0 个命中**。
- 10 个 `.json` = `Data/` 7 个正式数据 + `Assets/Atlas/atlas.json` + `GhostOverlay.deps.json` + `GhostOverlay.runtimeconfig.json`（后两者为运行清单；首轮已单独检查 deps 不含 SmokeTests/archive/samples 字样）。
- 无独立 `.pdb`，但 `GhostOverlay.dll` 含 `EmbeddedPortablePdb` 调试目录（见 V-06）。

### 4.3 运行资源、嵌入资源与版本（已实测）
- `Data/` 7 个文件 + `Assets/Atlas/atlas.json` + `Assets/Atlas/base/**/*.png` 50 张：共 **58** 个文件，对 HEAD 快照逐文件 SHA-256 比对 **58/58 一致，0 不匹配、0 缺失**。
- 主 DLL 的 ManifestResource 表（元数据读取）：2 个资源——`GhostOverlay.g.resources`、`GhostOverlay.FieldNotes.json`（即 `Assets/Atlas/field-notes.json` 以嵌入资源分发；`paper.png` 作为 WPF Resource 打进 `GhostOverlay.g.resources`；因此二者不以松散文件出现在 ZIP，属设计行为，非缺失）。
- 版本信息（`FileVersionInfo`，已实测）：
  - `GhostOverlay.exe`：544,768 B，SHA-256 `0CB3E1CF794BC5A11E5B7E7D06B82CC33195C6130E5B629F0988B41672BB883B`，FileVersion `1.2.3.0`，ProductVersion `1.2.3`，Product `GhostOverlay`。
  - `GhostOverlay.dll`：3,801,088 B，SHA-256 `1712F3996E4D6B6685D53A6C4930FD79166F4D1B21A6AD5409E74E32D203063F`，FileVersion `1.2.3.0`，ProductVersion `1.2.3`，Product `GhostOverlay`。
  - 干净发布 `GhostOverlay.exe` 哈希同为 `0CB3E1CF...`；干净发布 DLL 为 `0225BAEF...`（同大小、同版本）。

### 4.4 与当前 HEAD / 干净重建产物的关系与 V-03 根因

#### 4.4.1 文件级对比（已实测）

| 对比 | 结果 |
|---|---|
| release ZIP 解压 326 文件 vs 新干净发布 `publish-clean` 326 文件 | 文件名集合完全相同（onlyA=0, onlyB=0）；**325 个哈希相同，唯一不同：`GhostOverlay.dll`**（ZIP `1712F399...` vs `0225BAEF...`，同为 3,801,088 B）；`GhostOverlay.exe` 相同 |
| release ZIP 解压 326 文件 vs 原 RC3 路径重建 `repro-publish` 326 文件 | **326/326 文件名与 SHA-256 全部相同（0 不同）** |
| 首轮旧快照发布（`%TEMP%\go-clean-v123`，首轮记录） | DLL `2200FAAA...`；与本轮新路径 `0225BAEF...` 不同，说明未加 `PathMap` 时普通构建对源码路径敏感 |
| 首轮与本轮两次独立 `PathMap=$snap=E:\GhostOverlay\` 发布 | DLL 均为 `0B114B65...`，3,800,576 B；说明映射到同一有效路径后输出可复现 |
| 归档 RC1 / v1.2.2 | RC1 DLL `AF03D6F5...`（3,801,088 B，MVID `e480af34-6380-4ae8-9190-5b848a273502`，146 类型/1815 方法）；v1.2.2 DLL `97DD2F58...`（3,781,120 B，MVID `29817036-abb9-4c50-965f-5b8d6e3c348c`，142 类型/1781 方法）；release 为 `1712F399...`（147 类型/1817 方法），三者互不相同 |

#### 4.4.2 PE/CLI 与嵌入 Portable PDB 元数据（已实测；工具输出存 `audit/logs/v03-*`）

| 字段 | release ZIP DLL | 新干净发布（`snap` 路径） | 原 RC3 路径复现 | 说明 |
|---|---|---|---|---|
| SHA-256 | `1712F3996E4D6B6685D53A6C4930FD79166F4D1B21A6AD5409E74E32D203063F` | `0225BAEFDAD8C4D8DAC32DAA7EC2A17DDC248B140C3657271787434B23B4EDA2` | `1712F3996E4D6B6685D53A6C4930FD79166F4D1B21A6AD5409E74E32D203063F` | 复现与 ZIP 完全一致 |
| 大小 | 3,801,088 B | 3,801,088 B | 3,801,088 B | — |
| MVID | `f7ea6b6c-2700-485a-91b0-84a3d419ec2e` | `76976f87-9990-4528-b034-f4a9e5cdd421` | `f7ea6b6c-2700-485a-91b0-84a3d419ec2e` | 确定性构建下 MVID 也随 PDB/路径变化 |
| PE COFF TimeDateStamp | `0xDC52AE4A` | `0xC9222BE0` | `0xDC52AE4A` | 确定性构建的哈希派生时间戳 |
| 类型 / 方法 / 字段定义数 | 147 / 1817 / 1063 | 147 / 1817 / 1063 | 147 / 1817 / 1063 | 元数据规模相同 |
| CodeView（内嵌 PDB 入口） | guid `af4a402e-f1f0-44f8-a524-fe98e812d251`, age 1, path `GhostOverlay.pdb` | guid `78ce911a-347a-4d4b-970f-0002e7339067`, age 1 | 与 release 相同 | — |
| EmbeddedPortablePdb 大小 | 51,111 B | 51,095 B | 51,111 B | 路径字符串长度影响压缩后 PDB 大小 |
| PDB Id（20 字节） | `2E404AAFF0F1F844A524FE98E812D251852DA89C`（GUID `af4a402e-...`, stamp `0x9CA82D85`） | `1A91CE787A344B4D970F0002E73390679F8213CC`（GUID `78ce911a-...`, stamp `0xCC13829F`） | 与 release 相同 | — |
| PDB 文档数 | 60 | 60 | 60 | 38 源 `.cs` + 13 生成 `.g.cs` + 9 `.xaml` |
| 自定义调试信息数 | 23 | 23 | 23 | 含编译器版本、引用程序集清单等；未见 SourceLink/commit 信息 |
| 编译器版本（CDI） | `5.9.0-1.26570.119+13555f31c663b9fca05fc48a172e8be68c334d5c`；source-file-count 51 | 同左 | 同左 | Roslyn 版本一致 |
| AssemblyFileVersion / InformationalVersion / Configuration | `1.2.3.0` / `1.2.3` / `Release` | 同左 | 同左 | 无提交 SHA 等来源标识 |

#### 4.4.3 PDB 文档表对照（已实测）

- release 的 60 个 PDB 文档路径全部以
  `C:\Users\Egoist\AppData\Local\Temp\opencode\GhostOverlay-1.2.3-RC3-publish\GhostOverlay\`
  为根（含 13 个 `obj\Release\net10.0-windows\win-x64\*.g.cs` 生成文件）；新干净发布的文档根为
  `C:\Users\Egoist\AppData\Local\Temp\go-verify-20261231\snap\`；两者相对路径集合完全相同。
- 逐文档哈希对比：
  - **release vs 新干净发布：60/60 文档哈希完全一致，diff=0**（38 个源 `.cs` 用 SHA-256，9 个 `.xaml` 用 SHA-1，13 个生成 `.g.cs` 用 SHA-256）。
  - **release vs 原 RC3 路径复现：`v03-pdb-documents-release.tsv` 与 `v03-pdb-documents-repro-rc3-path.tsv` 文件级字节一致**（60 条逐行相同）。
  - **HEAD 文件对照**：38 个源 `.cs` 的文档哈希与 HEAD 快照原文件 SHA-256 逐一相同；13 个生成 `.g.cs` 与 HEAD 快照 Release 构建生成的同名文件哈希相同；9 个 XAML 的文档哈希算法为 **SHA-1**（不是 SHA-256），实测 `App.xaml` 原文件 SHA-1 = `058D6D133250DAF6B8EAD93543957293261EA81E`，与 release PDB 文档哈希一致。首轮若把 XAML 文档当 SHA-256 或直接对比会误判，这里已按算法纠正。
  - **release vs RC1**：60 个文档中 58 个哈希一致，2 个不同：`Views\FieldNotes.cs`（release `967F6ABA...` vs RC1 `98477128...`）与 `Views\MapPanelView.xaml.cs`（release `20BEFAF5...` vs RC1 `DB5EB5BA...`）；RC1 的文档根为 `...\opencode\GhostOverlay-1.2.3-publish\GhostOverlay\`。
- release vs v1.2.2：release 的 60 个文档中有 15 个哈希不同、1 个文件（`Views\FieldNotes.cs`）在 v1.2.2 文档表中不存在；v1.2.2 只有 59 个文档，程序集版本 1.2.2.0。故 release 不是 v1.2.2。

#### 4.4.4 IL 与代码语义对照（已实测）

- 用 `System.Reflection.Metadata` 读取每个方法的 IL 字节并计算 SHA-256，按“完整嵌套类型名 + 方法名 + 重载序号”对齐：
  - **release vs 新干净发布**：`same=1817, diff=0, onlyA=0, onlyB=0`（`v03-il-compare-release-vs-clean.tsv`）。
  - **release vs 原 RC3 路径复现**：`same=1817, diff=0, onlyA=0, onlyB=0`（`v03-il-compare-release-vs-repro.tsv`）。
  - **release vs RC1**：`same=175, diff=1638, onlyA=4, onlyB=2`（`v03-il-compare-release-vs-rc1.tsv`）；RC1 与 release 差异很大，进一步否定“release 是 RC1 改名”。
- 结合 60/60 文档哈希一致与 326/326 文件一致，**没有发现任何源码/IL 差异**；DLL 差异集中在与路径相关的内嵌 PDB 及其派生确定性哈希（PDB Id、MVID、PE TimeDateStamp/校验和、EmbeddedPortablePdb 压缩数据）。

#### 4.4.5 字节级复现命令与结果（已实测）

在 `%TEMP%` 新建独立目录，取 HEAD 干净快照放到 release PDB 记录的原始源码路径（该路径审计开始时不存在），执行与 `publish.bat:15` 等价的发布参数：

```powershell
$root = Join-Path $env:TEMP 'go-verify-20261231'
git -C E:\GhostOverlay archive --format=zip -o "$root\head.zip" HEAD
$target = 'C:\Users\Egoist\AppData\Local\Temp\opencode\GhostOverlay-1.2.3-RC3-publish\GhostOverlay'
Expand-Archive -LiteralPath "$root\head.zip" -DestinationPath $target
dotnet publish "$target\GhostOverlay.csproj" -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=embedded `
  -o "$root\repro-publish"
```

结果：exit=0；生成 `GhostOverlay.dll` 大小 3,801,088 B、SHA-256 **`1712F3996E4D6B6685D53A6C4930FD79166F4D1B21A6AD5409E74E32D203063F`**，与 release ZIP 内 DLL 完全一致；`repro-publish` 全部 326 个文件与 ZIP 解压文件逐一哈希相同。日志：`audit/logs/recheck-rc3-path-repro.log`、`audit/logs/v03-repro-summary.txt`。

#### 4.4.6 根因结论与边界

- **根因（已实测，置信度高）**：`GhostOverlay.csproj:32-33` 配置了 `DebugType=embedded` 与 `Deterministic=true`，但未设置 `PathMap` 或 `ContinuousIntegrationBuild`。Roslyn 把**绝对源码路径**写入嵌入的 Portable PDB 文档表、CodeView/PDB 标识；这些字节参与 DLL 内容及确定性 MVID/PE 时间戳计算。release 是在 `C:\Users\Egoist\AppData\Local\Temp\opencode\GhostOverlay-1.2.3-RC3-publish\GhostOverlay` 构建的（PDB 文档路径直接证明），而审计在 `%TEMP%\go-clean-v123` / `%TEMP%\go-verify-20261231\snap` 重建时路径不同，所以 DLL 哈希不同。`deterministic=true` 只保证“相同输入 + 相同路径 → 相同输出”，不保证跨路径一致。
- **不是**：源码快照不一致（60/60 文档哈希一致、1817/1817 IL 一致、326/326 文件一致）；不是 SDK 小版本或运行时依赖差异（同一 SDK 10.0.405 + 运行时 10.0.16 在原始路径直接逐字节复现 `1712F399...`）；不是 RC1 改名（RC1 2 个文档/大量 IL 不同）；不是 v1.2.2 旧 DLL。
- **首轮解释修正**：首轮 C6 用 `PathMap=$snap=E:\GhostOverlay\` 得到 `0B114B65...`，与 release 不匹配是**预期**，因为 release PDB 文档路径是 RC3 临时目录，不是 `E:\GhostOverlay\`；首轮“未能定位具体原因”现由 §4.4.5 的字节级复现闭环。首轮旧快照 `2200FAAA...` 也仅是旧临时路径的特例，不是 HEAD 的唯一发布哈希。
- **结论边界（未能证明）**：
  - 不能证明原始构建的具体时间、操作者、构建机镜像，也不能证明原始 `opencode\...RC3-publish` 目录当时与本次 HEAD 快照逐文件同 mtime；但 DLL 字节级相同 + 60/60 文档哈希匹配已足以证明**该 DLL 的全部编译/嵌入输入与 HEAD 快照一致**。
  - 不能证明 `release/` ZIP 的压缩字节或打包命令由 `publish.bat` 在历史时刻产生；本次只验证了载荷等价（326/326 文件与 RC3 路径重建输出相同）及脚本副本行为（见 5.1）。
  - 不能证明 `release/` 或 `archive/` 的来源、出现时间；`RC3` 名称只来自嵌入 PDB 路径，审计时不存在该原始目录（本轮复现目录是新建的临时目录）。
  - 无法排除原始构建机存在其他不影响最终输出的环境差异（既然逐字节相同，这些差异对制品无影响）。

---

## 5. `publish.bat`、主工程与测试工程只读审查

### 5.1 `publish.bat` 行为（逐行静态 + 临时副本实测）

| 行 | 内容/作用 | 审计结论 |
|---|---|---|
| 1-4 | `chcp 65001`、`cd /d "%~dp0"` | 切到脚本所在仓库根；UTF-8 控制台 |
| 6 | `set "VERSION=1.2.3"` | 版本号硬编码，与 `GhostOverlay.csproj:17-20` 双写，无一致性校验 |
| 7-9 | `RELEASE_ROOT=%~dp0Release-%VERSION%`；`APP_DIR=%RELEASE_ROOT%\GhostOverlay`；`ZIP_PATH=%~dp0GhostOverlay-v%VERSION%-win-x64.zip` | 输出到仓库根 `Release-1.2.3\GhostOverlay\` 与仓库根 ZIP，**不是 `release\`** |
| 11-12 | 若 `Release-1.2.3` 或根 ZIP 已存在则提示“已有发布目录/压缩包，请先另存。”并 `exit /b 1` | 非破坏性保护；不清理/刷新 `release\` |
| 15 | `dotnet publish "GhostOverlay.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=embedded -o "%APP_DIR%"` | 参数与 csproj 一致；未加 `--no-restore`；不运行测试；当前工作区会因 `archive/` 在此失败（静态判断+等价命令实测） |
| 16-26 | 检查 errorlevel 与 `%APP_DIR%\GhostOverlay.exe` 是否存在 | 基本失败检测，不校验版本/文件清单/哈希 |
| 29 | `powershell -NoProfile -ExecutionPolicy Bypass -Command "... Compress-Archive -LiteralPath $src -DestinationPath $dst -CompressionLevel Optimal"` | 生成顶层 `GhostOverlay\` 的 ZIP；依赖 Windows PowerShell 5.1 |
| 30-40 | 检查 ZIP 生成成功/存在 | 不检查条目内容、不生成校验和/清单 |
| 42-45 | 打印成功路径，`endlocal` | 退出码 0 |

**临时副本实测（已实测，日志 `audit/logs/recheck-publish-bat-copy.log`）**：在全新 HEAD 快照 `snap-bat` 中执行 `cmd /c publish.bat`：
- 首次运行 exit=0（10.47s）：输出目录 `...\go-verify-20261231\snap-bat\Release-1.2.3\GhostOverlay\` 与 `...\snap-bat\GhostOverlay-v1.2.3-win-x64.zip` 均生成；ZIP 328 条目 = 326 文件 + 2 目录，顶层 `GhostOverlay`；ZIP 75,893,507 B、SHA-256 `83FEF88A0185F2AEC74429298DCA1A78093853149FF06748DCE61AC0E1E53C1A`；发布目录 DLL `E1A26F0AA950BC0C11799BEFA3B7674BB4BBE017DBF12151609568974BB3C33C`（与 `snap-bat` 路径对应）、exe `0CB3E1CF...`；工作区 `release/` 未变化。
- 第二次运行：输出 `已有发布目录，请先另存。`，退出码 1；根 ZIP 的最后写入时间未变，`Release-1.2.3` 仍在；未删除/覆盖任何旧产物。
- 脚本副本新生成 ZIP 与现有 `release/` ZIP 大小不同（75,893,507 vs 75,893,428），且输出位置不同：进一步证明 `release/` 现有 ZIP 不由脚本自动刷新；两者载荷差异主因是源码路径不同导致 DLL 哈希不同，另 ZIP 元数据/压缩也可能不同（未逐字节比较两个 ZIP 容器，仅比较载荷与大小）。
- **删除/移动命令扫描**：`Select-String -Path publish.bat -Pattern '\b(del|erase|rd|rmdir|Remove-Item|rm|rmtree|Move-Item)\b'` 命中 0（已实测）。脚本不存在任何删除或移动操作，任务简报中“运行 publish.bat 会清空 release/”前提不成立。按硬约束未在工作区运行它。

因此，现有 `release\GhostOverlay-v1.2.3-win-x64.zip` 既不是 `publish.bat` 输出位置，也不能由脚本重建后自动替换；被 `.gitignore:4` 的 `Release/` 忽略、未被 git 跟踪，属于脱离版本管理与发布脚本的“孤儿交付物”。

### 5.2 `GhostOverlay.csproj`（已实测读取）
- 版本与元数据：`Version 1.2.3`、`AssemblyVersion/FileVersion 1.2.3.0`、`InformationalVersion 1.2.3`、`Product/AssemblyTitle GhostOverlay`（第 17-22 行）。
- 发布形态：`RuntimeIdentifier=win-x64`、`SelfContained=true`、`PublishSingleFile=false`、`PublishTrimmed=false`、`DebugType=embedded`、`Deterministic=true`（第 28-33 行）；**未固定 `PathMap`、未启用 `ContinuousIntegrationBuild`、无 SourceLink/提交 SHA 写入**，是 V-03 路径依赖与 V-06 路径暴露的直接配置条件。
- 编译排除项第 43 行仅 `tests\**;samples\**;Backups\**`，**漏 `archive\**`**（V-01 根因）。
- 资源：`Assets\GhostOverlay.ico` Resource、`Assets\Atlas\field-notes.json` EmbeddedResource（LogicalName `GhostOverlay.FieldNotes.json`）、`Assets\Casebook\paper.png` Resource、`InternalsVisibleTo GhostOverlay.SmokeTests`（第 46-51 行）；与 DLL ManifestResource 表一致（`GhostOverlay.g.resources`、`GhostOverlay.FieldNotes.json`）。
- 分发内容：`Data\**\*.json` None CopyToOutput/Publish PreserveNewest；`Assets\Atlas\atlas.json` 与 `Assets\Atlas\base\**\*.png` Content CopyToOutput/Publish PreserveNewest（第 53-58 行）；ZIP 内 58 个 Data/Assets 文件与 HEAD 一致，规则生效。
- 无任何 `PackageReference`/`Using Include`，仅 SDK 与 WPF/WinForms 框架。

### 5.3 `tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj`
- `OutputType=Exe`、`net10.0-windows`、`UseWPF=true`、`UseWindowsForms=true`、`ImplicitUsings=disable`、`Nullable=enable`、`RuntimeIdentifier=win-x64`、`SelfContained=true`、`PublishSingleFile=false`、`PublishTrimmed=false`；`ProjectReference ..\..\GhostOverlay.csproj`。
- 无 `PackageReference`（无 xUnit/NUnit/MSTest/测试 SDK），无 `dotnet test` 集成；`NoWarn WFO0003` 同主工程。
- 未设置 `Version` 等（测试程序集默认版本，不影响交付）。

---

## 6. CI、NuGet 依赖、网络与静态/安全分析配置

| 检查项 | 结果（本轮复核/首轮保留） |
|---|---|
| CI 配置（`.github/`、`.gitlab-ci.yml`、`azure-pipelines.yml`、`appveyor.yml`、`.circleci/`、`Jenkinsfile`、`.drone.yml`） | **全部缺失**（本轮 `Test-Path` 复核为空） |
| `Directory.Build.props/targets`、`Directory.Packages.props`、`*.sln/*.slnx` | 缺失 |
| `.editorconfig`、`.globalconfig`、StyleCop/Sonar 配置、`SECURITY.md` | 缺失 |
| 静态/安全分析 | 未发现 CodeQL/Dependabot/分析器包/Sonar 配置；clean build 0 警告但无 `TreatWarningsAsErrors`、无额外分析器/安全扫描门禁 |
| `global.json` | 固定 SDK `10.0.405`、`rollForward: latestFeature`、`allowPrerelease: false`；本机 `dotnet --version` 10.0.405 匹配 |
| NuGet 包依赖 | 主/测试工程 `PackageReference` 命中 0；无 `packages.lock.json`、`NuGet.config` |
| NuGet 源 | 首轮记录仅 `nuget.org` 默认源；本轮未变更 |
| 构建/测试自动化 | 无脚本/流水线自动执行 Debug/Release 构建、测试、ZIP 校验；`publish.bat` 不跑测试、不生成 SHA-256/SBOM/签名 |
| 离线还原 | 未在断网环境实测（首轮保留限制；依赖本机 SDK/运行时包，构建快速成功不等于完全离线可还原） |

---

## 7. 发现列表

> 严重级别：Blocker / Critical / High / Medium / Low / Info。所有条目均基于本轮实际命令或只读检查；未能证明的推测不写入结论。

### V-01【Blocker（当前工作区）】未跟踪的 `archive/` 旧版源码被默认编译项纳入，导致当前工作区构建与测试全部失败
- **证据（已实测）**：
  - 首轮原样命令 W1/W2 均 `0 个警告，856 个错误`，首条 `Integration\PanelDock.cs(5,23): error CS0101`；W3/W4 在构建阶段失败、测试 0 执行（`audit/logs/build-debug.log`、`build-release.log`、`test-debug.log`、`test-release.log`）。
  - 续审以 `--artifacts-path %TEMP%` 重跑 4 条命令结果一致（exit=1；构建 856 错误；测试构建失败、无用例执行）（`recheck-workspace-*.log`）。
  - `GhostOverlay.csproj:43` 的 `DefaultItemExcludes` 为 `tests\**;samples\**;Backups\**`，未排除 `archive`；`dotnet msbuild GhostOverlay.csproj -getItem:Compile` 输出 79 项，其中 `archive\*` 41 项、非归档主源码 38 项（`recheck-workspace-compile-items.log`）；`archive/GhostOverlay-v1.2.2/` 实测 41 个 `.cs`；`git ls-files archive` 为空。
  - 干净 HEAD 快照（`head.zip` 165 条目、`archive/` 0 条目）C1-C4 构建 0 警告 0 错误、测试 20/20 ×2（`recheck-clean-*.log`）。
- **影响**：当前工作区及任何保留旧版解压副本的开发者/构建机无法编译主程序；`publish.bat` 会在发布步骤失败；冒烟测试无法执行；若 CI 直接以非干净工作区构建会被污染。干净 git 检出不受影响（已实测）。
- **修复建议**：在 `GhostOverlay.csproj:43` 的 `DefaultItemExcludes` 增加 `archive\**`（并排除任何历史解压目录）；更根本地把归档移出工程根或放到 SDK 默认 glob 之外；发布/CI 先检查 `git status --porcelain` 或从干净导出目录构建。
- **置信度/复现**：高；两轮共复现（原样命令 + 临时产物重定向），并在 clean HEAD 快照对照通过。

### V-02【High】`publish.bat` 输出位置与已交付 `release/` 脱节，且无校验和/清单/测试门禁，现有 ZIP 无法由脚本刷新
- **证据（静态+临时副本实测）**：
  - `publish.bat:7-9` 定义 `RELEASE_ROOT=%~dp0Release-%VERSION%`、`ZIP_PATH=%~dp0GhostOverlay-v%VERSION%-win-x64.zip`；`:11-12` 仅在根产物已存在时退出；`:15` 直接 publish 到 `%APP_DIR%`；`:29` 压缩到根 ZIP；无删除/移动命令（扫描 0 命中）；不运行测试、不生成 SHA-256/清单。
  - 在 `snap-bat` 干净快照执行脚本副本（已实测）：生成 `snap-bat\Release-1.2.3\GhostOverlay\` 与 `snap-bat\GhostOverlay-v1.2.3-win-x64.zip`（328 条目/326 文件）；第二次运行输出“已有发布目录，请先另存。”exit=1，ZIP mtime 不变、目录存在；`release/` 未变化（`recheck-publish-bat-copy.log`）。
  - 现有包位于 `release/GhostOverlay-v1.2.3-win-x64.zip`；`git ls-files release` 为空；`.gitignore:4` 为 `Release/` 将其忽略；`.gitignore:5` 忽略根 `GhostOverlay-v*-win-x64.zip`。
  - `publish.bat:6` 与 `GhostOverlay.csproj:17-20` 版本双写无一致性校验。
- **影响**：按脚本重新发布只得到根目录新目录与新 ZIP，`release/` 被引用/交付的旧 ZIP 保持原样，容易“源码改了但发布包还是旧的”或同版本多份不同二进制；包无哈希清单/签名/提交标识，无法校验对应关系；打包前不跑测试，回归可无拦截进入发布包。
- **修复建议**：统一发布输出目录/命名并同步 `.gitignore` 与文档；脚本原子更新 `release/` ZIP 或明确交付根目录产物；同步生成 `SHA256SUMS`/发布清单（版本、提交 SHA、构建时间、SDK 版本、文件数、字节数）；版本号单一来源；发布前强制跑 Debug/Release 冒烟测试并检查干净工作区；建议固定 CI 构建并加 `PathMap`/`ContinuousIntegrationBuild`。
- **置信度/复现**：高；脚本路径、命令、无删除为静态事实，脚本行为已在临时副本实测；仍遵守约束未在工作区运行原脚本。

### V-03【原 Medium → 已定位；剩余可追溯性风险降为 Low】release ZIP 的 `GhostOverlay.dll` 与普通干净重建哈希不同，根因为构建路径写入嵌入 PDB，源码内容已证成与 HEAD 一致
- **证据（已实测）**：
  - 差异：ZIP `GhostOverlay.dll` SHA-256 `1712F399...` vs 新临时路径干净发布 `0225BAEF...`（均 3,801,088 B）；ZIP 与旧路径 `%TEMP%\go-clean-v123` 的 `2200FAAA...` 也不同。ZIP 与干净发布 326 个文件仅此 1 个 DLL 不同；与 `PathMap=E:\GhostOverlay\` 的 `0B114B65...` 不同（预期，因 release PDB 路径为 RC3 临时目录）。
  - 元数据（`audit/logs/v03-info-*.tsv`）：release PDB 文档根 `C:\Users\Egoist\AppData\Local\Temp\opencode\GhostOverlay-1.2.3-RC3-publish\GhostOverlay\`；新干净发布文档根 `...\go-verify-20261231\snap\`；两者 60 个文档相对路径集合相同，**60/60 文档哈希完全相同**（38 源 `.cs` SHA-256 + 13 生成 `.g.cs` SHA-256 + 9 `.xaml` SHA-1；均与 HEAD 快照文件内容一致）。
  - IL 对照：release vs 新干净发布 `same=1817, diff=0`；release vs RC3 路径复现 `same=1817, diff=0`（`v03-il-compare-*.tsv`）。
  - 字节级复现：`git archive HEAD` 放到原 RC3 路径后同参数 `dotnet publish`，得到 DLL SHA-256 **`1712F399...`**、MVID `f7ea6b6c-...`、PDB Id `2E404AAF...`、EmbeddedPortablePdb 51,111 B，与 ZIP 内 DLL 相同；`repro-publish` 326/326 文件与 ZIP 解压内容哈希一致（`recheck-rc3-path-repro.log`、`v03-repro-summary.txt`）。
  - 对照 RC1/v1.2.2：RC1 `AF03D6F5...` 与 release 60 文档中 2 个不同（`Views\FieldNotes.cs`、`Views\MapPanelView.xaml.cs`）、IL `same=175, diff=1638, onlyA=4, onlyB=2`、类型 146 vs 147；v1.2.2 `97DD2F58...` 版本 1.2.2.0、142 类型。release 非 RC1 改名、非 v1.2.2。
- **根因（已实测闭环）**：`DebugType=embedded` + `Deterministic=true` 但未固定 `PathMap`：绝对源码路径进入 Portable PDB 文档/标识，进而改变 PDB 校验和、确定性 MVID、PE 时间戳与 DLL 字节。release 在 RC3 临时目录构建，普通干净发布在别的临时路径构建，故哈希不同；**不是源码差异、不是 SDK/运行时小版本差异**（同机 SDK 10.0.405/运行时 10.0.16 在 RC3 路径直接逐字节复现）。
- **影响**：已确认现有 ZIP 载荷与当前 HEAD 源码内容一致，原“来源未证成”的技术风险解除；但该版本发布过程**不可由任意路径复现同一哈希**（除非在原始临时路径或固定 PathMap/CI 路径），且程序集未记录 git 提交 SHA，长期可追溯性仍弱。
- **结论边界（未能证明）**：无法证明原构建者/构建墙钟/构建机镜像或 `publish.bat` 的压缩字节；无法证明 `release/` 与 `archive/` 的来源/时间；原始 RC3 目录审计时不存在，由本轮按 `git archive HEAD` 创建用于复现。
- **修复建议**：在 `GhostOverlay.csproj` 或发布脚本固定 `PathMap`（如 `$(MSBuildProjectDirectory)=/_/` 或 CI 固定路径）并设 `ContinuousIntegrationBuild=true`；在 `InformationalVersion`/发布清单写入提交 SHA 与 SDK 版本；CI 从干净 tag 重建并同时发布 `SHA256SUMS`；确认新包替换 `release/` 现有包（若要求字节可复现，统一从 CI 路径重建）。
- **置信度/复现**：高；字节级复现与文档/IL 全量对照，命令与日志齐全。

### V-04【Medium】缺少 CI、自动化质量门禁与显式静态/安全分析配置
- **证据（静态，本轮复核关键项）**：`.github/`、`.gitlab-ci.yml`、`azure-pipelines.yml`、`appveyor.yml`、`.circleci/`、`Jenkinsfile`、`.drone.yml`、`Directory.Build.*`、`Directory.Packages.props`、`*.sln`、`.editorconfig`、`*.globalconfig`、`packages.lock.json`、`NuGet.config`、CodeQL/Sonar/StyleCop 配置均缺失；`PackageReference` 0 命中；clean build 0 警告但无 `TreatWarningsAsErrors`/额外分析规则；`publish.bat` 不跑测试、不出校验和/清单。
- **影响**：V-01 这类由工作区内容导致的构建污染无法在提交/发布前拦截；Debug/Release 双配置测试、发布包内容检查、哈希核对全靠人工；缺少统一分析规则，回归与安全反模式只能靠评审发现。
- **修复建议**：最小 CI（干净检出 → 校验 `global.json` → Debug/Release build → Debug/Release 冒烟测试 → `dotnet publish`（固定 PathMap）→ 校验 58 个 Data/Assets、无 pdb/源码/测试条目、生成 SHA-256 清单与发布清单）；启用 `TreatWarningsAsErrors` 与 .NET 分析器，按需加 `.editorconfig` 与安全扫描（CodeQL/Dependabot/等价物）；把发布/测试结果作为门禁。
- **置信度/复现**：高；文件缺失/开关缺失为直接观测。

### V-05【Low】冒烟测试为桌面耦合的自定义控制台运行器，写工作区 `samples/`，且 `GHOSTOVERLAY_ONLY` 会静默跳过用例
- **证据**：`Program.cs:56-94` 手工注册 20 个 `Run`（本轮复核 20 个注册点、273+686=959 处 `Check.`），`:96-120` 自定义统计与退出码；无测试框架/TRX/覆盖率；`:61` 固定 `samples/previews-20261218`，`:1072-1073,1109-1127` 创建目录并写 16 张 PNG；`.gitignore` 未含 `samples/`；`:98-101` `GHOSTOVERLAY_ONLY` 非空时直接 `return`，不打印/不计 `_skipped`，仍输出 `通过 N 项，失败 0 项` 且退出 0；测试实例化/展示真实 WPF 窗口（`Program.cs:626,659,668,870,880,1023,1109`；`V2Tests.cs:219,231,519,564,608,687,838,859,957,972`）；本轮实测耗时 Debug 32.21s、Release 30.72s，环境变量为空、20/20 全执行，临时快照生成 16 张 PNG。
- **影响**：CI/服务账户/无桌面/锁屏会话下可能失败或超时，结果不可移植；在开发者工作区运行会在仓库根生成未跟踪 PNG；环境变量误设会让 CI 把子集当全量通过；桌面耦合压力测试放大不稳定性。
- **修复建议**：预览输出改到 `bin/`、`obj/` 或显式 `--output`/临时目录（若保留工作区输出则把 `samples/` 加入 `.gitignore`）；仅在显式开关下允许过滤并打印“跳过 N 项”，或让过滤模式返回非零/标注不完整；将 16 张预览渲染/交互压力测试与纯逻辑测试分层、分类执行；输出 JUnit/TRX 等机器可读结果并考虑迁移标准测试框架。
- **置信度/复现**：高；桌面运行结果与 16 张 PNG 副作用已在临时快照复现；headless 失败未实测。

### V-06【Low】发布 DLL 内嵌 PDB，暴露构建机绝对路径/用户名与 RC3 目录名（包内无独立 `.pdb`）
- **证据（已实测）**：`GhostOverlay.csproj:32` `<DebugType>embedded</DebugType>`、`publish.bat:15` 传 `-p:DebugType=embedded`；ZIP 无独立 `.pdb`，但 `GhostOverlay.dll` 含 `EmbeddedPortablePdb`（release 51,111 B）与 CodeView `GhostOverlay.pdb`，PDB 60 个文档路径含 `C:\Users\Egoist\AppData\Local\Temp\opencode\GhostOverlay-1.2.3-RC3-publish\GhostOverlay\...`（含用户名 `Egoist`、目录 `opencode`、`RC3` 发布目录名，以及 13 个 obj 生成文件路径）；另含编译器版本/引用程序集清单等调试信息。
- **影响**：发布包不含松散 `.pdb`，但内嵌 PDB 向逆向者提供源码文件路径/方法名/行号/局部变量信息（含构建机用户目录、构建目录命名与 RC3 标识），属低危信息暴露，不直接影响功能/数据安全；也造成 V-03 的路径敏感哈希与同版本多二进制。
- **修复建议**：对外发布如无崩溃诊断需求改为 `DebugType=portable` 且不随包分发 `.pdb`，或 `DebugType=none`；若保留内嵌符号，固定 `PathMap`/CI 路径并在发布说明声明；同时可在 `InformationalVersion` 写提交 SHA 便于溯源。
- **置信度/复现**：高；`EmbeddedPortablePdb`、60 个文档路径、PDB 大小与哈希均直接读取；本轮未做全量符号/源码嵌入扫描，不夸大泄露范围。

---

## 8. 结论、剩余未验证项与证据索引

1. **工作区验收不通过**（已实测）：规定的 4 条命令全部退出 1，构建 856 个错误、测试 0 执行；根因 V-01（未排除 `archive/`）。干净 HEAD 快照 Debug/Release 构建 0 错误、测试 20/20 通过。
2. **现有 release ZIP 与 HEAD 源码一致**（已实测）：Data/Assets 58/58、exe、运行时依赖与普通干净发布相同；唯一不同的 `GhostOverlay.dll` 在原始 RC3 路径下由 HEAD 逐字节重现为 `1712F399...`，60/60 PDB 文档哈希与 1817/1817 IL 一致。V-03 根因是构建路径写入嵌入 PDB，不是源码差异（剩余仅可追溯性/路径依赖的建议项）。
3. **发布流程缺口仍在**（已实测/静态）：`publish.bat` 输出仓库根产物、不刷新 `release/`、不删除东西、不跑测试、不出校验和（V-02）；无 CI/静态分析配置（V-04）；测试桌面对话耦合及静默过滤（V-05）；PDB 路径暴露（V-06）。
4. **剩余未验证项**：真实游戏内运行与窗口交互、无交互桌面/CI/断网环境、原构建者/构建时间/构建机镜像、`release/` 与 `archive/` 的来源、ZIP 压缩字节是否由脚本在历史时刻产生、安全扫描器结果、headless 测试失败行为。
5. **建议 lead 决策**：是否将 `archive/` 移出工作区或接受“干净检出构建”作为结论；把 V-01/V-02 转给发布负责人；后续发布引入固定 PathMap + CI + SHA256SUMS/提交标识并从干净 tag 重建。`task-1` 完成后标记 completed；Timeline 更新接口本子代理工具未提供，请 lead 代写 `tree-bf680f3a5df3b49b` / `verify-build` 结果。

### 证据索引（均在 `audit/logs/`）

**工作区（当前失败）**：`build-debug.log`、`build-release.log`、`test-debug.log`、`test-release.log`（首轮原样）；`recheck-workspace-build-debug.log`、`recheck-workspace-build-release.log`、`recheck-workspace-test-debug.log`、`recheck-workspace-test-release.log`、`recheck-workspace-compile-items.log`（续审，`--artifacts-path %TEMP%`）。
**干净 HEAD 快照（通过）**：`recheck-clean-build-debug.log`、`recheck-clean-build-release.log`、`recheck-clean-test-debug.log`、`recheck-clean-test-release.log`、`recheck-clean-publish.log`、`recheck-clean-publish-pathmap.log`（续审）；`clean-*.log`（首轮，旧快照 `%TEMP%\go-clean-v123`）。
**发布包与 V-03**：`recheck-release-verification.log`（326 文件/58 Data+Assets/版本/条目/RC1 文档差异）；`recheck-rc3-path-repro.log`、`v03-repro-summary.txt`；`v03-info-release.tsv`、`v03-info-clean-publish.tsv`、`v03-info-repro-rc3-path.tsv`；`v03-pdb-documents-release.tsv`、`v03-pdb-documents-clean-publish.tsv`、`v03-pdb-documents-repro-rc3-path.tsv`；`v03-il-compare-release-vs-clean.tsv`、`v03-il-compare-release-vs-repro.tsv`、`v03-il-compare-release-vs-rc1.tsv`；`recheck-publish-bat-copy.log`；`recheck-static-checks.log`；`recheck-summary.log`。
**说明**：临时工具与中间产物位于 `%TEMP%\go-verify-20261231\`（可清理）；关键元数据/对照结果已复制到 `audit/logs/v03-*` 持久保留。`release/`、`archive/`、业务源码、Data/Assets/docs 未改动；首轮/续审均未运行工作区 `publish.bat`。

---

**续审完成标记**：本报告已完成续审复核（复核日期 2026-12-31），核心事实与 V-03 根因均有本轮日志/元数据/字节级复现支撑；未验证项已逐条列明，未以推测替代实测。
