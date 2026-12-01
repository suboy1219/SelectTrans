using System.Text.Json;

namespace SelectTrans;

internal static class SettingsStore
{
    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SelectTrans");

    public static string SettingsPath => Path.Combine(DataDir, "settings.json");

    public static bool Exists => File.Exists(SettingsPath);

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                string json = File.ReadAllText(SettingsPath);
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded is not null)
                {
                    return Sanitize(loaded);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("读取设置失败", ex);
        }

        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(DataDir);
        string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(SettingsPath, json);
    }

    private static AppSettings Sanitize(AppSettings settings)
    {
        settings.Provider = string.IsNullOrWhiteSpace(settings.Provider)
            ? "mymemory"
            : settings.Provider.Trim().ToLowerInvariant();
        settings.SourceLang = string.IsNullOrWhiteSpace(settings.SourceLang) ? "auto" : settings.SourceLang;
        settings.TargetLang = string.IsNullOrWhiteSpace(settings.TargetLang) ? "zh-Hans" : settings.TargetLang;
        settings.Hotkey = string.IsNullOrWhiteSpace(settings.Hotkey) ? "Ctrl+Alt+T" : settings.Hotkey.Trim();
        settings.MaxChars = settings.MaxChars is < 200 or > 20000 ? 3000 : settings.MaxChars;
        settings.BaseUrl = settings.BaseUrl?.Trim() ?? "";
        settings.ApiKey = settings.ApiKey?.Trim() ?? "";
        settings.AppId = settings.AppId?.Trim() ?? "";
        settings.Region = settings.Region?.Trim() ?? "";
        settings.Model = string.IsNullOrWhiteSpace(settings.Model) ? "gpt-4o-mini" : settings.Model.Trim();
        settings.PopupThemeId = Theme.NormalizePopupThemeId(settings.PopupThemeId);
        return settings;
    }
}
