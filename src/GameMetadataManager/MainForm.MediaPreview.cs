using System.Diagnostics;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private readonly ScrapePreviewImageLoader _scrapePreviewImageLoader = new();
    private readonly MainMediaDeleteService _mainMediaDeleteService = new();
    private CancellationTokenSource? _scrapePreviewLoadCts;
    private int _scrapePreviewLoadVersion;

    private static readonly Image GameBasicInfoIcon = LoadEmbeddedIcon("GameMetadataManager.Resources.game-basic-info.png");
    private static readonly Image GameManualIcon = LoadEmbeddedIcon("GameMetadataManager.Resources.game-manual.png");
    private void RefreshScrapeResultPreview(GameMetadata game)
    {
        CancelScrapePreviewImageLoads();
        var loadVersion = _scrapePreviewLoadVersion;
        var loadCts = new CancellationTokenSource();
        _scrapePreviewLoadCts = loadCts;

        _scrapeResultsPanel.SuspendLayout();
        try
        {
            StopActiveVideoPlayback();
            DisposeScrapePreviewControls();
            var order = new[] { "ScreenScraper", "TheGamesDB", "LaunchBox", "ArcadeDB", "GitHubRaw", "SteamGridDB", "IGDB", "MobyGames", "Steam", "GOG", "GameTDB", "HFSDB" };
            var entries = _mediaDiscoveryService.DiscoverGameMediaFiles(game)
                .OrderBy(x => { var i = Array.FindIndex(order, p => p.Equals(x.Provider, StringComparison.OrdinalIgnoreCase)); return i < 0 ? int.MaxValue : i; })
                .ThenBy(x => x.Key.Equals("manual", StringComparison.OrdinalIgnoreCase) || x.Key.Equals("game_manual", StringComparison.OrdinalIgnoreCase) ? 0 :
                    x.Key.Equals("video", StringComparison.OrdinalIgnoreCase) || x.Key.Equals("mixvideo", StringComparison.OrdinalIgnoreCase) ? 2 : 1)
                .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase).ToList();

            var metadataEntries = _gameInfoDiscoveryService.Discover(game, _romRootFolder);
            var providerNames = entries.Select(item => item.Provider)
                .Concat(metadataEntries.Keys)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(provider =>
                {
                    var index = Array.FindIndex(order, name => name.Equals(provider, StringComparison.OrdinalIgnoreCase));
                    return index < 0 ? int.MaxValue : index;
                })
                .ThenBy(provider => provider, StringComparer.OrdinalIgnoreCase);

            foreach (var provider in providerNames)
            {
                AddScrapePreviewHeader(provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase)
                    ? UiText.Get("MediaPreview_MainMediaScreenScraper")
                    : provider);
                if (metadataEntries.TryGetValue(provider, out var gameInfo))
                    AddScrapeTextCard(UiText.Get("ScrapePreview_BasicInfo"), gameInfo, provider, game);

                foreach (var item in entries.Where(item =>
                    item.Provider.Equals(provider, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(item => item.Key.Equals("manual", StringComparison.OrdinalIgnoreCase) || item.Key.Equals("game_manual", StringComparison.OrdinalIgnoreCase) ? 0 :
                        item.Key.Equals("video", StringComparison.OrdinalIgnoreCase) || item.Key.Equals("mixvideo", StringComparison.OrdinalIgnoreCase) ? 2 : 1)
                    .ThenBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
                    AddScrapeMediaCard(item.Key, item.Path, provider, game);
            }

            if (entries.Count == 0 && metadataEntries.Count == 0)
                _scrapeResultsPanel.Controls.Add(new Label { AutoSize = true, Text = UiText.Get("ScrapePreview_EmptyState"), ForeColor = Color.Gray });
        }
        // Keep layout suspended until every card exists. Arrange the complete
        // set synchronously before returning to the message loop so WinForms
        // cannot paint the newly-created controls at their default (0, 0) positions.
        finally { _scrapeResultsPanel.ResumeLayout(false); }

        RelayoutScrapeResultPreview();
    }

    // Window resize can complete its child-control layout after SizeChanged.
    // Queue a follow-up pass for resize only; game selection uses synchronous layout.
    private void QueueScrapePreviewRelayout()
    {
        if (IsDisposed || !IsHandleCreated) return;

        try
        {
            BeginInvoke((Action)(() =>
            {
                if (IsDisposed || _scrapeResultsPanel.IsDisposed) return;
                RelayoutScrapeResultPreview();
            }));
        }
        catch (InvalidOperationException)
        {
            // The form handle may be closing while a resize notification is queued.
        }
    }

    private void RelayoutScrapeResultPreview()
    {
        ScrapePreviewLayout.Apply(_scrapeResultsPanel);
    }

    private void CancelScrapePreviewImageLoads()
    {
        _scrapePreviewLoadVersion++;
        var previous = _scrapePreviewLoadCts;
        _scrapePreviewLoadCts = null;
        previous?.Cancel();
        previous?.Dispose();
    }

    private void DisposeScrapePreviewControls()
    {
        foreach (Control control in _scrapeResultsPanel.Controls)
            DisposeScrapePreviewImages(control);
        foreach (Control control in _scrapeResultsPanel.Controls.Cast<Control>().ToArray())
            control.Dispose();
        _scrapeResultsPanel.Controls.Clear();
    }

    private static void DisposeScrapePreviewImages(Control control)
    {
        if (control is PictureBox picture && picture.Image is { } image &&
            !ReferenceEquals(image, GameBasicInfoIcon) && !ReferenceEquals(image, GameManualIcon))
        {
            picture.Image = null;
            image.Dispose();
        }

        foreach (Control child in control.Controls)
            DisposeScrapePreviewImages(child);
    }

    private async Task LoadScrapePreviewImageAsync(
        string path, PictureBox pictureBox, int loadVersion, CancellationToken cancellationToken)
    {
        Image? image = null;
        try
        {
            image = await _scrapePreviewImageLoader.LoadAsync(path, cancellationToken);
            if (cancellationToken.IsCancellationRequested || IsDisposed || pictureBox.IsDisposed ||
                loadVersion != _scrapePreviewLoadVersion)
            {
                image.Dispose();
                return;
            }

            pictureBox.Image = image;
        }
        catch (OperationCanceledException)
        {
            image?.Dispose();
        }
        catch
        {
            image?.Dispose();
            if (cancellationToken.IsCancellationRequested || IsDisposed || pictureBox.IsDisposed ||
                loadVersion != _scrapePreviewLoadVersion)
                return;

            var host = pictureBox.Parent;
            if (host is null || host.IsDisposed) return;
            host.Controls.Remove(pictureBox);
            pictureBox.Dispose();
            host.Controls.Add(new Label
            {
                Text = UiText.Get("Legacy_0440"), Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            });
        }
    }

    private void AddScrapePreviewHeader(string title) =>
        _scrapeResultsPanel.Controls.Add(new Label
        {
            Text = title, AutoSize = false,
            Width = Math.Max(1, _scrapeResultsPanel.ClientSize.Width - _scrapeResultsPanel.Padding.Horizontal - 35),
            Height = 28, Margin = new Padding(2, 8, 2, 4),
            Font = new Font(Font, FontStyle.Bold), Tag = "ScrapePreviewHeader"
        });

    private static Image LoadEmbeddedIcon(string resourceName)
    {
        using var stream = typeof(MainForm).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(UiText.Format("MainForm_Message_126", resourceName));
        using var source = Image.FromStream(stream);
        return new Bitmap(source);
    }

    private void AddScrapeTextCard(string title, string content, string provider, GameMetadata game)
    {
        var tileBackColor = Color.FromArgb(211, 218, 228);
        var card = new Panel
        {
            Width = 240, Height = 200, Margin = new Padding(6),
            BackColor = tileBackColor, Cursor = Cursors.Hand,
            Padding = new Padding(8)
        };
        var iconArea = new Panel { Dock = DockStyle.Fill, BackColor = tileBackColor, Cursor = Cursors.Hand };
        var gameIcon = new PictureBox
        {
            Image = GameBasicInfoIcon,
            SizeMode = PictureBoxSizeMode.CenterImage, Dock = DockStyle.Fill,
            BackColor = Color.Transparent, Cursor = Cursors.Hand
        };
        iconArea.Controls.Add(gameIcon);
        var caption = new Label
        {
            Text = UiText.Normalize(title), Dock = DockStyle.Bottom, Height = 28,
            TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand,
            BackColor = tileBackColor
        };
        void Open(object? sender, EventArgs e) => ShowScrapeText(title, content);
        card.Click += Open; iconArea.Click += Open; gameIcon.Click += Open;
        caption.Click += Open;
        card.Controls.Add(iconArea); card.Controls.Add(caption);
        AttachMainGameInfoContextMenu(card, game, provider);
        _scrapeResultsPanel.Controls.Add(card);
    }

    private void AttachMainGameInfoContextMenu(Control card, GameMetadata game, string provider)
    {
        if (provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase))
            return;

        var menu = new ContextMenuStrip();
        var update = new ToolStripMenuItem(UiText.Get("MediaPreview_UpdateToMainGameInfo"));
        update.Click += async (_, _) => await UpdateGameInfoToMainAsync(game, provider);
        menu.Items.Add(update);

        foreach (var control in EnumerateMediaCardControls(card))
            control.ContextMenuStrip = menu;
        card.Disposed += (_, _) => menu.Dispose();
    }

    private async Task UpdateGameInfoToMainAsync(GameMetadata game, string provider)
    {
        try
        {
            var platformFolder = GetGameDataFolderName(GetScrapePlatformId(game));
            var mainGamelistPath = AppPaths.GetGamelistPath(platformFolder, "ScreenScraper");
            var providerGamelistPath = AppPaths.GetGamelistPath(platformFolder, provider);
            var updated = await _xmlStore.UpdateGameInfoFromProviderAsync(
                mainGamelistPath, providerGamelistPath, game, _romRootFolder);
            await RefreshMainMetadataWarningsAsync(GetScrapePlatformId(game));

            var message = UiText.Get(updated
                ? "MediaPreview_UpdateToMainGameInfo_Success"
                : "MediaPreview_UpdateToMainGameInfo_AlreadyCurrent");
            Log(message + " " + mainGamelistPath);
            RefreshScrapeResultPreview(game);
            ShowMessage(this, message, UiText.Get("MediaPreview_UpdateToMainGameInfo_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Log(UiText.Get("MediaPreview_UpdateToMainGameInfo_Failed") + ": " + ex.Message);
            ShowMessage(this, ex.Message, UiText.Get("MediaPreview_UpdateToMainGameInfo_Failed"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void AddScrapeMediaCard(string key, string path, string provider, GameMetadata game)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var video = ext is ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm";
        var image = ext is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" or ".gif";
        var tileBackColor = Color.FromArgb(211, 218, 228);
        var card = new Panel
        {
            Width = 240, Height = 200, Margin = new Padding(6),
            BackColor = tileBackColor, Padding = new Padding(8)
        };
        var preview = new Panel { Dock = DockStyle.Fill, Padding = Padding.Empty, BackColor = tileBackColor };
        var caption = new Label
        {
            Dock = DockStyle.Bottom, Height = 28, Text = GetMediaDisplayName(key, provider),
            TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true,
            BackColor = tileBackColor
        };
        if (image)
        {
            var imagePreview = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                Cursor = Cursors.Hand
            };
            imagePreview.Click += (_, _) =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                    Log(UiText.Get("Legacy_0438") + path);
                }
                catch (Exception ex)
                {
                    ShowMessage(this, ex.Message, UiText.Get("Legacy_0439"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            preview.Controls.Add(imagePreview);
            if (_scrapePreviewLoadCts is { } loadCts)
                _ = LoadScrapePreviewImageAsync(path, imagePreview, _scrapePreviewLoadVersion, loadCts.Token);
        }
        else if (video)
        {
            var videoHost = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Color.Black,
                Cursor = Cursors.Hand, TabStop = false
            };
            var playOverlay = new Label
            {
                Dock = DockStyle.Fill, Text = "▶", TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI Symbol", 34F, FontStyle.Regular),
                ForeColor = Color.White, BackColor = Color.Black,
                Cursor = Cursors.Hand
            };
            playOverlay.Click += async (_, _) => await PlayVideoAsync(path, videoHost, playOverlay);
            videoHost.Click += async (_, _) => await PlayVideoAsync(path, videoHost, playOverlay);
            videoHost.Controls.Add(playOverlay);
            preview.Controls.Add(videoHost);
        }
        else if (ext == ".pdf")
        {
            var manualIcon = new PictureBox
            {
                Image = GameManualIcon,
                SizeMode = PictureBoxSizeMode.CenterImage,
                Dock = DockStyle.Fill,
                BackColor = tileBackColor,
                Cursor = Cursors.Hand
            };
            void OpenPdf(object? sender, EventArgs e)
            {
                try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
                catch (Exception ex) { ShowMessage(this, ex.Message, UiText.Get("Legacy_0444"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
            manualIcon.Click += OpenPdf;
            preview.Controls.Add(manualIcon);
        }
        else
        {
            var open = new Button { Text = UiText.Get("Legacy_0445"), Dock = DockStyle.Fill, Cursor = Cursors.Hand };
            open.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception ex) { ShowMessage(this, ex.Message, UiText.Get("Legacy_0446"), MessageBoxButtons.OK, MessageBoxIcon.Warning); } };
            preview.Controls.Add(open);
        }
        card.Controls.Add(preview); card.Controls.Add(caption);
        AttachMainMediaContextMenu(card, game, key, path, provider);
        _scrapeResultsPanel.Controls.Add(card);
    }

    private void AttachMainMediaContextMenu(Control card, GameMetadata game, string key, string path, string provider)
    {
        if (provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase))
        {
            var deleteMenu = new ContextMenuStrip();
            var delete = new ToolStripMenuItem(UiText.Get("MediaPreview_DeleteMainMedia"));
            delete.Click += (_, _) => DeleteMainMedia(game, key, path);
            deleteMenu.Items.Add(delete);

            foreach (var control in EnumerateMediaCardControls(card))
                control.ContextMenuStrip = deleteMenu;
            card.Disposed += (_, _) => deleteMenu.Dispose();
            return;
        }

        if (!SourceProviderCatalog.CanUpdateToMainMedia(provider, key))
            return;

        var menu = new ContextMenuStrip();
        var update = new ToolStripMenuItem(UiText.Get("MediaPreview_UpdateToMainMedia"));
        update.Click += async (_, _) => await UpdateMediaToMainAsync(game, key, path, provider);
        menu.Items.Add(update);

        foreach (var control in EnumerateMediaCardControls(card))
            control.ContextMenuStrip = menu;
        card.Disposed += (_, _) => menu.Dispose();
    }

    private void DeleteMainMedia(GameMetadata game, string key, string path)
    {
        var fileName = Path.GetFileName(path);
        var confirmation = ShowMessage(this,
            UiText.Format("MediaPreview_DeleteMainMedia_Confirm", fileName),
            UiText.Get("MediaPreview_DeleteMainMedia_Title"),
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (confirmation != DialogResult.Yes)
            return;

        try
        {
            var platformFolder = GetGameDataFolderName(GetScrapePlatformId(game));
            var relativeRomDirectory = GamelistWorkspaceService.GetGameRomRelativeDirectory(game, _romRootFolder);
            _mainMediaDeleteService.DeleteMediaFile(platformFolder, key, path, relativeRomDirectory);

            var deletedPath = Path.GetFullPath(path);
            foreach (var mediaKey in game.Media
                         .Where(item => PathEquals(item.Value, deletedPath))
                         .Select(item => item.Key)
                         .ToArray())
                game.Media.Remove(mediaKey);

            var message = UiText.Format("MediaPreview_DeleteMainMedia_Success", fileName);
            Log(message + " " + path);
            RefreshScrapeResultPreview(game);
            ShowMessage(this, message, UiText.Get("MediaPreview_DeleteMainMedia_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Log(UiText.Get("MediaPreview_DeleteMainMedia_Failed") + ": " + ex.Message);
            ShowMessage(this, ex.Message, UiText.Get("MediaPreview_DeleteMainMedia_Failed"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static bool PathEquals(string left, string right)
    {
        try
        {
            return Path.GetFullPath(left).Equals(
                Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return false;
        }
    }

    private static IEnumerable<Control> EnumerateMediaCardControls(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
        foreach (var descendant in EnumerateMediaCardControls(child))
            yield return descendant;
    }

    private async Task UpdateMediaToMainAsync(GameMetadata game, string key, string path, string provider)
    {
        try
        {
            var result = await _mainMediaUpdateService.UpdateToMainMediaAsync(
                GetGameDataFolderName(GetScrapePlatformId(game)),
                provider,
                key,
                path,
                GamelistWorkspaceService.GetGameRomRelativeDirectory(game, _romRootFolder));

            game.Media[result.MainMediaKey] = result.DestinationPath;
            var message = UiText.Format("MediaPreview_UpdateToMainMedia_Success", result.DestinationPath);
            Log(message);
            RefreshScrapeResultPreview(game);
            ShowMessage(this, message, UiText.Get("MediaPreview_UpdateToMainMedia_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Log(UiText.Get("MediaPreview_UpdateToMainMedia_Failed") + ": " + ex.Message);
            ShowMessage(this, ex.Message, UiText.Get("MediaPreview_UpdateToMainMedia_Failed"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static string GetMediaDisplayName(string key, string provider)
    {
        if (key.Equals("miximage", StringComparison.OrdinalIgnoreCase))
            return UiText.Get("Miximage_DisplayName");

        return SourceProviderCatalog.FindCategory(provider, key) is { } category
            ? UiText.Get(category.Label)
            : key;
    }

    private void ShowScrapeText(string title, string content)
    {
        using var viewer = new Form { Text = UiText.Normalize(title), StartPosition = FormStartPosition.CenterParent, Size = new Size(760, 620), MinimumSize = new Size(480, 360), Font = Font };
        viewer.Controls.Add(new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = true, Text = UiText.Normalize(content), BackColor = Color.White });
        viewer.ShowDialog(this);
    }
}
