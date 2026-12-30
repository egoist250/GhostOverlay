@echo off
setlocal EnableExtensions
chcp 65001 >nul
cd /d "%~dp0"

set "VERSION=1.2.3"
set "RELEASE_ROOT=%~dp0Release-%VERSION%"
set "APP_DIR=%RELEASE_ROOT%\GhostOverlay"
set "ZIP_PATH=%~dp0GhostOverlay-v%VERSION%-win-x64.zip"

if exist "%RELEASE_ROOT%" (echo 已有发布目录，请先另存。 & exit /b 1)
if exist "%ZIP_PATH%" (echo 已有压缩包，请先另存。 & exit /b 1)

echo 正在发布 GhostOverlay V%VERSION%（Windows x64 / 自包含文件夹 / 非单文件 / 不裁剪）...
dotnet publish "GhostOverlay.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=embedded -o "%APP_DIR%"
if errorlevel 1 (
    echo.
    echo [错误] 发布失败，请查看上面的编译输出。
    exit /b 1
)

if not exist "%APP_DIR%\GhostOverlay.exe" (
    echo.
    echo [错误] 发布命令已结束，但未找到 GhostOverlay.exe。
    exit /b 1
)

echo 正在生成绿色免安装 ZIP 压缩包...
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; $src='%APP_DIR%'; $dst='%ZIP_PATH%'; Compress-Archive -LiteralPath $src -DestinationPath $dst -CompressionLevel Optimal"
if errorlevel 1 (
    echo.
    echo [错误] 生成 ZIP 压缩包失败。
    exit /b 1
)

if not exist "%ZIP_PATH%" (
    echo.
    echo [错误] 未找到生成的 ZIP 压缩包：%ZIP_PATH%
    exit /b 1
)

echo.
echo [成功] 绿色程序目录：%APP_DIR%
echo [成功] 免安装 ZIP：%ZIP_PATH%
endlocal
