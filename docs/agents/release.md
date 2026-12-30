# 发布与可追溯性（代理细则）

> 主入口：[AGENTS.md](../../AGENTS.md)；项目交接：[docs/先读我.md](../先读我.md)；实测记录：[docs/TEST_RESULTS_V1.2.3.md](../TEST_RESULTS_V1.2.3.md)。

## 入口与产物

- 正式发布：`cmd /c publish.bat`（`publish.bat` 仅把参数转发给 `scripts/publish.ps1`）。
- 版本单一来源：`src/GhostOverlay/GhostOverlay.csproj` 的 `<Version>1.2.3</Version>`；ZIP 名、清单、README 都从它派生。不要在其他脚本/文档另写一套版本号。
- 默认先执行 `scripts/verify.ps1`（Debug/Release 构建 + 全量 23 项测试，失败 0/跳过 0）。`-SkipTests` 仅用于本地调试，会在 `release-manifest.json` 标记 `testSummary.mode=skipped`，不能作为正式发布依据。
- 产物统一在 `release/`：
  - `release/GhostOverlay/`：自包含 win-x64 运行目录
  - `release/GhostOverlay-v1.2.3-win-x64.zip`：顶层 `GhostOverlay/`、条目正斜杠 `/`、含 `PRIVACY.txt`
  - `release/SHA256SUMS`：`<大写 SHA256>  <ZIP 文件名>`
  - `release/release-manifest.json`：版本、HEAD commit、SDK、构建时间、ZIP 大小/哈希、327 文件逐项大小/哈希、测试摘要、工作区状态
  - `release/README.md`：发布/校验/隐私说明
- 不要手改 `release/` 产物或旧 ZIP；重新发布由脚本原子替换并清理旧 staging。`release/*.zip` 与 `release/GhostOverlay/` 被 `.gitignore` 忽略；`release/README.md`、`release/SHA256SUMS`、`release/release-manifest.json` 可被 Git 跟踪，应随交付提交。

## 发布流程（脚本实际行为）

1. `verify.ps1`（默认）；2. `dotnet publish src/GhostOverlay/GhostOverlay.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=none -p:PathMap=<repoRoot>=/_/ -o <staging>`；3. 复制 `PRIVACY.txt`；4. 校验必需文件与禁止内容（无 `.pdb`、源码、测试、脚本、文档、便携配置、`tests/archive/samples/audit/scripts/docs/release/.git/.github` 目录）；5. .NET `ZipArchive` 生成正斜杠 ZIP 并回读校验；6. 生成 `SHA256SUMS`、`release-manifest.json`、`release/README.md`；7. 暂存后替换 `release/GhostOverlay/` 与 ZIP/清单文件，可重复运行。
- 隔离测试发布（不碰工作区 `release/`）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\publish.ps1 -SkipTests -OutputRoot "$env:TEMP\go-release-test"
```

## 可追溯性与提交

- 发布清单记录 `commit`（当前 HEAD）与 `sourceStatus`（modified/untracked 列表）。若工作树含未提交修改，`sourceStatus.clean=false` 会如实记录；正式对外交付前建议审阅并提交全部修复，再重跑 `publish.bat`，随后由用户/负责人打 tag（例如 `v1.2.3`）。**代理不得自行 `git commit`/`git push`/打 tag，除非用户明确要求。**
- 当前已发布 ZIP（2026-12-31）：`75,942,123` 字节、SHA-256 `565337CF90654B349C05AF357B0FA38AFDC37F0C62BB3CF0D9DDD5CC9B771CDF`、327 文件；发布时 HEAD `086dd44`、`sourceStatus.clean=true`；随后仅文档回填提交，不改变发布包。
- 历史 RC1 与旧 release 包仅作历史参考，不再作为当前交付物；旧 `docs/changes.diff` 已废弃，正式补丁用 `python tools/generate_changes_diff.py --output docs/changes.diff` 生成并验证。

## CI 与验证边界

- `.github/workflows/ci.yml` 在 `windows-latest` 上用 `.NET SDK 10.0.405` 运行 `scripts/verify.ps1`；首次 push 后由 GitHub Actions 运行，远端结果以 Actions 页面为准。
- 自动化通过不等于实机通过：真实游戏独占全屏、真实跨进程 Alt+Tab、真实托盘、多屏/混合 DPI、ZIP 解压后 GUI 启动、F-05 独立模式双开设置均未实机；详见 `../TEST_RESULTS_V1.2.3.md` §六，不得在发布说明中写成已通过。
