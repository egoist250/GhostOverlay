using System.Globalization;
using System.Text;

namespace GhostOverlay.Services;

internal sealed record LogEntry(
    DateTime Timestamp,
    string Level,
    string Message,
    string? ExceptionType = null,
    string? ExceptionMessage = null,
    string? StackTrace = null,
    string? InnerException = null);

/// <summary>
/// 纯内存日志。按最终需求不向 AppData、程序目录或其他位置写入日志文件；
/// 仅保留最近若干条诊断信息，供界面提示与测试断言使用，进程退出即丢弃。
/// </summary>
internal sealed class AppLogger
{
    private const int MaxEntries = 500;
    private const int MaxExceptionFieldLength = 16000;
    private readonly object _gate = new();
    private readonly Queue<LogEntry> _entries = new();

    public void Info(string message) => Write("INFO", message);

    public void Warn(string message) => Write("WARN", message);

    public void Error(string message, Exception? exception = null)
    {
        if (exception == null)
        {
            Write("ERROR", message);
            return;
        }

        string exceptionType = exception.GetType().FullName ?? exception.GetType().Name;
        string inner = FormatInnerExceptions(exception.InnerException);
        Enqueue(new LogEntry(
            DateTime.Now,
            "ERROR",
            message,
            exceptionType,
            exception.Message,
            Truncate(exception.StackTrace, MaxExceptionFieldLength),
            Truncate(inner, MaxExceptionFieldLength)));
    }

    public IReadOnlyList<LogEntry> Snapshot()
    {
        lock (_gate)
        {
            return _entries.ToArray();
        }
    }

    /// <summary>返回最近 count 条日志（按时间从旧到新），count 超出总数时返回全部。</summary>
    public IReadOnlyList<LogEntry> Recent(int count)
    {
        if (count <= 0)
        {
            return Array.Empty<LogEntry>();
        }

        lock (_gate)
        {
            LogEntry[] all = _entries.ToArray();
            if (all.Length <= count)
            {
                return all;
            }

            return all[^count..];
        }
    }

    /// <summary>把单条日志格式化为多行文本，包含异常类型、消息、堆栈与内部异常链。</summary>
    public static string FormatEntry(LogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var builder = new StringBuilder();
        builder.Append('[')
            .Append(entry.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))
            .Append("] [")
            .Append(entry.Level)
            .Append("] ")
            .Append(entry.Message);
        if (!string.IsNullOrWhiteSpace(entry.ExceptionType) || !string.IsNullOrWhiteSpace(entry.ExceptionMessage) ||
            !string.IsNullOrWhiteSpace(entry.StackTrace) || !string.IsNullOrWhiteSpace(entry.InnerException))
        {
            builder.AppendLine();
            builder.Append("    异常类型: ").AppendLine(entry.ExceptionType ?? string.Empty);
            builder.Append("    异常消息: ").AppendLine(entry.ExceptionMessage ?? string.Empty);
            if (!string.IsNullOrWhiteSpace(entry.StackTrace))
            {
                builder.AppendLine("    堆栈:");
                AppendIndented(builder, entry.StackTrace, "      ");
            }

            if (!string.IsNullOrWhiteSpace(entry.InnerException))
            {
                builder.AppendLine("    内部异常:");
                AppendIndented(builder, entry.InnerException, "      ");
            }
        }

        return builder.ToString();
    }

    /// <summary>返回最近 count 条日志拼接的多行文本；无日志时返回空字符串。</summary>
    public string FormatRecent(int count = 20)
    {
        IReadOnlyList<LogEntry> entries = Recent(count);
        if (entries.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        for (int i = 0; i < entries.Count; i++)
        {
            if (i > 0)
            {
                builder.AppendLine();
            }

            builder.Append(FormatEntry(entries[i]));
        }

        return builder.ToString();
    }

    public bool HasErrors
    {
        get
        {
            lock (_gate)
            {
                return _entries.Any(entry => entry.Level == "ERROR");
            }
        }
    }

    private void Write(string level, string message)
    {
        Enqueue(new LogEntry(DateTime.Now, level, message));
    }

    private void Enqueue(LogEntry entry)
    {
        lock (_gate)
        {
            _entries.Enqueue(entry);
            while (_entries.Count > MaxEntries)
            {
                _entries.Dequeue();
            }
        }

        System.Diagnostics.Debug.WriteLine(FormatEntry(entry));
    }

    private static string FormatInnerExceptions(Exception? inner)
    {
        if (inner == null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        int depth = 0;
        while (inner != null && depth < 32)
        {
            if (builder.Length > 0)
            {
                builder.AppendLine();
            }

            builder.Append(inner.GetType().FullName ?? inner.GetType().Name)
                .Append(": ")
                .Append(inner.Message);
            if (!string.IsNullOrWhiteSpace(inner.StackTrace))
            {
                builder.AppendLine();
                builder.Append(inner.StackTrace);
            }

            inner = inner.InnerException;
            depth++;
        }

        return builder.ToString();
    }

    private static void AppendIndented(StringBuilder builder, string text, string indent)
    {
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            builder.Append(indent).AppendLine(lines[i]);
        }
    }

    private static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= maxLength ? value : value[..maxLength] + "…（已截断）";
    }
}
