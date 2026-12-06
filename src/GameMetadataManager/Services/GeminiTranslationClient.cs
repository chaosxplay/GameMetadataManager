using System.Net;
using System.Net.Http.Json;
using GameMetadataManager.Domain;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GameMetadataManager.Services;

public sealed class GeminiTranslationClient : IDisposable
{
    private readonly HttpClient _http;

    public GeminiTranslationClient(AppSettings settings)
    {
        _http = NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(5));
    }

    public async Task<string> TranslateDescriptionAsync(string apiKey, string model, string title,
        string description, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("请先配置 Gemini API Key。");

        const string promptPrefix = "请将下面的电子游戏简介完整翻译成准确、自然的简体中文。必须逐句翻译，不能摘要、删减或跳过任何信息；保留所有事实、情节、人物、玩法、时间、评价和结尾。译文应覆盖原文全部内容。输出为连续的单段文字，不要换行、分段、项目符号或额外解释。中文与英文、数字混排时遵循自然中文排版习惯，不要为了分隔语言而强行添加空格。只输出译文。";
        var prompt = promptPrefix + "\n\n原文：\n" + description;
        string[] models = ["gemini-3.1-flash-lite", "gemini-3.5-flash-lite", "gemini-3.8-flash"];
        int[] delaysSeconds = [2, 5, 10];
        string? lastResponseError = null;
        string? lastAvailabilityError = null;

        foreach (var candidateModel in models)
        {
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{candidateModel}:generateContent?key=" +
                      Uri.EscapeDataString(apiKey);
            var transientRetries = 0;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var payload = new
                {
                    contents = new[] { new { parts = new[] { new { text = prompt } } } },
                    generationConfig = new { temperature = 0.1, maxOutputTokens = 8192 }
                };
                using var response = await _http.PostAsJsonAsync(url, payload, token);
                var responseBody = await response.Content.ReadAsStringAsync(token);
                if (response.IsSuccessStatusCode)
                {
                    using var json = JsonDocument.Parse(responseBody);
                    if (!json.RootElement.TryGetProperty("candidates", out var candidates) ||
                        candidates.ValueKind != JsonValueKind.Array || candidates.GetArrayLength() == 0)
                    {
                        lastResponseError = $"模型 {candidateModel} 未返回候选译文。";
                        break;
                    }
                    var candidate = candidates[0];
                    var translated = candidate.GetProperty("content").GetProperty("parts")[0]
                        .GetProperty("text").GetString()?.Trim() ?? "";
                    var finishReason = candidate.TryGetProperty("finishReason", out var finish)
                        ? finish.GetString() : null;
                    if (string.IsNullOrWhiteSpace(translated) || finishReason == "MAX_TOKENS")
                    {
                        lastResponseError = $"模型 {candidateModel} 返回空译文或因 MAX_TOKENS 截断（finishReason={finishReason ?? "未知"}）。";
                        break;
                    }
                    return NormalizeTranslatedDescription(translated);
                }

                var status = (int)response.StatusCode;
                var transient = status is 429 or 500 or 502 or 503 or 504;
                if (!transient)
                    throw new InvalidOperationException($"Gemini 模型 {candidateModel} API {status}: {responseBody}");

                if (transientRetries >= delaysSeconds.Length)
                {
                    lastAvailabilityError = $"模型 {candidateModel} 最终返回 HTTP {status}。";
                    break;
                }
                var delay = delaysSeconds[transientRetries++];
                await Task.Delay(TimeSpan.FromSeconds(delay), token);
            }
        }

        var details = string.Join(" ", new[] { lastResponseError, lastAvailabilityError }
            .Where(value => !string.IsNullOrWhiteSpace(value)));
        throw new InvalidOperationException("所有 Gemini 候选模型均未能返回可用译文。" +
            (details.Length > 0 ? details : ""));
    }
    private static string NormalizeTranslatedDescription(string value)
    {
        // Keep natural CJK/Latin typography. Remove line-break whitespace only
        // between adjacent CJK characters; preserve spaces inside Latin words and
        // phrases, then flatten the result to one paragraph for the ES-DE desc field.
        var text = (value ?? "").Trim();
        if (text.Length == 0) return text;

        const string cjk = @"[\u3400-\u4DBF\u4E00-\u9FFF\uF900-\uFAFF]";
        const string cjkPunctuationAndSymbols =
            @"[\u3001-\u303F\uFF01-\uFF0F\uFF1A-\uFF20\uFF3B-\uFF40\uFF5B-\uFF65\uFFE0-\uFFEE]";
        const string cjkUnit = cjk + "|" + cjkPunctuationAndSymbols;
        const string asciiLetterDigitPunctuationAndSymbols = @"[\x21-\x7E]";

        // Remove line-break whitespace inside continuous Chinese text and
        // punctuation, then flatten remaining whitespace to one space.
        text = Regex.Replace(text, $@"({cjkUnit})\s+({cjkUnit})", "$1$2");
        text = Regex.Replace(text, @"\s+([，。！？；：、])", "$1");
        text = Regex.Replace(text, @"\s+", " ");

        // Insert one space in both directions at every visible ASCII/CJK
        // boundary, including letters, digits, punctuation, and symbols.
        text = Regex.Replace(text, $@"({cjkUnit})(?={asciiLetterDigitPunctuationAndSymbols})", "$1 ");
        text = Regex.Replace(text, $@"({asciiLetterDigitPunctuationAndSymbols})(?={cjkUnit})", "$1 ");

        return text.Trim();
    }

    public void Dispose() => _http.Dispose();
}
