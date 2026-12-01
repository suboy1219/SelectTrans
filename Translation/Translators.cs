using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SelectTrans;

internal sealed class MyMemoryTranslator : ITranslator
{
    private const int ChunkSize = 450;
    private readonly AppSettings _settings;

    public MyMemoryTranslator(AppSettings settings) => _settings = settings;

    public async Task<TranslationResult> TranslateAsync(
        string text,
        string source,
        string target,
        CancellationToken ct)
    {
        string src = source == "auto" ? LangMap.Guess(text) : source;
        string srcCode = LangMap.MyMemory(src);
        string tgtCode = LangMap.MyMemory(target);
        if (srcCode == tgtCode)
        {
            return new TranslationResult(text, "MyMemory", src);
        }

        var translated = new List<string>();
        foreach (string chunk in Chunk(text, ChunkSize))
        {
            if (string.IsNullOrWhiteSpace(chunk))
            {
                translated.Add("");
                continue;
            }

            string url = "https://api.mymemory.translated.net/get?q=" + Uri.EscapeDataString(chunk)
                + "&langpair=" + Uri.EscapeDataString(srcCode + "|" + tgtCode);

            using HttpResponseMessage response = await Http.Client.GetAsync(url, ct);
            string body = await Http.EnsureSuccessAsync(response, ct);
            using JsonDocument doc = JsonDocument.Parse(body);
            JsonElement root = doc.RootElement;

            string? status = root.TryGetProperty("responseStatus", out JsonElement statusElement)
                ? statusElement.ToString()
                : null;
            if (status is not null && status != "200")
            {
                string detail = root.TryGetProperty("responseDetails", out JsonElement detailElement)
                    ? detailElement.ToString()
                    : "未知错误";
                throw new TranslationException("MyMemory 返回错误：" + Http.Truncate(detail, 200));
            }

            string result = root.GetProperty("responseData").GetProperty("translatedText").GetString() ?? "";
            result = WebUtility.HtmlDecode(result);
            if (result.Contains("MYMEMORY WARNING", StringComparison.OrdinalIgnoreCase))
            {
                throw new TranslationException("MyMemory 今天的免费额度用完了，建议在设置里换成 Azure 或 Google 接口。");
            }

            translated.Add(result);
        }

        return new TranslationResult(string.Join("\n", translated), "MyMemory", src);
    }

    private static IEnumerable<string> Chunk(string text, int limit)
    {
        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.TrimEnd('\r');
            string rest = line;
            while (rest.Length > limit)
            {
                int cut = rest.LastIndexOf(' ', Math.Min(limit, rest.Length - 1));
                if (cut < limit / 3)
                {
                    cut = limit;
                }

                yield return rest[..cut];
                rest = rest[cut..].TrimStart();
            }

            yield return rest;
        }
    }
}

internal sealed class AzureTranslator : ITranslator
{
    private readonly AppSettings _settings;

    public AzureTranslator(AppSettings settings) => _settings = settings;

    public async Task<TranslationResult> TranslateAsync(
        string text,
        string source,
        string target,
        CancellationToken ct)
    {
        string baseUrl = string.IsNullOrWhiteSpace(_settings.BaseUrl)
            ? "https://api.cognitive.microsofttranslator.com"
            : _settings.BaseUrl.TrimEnd('/');

        string url = $"{baseUrl}/translate?api-version=3.0&to={Uri.EscapeDataString(LangMap.Azure(target))}";
        if (source != "auto")
        {
            url += "&from=" + Uri.EscapeDataString(LangMap.Azure(source));
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", _settings.ApiKey);
        if (!string.IsNullOrWhiteSpace(_settings.Region))
        {
            request.Headers.TryAddWithoutValidation("Ocp-Apim-Subscription-Region", _settings.Region);
        }

        request.Content = new StringContent(
            JsonSerializer.Serialize(new[] { new { Text = text } }),
            Encoding.UTF8,
            "application/json");

        using HttpResponseMessage response = await Http.Client.SendAsync(request, ct);
        string body = await Http.EnsureSuccessAsync(response, ct);
        using JsonDocument doc = JsonDocument.Parse(body);
        JsonElement item = doc.RootElement[0];
        string translated = item.GetProperty("translations")[0].GetProperty("text").GetString() ?? "";

        string? detected = null;
        if (item.TryGetProperty("detectedLanguage", out JsonElement detectedElement)
            && detectedElement.TryGetProperty("language", out JsonElement languageElement))
        {
            detected = languageElement.GetString();
        }

        return new TranslationResult(translated, "Azure", detected ?? source);
    }
}

internal sealed class GoogleTranslator : ITranslator
{
    private readonly AppSettings _settings;

    public GoogleTranslator(AppSettings settings) => _settings = settings;

    public async Task<TranslationResult> TranslateAsync(
        string text,
        string source,
        string target,
        CancellationToken ct)
    {
        string baseUrl = string.IsNullOrWhiteSpace(_settings.BaseUrl)
            ? "https://translation.googleapis.com"
            : _settings.BaseUrl.TrimEnd('/');
        string url = baseUrl + "/language/translate/v2?key=" + Uri.EscapeDataString(_settings.ApiKey);

        var payload = new Dictionary<string, object>
        {
            ["q"] = text,
            ["target"] = LangMap.Google(target),
            ["format"] = "text"
        };
        if (source != "auto")
        {
            payload["source"] = LangMap.Google(source);
        }

        using var content = new StringContent(
            JsonSerializer.Serialize(payload),
            Encoding.UTF8,
            "application/json");
        using HttpResponseMessage response = await Http.Client.PostAsync(url, content, ct);
        string body = await Http.EnsureSuccessAsync(response, ct);
        using JsonDocument doc = JsonDocument.Parse(body);
        string translated = doc.RootElement
            .GetProperty("data")
            .GetProperty("translations")[0]
            .GetProperty("translatedText")
            .GetString() ?? "";

        return new TranslationResult(
            WebUtility.HtmlDecode(translated),
            "Google",
            source == "auto" ? null : source);
    }
}

internal sealed class DeepLTranslator : ITranslator
{
    private readonly AppSettings _settings;

    public DeepLTranslator(AppSettings settings) => _settings = settings;

    public async Task<TranslationResult> TranslateAsync(
        string text,
        string source,
        string target,
        CancellationToken ct)
    {
        string baseUrl;
        if (!string.IsNullOrWhiteSpace(_settings.BaseUrl))
        {
            baseUrl = _settings.BaseUrl.TrimEnd('/');
        }
        else
        {
            baseUrl = _settings.ApiKey.EndsWith(":fx", StringComparison.OrdinalIgnoreCase)
                ? "https://api-free.deepl.com"
                : "https://api.deepl.com";
        }

        var form = new Dictionary<string, string>
        {
            ["auth_key"] = _settings.ApiKey,
            ["text"] = text,
            ["target_lang"] = LangMap.DeepLTarget(target)
        };
        if (source != "auto")
        {
            form["source_lang"] = LangMap.DeepLSource(source);
        }

        using var content = new FormUrlEncodedContent(form);
        using HttpResponseMessage response = await Http.Client.PostAsync(baseUrl + "/v2/translate", content, ct);
        string body = await Http.EnsureSuccessAsync(response, ct);
        using JsonDocument doc = JsonDocument.Parse(body);
        JsonElement item = doc.RootElement.GetProperty("translations")[0];
        string translated = item.GetProperty("text").GetString() ?? "";
        string? detected = item.TryGetProperty("detected_source_language", out JsonElement lang)
            ? lang.GetString()
            : null;

        return new TranslationResult(translated, "DeepL", detected ?? source);
    }
}

internal sealed class CustomTranslator : ITranslator
{
    private readonly AppSettings _settings;

    public CustomTranslator(AppSettings settings) => _settings = settings;

    public async Task<TranslationResult> TranslateAsync(
        string text,
        string source,
        string target,
        CancellationToken ct)
    {
        string url = _settings.BaseUrl.Trim();
        if (url.Length == 0)
        {
            throw new TranslationException("还没有填写接口地址。右键托盘图标 → 设置。");
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new TranslationException("接口地址格式不对，要填写完整 URL（以 https:// 开头）。");
        }

        (string appid, string key) = SplitCredentials(url, _settings.ApiKey);
        if (key.Length == 0)
        {
            throw new TranslationException("还没有填写 API Key。右键托盘图标 → 设置。");
        }

        bool baidu = url.Contains("baidu.com", StringComparison.OrdinalIgnoreCase);
        if (baidu && appid.Length == 0)
        {
            throw new TranslationException("百度接口还需要 APP ID，请在设置里填写（控制台「开发者信息」页）。");
        }

        string from = source == "auto"
            ? "auto"
            : baidu ? LangMap.Baidu(source) : LangMap.Generic(source);
        string to = baidu ? LangMap.Baidu(target) : LangMap.Generic(target);

        string body;
        if (url.Contains("/api/trans/vip/translate", StringComparison.OrdinalIgnoreCase))
        {
            string salt = Random.Shared.Next(10000, 100000)
                .ToString(System.Globalization.CultureInfo.InvariantCulture);
            var form = new Dictionary<string, string>
            {
                ["q"] = text,
                ["from"] = from,
                ["to"] = to,
                ["appid"] = appid,
                ["salt"] = salt,
                ["sign"] = Md5Hex(appid + text + salt + key)
            };

            using var content = new FormUrlEncodedContent(form);
            using HttpResponseMessage response = await Http.Client.PostAsync(url, content, ct);
            body = await Http.EnsureSuccessAsync(response, ct);
        }
        else
        {
            var payload = new Dictionary<string, object>
            {
                ["q"] = text,
                ["from"] = from,
                ["to"] = to
            };
            if (baidu)
            {
                payload["appid"] = appid;
                payload["model_type"] = "llm";
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            request.Content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json");

            using HttpResponseMessage response = await Http.Client.SendAsync(request, ct);
            body = await Http.EnsureSuccessAsync(response, ct);
        }

        using JsonDocument doc = JsonDocument.Parse(body);
        JsonElement root = doc.RootElement;

        string? error = ReadError(root);
        if (error is not null)
        {
            throw new TranslationException(error);
        }

        string? translated = ReadTranslation(root, text);
        if (translated is null)
        {
            throw new TranslationException("接口返回了数据，但没有找到译文。请确认接口地址是否正确。");
        }

        string? detected = root.TryGetProperty("from", out JsonElement fromElement)
            ? fromElement.GetString()
            : null;

        return new TranslationResult(translated.Trim(), "自定义接口", detected ?? source);
    }

    private (string AppId, string Key) SplitCredentials(string url, string rawKey)
    {
        string key = rawKey.Trim();
        string? appid = string.IsNullOrWhiteSpace(_settings.AppId) ? null : _settings.AppId.Trim();

        int bar = key.IndexOf('|');
        string? keyAppId = null;
        if (bar > 0)
        {
            keyAppId = key[..bar].Trim();
            key = key[(bar + 1)..].Trim();
        }

        if (appid is null && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            foreach (string part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int separator = part.IndexOf('=');
                if (separator > 0
                    && part[..separator].Equals("appid", StringComparison.OrdinalIgnoreCase))
                {
                    appid = Uri.UnescapeDataString(part[(separator + 1)..]);
                }
            }
        }

        appid ??= keyAppId;

        return (appid ?? "", key);
    }

    private static string Md5Hex(string value)
    {
        byte[] hash = MD5.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string? ReadError(JsonElement root)
    {
        if (root.TryGetProperty("error_code", out JsonElement codeElement))
        {
            string code = codeElement.ToString();
            if (code is not "" and not "0" and not "52000")
            {
                string detail = root.TryGetProperty("error_msg", out JsonElement msgElement)
                    ? msgElement.ToString()
                    : "";
                if (code == "54000" && detail.Contains("appid", StringComparison.OrdinalIgnoreCase))
                {
                    return "百度接口还需要 APP ID：到控制台「开发者信息」页复制，然后按「APPID|API Key」的格式填到 API Key 输入框。";
                }

                return DescribeBaiduError(code, detail);
            }
        }

        if (root.TryGetProperty("error", out JsonElement error))
        {
            if (error.ValueKind == JsonValueKind.String)
            {
                return "接口返回错误：" + error.GetString();
            }

            if (error.ValueKind == JsonValueKind.Object)
            {
                string message = error.TryGetProperty("message", out JsonElement messageElement)
                    ? messageElement.ToString()
                    : error.ToString();
                return "接口返回错误：" + Http.Truncate(message, 200);
            }
        }

        return null;
    }

    private static string? ReadTranslation(JsonElement root, string sourceText)
    {
        if (root.TryGetProperty("trans_result", out JsonElement results)
            && results.ValueKind == JsonValueKind.Array)
        {
            return JoinBaiduResults(results, sourceText);
        }

        foreach (string name in new[] { "translatedText", "translation", "result" })
        {
            if (root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }

        if (root.TryGetProperty("data", out JsonElement data) && data.ValueKind == JsonValueKind.Object)
        {
            if (data.TryGetProperty("trans_result", out JsonElement nestedResults)
                && nestedResults.ValueKind == JsonValueKind.Array)
            {
                return JoinBaiduResults(nestedResults, sourceText);
            }

            if (data.TryGetProperty("translations", out JsonElement translations)
                && translations.ValueKind == JsonValueKind.Array
                && translations.GetArrayLength() > 0
                && translations[0].TryGetProperty("translatedText", out JsonElement googleText))
            {
                return WebUtility.HtmlDecode(googleText.GetString() ?? "");
            }

            foreach (string name in new[] { "translatedText", "translation", "result" })
            {
                if (data.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
                {
                    return value.GetString();
                }
            }
        }

        if (root.TryGetProperty("choices", out JsonElement choices)
            && choices.ValueKind == JsonValueKind.Array
            && choices.GetArrayLength() > 0
            && choices[0].TryGetProperty("message", out JsonElement message)
            && message.TryGetProperty("content", out JsonElement content))
        {
            return content.GetString();
        }

        return null;
    }

    private static string JoinBaiduResults(JsonElement results, string sourceText)
    {
        var lines = new List<string>();
        foreach (JsonElement item in results.EnumerateArray())
        {
            lines.Add(item.TryGetProperty("dst", out JsonElement dst) ? dst.GetString() ?? "" : "");
        }

        string[] sourceLines = sourceText
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n');
        int sourceLineCount = sourceLines.Count(line => !string.IsNullOrWhiteSpace(line));
        if (lines.Count == sourceLineCount)
        {
            var restored = new List<string>(sourceLines.Length);
            int translatedIndex = 0;
            foreach (string sourceLine in sourceLines)
            {
                restored.Add(string.IsNullOrWhiteSpace(sourceLine) ? "" : lines[translatedIndex++]);
            }

            return string.Join("\n", restored);
        }

        return string.Join("\n", lines);
    }

    private static string DescribeBaiduError(string code, string detail)
    {
        string message = code switch
        {
            "52001" => "请求超时，稍后重试。",
            "52002" => "系统错误，稍后重试。",
            "52003" => "未授权：APP ID 不正确，或对应服务未开通。",
            "54000" => "必填参数为空。",
            "54001" => "API Key 不正确，请重新复制。",
            "54003" => "访问频率受限，请稍后重试。",
            "54004" => "账户余额不足。",
            "54005" => "长文本请求过于频繁，请稍后重试。",
            "58000" => "客户端 IP 非法。",
            "58001" => "译文语言方向不支持。",
            "58002" => "服务当前已关闭，请先在控制台「我的服务」里开通。",
            "90107" => "认证未通过或未生效。",
            _ => "未知错误"
        };
        string suffix = string.IsNullOrWhiteSpace(detail) ? "" : "（" + Http.Truncate(detail, 120) + "）";
        return $"接口返回 {code}：{message}{suffix}";
    }
}

internal sealed class OpenAiTranslator : ITranslator
{
    private readonly AppSettings _settings;

    public OpenAiTranslator(AppSettings settings) => _settings = settings;

    public async Task<TranslationResult> TranslateAsync(
        string text,
        string source,
        string target,
        CancellationToken ct)
    {
        string baseUrl = string.IsNullOrWhiteSpace(_settings.BaseUrl)
            ? "https://api.openai.com/v1"
            : _settings.BaseUrl.TrimEnd('/');
        string model = string.IsNullOrWhiteSpace(_settings.Model) ? "gpt-4o-mini" : _settings.Model;
        string sourceHint = source == "auto" ? "自动判断原文语言" : "原文语言：" + LanguageCodes.Name(source);
        string systemPrompt =
            $"你是专业的翻译引擎。把用户提供的文本准确、通顺地翻译成{LanguageCodes.Name(target)}。" +
            $"{sourceHint}。只输出译文，不要解释、不要加引号、不要使用 Markdown 代码块；" +
            "保留原文的换行。如果原文已经是目标语言，就原样返回。";

        var payload = new
        {
            model,
            temperature = 0.2,
            stream = false,
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = text }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/chat/completions");
        if (!string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);
        }

        request.Content = new StringContent(
            JsonSerializer.Serialize(payload),
            Encoding.UTF8,
            "application/json");

        using HttpResponseMessage response = await Http.Client.SendAsync(request, ct);
        string body = await Http.EnsureSuccessAsync(response, ct);
        using JsonDocument doc = JsonDocument.Parse(body);
        string? translated = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();
        if (string.IsNullOrWhiteSpace(translated))
        {
            throw new TranslationException("接口没有返回译文，请检查模型名是否正确。");
        }

        return new TranslationResult(translated.Trim(), "AI", source == "auto" ? null : source);
    }
}

internal sealed class LibreTranslateTranslator : ITranslator
{
    private readonly AppSettings _settings;

    public LibreTranslateTranslator(AppSettings settings) => _settings = settings;

    public async Task<TranslationResult> TranslateAsync(
        string text,
        string source,
        string target,
        CancellationToken ct)
    {
        string baseUrl = string.IsNullOrWhiteSpace(_settings.BaseUrl)
            ? "http://localhost:5000"
            : _settings.BaseUrl.TrimEnd('/');

        var payload = new Dictionary<string, object>
        {
            ["q"] = text,
            ["source"] = source == "auto" ? "auto" : LangMap.Libre(source),
            ["target"] = LangMap.Libre(target),
            ["format"] = "text"
        };
        if (!string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            payload["api_key"] = _settings.ApiKey;
        }

        using var content = new StringContent(
            JsonSerializer.Serialize(payload),
            Encoding.UTF8,
            "application/json");
        using HttpResponseMessage response = await Http.Client.PostAsync(baseUrl + "/translate", content, ct);
        string body = await Http.EnsureSuccessAsync(response, ct);
        using JsonDocument doc = JsonDocument.Parse(body);
        string translated = doc.RootElement.GetProperty("translatedText").GetString() ?? "";
        return new TranslationResult(translated, "LibreTranslate", source == "auto" ? null : source);
    }
}
