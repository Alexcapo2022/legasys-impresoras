using System.Text;
using Microsoft.Extensions.Logging;

namespace Legasys.PrintBridge.Services;

public sealed class DailyFileLoggerProvider : ILoggerProvider
{
    private const long MaxFileBytes = 10 * 1024 * 1024;
    private const int RetentionDays = 14;
    private readonly object _sync = new();
    private readonly string _directory;

    public DailyFileLoggerProvider()
    {
        _directory = ResolveLogsDirectory();
        Directory.CreateDirectory(_directory);
        CleanupExpiredLogs();
    }

    public static string ResolveLogsDirectory() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Legasys",
        "PrintBridge",
        "logs");

    public ILogger CreateLogger(string categoryName) => new DailyFileLogger(this, categoryName);

    public void Dispose()
    {
    }

    internal void Write(LogLevel level, string category, string message, Exception? exception)
    {
        try
        {
            lock (_sync)
            {
                var currentPath = Path.Combine(_directory, $"printbridge-{DateTime.Now:yyyyMMdd}.log");
                RotateIfNeeded(currentPath);
                var timestamp = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz");
                var line = $"{timestamp} [{ShortLevel(level)}] {category} - {message}";
                if (exception is not null)
                {
                    line += Environment.NewLine + exception;
                }

                File.AppendAllText(currentPath, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch (IOException)
        {
            // Una falla de diagnóstico nunca debe interrumpir la impresión.
        }
        catch (UnauthorizedAccessException)
        {
            // Una falla de diagnóstico nunca debe interrumpir la impresión.
        }
    }

    private void RotateIfNeeded(string currentPath)
    {
        if (!File.Exists(currentPath) || new FileInfo(currentPath).Length < MaxFileBytes) return;

        var archivedPath = Path.Combine(
            _directory,
            $"printbridge-{DateTime.Now:yyyyMMdd}-anterior.log");
        File.Move(currentPath, archivedPath, true);
    }

    private void CleanupExpiredLogs()
    {
        try
        {
            var limit = DateTime.Now.AddDays(-RetentionDays);
            foreach (var path in Directory.EnumerateFiles(_directory, "printbridge-*.log"))
            {
                if (File.GetLastWriteTime(path) < limit)
                {
                    File.Delete(path);
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string ShortLevel(LogLevel level) => level switch
    {
        LogLevel.Trace => "TRC",
        LogLevel.Debug => "DBG",
        LogLevel.Information => "INF",
        LogLevel.Warning => "WRN",
        LogLevel.Error => "ERR",
        LogLevel.Critical => "CRT",
        _ => "NON",
    };

    private sealed class DailyFileLogger : ILogger
    {
        private readonly DailyFileLoggerProvider _provider;
        private readonly string _category;

        public DailyFileLogger(DailyFileLoggerProvider provider, string category)
        {
            _provider = provider;
            _category = category;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            _provider.Write(logLevel, _category, formatter(state, exception), exception);
        }
    }

    private sealed class NullScope : IDisposable
    {
        public static NullScope Instance { get; } = new();

        public void Dispose()
        {
        }
    }
}
