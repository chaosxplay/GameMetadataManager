using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GameMetadataManager.Services;

/// <summary>
/// HTML5 video host using the installed Microsoft Edge WebView2 Evergreen Runtime.
/// Local media is exposed through a virtual HTTPS origin so Chromium receives a
/// normal, correctly typed media request instead of loading file:// from about:blank.
/// </summary>
internal sealed class WebView2VideoPlayer : UserControl
{
    private const string VirtualHost = "gmm-media.local";
    private readonly WebView2 _webView = new() { Dock = DockStyle.Fill };
    private bool _initialized;
    private bool _stopped;
    private string? _mappedFolder;

    public bool IsStopped => _stopped || IsDisposed;

    public WebView2VideoPlayer()
    {
        BackColor = Color.Black;
        Controls.Add(_webView);
    }

    public async Task InitializeAsync(string filePath)
    {
        var fullPath = Path.GetFullPath(filePath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("Video file was not found.", fullPath);

        await _webView.EnsureCoreWebView2Async();
        var core = _webView.CoreWebView2;
        core.WebMessageReceived += (_, args) =>
        {
            if (args.TryGetWebMessageAsString() == "request-play")
                PlaybackToggleRequested?.Invoke(this, EventArgs.Empty);
        };
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.AreDevToolsEnabled = false;

        _mappedFolder = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException("The video folder could not be determined.");
        core.SetVirtualHostNameToFolderMapping(
            VirtualHost, _mappedFolder, CoreWebView2HostResourceAccessKind.Allow);

        var mediaUri = $"https://{VirtualHost}/{Uri.EscapeDataString(Path.GetFileName(fullPath))}";
        var html = $$"""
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
                <video id="movie" playsinline preload="auto" src="{{mediaUri}}"></video>
                <div id="hint">▶</div><div id="error"></div>
              </div>
              <script>
                const movie=document.getElementById('movie');
                const hint=document.getElementById('hint');
                const errorBox=document.getElementById('error');
                const showError=message=>{errorBox.textContent=message;errorBox.style.display='block';};
                document.getElementById('stage').addEventListener('click',async()=>{
                  if(movie.paused){
                    window.chrome.webview.postMessage('request-play');
                    try{await movie.play();}
                    catch(e){showError('Playback failed: '+e.message+
                      '\\ncanPlayType(video/mp4): '+movie.canPlayType('video/mp4')+
                      '\\nreadyState: '+movie.readyState+
                      '\\nnetworkState: '+movie.networkState);}
                  }else{movie.pause();}
                });
                movie.addEventListener('pause',()=>hint.style.display='block');
                movie.addEventListener('playing',()=>{hint.style.display='none';errorBox.style.display='none';});
                movie.addEventListener('ended',()=>hint.style.display='block');
                movie.addEventListener('error',()=>{
                  const e=movie.error;
                  showError('Video decode/load error'+(e?' (code '+e.code+
                    (e.message?': '+e.message:'')+')':'')+
                    '\ncanPlayType(video/mp4): '+movie.canPlayType('video/mp4')+
                    '\nreadyState: '+movie.readyState+
                    '\nnetworkState: '+movie.networkState+
                    '\nsource: '+movie.currentSrc);
                });
              </script>
            </body>
            </html>
            """;

        var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            core.NavigationCompleted -= OnNavigationCompleted;
            if (args.IsSuccess) completed.TrySetResult(true);
            else completed.TrySetException(new InvalidOperationException(
                "WebView2 could not load the local video preview page: " + args.WebErrorStatus));
        }

        core.NavigationCompleted += OnNavigationCompleted;
        _webView.NavigateToString(html);
        var finished = await Task.WhenAny(completed.Task, Task.Delay(TimeSpan.FromSeconds(15)));
        if (finished != completed.Task)
        {
            core.NavigationCompleted -= OnNavigationCompleted;
            throw new TimeoutException("WebView2 initialization timed out while loading the video preview.");
        }

        await completed.Task;
        _initialized = true;
    }

    public event EventHandler? PlaybackToggleRequested;

    public async Task TogglePlaybackAsync()
    {
        if (_stopped || !_initialized) return;
        await _webView.ExecuteScriptAsync(
            "(()=>{const v=document.getElementById('movie');if(v.paused)v.play();else v.pause();})()");
    }

    public async Task PausePlaybackAsync()
    {
        if (_stopped || !_initialized) return;
        await _webView.ExecuteScriptAsync(
            "(()=>{const v=document.getElementById('movie');if(!v.paused)v.pause();})()");
    }

    public void StopAndDispose()
    {
        if (_stopped) return;
        _stopped = true;
        try
        {
            if (_webView.CoreWebView2 is { } core)
            {
                core.Navigate("about:blank");
                core.SetVirtualHostNameToFolderMapping(
                    VirtualHost, AppContext.BaseDirectory, CoreWebView2HostResourceAccessKind.Deny);
            }
        }
        catch { }
        _mappedFolder = null;
        Dispose();
    }
}
