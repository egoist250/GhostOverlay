namespace GhostOverlay.Services;

internal sealed record LogEntry(DateTime Timestamp, string Level, string Message);

/// <summary>
/// 纯内存日志。按最终需求不向 AppData、程序目录或其他位置写入日志文件；
/// 仅保留最近若干条诊断信息，供界面提示与测试断言使用，进程退出即丢弃。
/// </summary>
internal sealed class AppLogger
{
    private const int MaxEntries = 500;
    private readonly object _gate = new();
    private readonly Queue<LogEntry> _entries = new();

    public void Info(string message) => Write("INFO", message);

    public void Warn(string message) => Write("WARN", message);

    public void Error(string message, Exception? exception = null) =>
        Write("ERROR", exception == null ? message : $"{message}: {exception.Message}");

    public IReadOnlyList<LogEntry> Snapshot()
    {
        lock (_gate)
        {
            return _entries.ToArray();
        }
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
        lock (_gate)
        {
            _entries.Enqueue(new LogEntry(DateTime.Now, level, message));
            while (_entries.Count > MaxEntries)
            {
                _entries.Dequeue();
            }
        }

        System.Diagnostics.Debug.WriteLine($"[{level}] {message}");
    }
}
