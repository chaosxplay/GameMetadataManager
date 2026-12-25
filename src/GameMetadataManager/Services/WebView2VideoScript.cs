using System.Text.Json;

namespace GameMetadataManager.Services;

internal static class WebView2VideoScript
{
    public const string VirtualHost = "gmm-media.example";

    public static string CreateMediaUri(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        var safeFileName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeFileName))
            throw new ArgumentException("A video file name is required.", nameof(fileName));

        return $"https://{VirtualHost}/{Uri.EscapeDataString(safeFileName)}";
    }

    public static string CreateLoadScript(string mediaUri)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaUri);
        var serializedUri = JsonSerializer.Serialize(mediaUri);
        return $"(()=>{{const v=document.getElementById('movie');const b=document.getElementById('error');v.pause();v.removeAttribute('src');v.load();b.textContent='';b.style.display='none';v.src={serializedUri};v.load();v.play().catch(e=>{{b.textContent='Playback failed: '+e.message;b.style.display='block';}});}})()";
    }
}
