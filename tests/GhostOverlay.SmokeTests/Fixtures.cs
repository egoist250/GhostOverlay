using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace GhostOverlay.SmokeTests;

internal static class Fixtures
{
    public static string FindRepoRoot([CallerFilePath] string sourceFile = "")
    {
        DirectoryInfo? directory = new FileInfo(sourceFile).Directory;
        // tests/GhostOverlay.SmokeTests -> tests -> 仓库根目录
        return directory?.Parent?.Parent?.FullName
               ?? throw new InvalidOperationException("无法定位仓库根目录。");
    }

    public static string FindProjectRoot([CallerFilePath] string sourceFile = "")
    {
        // 应用工程（含 Data/、Assets/、XAML）位于 src/GhostOverlay。
        return Path.Combine(FindRepoRoot(sourceFile), "src", "GhostOverlay");
    }
}
