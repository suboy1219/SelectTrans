using System.Text;

namespace SelectTrans;

internal static class Log
{
    private static readonly object Gate = new();
    private static readonly string FilePath = Path.Combine(SettingsStore.DataDir, "app.log");

    public static void Info(string message) => Write("INFO", message);

    public static void Error(string message, Exception? ex = null)
        => Write("ERROR", ex is null ? message : message + Environment.NewLine + ex);

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(SettingsStore.DataDir);
                var file = new FileInfo(FilePath);
                if (file.Exists && file.Length > 1024 * 1024)
                {
                    string old = FilePath + ".1";
                    if (File.Exists(old))
                    {
                        File.Delete(old);
                    }

                    File.Move(FilePath, old);
                }

                File.AppendAllText(
                    FilePath,
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}{Environment.NewLine}",
                    Encoding.UTF8);
            }
        }
        catch
        {
            // 日志失败不能影响主流程
        }
    }
}
