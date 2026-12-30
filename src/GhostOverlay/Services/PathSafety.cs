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

            if (!ContainsReparsePoint(rootFull, prefix, combined))
            {
                return false;
            }

            fullPath = combined;
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    /// <summary>
    /// 从根目录向下逐段检查已存在的路径分量：任何 junction / 符号链接 / 重解析点都拒绝。
    /// 不存在的尾部分量允许（调用方可能稍后创建或用于存在性判断），但一旦遇到不存在的分量即停止检查。
    /// </summary>
    private static bool ContainsReparsePoint(string rootFull, string prefix, string combined)
    {
        string minimumPrefix = rootFull.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
            ? rootFull
            : rootFull + Path.DirectorySeparatorChar;
        string relative = combined.Length > minimumPrefix.Length && combined.StartsWith(minimumPrefix, StringComparison.OrdinalIgnoreCase)
            ? combined[minimumPrefix.Length..]
            : string.Empty;
        if (relative.Length == 0)
        {
            return true;
        }

        string[] segments = relative.Split(
            new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
            StringSplitOptions.RemoveEmptyEntries);
        string current = minimumPrefix;
        foreach (string segment in segments)
        {
            current = Path.Combine(current, segment);
            FileAttributes attributes;
            try
            {
                attributes = File.GetAttributes(current);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                // 尾部分量尚不存在：允许词法合法路径，后续由调用方按存在性处理。
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
            {
                // 无法确认是否安全时保守拒绝。
                return false;
            }

            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                return false;
            }

            try
            {
                FileSystemInfo info = (attributes & FileAttributes.Directory) != 0
                    ? new DirectoryInfo(current)
                    : new FileInfo(current);
                if (info.LinkTarget != null)
                {
                    return false;
                }

                if (info.ResolveLinkTarget(returnFinalTarget: true) != null)
                {
                    return false;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
            {
                return false;
            }
        }

        return true;
    }
}
