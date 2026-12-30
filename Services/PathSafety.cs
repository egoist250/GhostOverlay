using System.IO;

namespace GhostOverlay.Services;

/// <summary>确保数据中引用的相对路径不会逃逸出程序根目录。</summary>
internal static class PathSafety
{
    public static bool TryResolveUnderRoot(string rootDirectory, string? relativePath, out string fullPath)
    {
        fullPath = string.Empty;
        if (string.IsNullOrWhiteSpace(rootDirectory) || string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        string relative = relativePath.Trim()
            .Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar);

        if (Path.IsPathRooted(relative))
        {
            return false;
        }

        try
        {
            string rootFull = Path.GetFullPath(rootDirectory);
            string prefix = rootFull.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? rootFull
                : rootFull + Path.DirectorySeparatorChar;

            string combined = Path.GetFullPath(Path.Combine(prefix, relative));
            if (!combined.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            fullPath = combined;
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or System.Security.SecurityException)
        {
            return false;
        }
    }
}
