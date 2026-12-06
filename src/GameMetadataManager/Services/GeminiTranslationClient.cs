using System.Net;
using System.Net.Http.Json;
using GameMetadataManager.Domain;
using System.Text.Json;

namespace GameMetadataManager.Services;

public sealed class GeminiTranslationClient
{
    private readonly HttpClient _http;

    public GeminiTranslationClient(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var handler = new SocketsHttpHandler { UseProxy = false };
        var proxyType = string.IsNullOrWhiteSpace(settings.ProxyType)
            ? "NONE" : settings.ProxyType.Trim().ToUpperInvariant();
        if (proxyType is not ("NONE" or "DIRECT"))
        {
            var address = settings.ProxyAddress?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(address))
                throw new ArgumentException("已启用代理，请填写代理服务器地址。", nameof(settings));
            if (settings.ProxyPort is < 1 or > 65535)
                throw new ArgumentException("代理端口必须是 1 到 65535 之间的整数。", nameof(settings));
            var scheme = proxyType switch
            {
                "HTTP" => "http",
                "HTTPS" => "https",
                "SOCKS5" => "socks5",
                _ => throw new ArgumentException("代理类型仅支持 HTTP、HTTPS、SOCKS5 或不使用代理。", nameof(settings))
            };
            var host = address;
            if (address.Contains("://", StringComparison.Ordinal))
            {
                if (!Uri.TryCreate(address, UriKind.Absolute, out var supplied) ||
                    string.IsNullOrWhiteSpace(supplied.Host) || !string.IsNullOrEmpty(supplied.UserInfo) ||
                    supplied.AbsolutePath != "/" || !string.IsNullOrEmpty(supplied.Query) ||
                    !string.IsNullOrEmpty(supplied.Fragment))
                    throw new ArgumentException("代理 URL 只能包含协议和服务器主机，不可包含路径、账号或参数。", nameof(settings));
                host = supplied.Host;
            }
            host = host.Trim('[', ']');
            if (host.Contains('/') || host.Contains('@') || host.Contains(' ') ||
                Uri.CheckHostName(host) == UriHostNameType.Unknown)
                throw new ArgumentException("代理服务器地址格式无效。", nameof(settings));
            var proxy = new WebProxy(new UriBuilder(scheme, host, settings.ProxyPort).Uri);
            if (!string.IsNullOrWhiteSpace(settings.ProxyUsername))
                proxy.Credentials = new NetworkCredential(settings.ProxyUsername, settings.ProxyPassword ?? "");
            handler.Proxy = proxy;
            handler.UseProxy = true;
        }
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(5) };
    }

    public async Task<string> TranslateDescriptionAsync(string apiKey, string model, string title,
        string description, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("请先配置 Gemini API Key。");

        const string promptPrefix = "请将下面的电子游戏简介完整翻译成准确、自然的简体中文。必须逐句翻译，不能摘要、删减、合并或跳过任何信息；保留所有事实、情节、人物、玩法、时间、评价和结尾。译文应覆盖原文全部内容。只输出译文，不要解释。";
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
                    return translated;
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
}
