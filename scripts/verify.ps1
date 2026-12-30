#requires -Version 5.1
<#
.SYNOPSIS
    GhostOverlay 构建与冒烟测试门禁（Debug / Release）。
.DESCRIPTION
    1. 校验 global.json 与当前 .NET SDK 版本一致；
    2. 拒绝 GHOSTOVERLAY_ONLY（防止过滤子集被当作全量验收）；
    3. 在仓库根执行 Debug/Release 构建与冒烟测试；
    4. 测试预览图输出到临时目录，避免污染工作区；
    5. 可选 -SummaryPath 将机器可读测试摘要写成 JSON，供发布脚本写入清单。
#>
[CmdletBinding()]
param(
    [string]$SummaryPath = ''
)

$ErrorActionPreference = 'Stop'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
try { [Console]::OutputEncoding = $utf8NoBom } catch { }
$OutputEncoding = $utf8NoBom

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($repoRoot)) { $repoRoot = (Get-Location).Path }

$resolvedSummaryPath = ''
if (-not [string]::IsNullOrWhiteSpace($SummaryPath)) {
    $resolvedSummaryPath = $SummaryPath
    if (-not [IO.Path]::IsPathRooted($resolvedSummaryPath)) {
        $resolvedSummaryPath = Join-Path (Get-Location).Path $resolvedSummaryPath
    }
    $resolvedSummaryPath = [IO.Path]::GetFullPath($resolvedSummaryPath)
}

function Write-Step {
    param([string]$Message)
    Write-Host "==> $Message"
}

function Invoke-Dotnet {
    param(
        [Parameter(Mandatory = $true)][string]$Label,
        [Parameter(Mandatory = $true)][string[]]$Arguments
    )
    Write-Step ("{0}: dotnet {1}" -f $Label, ($Arguments -join ' '))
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
    return [pscustomobject]@{ ExitCode = $exitCode; Output = ($lines -join "`n") }
}

# 1) 拒绝过滤模式：过滤子集不能冒充全量验收。
if (Test-Path Env:\GHOSTOVERLAY_ONLY) {
    $onlyValue = [Environment]::GetEnvironmentVariable('GHOSTOVERLAY_ONLY', 'Process')
    throw "检测到 GHOSTOVERLAY_ONLY='$onlyValue'：验收脚本拒绝在过滤模式下运行，请清除该环境变量后重试。"
}

# 2) SDK / global.json 校验。
$globalJsonPath = Join-Path $repoRoot 'global.json'
if (-not (Test-Path -LiteralPath $globalJsonPath -PathType Leaf)) {
    throw "缺少 global.json：$globalJsonPath"
}
$globalJson = [IO.File]::ReadAllText($globalJsonPath, $utf8NoBom) | ConvertFrom-Json
$expectedSdk = [string]$globalJson.sdk.version
if ([string]::IsNullOrWhiteSpace($expectedSdk)) {
    throw 'global.json 未声明 sdk.version'
}

$sdkResult = Invoke-Dotnet -Label 'SDK' -Arguments @('--version')
if ($sdkResult.ExitCode -ne 0) {
    throw "dotnet --version 失败（退出码 $($sdkResult.ExitCode)）"
}
$sdkLine = @($sdkResult.Output -split "`r?`n" | Where-Object { $_.Trim().Length -gt 0 } | Select-Object -Last 1)
if ($sdkLine.Count -eq 0) { throw '无法读取 dotnet --version 输出' }
$actualSdk = ([string]$sdkLine[0]).Trim()
if ($actualSdk -ne $expectedSdk) {
    throw "SDK 版本不匹配：global.json 要求 $expectedSdk，实际 dotnet --version = $actualSdk"
}
Write-Step "SDK 校验通过：$actualSdk（与 global.json 一致）"

# 3) Debug / Release 构建 + 冒烟测试。
$previewsRoot = Join-Path ([IO.Path]::GetTempPath()) ("GhostOverlay-verify-previews-" + [Guid]::NewGuid().ToString('N'))
$previousPreview = [Environment]::GetEnvironmentVariable('GHOSTOVERLAY_PREVIEW_DIR', 'Process')
$summary = [ordered]@{
    sdkVersion = $actualSdk
    globalJsonVersion = $expectedSdk
    configurations = [ordered]@{}
}
$originalLocation = (Get-Location).Path
$passedAll = $false

try {
    [Environment]::SetEnvironmentVariable('GHOSTOVERLAY_PREVIEW_DIR', $previewsRoot, 'Process')
    Push-Location -LiteralPath $repoRoot
    try {
        foreach ($configuration in @('Debug', 'Release')) {
            $build = Invoke-Dotnet -Label "build $configuration" -Arguments @('build', 'src/GhostOverlay/GhostOverlay.csproj', '-c', $configuration)
            if ($build.ExitCode -ne 0) {
                throw "$configuration 构建失败（退出码 $($build.ExitCode)）"
            }

            $testArgs = @('run', '--project', 'tests/GhostOverlay.SmokeTests/GhostOverlay.SmokeTests.csproj', '-c', $configuration)
            $test = Invoke-Dotnet -Label "test $configuration" -Arguments $testArgs
            if ($test.ExitCode -ne 0) {
                throw "$configuration 冒烟测试失败（退出码 $($test.ExitCode)）"
            }
            if ($test.Output -notmatch '失败 0 项') {
                throw "$configuration 测试输出未包含「失败 0 项」，视为无效通过"
            }
            if ($test.Output -match '过滤模式') {
                throw "$configuration 测试输出显示处于过滤模式，非全量结果"
            }

            $match = [regex]::Match($test.Output, '通过\s+(\d+)\s+项，失败\s+(\d+)\s+项(?:，跳过\s+(\d+)\s+项)?')
            if (-not $match.Success) {
                throw "$configuration 测试输出缺少统计行（通过/失败/跳过）"
            }
            $passed = [int]$match.Groups[1].Value
            $failed = [int]$match.Groups[2].Value
            $skipped = 0
            if ($match.Groups[3].Success) { $skipped = [int]$match.Groups[3].Value }

            if ($failed -ne 0) { throw "$configuration 测试报告失败 $failed 项" }
            if ($skipped -ne 0) { throw "$configuration 测试跳过 $skipped 项，非全量结果" }
            if ($passed -le 0) { throw "$configuration 测试通过 0 项，视为无效通过" }

            $summary.configurations[$configuration] = [ordered]@{
                buildExitCode = $build.ExitCode
                testExitCode = $test.ExitCode
                passed = $passed
                failed = $failed
                skipped = $skipped
            }
            Write-Step ("{0} 验证通过：通过 {1} 项，失败 0 项，跳过 0 项" -f $configuration, $passed)
        }
    }
    finally {
        Pop-Location
    }

    if (-not [string]::IsNullOrWhiteSpace($resolvedSummaryPath)) {
        $summaryDir = Split-Path -Parent $resolvedSummaryPath
        if (-not [string]::IsNullOrWhiteSpace($summaryDir) -and -not (Test-Path -LiteralPath $summaryDir)) {
            New-Item -ItemType Directory -Path $summaryDir -Force | Out-Null
        }
        $json = $summary | ConvertTo-Json -Depth 8
        [IO.File]::WriteAllText($resolvedSummaryPath, $json + "`n", $utf8NoBom)
    }

    $passedAll = $true
    Write-Host ''
    Write-Host ("[OK] Debug/Release 构建与冒烟测试全部通过：Debug 通过 {0} 项 / Release 通过 {1} 项，失败 0 项，跳过 0 项。" -f $summary.configurations['Debug']['passed'], $summary.configurations['Release']['passed'])
}
finally {
    [Environment]::SetEnvironmentVariable('GHOSTOVERLAY_PREVIEW_DIR', $previousPreview, 'Process')
    if (Test-Path -LiteralPath $previewsRoot) {
        Remove-Item -LiteralPath $previewsRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
    [void]$passedAll
    [void]$originalLocation
}
