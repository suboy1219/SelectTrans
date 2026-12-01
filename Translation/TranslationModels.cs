using System.Text.Json;

namespace SelectTrans;

internal sealed class TranslationException : Exception
{
    public TranslationException(string message) : base(message)
    {
    }
}

internal sealed record TranslationResult(string Text, string Provider, string? DetectedSource = null);

internal interface ITranslator
{
    Task<TranslationResult> TranslateAsync(string text, string source, string target, CancellationToken ct);
}

internal sealed record LanguageOption(string Code, string Name);

internal static class LanguageCodes
{
    public static readonly LanguageOption[] All =
    {
        new("auto", "自动检测"),
        new("zh-Hans", "简体中文"),
        new("zh-Hant", "繁體中文"),
        new("en", "英语"),
        new("ja", "日语"),
        new("ko", "韩语"),
        new("fr", "法语"),
        new("de", "德语"),
        new("es", "西班牙语"),
        new("ru", "俄语"),
        new("pt", "葡萄牙语"),
        new("it", "意大利语"),
        new("ar", "阿拉伯语"),
        new("th", "泰语"),
        new("vi", "越南语")
    };

    public static LanguageOption[] Targets => All.Where(x => x.Code != "auto").ToArray();

    public static string Name(string code)
        => All.FirstOrDefault(x => x.Code == code)?.Name ?? code;
}

internal static class LangMap
{
    public static string Guess(string text)
    {
        foreach (char c in text)
        {
            if (c is >= '\u3040' and <= '\u30FF')
            {
                return "ja";
            }
        }

        foreach (char c in text)
        {
            if (c is >= '\uAC00' and <= '\uD7AF')
            {
                return "ko";
            }
        }

        foreach (char c in text)
        {
            if (c is >= '\u4E00' and <= '\u9FFF')
            {
                return "zh-Hans";
            }
        }

        return "en";
    }

    public static string MyMemory(string code) => code switch
    {
        "zh-Hans" => "zh-CN",
        "zh-Hant" => "zh-TW",
        _ => code
    };

    public static string Google(string code) => code switch
    {
        "zh-Hans" => "zh-CN",
        "zh-Hant" => "zh-TW",
        _ => code
    };

    public static string Azure(string code) => code switch
    {
        "zh-Hans" => "zh-Hans",
        "zh-Hant" => "zh-Hant",
        _ => code
    };

    public static string DeepLSource(string code) => code switch
    {
        "zh-Hans" or "zh-Hant" => "ZH",
        _ => code.ToUpperInvariant()
    };

    public static string DeepLTarget(string code) => code switch
    {
        "zh-Hans" => "ZH-HANS",
        "zh-Hant" => "ZH-HANT",
        _ => code.ToUpperInvariant()
    };

    public static string Libre(string code) => code switch
    {
        "zh-Hans" => "zh",
        "zh-Hant" => "zt",
        _ => code
    };

    public static string Baidu(string code) => code switch
    {
        "zh-Hans" => "zh",
        "zh-Hant" => "cht",
        "ja" => "jp",
        "ko" => "kor",
        "fr" => "fra",
        "es" => "spa",
        "ar" => "ara",
        "vi" => "vie",
        _ => code
    };

    public static string Generic(string code) => code switch
    {
        "zh-Hans" => "zh",
        "zh-Hant" => "zh-TW",
        _ => code
    };
}

internal static class Http
{
    public static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    public static async Task<string> EnsureSuccessAsync(HttpResponseMessage response, CancellationToken ct)
    {
        string body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new TranslationException(
                $"接口返回 {(int)response.StatusCode} {response.ReasonPhrase}。{Truncate(body, 240)}");
        }

        return body;
    }

    public static string Truncate(string text, int max)
        => string.IsNullOrEmpty(text) || text.Length <= max ? text : text[..max] + "…";

    public static string ToJson(object value) => JsonSerializer.Serialize(value);
}
