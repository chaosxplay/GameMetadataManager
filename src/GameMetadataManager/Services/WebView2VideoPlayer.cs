using System.Net;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GameMetadataManager.Services;

/// <summary>
/// Lightweight HTML5 video host backed by the system WebView2 Evergreen Runtime.
/// No browser runtime or media codec binaries are bundled with GMM.
/// </summary>
internal sealed class WebView2VideoPlayer : UserControl
{
    private readonly WebView2 _webView = new() { Dock = DockStyle.Fill };
    private bool _initialized;
    private bool _stopped;

    public WebView2VideoPlayer()
    {
        BackColor = Color.Black;
        Controls.Add(_webView);
    }

    public async Task InitializeAsync(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException("Video file was not found.", filePath);

        await _webView.EnsureCoreWebView2Async();
        _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
        _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
        _webView.CoreWebView2.Settings.IsZoomControlEnabled = false;
        _webView.CoreWebView2.Settings.AreDevToolsEnabled = false;

        var mediaUri = WebUtility.HtmlEncode(new Uri(Path.GetFullPath(filePath)).AbsoluteUri);
        var html = $$"""
            <!doctype html>
            <html>
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <style>
                html,body{width:100%;height:100%;margin:0;background:#000;overflow:hidden}
                #stage{width:100%;height:100%;display:flex;align-items:center;justify-content:center;position:relative}
                video{width:100%;height:100%;object-fit:contain;background:#000}
                #hint{position:absolute;color:#fff;font:36px "Segoe UI Symbol",sans-serif;
                  text-shadow:0 1px 5px #000;pointer-events:none}
                #error{display:none;position:absolute;left:8px;right:8px;bottom:8px;
                  color:#fff;background:#900c;padding:8px;font:12px sans-serif;overflow-wrap:anywhere}
              </style>
            </head>
            <body>
              <div id="stage">
                <video id="movie" playsinline preload="metadata" src="{{mediaUri}}"></video>
                <div id="hint">▶</div><div id="error"></div>
              </div>
              <script>
                const movie=document.getElementById('movie');
                const hint=document.getElementById('hint');
                const errorBox=document.getElementById('error');
                document.getElementById('stage').addEventListener('click',async()=>{
                  try{
                    if(movie.paused){await movie.play();hint.style.display='none';}
                    else{movie.pause();hint.style.display='block';}
                  }catch(e){errorBox.textContent='Playback failed: '+e.message;errorBox.style.display='block';}
                });
                movie.addEventListener('pause',()=>hint.style.display='block');
                movie.addEventListener('playing',()=>{hint.style.display='none';errorBox.style.display='none';});
                movie.addEventListener('ended',()=>hint.style.display='block');
                movie.addEventListener('error',()=>{
                  const e=movie.error;
                  errorBox.textContent='Video decode/load error'+(e?' (code '+e.code+')':'')+'.';
                  errorBox.style.display='block';
                });
              </script>
            </body>
            </html>
            """;

        var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            _webView.CoreWebView2.NavigationCompleted -= OnNavigationCompleted;
            if (args.IsSuccess) completed.TrySetResult(true);
            else completed.TrySetException(new InvalidOperationException(
                "WebView2 could not load the local video preview page: " + args.WebErrorStatus));
        }

        _webView.CoreWebView2.NavigationCompleted += OnNavigationCompleted;
        _webView.NavigateToString(html);
        var finished = await Task.WhenAny(completed.Task, Task.Delay(TimeSpan.FromSeconds(15)));
        if (finished != completed.Task)
        {
            _webView.CoreWebView2.NavigationCompleted -= OnNavigationCompleted;
            throw new TimeoutException("WebView2 initialization timed out while loading the video preview.");
        }
        await completed.Task;
        _initialized = true;
    }

    public async Task TogglePlaybackAsync()
    {
        if (_stopped || !_initialized) return;
        await _webView.ExecuteScriptAsync(
            "(()=>{const v=document.getElementById('movie');if(v.paused)v.play();else v.pause();})()");
    }

    public void StopAndDispose()
    {
        if (_stopped) return;
        _stopped = true;
        try
        {
            if (_initialized && _webView.CoreWebView2 is not null)
                _ = _webView.ExecuteScriptAsync(
                    "(()=>{const v=document.getElementById('movie');v.pause();v.removeAttribute('src');v.load();})()");
        }
        catch { }
        Dispose();
    }
}
