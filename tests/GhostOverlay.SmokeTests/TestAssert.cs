using System;
using System.Collections.Generic;
using System.Linq;

namespace GhostOverlay.SmokeTests;

internal static class Check
{
    public static void True(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception("断言失败：" + message);
        }
    }

    public static void False(bool condition, string message) => True(!condition, message);

    public static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new Exception($"断言失败：{message}（期望：{expected}，实际：{actual}）");
        }
    }

    public static void Contains(string expectedPart, string? actual, string message)
    {
        if (actual == null || !actual.Contains(expectedPart, StringComparison.Ordinal))
        {
            throw new Exception($"断言失败：{message}（未找到“{expectedPart}”，实际：{actual}）");
        }
    }

    public static void SequenceEqual<T>(IReadOnlyList<T> expected, IReadOnlyList<T> actual, string message)
    {
        if (!expected.SequenceEqual(actual))
        {
            throw new Exception($"断言失败：{message}（期望：[{string.Join(", ", expected)}]，实际：[{string.Join(", ", actual)}]）");
        }
    }
}
