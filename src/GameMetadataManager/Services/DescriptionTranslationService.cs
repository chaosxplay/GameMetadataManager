using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Executes description translation for a prepared set of games.
/// UI progress, logging presentation, cancellation ownership, and save prompts
/// remain with MainForm.
/// </summary>
public sealed class DescriptionTranslationService
{
    public static IReadOnlyList<GameMetadata> GetGamesNeedingTranslation(
        IEnumerable<GameMetadata> games, string targetLanguage) =>
        games.Where(game => !string.IsNullOrWhiteSpace(game.Description) &&
            !IsDescriptionAlreadyInTargetLanguage(game.Description, targetLanguage)).ToArray();

    public static int CountAlreadyTranslated(IEnumerable<GameMetadata> games, string targetLanguage) =>
        games.Count(game => !string.IsNullOrWhiteSpace(game.Description) &&
            IsDescriptionAlreadyInTargetLanguage(game.Description, targetLanguage));

    public static bool IsDescriptionAlreadyInTargetLanguage(string description, string targetLanguage)
    {
        var hasCjk = description.Any(character => character >= '\u3400' && character <= '\u9FFF');
        return targetLanguage switch
        {
            "zh-CN" => hasCjk,
            "zh-TW" => hasCjk && string.Equals(UiText.ToTraditionalChinese(description), description, StringComparison.Ordinal),
            "ja" => description.Any(character => character is >= '\u3040' and <= '\u30FF'),
            "ko" => description.Any(character => character is >= '\uAC00' and <= '\uD7AF'),
            "en" => !hasCjk && description.Any(char.IsLetter),
            _ => false
        };
    }

    public async Task<int> TranslateAsync(
        IReadOnlyList<GameMetadata> games,
        AppSettings settings,
        string targetLanguage,
        string targetLanguageCode,
        Action<int, int, string> reportProgress,
        Action<string> reportTranslated,
        Action<string, Exception> reportFailure,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(games);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(reportProgress);
        ArgumentNullException.ThrowIfNull(reportTranslated);
        ArgumentNullException.ThrowIfNull(reportFailure);

        var provider = settings.ApiCredentials.TryGetValue("Translation.Provider", out var configuredProvider)
            ? configuredProvider : "Gemini";
        GeminiTranslationClient? geminiClient = null;
        BaiduTranslationClient? baiduClient = null;
        BaiduLlmTranslationClient? baiduLlmClient = null;
        string? geminiApiKey = null;
        string? geminiModel = null;
        string? baiduAppId = null;
        string? baiduApiKey = null;
        string? baiduSecret = null;
        var useBaiduGeneral = provider.Equals("Baidu", StringComparison.OrdinalIgnoreCase) ||
            provider.Equals("BaiduGeneral", StringComparison.OrdinalIgnoreCase);
        var useBaiduLlm = provider.Equals("BaiduLlm", StringComparison.OrdinalIgnoreCase);

        if (useBaiduGeneral)
        {
            settings.ApiCredentials.TryGetValue("Baidu.AppId", out baiduAppId);
            settings.ApiCredentials.TryGetValue("Baidu.Secret", out baiduSecret);
            if (string.IsNullOrWhiteSpace(baiduAppId) || string.IsNullOrWhiteSpace(baiduSecret))
                throw new InvalidOperationException(UiText.Get("Baidu_Error_MissingCredentials"));
            baiduClient = new BaiduTranslationClient(settings);
        }
        else if (useBaiduLlm)
        {
            settings.ApiCredentials.TryGetValue("Baidu.ApiKey", out baiduApiKey);
            settings.ApiCredentials.TryGetValue("Baidu.Secret", out baiduSecret);
            if (string.IsNullOrWhiteSpace(baiduApiKey) || string.IsNullOrWhiteSpace(baiduSecret))
                throw new InvalidOperationException(UiText.Get("BaiduLlm_Error_MissingCredentials"));
            baiduLlmClient = new BaiduLlmTranslationClient(settings);
        }
        else
        {
            settings.ApiCredentials.TryGetValue("Gemini.ApiKey", out geminiApiKey);
            if (string.IsNullOrWhiteSpace(geminiApiKey))
                throw new InvalidOperationException(UiText.Get("Legacy_0086"));
            geminiModel = settings.ApiCredentials.TryGetValue("Gemini.Model", out var configuredModel)
                ? configuredModel : "gemini-3.5-flash-lite";
            geminiClient = new GeminiTranslationClient(settings);
        }

        using var clientLifetime = new TranslationClientLifetime(geminiClient, baiduClient, baiduLlmClient);
        var translated = 0;
        for (var index = 0; index < games.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var game = games[index];
            reportProgress(index + 1, games.Count, game.Name);
            try
            {
                game.Description = useBaiduGeneral
                    ? await baiduClient!.TranslateDescriptionAsync(
                        baiduAppId!, baiduSecret!, game.Description, targetLanguageCode, cancellationToken)
                    : useBaiduLlm
                        ? await baiduLlmClient!.TranslateDescriptionAsync(
                            baiduApiKey!, baiduSecret!, game.Description, targetLanguageCode, cancellationToken)
                        : await geminiClient!.TranslateDescriptionAsync(
                            geminiApiKey!, geminiModel!, game.Name, game.Description, targetLanguage, cancellationToken);
                game.HasLocalizedDescription = true;
                translated++;
                reportTranslated(game.Name);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                reportFailure(game.Name, ex);
            }

            if (index + 1 < games.Count)
                await Task.Delay(350, cancellationToken);
        }

        return translated;
    }

    private sealed class TranslationClientLifetime(
        GeminiTranslationClient? geminiClient, BaiduTranslationClient? baiduClient,
        BaiduLlmTranslationClient? baiduLlmClient) : IDisposable
    {
        public void Dispose()
        {
            geminiClient?.Dispose();
            baiduClient?.Dispose();
            baiduLlmClient?.Dispose();
        }
    }
}
