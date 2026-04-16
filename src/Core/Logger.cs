namespace BANEngine.Core;

public enum LogLevel
{
    Info,
    Warning,
    Error,
    Success
}

public struct LogMessage
{
    public string Text;
    public LogLevel Level;
    public DateTime Timestamp;
}

public static class Logger
{
    private static readonly List<LogMessage> _messages = new();
    private static readonly object _lock = new();
    public const int MaxMessages = 2000;

    public static IReadOnlyList<LogMessage> Messages
    {
        get { lock (_lock) { return _messages.ToList(); } }
    }

    public static int MessageCount
    {
        get { lock (_lock) { return _messages.Count; } }
    }

    public static void Info(string message)
    {
        Log(message, LogLevel.Info);
    }

    public static void Warn(string message)
    {
        Log(message, LogLevel.Warning);
    }

    public static void Error(string message)
    {
        Log(message, LogLevel.Error);
    }

    public static void Success(string message)
    {
        Log(message, LogLevel.Success);
    }

    public static void Log(string message, LogLevel level)
    {
        var entry = new LogMessage
        {
            Text = message,
            Level = level,
            Timestamp = DateTime.Now
        };

        lock (_lock)
        {
            _messages.Add(entry);
            if (_messages.Count > MaxMessages)
                _messages.RemoveAt(0);
        }

        var color = level switch
        {
            LogLevel.Info => ConsoleColor.White,
            LogLevel.Warning => ConsoleColor.Yellow,
            LogLevel.Error => ConsoleColor.Red,
            LogLevel.Success => ConsoleColor.Green,
            _ => ConsoleColor.White
        };

        var prefix = level switch
        {
            LogLevel.Info => "[INFO]",
            LogLevel.Warning => "[WARN]",
            LogLevel.Error => "[ERROR]",
            LogLevel.Success => "[OK]",
            _ => "[LOG]"
        };

        var prevColor = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.WriteLine($"{entry.Timestamp:HH:mm:ss} {prefix} {message}");
        Console.ForegroundColor = prevColor;
    }

    public static void Clear()
    {
        lock (_lock) { _messages.Clear(); }
    }
}
