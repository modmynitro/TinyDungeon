namespace TinyDungeon.Core.Diagnostics;

/// <summary>Severity of a log message, from least to most severe.</summary>
public enum LogLevel
{
    /// <summary>Verbose diagnostic output, usually only useful while developing.</summary>
    Debug,

    /// <summary>Normal operational messages (startup, level loaded, ...).</summary>
    Info,

    /// <summary>Something unexpected that the game can recover from.</summary>
    Warning,

    /// <summary>A failure; something did not work.</summary>
    Error,
}

/// <summary>
/// Minimal process-wide logger.
/// </summary>
/// <remarks>
/// Writes to the console by default. Replace <see cref="Sink"/> to route messages elsewhere
/// (a file, an in-game console, a test output helper). Not intended for hot paths.
/// </remarks>
public static class Log
{
    /// <summary>Messages below this level are dropped. Defaults to <see cref="LogLevel.Debug"/>.</summary>
    public static LogLevel MinimumLevel { get; set; } = LogLevel.Debug;

    /// <summary>
    /// Receives every message at or above <see cref="MinimumLevel"/>.
    /// The default sink writes warnings and errors to stderr and everything else to stdout.
    /// </summary>
    public static Action<LogLevel, string> Sink { get; set; } = DefaultSink;

    /// <summary>Logs a <see cref="LogLevel.Debug"/> message.</summary>
    /// <param name="message">Text to log.</param>
    public static void Debug(string message) => Write(LogLevel.Debug, message);

    /// <summary>Logs an <see cref="LogLevel.Info"/> message.</summary>
    /// <param name="message">Text to log.</param>
    public static void Info(string message) => Write(LogLevel.Info, message);

    /// <summary>Logs a <see cref="LogLevel.Warning"/> message.</summary>
    /// <param name="message">Text to log.</param>
    public static void Warning(string message) => Write(LogLevel.Warning, message);

    /// <summary>Logs an <see cref="LogLevel.Error"/> message.</summary>
    /// <param name="message">Text to log.</param>
    public static void Error(string message) => Write(LogLevel.Error, message);

    private static void Write(LogLevel level, string message)
    {
        if (level >= MinimumLevel)
        {
            Sink(level, message);
        }
    }

    private static void DefaultSink(LogLevel level, string message)
    {
        var writer = level >= LogLevel.Warning ? Console.Error : Console.Out;
        writer.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [{level,-7}] {message}");
    }
}
