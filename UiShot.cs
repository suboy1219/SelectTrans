using System.Drawing.Imaging;

namespace SelectTrans;

internal static class UiShot
{
    public static void RunSettings(string path)
    {
        using var form = new SettingsForm(new AppSettings(), _ => Task.FromResult("你好，世界。"));
        form.Show();
        Application.DoEvents();
        Thread.Sleep(150);
        Application.DoEvents();

        using var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, new Rectangle(0, 0, form.Width, form.Height));
        bitmap.Save(path, ImageFormat.Png);

        form.Close();
    }

    public static void RunPopup(string path)
    {
        using var popup = new PopupForm(new AppSettings());
        var anchor = new Rectangle(160, 160, 1, 16);
        popup.ShowLoading(anchor, "自动 → 简体中文 · MyMemory");
        popup.SetSource(
            "Select text in any application.\n\n"
            + "Press Ctrl+Alt+T to translate it instantly.\n\n"
            + "Source and translation stay side by side,\n"
            + "and scroll together.\n\n"
            + "Choose dark, light, warm paper, or mist blue.",
            "自动 → 简体中文 · MyMemory");
        popup.ShowResult(
            "在任意应用中选中文字。\n\n"
            + "按 Ctrl+Alt+T 即可即时翻译。\n\n"
            + "原文和译文左右对照，\n"
            + "滚动时保持同步。\n\n"
            + "可选深色、浅色、暖纸或雾蓝主题。",
            "自动 → 简体中文 · MyMemory");

        Application.DoEvents();
        Thread.Sleep(150);
        Application.DoEvents();

        using var bitmap = new Bitmap(popup.Width, popup.Height);
        popup.DrawToBitmap(bitmap, new Rectangle(0, 0, popup.Width, popup.Height));
        bitmap.Save(path, ImageFormat.Png);
        popup.HidePopup();
    }
}
