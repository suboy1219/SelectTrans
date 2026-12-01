using System.Text;

namespace SelectTrans;

internal static class Probe
{
    public static async Task RunAsync(string outputPath, string? provider)
    {
        var report = new StringBuilder();
        try
        {
            AppSettings settings = SettingsStore.Load();
            if (!string.IsNullOrWhiteSpace(provider))
            {
                settings.Provider = provider;
            }

            report.AppendLine("provider=" + settings.Provider);
            report.AppendLine("target=" + settings.TargetLang);

            TranslationResult result = await new TranslationService(settings)
                .TranslateAsync("Hello, world.", CancellationToken.None);
            report.AppendLine("ok=" + result.Text);
            report.AppendLine("detected=" + result.DetectedSource);
        }
        catch (Exception ex)
        {
            report.AppendLine("error=" + ex);
        }

        File.WriteAllText(outputPath, report.ToString(), Encoding.UTF8);
    }
}
