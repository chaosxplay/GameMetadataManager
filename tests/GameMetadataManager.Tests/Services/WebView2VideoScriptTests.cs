using System.Text.Json;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class WebView2VideoScriptTests
{
    [Fact]
    public void CreateMediaUri_EscapesReservedAndUnicodeFileNameCharacters()
    {
        var uri = WebView2VideoScript.CreateMediaUri(@"D:\Videos\Game #1 100% 世界.mp4");

        Assert.Equal(
            "https://gmm-media.example/Game%20%231%20100%25%20%E4%B8%96%E7%95%8C.mp4",
            uri);
    }

    [Fact]
    public void CreateMediaUri_RejectsBlankOrDirectoryOnlyPath()
    {
        Assert.Throws<ArgumentException>(() => WebView2VideoScript.CreateMediaUri(""));
        Assert.Throws<ArgumentException>(() => WebView2VideoScript.CreateMediaUri("   "));
        Assert.Throws<ArgumentException>(() => WebView2VideoScript.CreateMediaUri(@"D:\Videos\"));
    }

    [Fact]
    public void CreateLoadScript_EmbedsMediaUriAsJsonStringWithoutJavaScriptInjection()
    {
        const string mediaUri = "https://gmm-media.example/clip.mp4?caption=\"</script>\nalert(1)";
        var script = WebView2VideoScript.CreateLoadScript(mediaUri);

        const string assignment = "v.src=";
        var start = script.IndexOf(assignment, StringComparison.Ordinal) + assignment.Length;
        var end = script.IndexOf(";v.load();h.style.display", start, StringComparison.Ordinal);
        Assert.True(start >= assignment.Length);
        Assert.True(end > start);

        var serializedUri = script[start..end];
        Assert.Equal(mediaUri, JsonSerializer.Deserialize<string>(serializedUri));
        Assert.DoesNotContain("</script>", serializedUri);
        Assert.Contains("v.pause();", script);
        Assert.Contains("v.removeAttribute('src');v.load();", script);
        Assert.Contains("v.src=", script);
        Assert.Contains("v.load();h.style.display='block';return true;", script);
        Assert.DoesNotContain("v.play()", script);
    }

    [Fact]
    public void CreateLoadScript_RejectsBlankMediaUri()
    {
        Assert.Throws<ArgumentException>(() => WebView2VideoScript.CreateLoadScript(""));
        Assert.Throws<ArgumentException>(() => WebView2VideoScript.CreateLoadScript("   "));
    }
}
