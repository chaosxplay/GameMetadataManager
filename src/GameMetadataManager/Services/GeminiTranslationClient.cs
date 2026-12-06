using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace GameMetadataManager.Services;

public sealed class GeminiTranslationClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };

    public async Task<string> TranslateDescriptionAsync(string apiKey, string model, string title,
        string description, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("请先配置 Gemini API Key。");
        var preferredModel = string.IsNullOrWhiteSpace(model) || model.Trim().Equals("gemini-2.5-flash", StringComparison.OrdinalIgnoreCase) ||
            model.Trim().Equals("gemini-3.1-flash-lite", StringComparison.OrdinalIgnoreCase)
            ? "gemini-3.5-flash-lite" : model.Trim();
        var models = new[] { preferredModel, "gemini-3.5-flash-lite", "gemini-3.8-flash", "gemini-3.1-flash-lite" }
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var prompt = "你是一名电子游戏资料本地化译者。请将下面游戏的简介翻译为自然、准确、简体中文。" +
            "保留专有名词、作品名和原文中的事实，不要添加原文没有的信息。只输出译文，不要解释，不要加标题。\n\n" +
            "游戏名称：" + title + "\n游戏简介：\n" + description;
        var payload = new
        {
            contents = new[] { new { parts = new[] { new { text = prompt } } } },
            generationConfig = new { temperature = 0.2, maxOutputTokens = 2048 }
        };
        string json = "";
        Exception? lastError = null;
        var succeeded = false;
        foreach (var candidateModel in models)
        {
            var uri = "https://generativelanguage.googleapis.com/v1beta/models/" +
                Uri.EscapeDataString(candidateModel) + ":generateContent?key=" + Uri.EscapeDataString(apiKey);
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, uri)
                {
                    Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
                };
                try
                {
                    using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
                    json = await response.Content.ReadAsStringAsync(token);
                    if (!response.IsSuccessStatusCode)
                    {
                        var message = json.Length > 1200 ? json[..1200] : json;
                        lastError = new HttpRequestException($"模型 {candidateModel} 请求失败（{(int)response.StatusCode} {response.ReasonPhrase}）：{message}", null, response.StatusCode);
                        if ((int)response.StatusCode is 400 or 401 or 403 or 404) break;
                        if (attempt < 3)
                        {
                            await Task.Delay(TimeSpan.FromSeconds(attempt == 1 ? 2 : attempt == 2 ? 5 : 10), token);
                            continue;
                        }
                        break;
                    }
                    succeeded = true;
                    break;
                }
                catch (TaskCanceledException ex) when (!token.IsCancellationRequested)
                {
                    lastError = ex;
                    if (attempt < 3)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(attempt == 1 ? 2 : attempt == 2 ? 5 : 10), token);
                        continue;
                    }
                    break;
                }
                catch (HttpRequestException ex)
                {
                    lastError = ex;
                    if (attempt < 3)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(attempt == 1 ? 2 : attempt == 2 ? 5 : 10), token);
                        continue;
                    }
                    break;
                }
            }
            if (succeeded) break;
        }
        if (!succeeded) throw new InvalidOperationException("Gemini 所有候选模型均翻译失败。", lastError);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
            throw new InvalidDataException("Gemini 未返回候选译文。");
        var parts = candidates[0].GetProperty("content").GetProperty("parts");
        var translated = string.Join("\n", parts.EnumerateArray()
            .Where(part => part.TryGetProperty("text", out _))
            .Select(part => part.GetProperty("text").GetString()));
        translated = translated.Trim();
        if (translated.Length == 0)
            throw new InvalidDataException("Gemini 返回了空译文。");
        return translated;
    }
}
