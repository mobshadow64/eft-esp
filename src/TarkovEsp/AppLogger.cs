using System.ComponentModel;
using System.Globalization;

namespace TarkovEsp;

internal enum LogLevel { Debug, Info, Warning, Error }

/// <summary>Thread-safe text logger shared by the loader and runtime.</summary>
internal static class AppLogger
{
    private static readonly object Sync = new();
    private static readonly string LogPath = Path.Combine(AppContext.BaseDirectory, "logs", "attach.log");
    private const long MaxFileBytes = 5 * 1024 * 1024;
    private const int RetainedFiles = 3;

    public static void Info(string component, string message) => Write(LogLevel.Info, component, message);
    public static void Warning(string component, string message) => Write(LogLevel.Warning, component, message);
    public static void Error(string component, string message, Exception? exception = null)
        => Write(LogLevel.Error, component, message, exception);

    private static void Write(LogLevel level, string component, string message, Exception? exception = null)
    {
        var tid = Environment.CurrentManagedThreadId;
        var header = $"{DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)} [{level.ToString().ToUpperInvariant()}] [T{tid}] [{component}] {message}";
        var entry = exception is null ? header : header + Environment.NewLine + FormatException(exception);

        lock (Sync)
        {
            try
            {
                var directory = Path.GetDirectoryName(LogPath)!;
                Directory.CreateDirectory(directory);
                RotateIfNeeded();
                File.AppendAllText(LogPath, entry + Environment.NewLine, System.Text.Encoding.UTF8);
            }
            catch
            {
                // Logging must never crash the loader or reader threads.
            }
        }
    }

    private static string FormatException(Exception exception)
    {
        var detail = exception.ToString();
        if (exception is Win32Exception win32)
            detail += $"{Environment.NewLine}Win32ErrorCode={win32.NativeErrorCode} (0x{win32.NativeErrorCode:X})";
        return string.Join(Environment.NewLine, detail.Split('\n').Select(line => "    " + line.TrimEnd('\r')));
    }

    private static void RotateIfNeeded()
    {
        if (!File.Exists(LogPath) || new FileInfo(LogPath).Length < MaxFileBytes) return;
        for (var i = RetainedFiles - 1; i >= 1; i--)
        {
            var source = $"{LogPath}.{i}";
            var destination = $"{LogPath}.{i + 1}";
            if (File.Exists(destination)) File.Delete(destination);
            if (File.Exists(source)) File.Move(source, destination);
        }
        var first = LogPath + ".1";
        if (File.Exists(first)) File.Delete(first);
        File.Move(LogPath, first);
    }
}
