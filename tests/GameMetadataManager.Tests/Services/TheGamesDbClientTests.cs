using System.Net;
using System.Text;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class TheGamesDbClientTests
{
    [Fact]
    public async Task TestApiKeyAsync_ParsesAllowanceAndEncodesApiKey()
    {
        HttpRequestMessage? capturedRequest = null;
        using var client = CreateClient("test key&value", (request, _) =>
        {
            capturedRequest = request;
            return Task.FromResult(JsonResponse(
                """{"status":"Success","remaining_monthly_allowance":42,"extra_allowance":5}"""));
        });

        var result = await client.TestApiKeyAsync();

        Assert.False(string.IsNullOrWhiteSpace(result));
        Assert.NotNull(capturedRequest);
        Assert.Equal("/v1/API/Limit", capturedRequest!.RequestUri!.AbsolutePath);
        Assert.Contains("apikey=test%20key%26value", capturedRequest.RequestUri.Query);
    }

    [Fact]
    public async Task TestApiKeyAsync_HandlesExhaustedAllowance()
    {
        using var client = CreateClient("test-key", (_, _) =>
            Task.FromResult(JsonResponse(
                """{"status":"Success","remaining_monthly_allowance":0,"extra_allowance":0}""")));

        var result = await client.TestApiKeyAsync();

        Assert.False(string.IsNullOrWhiteSpace(result));
    }

    [Fact]
    public async Task TestApiKeyAsync_RejectsApiLevelFailure()
    {
        using var client = CreateClient("test-key", (_, _) =>
            Task.FromResult(JsonResponse(
                """{"status":"Error","remaining_monthly_allowance":0}""")));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.TestApiKeyAsync());
    }

    [Fact]
    public async Task TestApiKeyAsync_PropagatesRateLimitStatus()
    {
        using var client = CreateClient("test-key", (_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = new StringContent("rate limited", Encoding.UTF8, "text/plain")
            }));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => client.TestApiKeyAsync());

        Assert.Equal(HttpStatusCode.TooManyRequests, exception.StatusCode);
    }

    [Fact]
    public async Task TestApiKeyAsync_RejectsMalformedJson()
    {
        using var client = CreateClient("test-key", (_, _) =>
            Task.FromResult(JsonResponse("""{"status":""")));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.TestApiKeyAsync());

        Assert.IsAssignableFrom<System.Text.Json.JsonException>(exception.InnerException);
    }

    [Fact]
    public async Task GetImagesAsync_MapsImageMetadataAndBuildsOriginalUrls()
    {
        HttpRequestMessage? capturedRequest = null;
        using var client = CreateClient("test-key", (request, _) =>
        {
            capturedRequest = request;
            return Task.FromResult(JsonResponse(
                """
                {
                  "status": "Success",
                  "data": {
                    "base_url": { "original": "https://cdn.example.test/original" },
                    "images": {
                      "123": [
                        {
                          "type": "boxart",
                          "side": "front",
                          "filename": "boxart/front.png",
                          "resolution": "600x900"
                        },
                        {
                          "type": "screenshot",
                          "side": "1",
                          "url": "https://cdn.example.test/screenshots/shot-1.png",
                          "resolution": "1920x1080"
                        },
                        {
                          "type": "fanart",
                          "filename": ""
                        }
                      ]
                    }
                  }
                }
                """));
        });

        var images = await client.GetImagesAsync("123");

        Assert.NotNull(capturedRequest);
        Assert.Equal("/v1/Games/Images", capturedRequest!.RequestUri!.AbsolutePath);
        Assert.Contains("games_id=123", capturedRequest.RequestUri.Query);
        Assert.Equal(2, images.Count);
        Assert.Equal("boxart", images[0].Type);
        Assert.Equal("front", images[0].Side);
        Assert.Equal("https://cdn.example.test/original/boxart/front.png", images[0].Url);
        Assert.Equal("600x900", images[0].Resolution);
        Assert.Equal("screenshot", images[1].Type);
        Assert.Equal("https://cdn.example.test/screenshots/shot-1.png", images[1].Url);
    }

    [Fact]
    public async Task GetImagesAsync_ReturnsEmptyWhenImageCollectionIsMissing()
    {
        using var client = CreateClient("test-key", (_, _) =>
            Task.FromResult(JsonResponse(
                """{"status":"Success","data":{"images":[]}}""")));

        var images = await client.GetImagesAsync("missing-images");

        Assert.Empty(images);
    }

    private static TheGamesDbClient CreateClient(
        string apiKey,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
    {
        var handler = new StubHttpMessageHandler(responseFactory);
        return new TheGamesDbClient(new HttpClient(handler), apiKey);
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            responseFactory(request, cancellationToken);
    }
}
