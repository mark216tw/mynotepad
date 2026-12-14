using System.Text;

namespace MyNotepad.Services;

public static class AppLogger
{
    private const long MaxLogBytes = 1024 * 1024;
    private static readonly Lock SyncLock = new();
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static string? _logFilePath;

    public static void Initialize(string logsDirectory)
    {
        if (string.IsNullOrWhiteSpace(logsDirectory))
        {
            return;
        }

        lock (SyncLock)
        {
            try
            {
                Directory.CreateDirectory(logsDirectory);
                _logFilePath = Path.Combine(logsDirectory, "app.log");
            }
            catch
            {
                _logFilePath = null;
            }
        }
    }

    public static void Warn(string message, Exception? ex = null) => Write("WARN", message, ex);

    public static void Error(string message, Exception? ex = null) => Write("ERROR", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        var path = _logFilePath;
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        lock (SyncLock)
        {
            try
            {
                RotateIfNeeded(path);

                var sb = new StringBuilder(256);
                sb.Append('[')
                  .Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz"))
                  .Append("] [")
                  .Append(level)
                  .Append("] ")
                  .AppendLine(message);

                if (ex is not null)
                {
                    sb.AppendLine(ex.ToString());
                }

                File.AppendAllText(path, sb.ToString(), Utf8NoBom);
            }
            catch
            {
                // Logger must never crash the application.
            }
        }
    }

    private static void RotateIfNeeded(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        var info = new FileInfo(path);
        if (info.Length < MaxLogBytes)
        {
            return;
        }

        var rotated = path + ".1";
        File.Move(path, rotated, overwrite: true);
    }
}
