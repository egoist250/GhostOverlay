#requires -Version 5.1
<#
.SYNOPSIS
    GhostOverlay 安全可重复发布脚本（发布到 release/ 或 -OutputRoot 指定目录）。
.DESCRIPTION
    1. 默认先运行 scripts/verify.ps1（Debug/Release 构建 + 全量冒烟测试）；-SkipTests 仅供本地调试；
    2. dotnet publish 到临时 staging（自包含、非单文件、不裁剪、DebugType=none、固定 PathMap）；
    3. 复制 PRIVACY.txt 并校验必需文件/禁止内容；
    4. 使用 .NET ZipArchive 生成正斜杠条目、顶层 GhostOverlay/ 的 ZIP 到临时文件后替换；
    5. 生成 SHA256SUMS、release-manifest.json 与 README.md；
    6. 先暂存再替换 GhostOverlay/ 与 ZIP，可重复运行且不把旧 ZIP/旧 staging 纳入压缩。
.PARAMETER OutputRoot
    输出根目录，默认 <仓库>/release；测试时可用临时目录隔离。
.PARAMETER SkipTests
    跳过 verify.ps1（仅本地调试，会在清单中明确标记，不能作为正式发布依据）。
#>
[CmdletBinding()]
param(
    [string]$OutputRoot = '',
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
try { [Console]::OutputEncoding = $utf8NoBom } catch { }
$OutputEncoding = $utf8NoBom

if (-not ('System.IO.Compression.ZipArchive' -as [type])) {
    Add-Type -AssemblyName System.IO.Compression
}
if (-not ('System.IO.Compression.ZipFile' -as [type])) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
}

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($repoRoot)) { $repoRoot = (Get-Location).Path }
$repoRoot = [IO.Path]::GetFullPath($repoRoot)

function Write-Step {
    param([string]$Message)
    Write-Host "==> $Message"
}

function Get-SdkVersion {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $lines = @(& dotnet --version 2>&1 | ForEach-Object { $_.ToString() })
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }
    if ($exitCode -ne 0) { throw "dotnet --version 失败（退出码 $exitCode）" }
    $last = @($lines | Where-Object { $_.Trim().Length -gt 0 } | Select-Object -Last 1)
    if ($last.Count -eq 0) { throw '无法读取 dotnet --version 输出' }
    return ([string]$last[0]).Trim()
}

function Invoke-Publish {
    param([string[]]$Arguments)
    Write-Step ("dotnet " + ($Arguments -join ' '))
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $lines = @(& dotnet @Arguments 2>&1 | ForEach-Object { $_.ToString() })
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }
    foreach ($line in $lines) { Write-Host $line }
    if ($exitCode -ne 0) { throw "dotnet publish 失败（退出码 $exitCode）" }
}

function Move-FileIntoPlace {
    param(
        [Parameter(Mandatory = $true)][string]$Source,
        [Parameter(Mandatory = $true)][string]$Destination
    )
    if (Test-Path -LiteralPath $Destination -PathType Leaf) {
        [IO.File]::Replace($Source, $Destination, [System.Management.Automation.Language.NullString]::Value)
    }
    else {
        [IO.File]::Move($Source, $Destination)
    }
}

function Get-GitInfo {
    param([string]$Root)
    $info = [ordered]@{
        gitAvailable = $false
        commit = 'unknown'
        clean = $null
        modifiedCount = 0
        untrackedCount = 0
        modified = @()
        untracked = @()
    }
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $commitLines = @(& git -C $Root rev-parse HEAD 2>$null | ForEach-Object { $_.ToString() })
        if ($LASTEXITCODE -eq 0 -and $commitLines.Count -gt 0) {
            $info.gitAvailable = $true
            $info.commit = ([string]$commitLines[0]).Trim()
            $statusLines = @()
            $statusOutput = @(& git -C $Root -c core.quotepath=false status --porcelain 2>$null | ForEach-Object { $_.ToString() })
            if ($LASTEXITCODE -eq 0) {
                $statusLines = $statusOutput
                $modified = @()
                $untracked = @()
                foreach ($line in $statusLines) {
                    if ($line.Length -lt 4) { continue }
                    $code = $line.Substring(0, 2)
                    $pathPart = $line.Substring(3).Trim()
                    if ($code -eq '??') {
                        $untracked += $pathPart
                    }
                    else {
                        $modified += ("{0} {1}" -f $code.Trim(), $pathPart)
                    }
                }
                $info.modified = @($modified)
                $info.untracked = @($untracked)
                $info.modifiedCount = $modified.Count
                $info.untrackedCount = $untracked.Count
                $info.clean = (($modified.Count + $untracked.Count) -eq 0)
            }
        }
    }
    catch {
        # git 不可用时保留 unknown/空摘要，不阻断发布。
    }
    finally {
        $ErrorActionPreference = $previous
    }
    return $info
}

# ---------------------------------------------------------------------------
# 0) 基础信息与参数
# ---------------------------------------------------------------------------
if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $releaseRoot = Join-Path $repoRoot 'release'
}
else {
    $releaseRoot = $OutputRoot
    if (-not [IO.Path]::IsPathRooted($releaseRoot)) {
        $releaseRoot = Join-Path (Get-Location).Path $releaseRoot
    }
    $releaseRoot = [IO.Path]::GetFullPath($releaseRoot)
}

$csprojPath = Join-Path $repoRoot 'src\GhostOverlay\GhostOverlay.csproj'
if (-not (Test-Path -LiteralPath $csprojPath -PathType Leaf)) { throw "未找到主工程：$csprojPath" }
$csproj = [xml]([IO.File]::ReadAllText($csprojPath, $utf8NoBom))
$versionNode = $csproj.SelectSingleNode('/Project/PropertyGroup/Version')
if ($null -eq $versionNode -or [string]::IsNullOrWhiteSpace($versionNode.InnerText)) {
    throw 'GhostOverlay.csproj 缺少 <Version>'
}
$version = $versionNode.InnerText.Trim()
if ($version -notmatch '^[0-9]+(\.[0-9]+){1,3}$') { throw "版本号格式异常：$version" }
$zipName = "GhostOverlay-v$version-win-x64.zip"
$finalZip = Join-Path $releaseRoot $zipName
$finalApp = Join-Path $releaseRoot 'GhostOverlay'

$privacyPath = Join-Path $repoRoot 'PRIVACY.txt'
if (-not (Test-Path -LiteralPath $privacyPath -PathType Leaf)) { throw "缺少 PRIVACY.txt：$privacyPath" }

$sdkVersion = Get-SdkVersion
Write-Step "版本 $version，SDK $sdkVersion，输出目录 $releaseRoot"

# ---------------------------------------------------------------------------
# 1) 发布前验证（默认强制全量 Debug/Release 构建 + 冒烟测试）
# ---------------------------------------------------------------------------
$testSummary = $null
if ($SkipTests) {
    Write-Warning '已指定 -SkipTests：跳过 Debug/Release 构建与冒烟测试；本次产物仅用于本地调试，不能作为正式发布门禁。'
    $testSummary = [ordered]@{
        mode = 'skipped'
        note = '-SkipTests 本地调试，未运行 Debug/Release 构建与冒烟测试'
    }
}
else {
    $verifyScript = Join-Path $PSScriptRoot 'verify.ps1'
    if (-not (Test-Path -LiteralPath $verifyScript -PathType Leaf)) { throw "缺少验证脚本：$verifyScript" }
    $verifySummaryPath = Join-Path ([IO.Path]::GetTempPath()) ("GhostOverlay-verify-summary-" + [Guid]::NewGuid().ToString('N') + '.json')
    try {
        Write-Step "发布前验证：$verifyScript"
        & $verifyScript -SummaryPath $verifySummaryPath
        if (-not (Test-Path -LiteralPath $verifySummaryPath -PathType Leaf)) { throw 'verify.ps1 未生成测试摘要' }
        $verifyData = [IO.File]::ReadAllText($verifySummaryPath, $utf8NoBom) | ConvertFrom-Json
        $debugCfg = $verifyData.configurations.Debug
        $releaseCfg = $verifyData.configurations.Release
        if ($null -eq $debugCfg -or $null -eq $releaseCfg) { throw 'verify.ps1 摘要缺少 Debug/Release 结果' }
        foreach ($cfg in @($debugCfg, $releaseCfg)) {
            if ([int]$cfg.failed -ne 0 -or [int]$cfg.skipped -ne 0 -or [int]$cfg.passed -le 0) {
                throw 'verify.ps1 摘要不是全量通过结果'
            }
        }
        $testSummary = [ordered]@{
            mode = 'full'
            debug = [ordered]@{
                passed = [int]$debugCfg.passed
                failed = [int]$debugCfg.failed
                skipped = [int]$debugCfg.skipped
            }
            release = [ordered]@{
                passed = [int]$releaseCfg.passed
                failed = [int]$releaseCfg.failed
                skipped = [int]$releaseCfg.skipped
            }
        }
    }
    finally {
        if (Test-Path -LiteralPath $verifySummaryPath) {
            Remove-Item -LiteralPath $verifySummaryPath -Force -ErrorAction SilentlyContinue
        }
    }
}

# ---------------------------------------------------------------------------
# 2) 准备输出目录与临时 staging（不先删除现有 ZIP / 目录）
# ---------------------------------------------------------------------------
if (-not (Test-Path -LiteralPath $releaseRoot)) {
    New-Item -ItemType Directory -Path $releaseRoot -Force | Out-Null
}
if (-not (Test-Path -LiteralPath $releaseRoot -PathType Container)) {
    throw "输出路径不是目录：$releaseRoot"
}

# 清理上次异常中断遗留的脚本临时目录；不触碰现有 ZIP 与 GhostOverlay 目录。
Get-ChildItem -LiteralPath $releaseRoot -Force -Directory -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -like '.staging-*' -or $_.Name -like '.backup-*' } |
    ForEach-Object { Remove-Item -LiteralPath $_.FullName -Recurse -Force -ErrorAction SilentlyContinue }

$runId = (Get-Date -Format 'yyyyMMddHHmmss') + '-' + $PID + '-' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))
$stagingRoot = Join-Path $releaseRoot ".staging-$runId"
$stagingApp = Join-Path $stagingRoot 'GhostOverlay'
$stagingZip = Join-Path $stagingRoot $zipName
$stagingSums = Join-Path $stagingRoot 'SHA256SUMS'
$stagingManifest = Join-Path $stagingRoot 'release-manifest.json'
$stagingReadme = Join-Path $stagingRoot 'README.md'
$backupRoot = Join-Path $releaseRoot ".backup-$runId"
$backupApp = Join-Path $backupRoot 'GhostOverlay'

$oldAppMoved = $false
$newAppInstalled = $false
$succeeded = $false

try {
    New-Item -ItemType Directory -Path $stagingRoot -Force | Out-Null

    # 2.1 dotnet publish 到 staging
    $pathMap = "$repoRoot=/_/"
    $publishArgs = @(
        'publish', 'src/GhostOverlay/GhostOverlay.csproj',
        '-c', 'Release',
        '-r', 'win-x64',
        '--self-contained', 'true',
        '-p:PublishSingleFile=false',
        '-p:PublishTrimmed=false',
        '-p:DebugType=none',
        "-p:PathMap=$pathMap",
        '-o', $stagingApp
    )
    Push-Location -LiteralPath $repoRoot
    try {
        Invoke-Publish -Arguments $publishArgs
    }
    finally {
        Pop-Location
    }

    if (-not (Test-Path -LiteralPath $stagingApp -PathType Container)) {
        throw "发布目录未生成：$stagingApp"
    }

    # 2.2 复制隐私说明
    Copy-Item -LiteralPath $privacyPath -Destination (Join-Path $stagingApp 'PRIVACY.txt') -Force

    # 2.3 必需文件校验
    foreach ($required in @('GhostOverlay.exe', 'GhostOverlay.dll', 'GhostOverlay.deps.json', 'GhostOverlay.runtimeconfig.json', 'PRIVACY.txt')) {
        if (-not (Test-Path -LiteralPath (Join-Path $stagingApp $required) -PathType Leaf)) {
            throw "发布产物缺少必需文件：$required"
        }
    }
    $stagedDataDir = Join-Path $stagingApp 'Data'
    if (-not (Test-Path -LiteralPath $stagedDataDir -PathType Container)) { throw '发布产物缺少 Data 目录' }
    $repoDataDir = Join-Path $repoRoot 'src\GhostOverlay\Data'
    $repoDataFiles = @(Get-ChildItem -LiteralPath $repoDataDir -Filter '*.json' -File -Recurse -ErrorAction SilentlyContinue)
    if ($repoDataFiles.Count -eq 0) { throw '仓库 Data 目录中没有 JSON 数据文件' }
    foreach ($dataFile in $repoDataFiles) {
        $dataRel = $dataFile.FullName.Substring($repoDataDir.Length).TrimStart('\', '/')
        if (-not (Test-Path -LiteralPath (Join-Path $stagedDataDir $dataRel) -PathType Leaf)) {
            throw "发布产物缺少数据文件：Data\$($dataRel.Replace('\', '/'))"
        }
    }
    if (-not (Test-Path -LiteralPath (Join-Path $stagingApp 'Assets\Atlas\atlas.json') -PathType Leaf)) {
        throw '发布产物缺少 Assets\Atlas\atlas.json'
    }
    $stagedPngs = @(Get-ChildItem -LiteralPath (Join-Path $stagingApp 'Assets\Atlas\base') -Filter '*.png' -File -Recurse -ErrorAction SilentlyContinue)
    $repoPngs = @(Get-ChildItem -LiteralPath (Join-Path $repoRoot 'src\GhostOverlay\Assets\Atlas\base') -Filter '*.png' -File -Recurse -ErrorAction SilentlyContinue)
    if ($stagedPngs.Count -eq 0) { throw '发布产物缺少 Assets\Atlas\base 底图' }
    if ($repoPngs.Count -ne $stagedPngs.Count) {
        throw "发布产物 Atlas 底图数量不一致：仓库 $($repoPngs.Count)，产物 $($stagedPngs.Count)"
    }

    # 2.4 禁止内容校验
    $allFiles = @(Get-ChildItem -LiteralPath $stagingApp -Recurse -File | Sort-Object FullName)
    $forbiddenExtensions = @(
        '.pdb', '.cs', '.xaml', '.csproj', '.sln', '.slnx', '.md', '.bat', '.cmd', '.ps1',
        '.diff', '.log', '.tmp', '.bak', '.user', '.suo', '.zip', '.nupkg', '.snupkg'
    )
    $forbiddenDirs = @('tests', 'archive', 'samples', 'audit', 'scripts', 'docs', 'release', '.git', '.github', 'obj', 'bin', 'src')
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($file in $allFiles) {
        $rel = $file.FullName.Substring($stagingApp.Length).TrimStart('\', '/')
        $relSlash = $rel.Replace('\', '/')
        $extension = [IO.Path]::GetExtension($file.Name).ToLowerInvariant()
        if ($forbiddenExtensions -contains $extension) { $problems.Add("禁止的扩展名：$relSlash") }
        if ($file.Name -like 'portable-settings*') { $problems.Add("禁止打包便携配置：$relSlash") }
        if ($file.Name -like 'GhostOverlay.SmokeTests*') { $problems.Add("禁止打包测试程序集：$relSlash") }
        $segments = $relSlash.Split('/')
        if ($segments.Length -gt 1) {
            foreach ($segment in $segments[0..($segments.Length - 2)]) {
                if ($forbiddenDirs -contains $segment.ToLowerInvariant()) {
                    $problems.Add("禁止的目录：$relSlash")
                    break
                }
            }
        }
    }
    if ($problems.Count -gt 0) {
        throw ("发布产物校验失败：`n - " + ($problems -join "`n - "))
    }
    Write-Step "发布产物校验通过：$($allFiles.Count) 个文件，必需文件齐全，无禁止内容"

    # 2.5 生成 ZIP（正斜杠条目，顶层 GhostOverlay/）
    Write-Step "生成 ZIP（正斜杠条目，顶层 GhostOverlay/）：$zipName"
    $zipStream = [IO.File]::Open($stagingZip, [IO.FileMode]::CreateNew, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    try {
        $archive = New-Object System.IO.Compression.ZipArchive($zipStream, [System.IO.Compression.ZipArchiveMode]::Create, $false, [System.Text.Encoding]::UTF8)
        try {
            foreach ($file in $allFiles) {
                $rel = $file.FullName.Substring($stagingApp.Length).TrimStart('\', '/').Replace('\', '/')
                $entryName = "GhostOverlay/$rel"
                [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entryName, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
            }
        }
        finally {
            $archive.Dispose()
        }
    }
    finally {
        $zipStream.Dispose()
    }

    # 2.6 回读 ZIP 条目校验
    $readStream = [IO.File]::OpenRead($stagingZip)
    try {
        $readArchive = New-Object System.IO.Compression.ZipArchive($readStream, [System.IO.Compression.ZipArchiveMode]::Read, $false)
        try {
            $entryNames = @($readArchive.Entries | ForEach-Object { $_.FullName })
        }
        finally {
            $readArchive.Dispose()
        }
    }
    finally {
        $readStream.Dispose()
    }
    if ($entryNames.Count -ne $allFiles.Count) {
        throw "ZIP 条目数与文件数不一致：条目 $($entryNames.Count)，文件 $($allFiles.Count)"
    }
    foreach ($entryName in $entryNames) {
        if ($entryName -like '*\*') { throw "ZIP 条目包含反斜杠：$entryName" }
        if (-not $entryName.StartsWith('GhostOverlay/', [StringComparison]::Ordinal)) { throw "ZIP 条目不在顶层 GhostOverlay/ 下：$entryName" }
        if ($entryName -like '*/../*' -or $entryName -like '../*' -or $entryName -like '/*') { throw "ZIP 条目路径越界：$entryName" }
    }

    $zipItem = Get-Item -LiteralPath $stagingZip
    $zipSize = [long]$zipItem.Length
    $zipSha = (Get-FileHash -LiteralPath $stagingZip -Algorithm SHA256).Hash.ToUpperInvariant()

    # 2.7 生成文件清单、SHA256SUMS、manifest、README（先写 staging，后原子替换）
    $fileEntries = New-Object System.Collections.Generic.List[object]
    foreach ($file in $allFiles) {
        $rel = $file.FullName.Substring($stagingApp.Length).TrimStart('\', '/').Replace('\', '/')
        $fileEntries.Add([ordered]@{
            path = "GhostOverlay/$rel"
            size = [long]$file.Length
            sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToUpperInvariant()
        })
    }

    $gitInfo = Get-GitInfo -Root $repoRoot
    $sourceStatus = [ordered]@{
        gitAvailable = [bool]$gitInfo.gitAvailable
        clean = $gitInfo.clean
        modifiedCount = [int]$gitInfo.modifiedCount
        untrackedCount = [int]$gitInfo.untrackedCount
        modified = @($gitInfo.modified)
        untracked = @($gitInfo.untracked)
    }
    $builtAtUtc = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')

    $manifest = [ordered]@{
        version = $version
        commit = [string]$gitInfo.commit
        sdkVersion = $sdkVersion
        builtAtUtc = $builtAtUtc
        configuration = 'Release'
        runtime = 'win-x64'
        selfContained = $true
        zipFile = $zipName
        zipSize = $zipSize
        zipSha256 = $zipSha
        fileCount = [int]$allFiles.Count
        files = @($fileEntries.ToArray())
        testSummary = $testSummary
        sourceStatus = $sourceStatus
        privacyFile = 'GhostOverlay/PRIVACY.txt'
    }
    $manifestJson = $manifest | ConvertTo-Json -Depth 10
    [IO.File]::WriteAllText($stagingManifest, $manifestJson + "`n", $utf8NoBom)
    [IO.File]::WriteAllText($stagingSums, "$zipSha  $zipName`n", $utf8NoBom)

    $testNote = ''
    if ($SkipTests) {
        $testNote = '已跳过（-SkipTests 本地调试，非正式发布门禁）'
    }
    else {
        $testNote = ("全量通过（Debug 通过 {0} 项 / Release 通过 {1} 项；失败 0 项；跳过 0 项）" -f $testSummary.debug.passed, $testSummary.release.passed)
    }
    $readmeTemplate = @'
# GhostOverlay V__VERSION__ 发布说明

本次发布由 `scripts/publish.ps1` 自动生成，产物位于 `release/`。

## 产物

| 文件 | 说明 |
| --- | --- |
| `GhostOverlay/` | 解压后的 Windows x64 自包含绿色目录（非单文件、不裁剪） |
| `__ZIP__` | 免安装 ZIP，顶层目录 `GhostOverlay/`，条目统一使用正斜杠 `/` |
| `SHA256SUMS` | ZIP 的 SHA-256 校验和（格式：`<SHA256>  <filename>`） |
| `release-manifest.json` | 版本、提交、SDK、构建时间、文件清单/大小/哈希、测试摘要与工作区状态 |

- 版本：`__VERSION__`
- ZIP 大小：`__ZIPSIZE__` 字节
- ZIP SHA-256：`__ZIPSHA__`
- 文件数：`__FILECOUNT__`
- 构建时间（UTC）：`__BUILTAT__`
- Git 提交：`__COMMIT__`
- .NET SDK：`__SDK__`
- 发布前验证：__TESTNOTE__

## 如何校验

PowerShell（Windows 自带）：

```powershell
Get-FileHash .\release\__ZIP__ -Algorithm SHA256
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
'@
    $readme = $readmeTemplate.Replace('__VERSION__', $version).Replace('__ZIP__', $zipName).Replace('__ZIPSIZE__', [string]$zipSize).Replace('__ZIPSHA__', $zipSha).Replace('__FILECOUNT__', [string]$allFiles.Count).Replace('__BUILTAT__', $builtAtUtc).Replace('__COMMIT__', [string]$gitInfo.commit).Replace('__SDK__', $sdkVersion).Replace('__TESTNOTE__', $testNote)
    [IO.File]::WriteAllText($stagingReadme, $readme.Replace("`r`n", "`n") + "`n", $utf8NoBom)

    # 2.8 暂存就绪：替换发布目录 / ZIP / 校验文件
    if (Test-Path -LiteralPath $finalApp) {
        New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
        Move-Item -LiteralPath $finalApp -Destination $backupApp
        $oldAppMoved = $true
    }
    Move-Item -LiteralPath $stagingApp -Destination $finalApp
    $newAppInstalled = $true

    Move-FileIntoPlace -Source $stagingZip -Destination $finalZip
    Move-FileIntoPlace -Source $stagingSums -Destination (Join-Path $releaseRoot 'SHA256SUMS')
    Move-FileIntoPlace -Source $stagingManifest -Destination (Join-Path $releaseRoot 'release-manifest.json')
    Move-FileIntoPlace -Source $stagingReadme -Destination (Join-Path $releaseRoot 'README.md')

    $succeeded = $true

    Write-Host ''
    Write-Host "[OK] 发布完成：$releaseRoot"
    Write-Host "     解压目录：$finalApp"
    Write-Host "     ZIP：$finalZip（$zipSize 字节，SHA-256 $zipSha）"
    Write-Host "     清单：$(Join-Path $releaseRoot 'release-manifest.json')"
    if ($SkipTests) {
        Write-Warning '本次使用 -SkipTests，测试未执行，不能作为正式发布依据。'
    }
}
catch {
    if ($newAppInstalled) {
        if (Test-Path -LiteralPath $finalApp) {
            Remove-Item -LiteralPath $finalApp -Recurse -Force -ErrorAction SilentlyContinue
        }
        if ($oldAppMoved -and (Test-Path -LiteralPath $backupApp)) {
            Move-Item -LiteralPath $backupApp -Destination $finalApp -ErrorAction SilentlyContinue
        }
    }
    elseif ($oldAppMoved -and -not (Test-Path -LiteralPath $finalApp) -and (Test-Path -LiteralPath $backupApp)) {
        Move-Item -LiteralPath $backupApp -Destination $finalApp -ErrorAction SilentlyContinue
    }
    throw
}
finally {
    if (Test-Path -LiteralPath $stagingRoot) {
        Remove-Item -LiteralPath $stagingRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
    if (Test-Path -LiteralPath $backupRoot) {
        Remove-Item -LiteralPath $backupRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
