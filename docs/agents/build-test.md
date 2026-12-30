# 构建与测试（代理细则）

> 主入口：[AGENTS.md](../../AGENTS.md)；项目交接：[docs/先读我.md](../先读我.md)；实测记录：[docs/TEST_RESULTS_V1.2.3.md](../TEST_RESULTS_V1.2.3.md)。

## 环境与命令

- Windows x64；`.NET SDK 10.0.405`（`global.json` 固定 `10.0.405`、`rollForward=latestFeature`、`allowPrerelease=false`）；无 NuGet 包；`net10.0-windows`（WPF + WinForms 托盘）。
- **不是 `dotnet test`**。测试工程是自定义控制台运行器（`OutputType=Exe`），入口 `tests/GhostOverlay.SmokeTests/Program.cs`：

```powershell
dotnet build src/GhostOverlay/GhostOverlay.csproj -c Debug
dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Debug
dotnet run --project tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj -c Release
```

- 正式门禁（推荐/发布前必须）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1
```

`verify.ps1` 校验 `dotnet --version` 与 `global.json` 完全一致；若设置了 `GHOSTOVERLAY_ONLY` 直接失败；执行 Debug/Release 构建与测试；要求输出“失败 0 项”、无“过滤模式”、通过 > 0、失败 0、跳过 0；预览图重定向到临时目录并清理。当前全量 **23 项**（20 项既有回归 + 3 项审计回归）。

## 测试运行器细节

- 过滤：`GHOSTOVERLAY_ONLY=<子串>` 只用于本地调试；会逐项打印 `[跳过]`、最终打印“过滤模式（非全量结果）；跳过 N 项”。不得把过滤输出当验收结果。
- 预览：默认写 `samples/previews-20261218/`（已被 `.gitignore` 忽略）；`GHOSTOVERLAY_PREVIEW_DIR=<目录>` 可重定向；`verify.ps1` 使用临时目录。仓库不预置 `samples/`。
- 调试堆栈：`GHOSTOVERLAY_TEST_TRACE=1` 输出失败堆栈；`GHOSTOVERLAY_ONLY` 可配合定位单个测试。
- 当前 23 项注册见 `Program.cs` 的 `Run(...)`；新增测试必须同时注册，否则不会执行。审计回归文件：
  - `AuditSecurityTests.cs` → `TestAuditSecurityRegressions`（SEC-01/02/03/04/07）
  - `AuditCorrectnessTests.cs` → `TestAuditCorrectnessRegressions`（F-01…F-04）
  - `AuditDataTests.cs` → `TestAuditDataRegressions`（DATA-F1/F3/F4）
- 测试会创建真实 WPF 窗口/模拟游戏窗口；必须在有桌面会话的 Windows 上运行，测试结束应清理窗口/临时目录，不访问真实游戏、不联网、不写工作区（除预览目录）。
- 断言/数据变更：`src/GhostOverlay/Assets/Atlas/field-notes.json` 当前 22 条（7 钥 + 15 A–D）；`src/GhostOverlay/Data/sources.json` 当前 151 条；`docs/地图核对.md` 由 `python tools/generate_map_notes_doc.py` 生成。

## 常见问题

- **工作区含 `archive/` 导致旧版编译冲突**：主工程已迁入 `src/GhostOverlay/`，且 `src/GhostOverlay/GhostOverlay.csproj` 的 `DefaultItemExcludes` 排除 `archive\**;audit\**;release\**;tools\**;scripts\**;.github\**;docs\**`；仍建议干净检出/清理 `bin/obj` 后构建。
- **Windows PowerShell 中文/编码**：脚本带 UTF-8 输出设置；终端若显示乱码不代表文件损坏，优先用 `Get-Content -Encoding UTF8` 或读取工具确认。
- **构建警告**：主工程启用 `TreatWarningsAsErrors=true`，新增警告即失败；不要用 `NoWarn` 掩盖真实问题。
- **不要运行 `publish.bat` 来“测一下”**：它会跑完整门禁并原子替换 `release/`；本地验证用 `scripts/verify.ps1`，隔离发布用 `scripts/publish.ps1 -SkipTests -OutputRoot <临时目录>`。
