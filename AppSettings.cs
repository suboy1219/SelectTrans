namespace SelectTrans;

public sealed class AppSettings
{
    public string Provider { get; set; } = "mymemory";
    public string ApiKey { get; set; } = "";
    public string AppId { get; set; } = "";
    public string Region { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    public string Model { get; set; } = "gpt-4o-mini";
    public string SourceLang { get; set; } = "auto";
    public string TargetLang { get; set; } = "zh-Hans";
    public string Hotkey { get; set; } = "Ctrl+Alt+T";
    public bool ShowSource { get; set; } = true;
    public bool RestoreClipboard { get; set; } = true;
    public bool StartWithWindows { get; set; } = true;
    public bool CheckForUpdatesOnStartup { get; set; } = true;
    public string PopupThemeId { get; set; } = "dark";
    public int MaxChars { get; set; } = 3000;

    public AppSettings Copy() => (AppSettings)MemberwiseClone();
}
