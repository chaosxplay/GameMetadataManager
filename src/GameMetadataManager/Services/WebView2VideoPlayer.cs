using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GameMetadataManager.Services;

/// <summary>
/// A single application-wide HTML5 video host. WebView2 is initialized once at
/// application startup and reused by changing the local media URL for each card.
/// </summary>
internal sealed class WebView2VideoPlayer : UserControl
{
    // Avoid the reserved .local mDNS namespace for WebView2 virtual-host mappings.
    private const string VirtualHost = WebView2VideoScript.VirtualHost;
    private const string PlayerHtml = """
            <!doctype html>
            <html>
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <style>
                html,body{width:100%;height:100%;margin:0;background:#000;overflow:hidden}
                #stage{width:100%;height:100%;display:flex;align-items:center;justify-content:center;position:relative}
                video{width:100%;height:100%;object-fit:contain;background:#000;outline:none}
                #hint{position:absolute;color:#fff;font:36px "Segoe UI Symbol",sans-serif;
                  text-shadow:0 1px 5px #000;pointer-events:none}
                #error{display:none;position:absolute;left:8px;right:8px;bottom:8px;
                  color:#fff;background:#900e;padding:8px;font:12px "Segoe UI",sans-serif;
                  overflow-wrap:anywhere;max-height:45%;overflow:auto}
              </style>
            </head>
            <body>
              <div id="stage">
                <video id="movie" playsinline preload="auto"></video>
                <div id="hint">▶</div><div id="error"></div>
              </div>
              <script>
                const movie=document.getElementById('movie');
                const hint=document.getElementById('hint');
                const errorBox=document.getElementById('error');
                const showError=message=>{errorBox.textContent=message;errorBox.style.display='block';};
                const report=(eventName,extra={})=>{
                  try{chrome.webview.postMessage(JSON.stringify({event:eventName,
                    errorCode:movie.error?movie.error.code:null,
                    errorMessage:movie.error?movie.error.message:null,
                    readyState:movie.readyState,networkState:movie.networkState,
                    paused:movie.paused,ended:movie.ended,currentSrc:movie.currentSrc,...extra}));}
                  catch(_){}
                };
                document.getElementById('stage').addEventListener('click',async()=>{
                  if(movie.paused){
                    try{await movie.play();report('playing-request-resolved');}
                    catch(e){report('play-rejected',{message:e.message});const mediaError=movie.error;
                      showError('Playback failed: '+e.message+
                      '\nMedia error code: '+(mediaError?mediaError.code:'none')+
                      '\ncanPlayType(video/mp4): '+movie.canPlayType('video/mp4')+
                      '\ncanPlayType(H.264): '+movie.canPlayType('video/mp4; codecs="avc1.42E01E"')+
                      '\nreadyState: '+movie.readyState+
                      '\nnetworkState: '+movie.networkState+
                      '\nsource: '+movie.currentSrc);}
                  }else{movie.pause();}
                });
                for(const eventName of ['loadstart','loadedmetadata','canplay','playing','pause','waiting','stalled','ended'])
                  movie.addEventListener(eventName,()=>report(eventName));
                movie.addEventListener('pause',()=>hint.style.display='block');
                movie.addEventListener('playing',()=>{hint.style.display='none';errorBox.style.display='none';});
                movie.addEventListener('ended',()=>hint.style.display='block');
                movie.addEventListener('error',()=>{
                  report('media-error');
                  const e=movie.error;
                  showError('Video decode/load error'+(e?' (code '+e.code+
                    (e.message?': '+e.message:'')+')':'')+
                    '\ncanPlayType(video/mp4): '+movie.canPlayType('video/mp4')+
                    '\nreadyState: '+movie.readyState+
                    '\nnetworkState: '+movie.networkState+
                    '\nsource: '+movie.currentSrc);
                });
                window.gmmStopVideo=()=>{
                  movie.pause();
                  movie.removeAttribute('src');
                  movie.load();
                  hint.style.display='block';
                  errorBox.style.display='none';
                };
              </script>
            </body>
            </html>
        """;

    public event Action<string>? DiagnosticMessage;
    private readonly WebView2 _webView = new() { Dock = DockStyle.Fill };
    // Serialize every command sent to the HTML media element. Stop requests are
    // sometimes initiated while the preview cards are being rebuilt; without this
    // gate a delayed stop can run after the next video's load/play command.
    private readonly SemaphoreSlim _mediaCommandGate = new(1, 1);
    private bool _initialized;
    private bool _stopped;
    private string? _mappedFolder;

    public bool IsInitialized => _initialized && !_stopped && !IsDisposed;

    public WebView2VideoPlayer()
    {
        BackColor = Color.Black;
        Controls.Add(_webView);
    }

    public async Task InitializeAsync()
    {
        if (IsInitialized) return;
        if (_stopped || IsDisposed)
            throw new ObjectDisposedException(nameof(WebView2VideoPlayer));

        await _webView.EnsureCoreWebView2Async();
        var core = _webView.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.WebMessageReceived += (_, args) =>
        {
            try
            {
                var message = args.TryGetWebMessageAsString();
                using var document = JsonDocument.Parse(message);
                var root = document.RootElement;
                var eventName = root.TryGetProperty("event", out var eventValue)
                    ? eventValue.GetString() : "unknown";
                DiagnosticMessage?.Invoke($"WebView2 media event: {eventName}; {message}");
            }
            catch (Exception ex)
            {
                DiagnosticMessage?.Invoke("WebView2 media diagnostic could not be parsed: " + ex.Message);
            }
        };
        core.WebResourceResponseReceived += (_, args) =>
        {
            if (Uri.TryCreate(args.Request.Uri, UriKind.Absolute, out var requestUri) &&
                requestUri.Host.Equals(VirtualHost, StringComparison.OrdinalIgnoreCase))
            {
                DiagnosticMessage?.Invoke(
                    $"Video resource response: HTTP {args.Response.StatusCode}; " +
                    $"Content-Type: {args.Response.Headers.GetHeader("Content-Type")}; URL: {args.Request.Uri}");
            }
        };



        await LoadPlayerDocumentAsync(core);
        _initialized = true;
    }

    private async Task LoadPlayerDocumentAsync(CoreWebView2 core)
    {
        var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            core.NavigationCompleted -= OnNavigationCompleted;
            if (args.IsSuccess) completed.TrySetResult(true);
            else completed.TrySetException(new InvalidOperationException(
                "WebView2 could not load the shared video player page: " + args.WebErrorStatus));
        }

        core.NavigationCompleted += OnNavigationCompleted;
        _webView.NavigateToString(PlayerHtml);
        var finished = await Task.WhenAny(completed.Task, Task.Delay(TimeSpan.FromSeconds(15)));
        if (finished != completed.Task)
        {
            core.NavigationCompleted -= OnNavigationCompleted;
            throw new TimeoutException("WebView2 timed out while reloading the shared video player page.");
        }

        await completed.Task;
    }

    public async Task LoadVideoAsync(string filePath)
    {
        if (!IsInitialized)
            throw new InvalidOperationException("The shared WebView2 player is not initialized.");

        var fullPath = Path.GetFullPath(filePath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("Video file was not found.", fullPath);

        await _mediaCommandGate.WaitAsync();
        try
        {
            if (!IsInitialized)
                throw new InvalidOperationException("The shared WebView2 player is not initialized.");

            var folder = Path.GetDirectoryName(fullPath)
                ?? throw new InvalidOperationException("The video folder could not be determined.");
            var core = _webView.CoreWebView2;
            var mappingChanged = !string.Equals(_mappedFolder, folder, StringComparison.OrdinalIgnoreCase);
            if (mappingChanged)
            {
                if (_mappedFolder is not null)
                    core.ClearVirtualHostNameToFolderMapping(VirtualHost);
                core.SetVirtualHostNameToFolderMapping(
                    VirtualHost, folder, CoreWebView2HostResourceAccessKind.Allow);
                _mappedFolder = folder;

                // Recreate the document's resource loader after changing the virtual-host
                // mapping. The existing NavigateToString document may retain its old loader.
                await LoadPlayerDocumentAsync(core);
                DiagnosticMessage?.Invoke($"Video virtual host mapped: https://{VirtualHost}/ -> {folder}");
            }

            var mediaUri = WebView2VideoScript.CreateMediaUri(Path.GetFileName(fullPath));
            DiagnosticMessage?.Invoke(
                $"Loading video: {fullPath}; Size: {new FileInfo(fullPath).Length} bytes; URL: {mediaUri}");
            await _webView.ExecuteScriptAsync(WebView2VideoScript.CreateLoadScript(mediaUri));
        }
        finally
        {
            _mediaCommandGate.Release();
        }
    }

    public async Task TogglePlaybackAsync()
    {
        if (!IsInitialized) return;
        await _mediaCommandGate.WaitAsync();
        try
        {
            if (!IsInitialized) return;
            await _webView.ExecuteScriptAsync(
                "(()=>{const v=document.getElementById('movie');if(v.paused)v.play();else v.pause();})()");
        }
        finally
        {
            _mediaCommandGate.Release();
        }
    }

    public async Task StopPlaybackAsync()
    {
        if (!IsInitialized) return;
        await _mediaCommandGate.WaitAsync();
        try
        {
            if (!IsInitialized) return;
            await _webView.ExecuteScriptAsync("window.gmmStopVideo&&window.gmmStopVideo()");
        }
        finally
        {
            _mediaCommandGate.Release();
        }
    }

    public void StopAndDispose()
    {
        if (_stopped) return;
        _stopped = true;
        try
        {
            if (_webView.CoreWebView2 is { } core)
                core.Navigate("about:blank");
        }
        catch { }
        _mappedFolder = null;
        Dispose();
    }
}
