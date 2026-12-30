using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace GhostOverlay.SmokeTests;

internal static class Fixtures
{
    public static string FindProjectRoot([CallerFilePath] string sourceFile = "")
    {
        DirectoryInfo? directory = new FileInfo(sourceFile).Directory;
        // tests/GhostOverlay.SmokeTests -> tests -> 项目根目录
        return directory?.Parent?.Parent?.FullName
               ?? throw new InvalidOperationException("无法定位工程根目录。");
    }
}
