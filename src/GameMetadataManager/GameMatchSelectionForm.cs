using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed class GameMatchSelectionForm : Form
{
    private readonly ListView _results = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        GridLines = true,
        MultiSelect = false
    };
    private readonly PictureBox _preview = new()
    {
        Dock = DockStyle.Fill,
        SizeMode = PictureBoxSizeMode.Zoom,
        BackColor = Color.FromArgb(32, 32, 32)
    };
    private readonly Label _previewHint = new()
    {
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        ForeColor = Color.Gainsboro,
        BackColor = Color.FromArgb(32, 32, 32),
        Text = UiText.Get("Dialog_MatchSelection_NoScreenshot")
    };
    private readonly Button _acceptButton = new()
    {
        Text = UiText.Get("Dialog_MatchSelection_Accept"),
        DialogResult = DialogResult.None,
        AutoSize = true,
        Enabled = false
    };
    private readonly HttpClient _previewClient;
    private readonly bool _ownsPreviewClient;
    private CancellationTokenSource? _previewCancellation;

    public bool RefineSearchRequested { get; private set; }

    public ScreenScraperGame? SelectedGame =>
        _results.SelectedItems.Count > 0
            ? _results.SelectedItems[0].Tag as ScreenScraperGame
            : null;

    public GameMatchSelectionForm(
        IReadOnlyList<ScreenScraperGame> games, string searchTerm,
        string provider = "ScreenScraper", HttpClient? previewHttpClient = null)
    {
        _ownsPreviewClient = previewHttpClient is null;
        _previewClient = previewHttpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(20) };

        Text = UiText.Format("Dialog_MatchSelection_Title", provider);
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(900, 460);
        Size = new Size(1120, 620);
        Font = new Font("Microsoft YaHei UI", 9F);
        _results.Columns.Add(UiText.Get("Dialog_MatchSelection_Column_GameName"), 300);
        _results.Columns.Add(UiText.Get("Dialog_MatchSelection_Column_Country"), 150);
        _results.Columns.Add(UiText.Get("Dialog_MatchSelection_Column_Language"), 130);
        _results.Columns.Add(UiText.Get("Dialog_MatchSelection_Column_ReleaseDate"), 120);
        _results.Columns.Add(UiText.Get("Dialog_MatchSelection_Column_Screenshot"), 90);
        foreach (var game in games)
        {
            var item = new ListViewItem(game.Name) { Tag = game };
            item.SubItems.Add(game.CountryVersion);
            item.SubItems.Add(game.LanguageVersion);
            item.SubItems.Add(game.ReleaseDate);
            var hasScreenshot = game.MediaAssets.Any(asset =>
                (asset.Type.Equals("ss", StringComparison.OrdinalIgnoreCase) ||
                 asset.Type.Equals("screenshot", StringComparison.OrdinalIgnoreCase)) &&
                (File.Exists(asset.Url) ||
                 (Uri.TryCreate(asset.Url, UriKind.Absolute, out var uri) &&
                  uri is not null && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))));
            item.SubItems.Add(UiText.Get(hasScreenshot
                ? "Dialog_MatchSelection_ScreenshotAvailable"
                : "Dialog_MatchSelection_ScreenshotUnavailable"));
            _results.Items.Add(item);
        }
        _results.SelectedIndexChanged += async (_, _) =>
        {
            // The accept button starts disabled and must follow the current
            // ListView selection; double-click remains a convenience only.
            _acceptButton.Enabled = SelectedGame is not null;
            await LoadSelectedPreviewAsync();
        };
        _results.DoubleClick += (_, _) => AcceptSelection();

        var heading = new Label
        {
            Dock = DockStyle.Top, Height = 42, Padding = new Padding(10, 12, 8, 4),
            Text = UiText.Format("Dialog_MatchSelection_Heading", searchTerm, games.Count), AutoEllipsis = true
        };
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Size = new Size(1100, 520),
            Orientation = Orientation.Vertical,
            SplitterWidth = 6,
            Panel1MinSize = 520,
            Panel2MinSize = 250,
            SplitterDistance = 680
        };
        split.Panel1.Controls.Add(_results);
        var previewPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(32, 32, 32) };
        previewPanel.Controls.Add(_preview);
        previewPanel.Controls.Add(_previewHint);
        _previewHint.BringToFront();
        split.Panel2.Controls.Add(previewPanel);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8), WrapContents = false
        };
        _acceptButton.Click += (_, _) => AcceptSelection();
        var cancelButton = new Button { Text = UiText.Get("Dialog_MatchSelection_Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        var refineButton = new Button
        {
            Text = UiText.Get("Button_RefineSearch"),
            DialogResult = DialogResult.None,
            AutoSize = true
        };
        refineButton.Click += (_, _) =>
        {
            RefineSearchRequested = true;
            DialogResult = DialogResult.Retry;
            Close();
        };
        buttons.Controls.Add(cancelButton);
        buttons.Controls.Add(refineButton);
        buttons.Controls.Add(_acceptButton);
        Controls.Add(split);
        Controls.Add(buttons);
        Controls.Add(heading);
        AcceptButton = _acceptButton;
        CancelButton = cancelButton;
        FormClosed += (_, _) =>
        {
            _previewCancellation?.Cancel();
            _previewCancellation?.Dispose();
            _preview.Image?.Dispose();
            _preview.Image = null;
            if (_ownsPreviewClient) _previewClient.Dispose();
        };
    }

    private async Task LoadSelectedPreviewAsync()
    {
        var selected = SelectedGame;
        var screenshot = selected?.MediaAssets.FirstOrDefault(asset =>
            (asset.Type.Equals("ss", StringComparison.OrdinalIgnoreCase) ||
             asset.Type.Equals("screenshot", StringComparison.OrdinalIgnoreCase)) &&
            (File.Exists(asset.Url) ||
             (Uri.TryCreate(asset.Url, UriKind.Absolute, out var uri) &&
              uri is not null && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))));

        _previewCancellation?.Cancel();
        _previewCancellation?.Dispose();
        _previewCancellation = null;
        var previousImage = _preview.Image;
        _preview.Image = null;
        previousImage?.Dispose();
        _previewHint.Text = screenshot is null
            ? UiText.Get("Dialog_MatchSelection_NoScreenshot")
            : UiText.Get("Dialog_MatchSelection_LoadingScreenshot");
        _previewHint.Visible = !IsDisposed;
        if (screenshot is null || IsDisposed) return;

        var cancellation = new CancellationTokenSource();
        _previewCancellation = cancellation;
        try
        {
            Bitmap image;
            if (File.Exists(screenshot.Url))
            {
                using var source = Image.FromFile(screenshot.Url);
                image = new Bitmap(source);
            }
            else
            {
                var bytes = await _previewClient.GetByteArrayAsync(screenshot.Url, cancellation.Token);
                using var stream = new MemoryStream(bytes);
                using var source = Image.FromStream(stream);
                image = new Bitmap(source);
            }
            if (cancellation.IsCancellationRequested || IsDisposed)
            {
                image.Dispose();
                return;
            }
            previousImage = _preview.Image;
            _preview.Image = image;
            _previewHint.Visible = false;
            previousImage?.Dispose();
        }
        catch (OperationCanceledException) { }
        catch (HttpRequestException) { ShowPreviewUnavailable(cancellation); }
        catch (IOException) { ShowPreviewUnavailable(cancellation); }
        catch (InvalidOperationException) { ShowPreviewUnavailable(cancellation); }
        catch (ArgumentException) { ShowPreviewUnavailable(cancellation); }
        catch (OutOfMemoryException) { ShowPreviewUnavailable(cancellation); }
    }

    private void ShowPreviewUnavailable(CancellationTokenSource cancellation)
    {
        if (cancellation.IsCancellationRequested || IsDisposed) return;
        _previewHint.Text = UiText.Get("Dialog_MatchSelection_NoScreenshot");
        _previewHint.Visible = true;
    }

    private void AcceptSelection()
    {
        if (SelectedGame is null) return;
        DialogResult = DialogResult.OK;
        Close();
    }
}
