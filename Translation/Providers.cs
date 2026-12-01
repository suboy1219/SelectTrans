namespace SelectTrans;

internal sealed record ProviderInfo(
    string Id,
    string DisplayName,
    string Hint,
    string DefaultBase,
    bool NeedsKey,
    bool NeedsRegion = false,
    bool NeedsModel = false,
    bool NeedsAppId = false);

internal static class Providers
{
    public static readonly ProviderInfo[] All =
    {
        new(
            "mymemory",
            "MyMemory（免费，无需 Key）",
            "公共免费接口，不需要 Key，适合先试用。单次上限约 500 字符，长文本会自动分段；额度有限，偶尔会限流。",
            "",
            false),
        new(
            "baidu",
            "百度翻译",
            "在「API Key 管理」创建 Key，在「开发者信息」页复制 APP ID，并确认已开通大模型文本翻译。接口地址留空即可。",
            "https://fanyi-api.baidu.com/ait/api/aiTextTranslate",
            true,
            false,
            false,
            true),
        new(
            "azure",
            "Azure Translator",
            "免费 F0 每月 200 万字符。填 API Key 和区域（例如 eastasia），接口地址留空即可。",
            "https://api.cognitive.microsofttranslator.com",
            true,
            true),
        new(
            "google",
            "Google Cloud Translation",
            "每月 50 万字符免费。填 API Key，接口地址留空即可。",
            "https://translation.googleapis.com",
            true),
        new(
            "deepl",
            "DeepL API",
            "免费版每月 50 万字符。Key 以 :fx 结尾时自动使用免费端点。",
            "https://api-free.deepl.com",
            true),
        new(
            "openai",
            "OpenAI 兼容接口",
            "任意 OpenAI 兼容服务：Ollama（http://localhost:11434/v1）、DeepSeek、硅基流动等。模型名必填，本地服务 Key 可留空。",
            "https://api.openai.com/v1",
            false,
            false,
            true),
        new(
            "libre",
            "LibreTranslate",
            "可自建的离线翻译服务，默认 http://localhost:5000。公共实例通常需要 api_key。",
            "http://localhost:5000",
            false)
    };

    public static ProviderInfo Get(string id)
        => All.FirstOrDefault(p => p.Id == id) ?? All[0];

    public static string DisplayName(string id)
        => id == "custom" ? "自定义接口" : Get(id).DisplayName;

    public static ITranslator Create(AppSettings settings)
    {
        ProviderInfo info = Get(settings.Provider);
        if (info.NeedsKey && string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            throw new TranslationException(
                $"还没有填写 {info.DisplayName} 的 API Key。右键托盘图标 → 设置，填好后再试。");
        }

        if (info.NeedsAppId && string.IsNullOrWhiteSpace(settings.AppId))
        {
            throw new TranslationException(
                $"还没有填写 {info.DisplayName} 的 APP ID。右键托盘图标 → 设置，填好后再试。");
        }

        return settings.Provider switch
        {
            "azure" => new AzureTranslator(settings),
            "google" => new GoogleTranslator(settings),
            "deepl" => new DeepLTranslator(settings),
            "openai" => new OpenAiTranslator(settings),
            "libre" => new LibreTranslateTranslator(settings),
            _ => new MyMemoryTranslator(settings)
        };
    }
}
