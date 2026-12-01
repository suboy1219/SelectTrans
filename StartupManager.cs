using Microsoft.Win32;
using System.Windows.Forms;

namespace SelectTrans;

internal static class StartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SelectTrans";

    public static bool TrySetEnabled(bool enabled, out string error)
    {
        error = "";
        try
        {
            SetEnabled(enabled);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("修改开机启动设置失败", ex);
            error = "无法修改开机启动项：" + ex.Message;
            return false;
        }
    }

    private static void SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            using RegistryKey? existingKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            existingKey?.DeleteValue(ValueName, throwOnMissingValue: false);
            return;
        }

        string? processPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath))
        {
            processPath = Application.ExecutablePath;
        }

        if (string.IsNullOrWhiteSpace(processPath))
        {
            throw new InvalidOperationException("无法确定程序路径。");
        }

        string executable = Path.GetFullPath(processPath);
        using RegistryKey runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true)
            ?? throw new InvalidOperationException("无法打开当前用户的开机启动注册表项。");
        runKey.SetValue(ValueName, "\"" + executable + "\"", RegistryValueKind.String);
    }
}
