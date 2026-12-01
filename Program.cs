using System.Threading;

namespace SelectTrans;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        string? probePath = GetOption(args, "--probe");
        if (probePath is not null)
        {
            Probe.RunAsync(probePath, GetOption(args, "--provider")).GetAwaiter().GetResult();
            return;
        }

        ApplicationConfiguration.Initialize();

        string? settingsShot = GetOption(args, "--shot");
        if (settingsShot is not null)
        {
            UiShot.RunSettings(settingsShot);
            return;
        }

        string? popupShot = GetOption(args, "--shot-popup");
        if (popupShot is not null)
        {
            UiShot.RunPopup(popupShot);
            return;
        }

        using var mutex = new Mutex(true, @"Local\SelectTrans.SingleInstance", out bool isFirstInstance);
        if (!isFirstInstance)
        {
            MessageBox.Show(
                "划词译已经在运行了，看一下任务栏右下角的托盘图标。",
                "划词译",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        Application.ThreadException += (_, e) =>
        {
            Log.Error("未处理异常", e.Exception);
            MessageBox.Show(
                e.Exception.Message,
                "划词译",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.Error("未处理异常", e.ExceptionObject as Exception);

        try
        {
            var context = new TrayContext();
            Application.Run(context);
        }
        catch (Exception ex)
        {
            Log.Error("启动失败", ex);
            MessageBox.Show(
                ex.ToString(),
                "划词译启动失败",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }

        GC.KeepAlive(mutex);
    }

    private static string? GetOption(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }
}
