using System.Diagnostics;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private static readonly Image GameBasicInfoIcon = LoadEmbeddedIcon("GameMetadataManager.Resources.game-basic-info.png");
    private static readonly Image GameManualIcon = LoadEmbeddedIcon("GameMetadataManager.Resources.game-manual.png");
    private void RefreshScrapeResultPreview(GameMetadata game)
    {
        _scrapeResultsPanel.SuspendLayout();
        try
        {
            StopActiveVideoPlayback();
            _scrapeResultsPanel.Controls.Clear();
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
                AddScrapePreviewHeader(provider);
                if (metadataEntries.TryGetValue(provider, out var gameInfo))
                    AddScrapeTextCard(UiText.Get("ScrapePreview_BasicInfo"), gameInfo);

                foreach (var item in entries.Where(item =>
                    item.Provider.Equals(provider, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(item => item.Key.Equals("manual", StringComparison.OrdinalIgnoreCase) || item.Key.Equals("game_manual", StringComparison.OrdinalIgnoreCase) ? 0 :
                        item.Key.Equals("video", StringComparison.OrdinalIgnoreCase) || item.Key.Equals("mixvideo", StringComparison.OrdinalIgnoreCase) ? 2 : 1)
                    .ThenBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
                    AddScrapeMediaCard(item.Key, item.Path);
            }

            if (entries.Count == 0 && metadataEntries.Count == 0)
                _scrapeResultsPanel.Controls.Add(new Label { AutoSize = true, Text = UiText.Get("ScrapePreview_EmptyState"), ForeColor = Color.Gray });
        }
        finally { _scrapeResultsPanel.ResumeLayout(true); }
    }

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
        if (_scrapeResultsPanel.IsDisposed || _scrapeResultsPanel.ClientSize.Width <= 0) return;

        // This preview is a wrapping card grid: it scrolls vertically only.
        // Disable horizontal scrolling so a stale FlowLayoutPanel extent cannot
        // leave a redundant horizontal scrollbar after the window is restored.
        _scrapeResultsPanel.HorizontalScroll.Enabled = false;
        _scrapeResultsPanel.AutoScrollMinSize = Size.Empty;
        _scrapeResultsPanel.AutoScrollPosition = Point.Empty;

        var headerWidth = Math.Max(1,
            _scrapeResultsPanel.ClientSize.Width - _scrapeResultsPanel.Padding.Horizontal - 35);
        foreach (Control control in _scrapeResultsPanel.Controls)
        {
            if (control is Label { Tag: "ScrapePreviewHeader" } header)
                header.Width = headerWidth;
        }

        // Force FlowLayoutPanel to recalculate wrapping for the existing cards.
        _scrapeResultsPanel.PerformLayout();
        _scrapeResultsPanel.Invalidate();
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

    private void AddScrapeTextCard(string title, string content)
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
        card.Controls.Add(iconArea); card.Controls.Add(caption); _scrapeResultsPanel.Controls.Add(card);
    }

    private void AddScrapeMediaCard(string key, string path)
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
            Dock = DockStyle.Bottom, Height = 28, Text = GetMediaDisplayName(key),
            TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true,
            BackColor = tileBackColor
        };
        if (image)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var source = Image.FromStream(stream);
                var imagePreview = new PictureBox
                {
                    Dock = DockStyle.Fill,
                    Image = new Bitmap(source),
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
            }
            catch { preview.Controls.Add(new Label { Text = UiText.Get("Legacy_0440"), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter }); }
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
        card.Controls.Add(preview); card.Controls.Add(caption); _scrapeResultsPanel.Controls.Add(card);
    }

    private static string GetMediaDisplayName(string key) => UiText.Normalize(key.ToLowerInvariant() switch
    {
        "image" or "cover" => UiText.Get("Legacy_0172"), "screenshot" => UiText.Get("Legacy_0622"),
        "titlescreen" or "title" => UiText.Get("Legacy_0623"), "wheel" or "logo" => UiText.Get("Legacy_0730"),
        "fanart" or "background" => UiText.Get("Legacy_0447"), "video" or "mixvideo" => UiText.Get("Legacy_0448"),
        "manual" or "game_manual" => UiText.Get("Legacy_0174"),
        "bezel-4-3" => "Bezel（4:3）", "bezel-16-9" => "Bezel（16:9）", "bezel" => UiText.Get("Legacy_0732"),
        "marquee" or "banner" => UiText.Get("Legacy_0449"), _ => key
    });

    private void ShowScrapeText(string title, string content)
    {
        using var viewer = new Form { Text = UiText.Normalize(title), StartPosition = FormStartPosition.CenterParent, Size = new Size(760, 620), MinimumSize = new Size(480, 360), Font = Font };
        viewer.Controls.Add(new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = true, Text = UiText.Normalize(content), BackColor = Color.White });
        viewer.ShowDialog(this);
    }
}
