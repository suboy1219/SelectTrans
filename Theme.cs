namespace SelectTrans;

internal sealed record PopupTheme(
    string Id,
    string Name,
    Color Background,
    Color Border,
    Color Text,
    Color Muted,
    Color SourceText,
    Color Separator,
    Color Accent,
    Color Error,
    Color ButtonBack,
    Color ButtonHover,
    Color ButtonDown);

internal static class Theme
{
    public static readonly PopupTheme[] PopupThemes =
    {
        new(
            "dark",
            "深色（默认）",
            Color.FromArgb(31, 33, 38),
            Color.FromArgb(58, 63, 72),
            Color.FromArgb(237, 238, 241),
            Color.FromArgb(154, 161, 171),
            Color.FromArgb(178, 185, 196),
            Color.FromArgb(51, 55, 62),
            Color.FromArgb(106, 169, 255),
            Color.FromArgb(255, 123, 114),
            Color.FromArgb(44, 48, 56),
            Color.FromArgb(54, 59, 69),
            Color.FromArgb(38, 42, 49)),
        new(
            "light",
            "浅色",
            Color.FromArgb(255, 255, 255),
            Color.FromArgb(216, 221, 230),
            Color.FromArgb(31, 35, 41),
            Color.FromArgb(113, 124, 138),
            Color.FromArgb(71, 82, 96),
            Color.FromArgb(231, 235, 241),
            Color.FromArgb(59, 130, 246),
            Color.FromArgb(217, 45, 32),
            Color.FromArgb(243, 245, 248),
            Color.FromArgb(233, 238, 245),
            Color.FromArgb(221, 229, 239)),
        new(
            "warm",
            "暖纸",
            Color.FromArgb(251, 246, 236),
            Color.FromArgb(222, 210, 191),
            Color.FromArgb(56, 47, 37),
            Color.FromArgb(128, 111, 91),
            Color.FromArgb(94, 79, 61),
            Color.FromArgb(231, 220, 203),
            Color.FromArgb(194, 112, 61),
            Color.FromArgb(180, 35, 24),
            Color.FromArgb(242, 233, 218),
            Color.FromArgb(234, 221, 200),
            Color.FromArgb(223, 207, 182)),
        new(
            "mist",
            "雾蓝",
            Color.FromArgb(16, 26, 43),
            Color.FromArgb(42, 59, 88),
            Color.FromArgb(232, 240, 255),
            Color.FromArgb(145, 164, 194),
            Color.FromArgb(182, 200, 230),
            Color.FromArgb(34, 50, 74),
            Color.FromArgb(92, 168, 255),
            Color.FromArgb(255, 138, 128),
            Color.FromArgb(27, 42, 66),
            Color.FromArgb(37, 55, 84),
            Color.FromArgb(22, 36, 58))
    };

    public static readonly Color Bg = Color.FromArgb(17, 19, 24);
    public static readonly Color Card = Color.FromArgb(31, 33, 38);
    public static readonly Color Border = Color.FromArgb(58, 63, 72);
    public static readonly Color Text = Color.FromArgb(237, 238, 241);
    public static readonly Color Muted = Color.FromArgb(154, 161, 171);
    public static readonly Color SourceText = Color.FromArgb(178, 185, 196);
    public static readonly Color Separator = Color.FromArgb(51, 55, 62);
    public static readonly Color Accent = Color.FromArgb(106, 169, 255);
    public static readonly Color AccentHover = Color.FromArgb(88, 152, 255);
    public static readonly Color Field = Color.FromArgb(22, 24, 30);
    public static readonly Color FieldBorder = Color.FromArgb(48, 53, 63);
    public static readonly Color SwitchOff = Color.FromArgb(54, 59, 69);
    public static readonly Color Success = Color.FromArgb(93, 211, 158);
    public static readonly Color Error = Color.FromArgb(255, 123, 114);
    public static readonly Color ButtonBack = Color.FromArgb(44, 48, 56);
    public static readonly Color ButtonHover = Color.FromArgb(54, 59, 69);
    public static readonly Color ButtonDown = Color.FromArgb(38, 42, 49);

    public static Font UiFont(float size, FontStyle style = FontStyle.Regular)
        => new("Microsoft YaHei UI", size, style);

    public static PopupTheme GetPopupTheme(string? id)
    {
        foreach (PopupTheme theme in PopupThemes)
        {
            if (string.Equals(theme.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return theme;
            }
        }

        return PopupThemes[0];
    }

    public static string NormalizePopupThemeId(string? id) => GetPopupTheme(id).Id;
}
