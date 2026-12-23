using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private readonly Panel _videoPlayerParkingHost = new() { Size = new Size(1, 1), Location = new Point(-2, -2), Visible = true };
    private readonly WebView2VideoPlayer _videoPlayer = new() { Dock = DockStyle.Fill };
    private Task? _videoPlayerInitializationTask;
    private string? _activeVideoPath;
    private Panel? _activeVideoHost;
    private Label? _activeVideoOverlay;

    private async Task EnsureVideoPlayerInitializedAsync()
    {
        if (_videoPlayer.IsInitialized) return;
        _videoPlayerInitializationTask ??= _videoPlayer.InitializeAsync();
        try
        {
            await _videoPlayerInitializationTask;
            Log(UiText.Get("Legacy_0441"));
        }
        catch (Exception ex)
        {
            _videoPlayerInitializationTask = null;
            Log(UiText.Get("Legacy_0507") + ex.Message);
            ShowMessage(this,
                UiText.Get("Legacy_0513") + ex.Message,
                UiText.Get("Legacy_0443"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task PlayVideoAsync(string path, Panel videoHost, Label playOverlay)
    {
        await EnsureVideoPlayerInitializedAsync();
        if (!_videoPlayer.IsInitialized) return;

        var sameVideoInSameHost =
            string.Equals(_activeVideoPath, path, StringComparison.OrdinalIgnoreCase) &&
            ReferenceEquals(_activeVideoHost, videoHost);

        if (sameVideoInSameHost)
        {
            await _videoPlayer.TogglePlaybackAsync();
            return;
        }

        if (_activeVideoOverlay is not null && !_activeVideoOverlay.IsDisposed)
            _activeVideoOverlay.Visible = true;

        if (!ReferenceEquals(_videoPlayer.Parent, videoHost))
        {
            _videoPlayer.Parent?.Controls.Remove(_videoPlayer);
            videoHost.Controls.Add(_videoPlayer);
        }

        _videoPlayer.Dock = DockStyle.Fill;
        _videoPlayer.Visible = true;
        _videoPlayer.BringToFront();
        _activeVideoPath = path;
        _activeVideoHost = videoHost;
        _activeVideoOverlay = playOverlay;
        playOverlay.Visible = false;

        try
        {
            await _videoPlayer.LoadVideoAsync(path);
        }
        catch (Exception ex)
        {
            Log(UiText.Get("Legacy_0507") + ex.Message);
            _activeVideoPath = null;
            _activeVideoHost = null;
            _activeVideoOverlay = null;
            if (!playOverlay.IsDisposed) playOverlay.Visible = true;
            _videoPlayer.Parent?.Controls.Remove(_videoPlayer);
            if (!_videoPlayerParkingHost.IsDisposed)
                _videoPlayerParkingHost.Controls.Add(_videoPlayer);
            ShowMessage(this,
                UiText.Get("Legacy_0513") + ex.Message,
                UiText.Get("Legacy_0443"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void StopActiveVideoPlayback()
    {
        if (_activeVideoOverlay is not null && !_activeVideoOverlay.IsDisposed)
            _activeVideoOverlay.Visible = true;
        _activeVideoPath = null;
        _activeVideoHost = null;
        _activeVideoOverlay = null;

        if (!_videoPlayer.IsDisposed && !ReferenceEquals(_videoPlayer.Parent, _videoPlayerParkingHost))
        {
            _videoPlayer.Parent?.Controls.Remove(_videoPlayer);
            if (!_videoPlayerParkingHost.IsDisposed)
                _videoPlayerParkingHost.Controls.Add(_videoPlayer);
        }

        if (_videoPlayer.IsInitialized)
            _ = _videoPlayer.StopPlaybackAsync();
    }

    private void DisposeVideoPlayer()
    {
        _activeVideoPath = null;
        _activeVideoHost = null;
        _activeVideoOverlay = null;
        try { _videoPlayer.StopAndDispose(); }
        catch (Exception ex) { Log(UiText.Get("Legacy_0500") + ex.Message); }
    }
}
