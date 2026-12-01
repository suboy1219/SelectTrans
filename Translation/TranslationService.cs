namespace SelectTrans;

internal sealed class TranslationService
{
    private readonly AppSettings _settings;
    private readonly Dictionary<string, TranslationResult> _cache = new();
    private readonly Queue<string> _cacheOrder = new();
    private readonly object _gate = new();

    public TranslationService(AppSettings settings)
    {
        _settings = settings.Copy();
    }

    public async Task<TranslationResult> TranslateAsync(string text, CancellationToken ct)
    {
        string key = string.Join('\u001F', _settings.Provider, _settings.SourceLang, _settings.TargetLang, text);
        lock (_gate)
        {
            if (_cache.TryGetValue(key, out TranslationResult? cached))
            {
                return cached;
            }
        }

        ITranslator translator = CreateTranslator(_settings);
        TranslationResult result = await translator.TranslateAsync(
            text,
            _settings.SourceLang,
            _settings.TargetLang,
            ct);

        lock (_gate)
        {
            if (!_cache.ContainsKey(key))
            {
                _cache[key] = result;
                _cacheOrder.Enqueue(key);
                while (_cacheOrder.Count > 200)
                {
                    _cache.Remove(_cacheOrder.Dequeue());
                }
            }
        }

        return result;
    }

    public static async Task<string> TestAsync(AppSettings settings)
    {
        ITranslator translator = CreateTranslator(settings);
        string sample = settings.TargetLang.StartsWith("zh", StringComparison.Ordinal)
            ? "Hello, world."
            : "你好，世界。";
        string source = settings.TargetLang.StartsWith("zh", StringComparison.Ordinal) ? "en" : "zh-Hans";
        TranslationResult result = await translator.TranslateAsync(
            sample,
            source,
            settings.TargetLang,
            CancellationToken.None);
        return result.Text;
    }

    private static ITranslator CreateTranslator(AppSettings settings)
        => string.IsNullOrWhiteSpace(settings.BaseUrl)
            ? new MyMemoryTranslator(settings)
            : new CustomTranslator(settings);
}
