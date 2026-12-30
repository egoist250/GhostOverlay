# GhostOverlay V1.2.3 发布说明

本次发布由 `scripts/publish.ps1` 自动生成，产物位于 `release/`。

## 产物

| 文件 | 说明 |
| --- | --- |
| `GhostOverlay/` | 解压后的 Windows x64 自包含绿色目录（非单文件、不裁剪） |
| `GhostOverlay-v1.2.3-win-x64.zip` | 免安装 ZIP，顶层目录 `GhostOverlay/`，条目统一使用正斜杠 `/` |
| `SHA256SUMS` | ZIP 的 SHA-256 校验和（格式：`<SHA256>  <filename>`） |
| `release-manifest.json` | 版本、提交、SDK、构建时间、文件清单/大小/哈希、测试摘要与工作区状态 |

- 版本：`1.2.3`
- ZIP 大小：`75942123` 字节
- ZIP SHA-256：`565337CF90654B349C05AF357B0FA38AFDC37F0C62BB3CF0D9DDD5CC9B771CDF`
- 文件数：`327`
- 构建时间（UTC）：`2026-12-30T20:17:28Z`
- Git 提交：`086dd44c1ea20a390cb3b251da165938f80e590e`
- .NET SDK：`10.0.405`
- 发布前验证：全量通过（Debug 通过 23 项 / Release 通过 23 项；失败 0 项；跳过 0 项）

## 如何校验

PowerShell（Windows 自带）：

```powershell
Get-FileHash .\release\GhostOverlay-v1.2.3-win-x64.zip -Algorithm SHA256
Get-Content .\release\SHA256SUMS
```

Git Bash / WSL（在 `release/` 目录下）：

```bash
sha256sum -c SHA256SUMS
```

校验值应与 `SHA256SUMS` 及 `release-manifest.json` 的 `zipSha256` 完全一致。

## 包内内容与隐私

- 发布包只包含程序运行所需的可执行文件、.NET 运行时、`Data/` 正式数据、`Assets/Atlas/` 图集/底图与 `PRIVACY.txt`。
- 不随包分发源码、测试、PDB 调试符号、文档、批处理/脚本、审计/归档目录或便携配置 `portable-settings.json`。
- `PRIVACY.txt`：本程序离线运行、无遥测/联网；唯一可选写盘是 EXE 旁的 `portable-settings.json`（仅在用户勾选“记住设置”并保存时），不写注册表或 AppData，日志仅保留在内存中。
- 发布参数：`-c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=none`，并固定 `PathMap` 以保证可复现。

## 复现发布

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\publish.ps1
```

正式发布默认先运行 `scripts/verify.ps1`（Debug/Release 构建 + 冒烟测试，要求全量通过）。`-SkipTests` 仅用于本地调试，会在清单中标记为跳过，不能作为正式发布依据。
