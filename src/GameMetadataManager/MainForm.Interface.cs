using System.Globalization;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private static readonly Image AuthorLogo = LoadEmbeddedIcon("GameMetadataManager.Resources.ChaosXplay-logo.png");

    internal static void ConfigurePlatformListItemRendering(ComboBox comboBox)
    {
        comboBox.DrawMode = DrawMode.OwnerDrawFixed;
        comboBox.ItemHeight = Math.Max(comboBox.Font.Height + 4, 20);
        comboBox.DrawItem += (_, e) =>
        {
            if (e.Index >= comboBox.Items.Count) return;
            e.DrawBackground();
            var choice = e.Index >= 0
                ? comboBox.Items[e.Index] as PlatformListItem
                : comboBox.SelectedItem as PlatformListItem;
            if (choice is null) return;

            if (choice.IsHeader)
            {
                using var background = new SolidBrush(Color.FromArgb(235, 239, 244));
                e.Graphics.FillRectangle(background, e.Bounds);
                using var headerFont = new Font(comboBox.Font, FontStyle.Bold);
                TextRenderer.DrawText(e.Graphics, UiText.Normalize(choice.Name), headerFont,
                    e.Bounds, Color.FromArgb(71, 85, 105),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            else
            {
                TextRenderer.DrawText(e.Graphics, UiText.Normalize(choice.Name), e.Font ?? comboBox.Font,
                    e.Bounds, e.ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            e.DrawFocusRectangle();
        };
    }

    private void BuildInterface()
    {
        _platformBox.Items.AddRange(PlatformListCatalog.Create(
            UiText.Get, UiText.Get("Legacy_0533"),
            includeUnrecognizedPlatform: true).Cast<object>().ToArray());
        ConfigurePlatformListItemRendering(_platformBox);
        _platformBox.SelectedIndex = 0;
        _platformBox.SelectedIndexChanged += async (_, _) =>
        {
            if (_isRestoringPlatformSelection) return;
            if (TryGetArcadeRomFolderName(_currentFolder, out _))
            {
                var arcadeChoice = _platformBox.Items.Cast<PlatformListItem>()
                    .FirstOrDefault(choice => choice.Id.Equals("arcade", StringComparison.OrdinalIgnoreCase));
                if (arcadeChoice is not null && !ReferenceEquals(_platformBox.SelectedItem, arcadeChoice))
                {
                    _isRestoringPlatformSelection = true;
                    _platformBox.SelectedItem = arcadeChoice;
                    _isRestoringPlatformSelection = false;
                }

                // This path returns before the normal platform-change refresh.
                // Refresh explicitly so ArcadeDB is offered for arcade ROM folders.
                RefreshScrapeProviderChoices();
                UpdateMiximageButtonAvailability();
                return;
            }
            if (_platformBox.SelectedItem is PlatformListItem { IsHeader: true })
            {
                _isRestoringPlatformSelection = true;
                _platformBox.SelectedIndex = _lastPlatformSelectionIndex;
                _isRestoringPlatformSelection = false;
                return;
            }

            _lastPlatformSelectionIndex = _platformBox.SelectedIndex;
            if (_platformBox.SelectedItem is PlatformListItem { IsUnrecognized: true })
            {
                _directoryScrapePlatformId = "";
                if (_games.Count > 0 && !string.IsNullOrWhiteSpace(_romRootFolder))
                {
                    var targetPath = AppPaths.GetGamelistPath(
                        GetGameDataFolderName(), GetActiveMetadataProvider());
                    if (File.Exists(targetPath))
                    {
                        await _xmlStore.ImportAsync(
                            targetPath, _games, romRootPath: _romRootFolder);
                        SetCurrentGamelistPath(targetPath);
                        RefreshGameRows();
                    }
                    else
                    {
                        SetCurrentGamelistPath("");
                        RefreshGameRows();
                    }
                }
                else
                {
                    SetCurrentGamelistPath("");
                }
                RefreshScrapeProviderChoices();
                UpdateMiximageButtonAvailability();
                return;
            }

            await ApplySelectedPlatformToGamesAsync();
            RefreshScrapeProviderChoices();
            UpdateMiximageButtonAvailability();
        };
        _localizationPlatformBox.Items.AddRange(PlatformListCatalog.Create(
            UiText.Get, UiText.Get("Platform_AutoDetectOrChoose")).Cast<object>().ToArray());
        ConfigurePlatformListItemRendering(_localizationPlatformBox);
        _localizationPlatformBox.SelectedIndex = 0;
        _localizationPlatformBox.SelectedIndexChanged += (_, _) =>
        {
            if (_isRestoringLocalizationPlatformSelection) return;
            if (_localizationPlatformBox.SelectedItem is PlatformListItem { IsHeader: true })
            {
                _isRestoringLocalizationPlatformSelection = true;
                _localizationPlatformBox.SelectedIndex = _lastLocalizationPlatformSelectionIndex;
                _isRestoringLocalizationPlatformSelection = false;
                return;
            }

            _lastLocalizationPlatformSelectionIndex = _localizationPlatformBox.SelectedIndex;
            ApplyLocalizationPlatformSelection();
        };

        _gamesList.Columns.Add(UiText.Get("Legacy_0534"), 250);
        _gamesList.Columns.Add(UiText.Get("Legacy_0673"), 300);
        void ResizeGameListColumns()
        {
            if (_gamesList.Columns.Count != 2 || _gamesList.ClientSize.Width <= 0) return;
            var usableWidth = Math.Max(240, _gamesList.ClientSize.Width - 4);
            var maxNameWidth = Math.Max(100, usableWidth - 100);
            var minNameWidth = Math.Min(150, maxNameWidth);
            var nameWidth = Math.Clamp((int)(usableWidth * 0.42), minNameWidth, maxNameWidth);
            _gamesList.Columns[0].Width = nameWidth;
            _gamesList.Columns[1].Width = Math.Max(100, usableWidth - nameWidth);
        }
        _gamesList.SizeChanged += (_, _) => ResizeGameListColumns();
        _gamesList.HandleCreated += (_, _) => ResizeGameListColumns();
        _gamesList.SelectedIndexChanged += (_, _) => ShowSelectedGame();
        _scrapeResultsPanel.HorizontalScroll.Enabled = false;
        _scrapeResultsPanel.SizeChanged += (_, _) => RelayoutScrapeResultPreview();
        _romFilesList.Columns.Add(UiText.Get("Legacy_0674"), 900);
        // Column sizing is queued after the parent split container finishes resizing.
        // Immediate ListView.Layout callbacks can run against stale client dimensions
        // while a maximized window is being restored.
        _romFilesList.ItemChecked += (_, e) =>
        {
            if (e.Item.Tag is not GameMetadata game) return;
            var row = _gamesList.Items.Cast<ListViewItem>()
                .FirstOrDefault(item => ReferenceEquals(item.Tag, game));
            if (row is not null) row.Selected = e.Item.Checked;
        };
        _romFilesList.SelectedIndexChanged += (_, _) =>
        {
            if (_fuzzySearchButton is not null)
                _fuzzySearchButton.Enabled = _romFilesList.SelectedItems.Count == 1 &&
                    _romFilesList.SelectedItems[0].Tag is GameMetadata;

            if (_romFilesList.SelectedItems.Count > 0 &&
                _romFilesList.SelectedItems[0].Tag is GameMetadata game)
            {
                var row = _gamesList.Items.Cast<ListViewItem>()
                    .FirstOrDefault(item => ReferenceEquals(item.Tag, game));
                if (row is not null) row.Selected = true;
                RefreshScrapeResultPreview(game);
            }
            else
            {
                // The shared WebView2 player may still be parented by one of the
                // preview cards. Detach it before recursively disposing those cards.
                StopActiveVideoPlayback();
                CancelScrapePreviewImageLoads();
                DisposeScrapePreviewControls();
            }
        };
        var gameContextMenu = new ContextMenuStrip();
        gameContextMenu.Items.Add(UiText.Get("Legacy_0675"), null, (_, _) => RevealSelectedRom());
        gameContextMenu.Items.Add(UiText.Get("Legacy_0676"), null, (_, _) => OpenSelectedRomFolder());
        gameContextMenu.Items.Add(UiText.Get("Legacy_0677"), null, (_, _) => CopySelectedRomPath());
        gameContextMenu.Items.Add(new ToolStripSeparator());
        gameContextMenu.Items.Add(UiText.Get("Legacy_0678"), null, (_, _) => RemoveSelectedGame());
        gameContextMenu.Opening += (_, _) =>
        {
            var hasSelection = _gamesList.SelectedItems.Count > 0;
            foreach (ToolStripItem item in gameContextMenu.Items)
                if (item is not ToolStripSeparator) item.Enabled = hasSelection;
        };
        _gamesList.ContextMenuStrip = gameContextMenu;
        _gamesList.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            var hit = _gamesList.GetItemAt(e.X, e.Y);
            if (hit is null) return;
            _gamesList.SelectedItems.Clear();
            hit.Selected = true;
            hit.Focused = true;
        };

        var root = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(244, 246, 250) };
        var navigation = _tabs;
        navigation.Dock = DockStyle.Top;
        navigation.Height = 30;
        navigation.Alignment = TabAlignment.Top;
        navigation.Appearance = TabAppearance.Normal;
        navigation.SizeMode = TabSizeMode.Fixed;
        navigation.ItemSize = new Size(CultureInfo.CurrentUICulture.Name.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? 150 : 104, 27);

        var pageHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8), BackColor = Color.FromArgb(248, 249, 251) };
        var pages = new Dictionary<string, Panel>();

        Panel CreatePage(string key, string title, string description)
        {
            var page = new Panel { Dock = DockStyle.Fill, Visible = false, BackColor = Color.FromArgb(248, 249, 251), Tag = key, Padding = new Padding(2) };
            pages.Add(key, page);
            pageHost.Controls.Add(page);
            return page;
        }

        void ShowPage(string key)
        {
            foreach (var pair in pages) pair.Value.Visible = pair.Key == key;
            if (pages.TryGetValue(key, out var selectedPage)) selectedPage.BringToFront();
        }

        void AddNavigation(string key, string caption)
        {
            navigation.TabPages.Add(new TabPage(caption) { Tag = key, Padding = new Padding(3) });
        }

        navigation.SelectedIndexChanged += (_, _) =>
        {
            if (navigation.SelectedTab?.Tag is not string key) return;

            // Video previews belong to the game-scraping page. Stop playback as soon
            // as the user navigates elsewhere, even though the preview controls remain
            // alive while their page is hidden.
            if (!key.Equals("game-select", StringComparison.Ordinal))
                StopActiveVideoPlayback();

            ShowPage(key);
        };

        var gamePage = CreatePage("game-select", UiText.Get("Legacy_0535"), UiText.Get("Legacy_0536"));
        var gameActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, Height = 42, WrapContents = false, AutoScroll = true,
            Padding = new Padding(0, 4, 0, 4), BackColor = Color.Transparent
        };
        gameActions.Controls.Add(new Label { Text = UiText.Get("Label_RomFolder"), AutoSize = true, Padding = new Padding(0, 8, 0, 0) });
        var chooseFolderButton = CreateActionButton(UiText.Get("Legacy_0537"), async () => await ChooseFolderAndScanAsync());
        chooseFolderButton.AutoSize = false;
        chooseFolderButton.MinimumSize = new Size(124, 24);
        chooseFolderButton.Height = 24;
        chooseFolderButton.Margin = new Padding(3, 3, 3, 3);
        gameActions.Controls.Add(chooseFolderButton);
        gameActions.Controls.Add(new Label { Text = UiText.Get("Legacy_0538"), AutoSize = true, Padding = new Padding(8, 8, 0, 0) });
        _platformBox.Width = 190;
        gameActions.Controls.Add(_platformBox);
        gameActions.Controls.Add(new Label { Text = UiText.Get("Legacy_0539"), AutoSize = true, Padding = new Padding(8, 8, 0, 0) });
        _scrapeProviderBox.Width = 170;
        gameActions.Controls.Add(_scrapeProviderBox);
        var folderBar = new Panel { Dock = DockStyle.Top, Height = 27, Padding = new Padding(3, 4, 3, 2) };
        _folderLabel.AutoEllipsis = true;
        _folderLabel.Dock = DockStyle.Fill;
        folderBar.Controls.Add(_folderLabel);

        var romFooter = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 48, WrapContents = false, AutoScroll = true,
            FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 5, 0, 3),
            BackColor = Color.FromArgb(241, 245, 249)
        };
        romFooter.Controls.Add(CreateActionButton(UiText.Get("Legacy_0540"), async () =>
        {
            foreach (ListViewItem item in _romFilesList.Items) item.Checked = true;
            await Task.CompletedTask;
        }));
        romFooter.Controls.Add(CreateActionButton(UiText.Get("Legacy_0541"), async () =>
        {
            foreach (ListViewItem item in _romFilesList.Items) item.Checked = false;
            _gamesList.SelectedItems.Clear();
            await Task.CompletedTask;
        }));
        romFooter.Controls.Add(CreateActionButton(UiText.Get("Legacy_0542"), async () => await LookupSelectedGamesAsync()));
        _fuzzySearchButton = CreateActionButton(UiText.Get("Button_FuzzySearch"),
            async () => await StartSupplementalScrapeForSelectedGameAsync());
        _fuzzySearchButton.Enabled = false;
        romFooter.Controls.Add(_fuzzySearchButton);
        _cancelScrapeButton = CreateActionButton(UiText.Get("Legacy_0543"), () =>
        {
            if (_selectedScrapeCancellation is { IsCancellationRequested: false } cancellation)
            {
                Log(UiText.Get("Legacy_0168"));
                cancellation.Cancel();
                _statusLabel.Text = UiText.Get("Legacy_0544");
            }
            return Task.CompletedTask;
        });
        _cancelScrapeButton.Enabled = false;
        romFooter.Controls.Add(_cancelScrapeButton);

        var miximageButton = CreateActionButton(UiText.Get("Miximage_Button"),
            async () => await OpenMiximageGeneratorAsync());
        _generateMiximageButton = miximageButton;
        UpdateMiximageButtonAvailability();
        _cancelMiximageButton = CreateActionButton(UiText.Get("Miximage_Cancel"), () =>
        {
            _miximageGenerationCts?.Cancel();
            return Task.CompletedTask;
        });
        _cancelMiximageButton.Enabled = false;
        var miximageActions = new FlowLayoutPanel
        {
            Height = romFooter.Height, WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight, AutoScroll = false,
            Padding = new Padding(0, 5, 0, 3), Margin = Padding.Empty,
            BackColor = romFooter.BackColor,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right
        };
        miximageActions.Controls.Add(miximageButton);
        miximageActions.Controls.Add(_cancelMiximageButton);
        miximageActions.Width = miximageButton.Width + _cancelMiximageButton.Width +
            miximageButton.Margin.Horizontal + _cancelMiximageButton.Margin.Horizontal;
        void AlignMiximageActions()
        {
            var location = new Point(
                Math.Max(0, romFooter.Right - miximageActions.Width),
                romFooter.Top);
            if (miximageActions.Location != location)
                miximageActions.Location = location;
        }
        gamePage.Layout += (_, _) => AlignMiximageActions();
        romFooter.SizeChanged += (_, _) => AlignMiximageActions();

        var scrapeSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 6, Panel1MinSize = 0, Panel2MinSize = 0, FixedPanel = FixedPanel.Panel1 };
        var romListLayoutRefreshPending = false;
        void QueueRomListLayoutRefresh()
        {
            if (romListLayoutRefreshPending || IsDisposed || !IsHandleCreated) return;
            romListLayoutRefreshPending = true;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    romListLayoutRefreshPending = false;
                    if (IsDisposed || _romFilesList.IsDisposed || !_romFilesList.IsHandleCreated ||
                        _romFilesList.Columns.Count != 1) return;

                    var clientWidth = _romFilesList.ClientSize.Width;
                    if (clientWidth <= 0) return;
                    var targetWidth = Math.Max(120, clientWidth - 4);
                    _romFilesList.BeginUpdate();
                    try
                    {
                        if (_romFilesList.Columns[0].Width != targetWidth)
                            _romFilesList.Columns[0].Width = targetWidth;
                    }
                    finally
                    {
                        _romFilesList.EndUpdate();
                    }
                    _romFilesList.Invalidate(true);
                    _romFilesList.Update();
                }));
            }
            catch (InvalidOperationException)
            {
                romListLayoutRefreshPending = false;
            }
        }
        _romFilesList.SizeChanged += (_, _) => QueueRomListLayoutRefresh();
        _romFilesList.HandleCreated += (_, _) => QueueRomListLayoutRefresh();
        scrapeSplit.SizeChanged += (_, _) => QueueRomListLayoutRefresh();
        scrapeSplit.Panel1.SizeChanged += (_, _) => QueueRomListLayoutRefresh();
        Resize += (_, _) => QueueRomListLayoutRefresh();
        ResizeEnd += (_, _) => QueueRomListLayoutRefresh();
        scrapeSplit.Panel1.Controls.Add(_romFilesList);
        scrapeSplit.Panel2.Controls.Add(_scrapeResultsPanel);
        ConfigureSplitterInitialRatio(scrapeSplit, 0.40);
        gamePage.Controls.Add(scrapeSplit);
        gamePage.Controls.Add(romFooter);
        gamePage.Controls.Add(folderBar);
        gamePage.Controls.Add(gameActions);
        gamePage.Controls.Add(miximageActions);
        AlignMiximageActions();
        miximageActions.BringToFront();

        var listPage = CreatePage("list", UiText.Get("Nav_GameList"), UiText.Get("Legacy_0032"));
        var listTools = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 48, WrapContents = false, AutoScroll = true,
            Padding = new Padding(0, 5, 0, 3), BackColor = Color.Transparent
        };
        listTools.Controls.Add(CreateActionButton(UiText.Get("Legacy_0679"), async () => await ImportGamelistAsync()));
        listTools.Controls.Add(CreateActionButton(UiText.Get("Legacy_0680"), async () => await ExportGamelistAsync()));
        var listInfo = new GroupBox
        {
            Text = UiText.Get("Legacy_0545"), Dock = DockStyle.Fill,
            Font = new Font("Microsoft YaHei UI", 9F), Padding = new Padding(14)
        };
        var listInfoText = new Label
        {
            Dock = DockStyle.Fill, Font = new Font("Microsoft YaHei UI", 10F),
            Text = UiText.Get("Legacy_0501")
        };
        listInfo.Controls.Add(listInfoText);
        var gameSplit = new SplitContainer
        {
            Dock = DockStyle.Fill, Orientation = Orientation.Vertical
        };
        ConfigureSplitterRatio(gameSplit, 0.50);
        BuildMetadataEditor();
        gameSplit.Panel1.Controls.Add(_gamesList);
        gameSplit.Panel2.Controls.Add(_metadataEditor);
        var listPageBody = new Panel { Dock = DockStyle.Fill, Padding = Padding.Empty, BackColor = Color.White };
        var listSummary = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = Color.White, Padding = new Padding(8, 0, 8, 0) };
        var listPathLabel = new LocalizedLabel { Dock = DockStyle.Left, AutoSize = false, Width = 780, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, ForeColor = Color.FromArgb(71, 85, 105) };
        _listPathLabel = listPathLabel;
        var listCountLabel = new LocalizedLabel { Dock = DockStyle.Right, AutoSize = false, Width = 150, TextAlign = ContentAlignment.MiddleRight, ForeColor = Color.FromArgb(71, 85, 105) };
        _listCountLabel = listCountLabel;
        listSummary.Controls.Add(listCountLabel);
        listSummary.Controls.Add(listPathLabel);
        listPathLabel.Text = UiText.Format("MainForm_Message_001", _hasLoadedGamelistForListEditor ? _currentGamelistPath : UiText.Get("MainForm_NoGamelistLoaded"));
        listCountLabel.Text = UiText.Format("MainForm_Message_002", _gamesList.Items.Count);
        listPageBody.Controls.Add(gameSplit);
        listPageBody.Controls.Add(listSummary);
        listPage.Controls.Add(listPageBody);
        listPage.Controls.Add(listTools);
        void RefreshListSummary()
        {
            listPathLabel.Text = UiText.Format("MainForm_Message_001", (_hasLoadedGamelistForListEditor ? _currentGamelistPath : UiText.Get("MainForm_NoGamelistLoaded")));
            listCountLabel.Text = UiText.Format("MainForm_Message_002", _gamesList.Items.Count);
        }
        _gamesList.SelectedIndexChanged += (_, _) => RefreshListSummary();

        var localizationPage = CreatePage("localization", UiText.Get("Legacy_0546"), UiText.Get("Legacy_0034"));
        var localizationLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(2),
            BackColor = Color.Transparent
        };
        localizationLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        localizationLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        var localizationHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Top, Height = 132, ColumnCount = 1, RowCount = 3,
            Padding = new Padding(4, 2, 4, 2), BackColor = Color.Transparent
        };
        // Give the 36px action button room for its vertical margins; keep the
        // current-file label and platform selector in separate, non-overlapping rows.
        localizationHeader.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        localizationHeader.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        localizationHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var localizationFileActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, WrapContents = false, Padding = Padding.Empty,
            Margin = Padding.Empty, AutoScroll = false
        };
        localizationFileActions.Controls.Add(CreateActionButton(UiText.Get("Legacy_0683"), async () => await SelectLocalizationGamelistAsync()));
        _localizationPathLabel.Dock = DockStyle.Fill;
        _localizationPathLabel.AutoEllipsis = true;
        _localizationPathLabel.Padding = new Padding(2, 0, 2, 0);
        _localizationPathLabel.Font = new Font("Microsoft YaHei UI", 8.5F);
        _localizationPathLabel.ForeColor = Color.FromArgb(100, 116, 139);
        _localizationPathLabel.Text = UiText.Get("Legacy_0033");
        var localizationPlatformRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 1, 0, 0)
        };
        localizationPlatformRow.Controls.Add(new Label
        {
            Text = UiText.Get("Legacy_0547"), AutoSize = true, Padding = new Padding(2, 5, 0, 0),
            Font = new Font("Microsoft YaHei UI", 9F)
        });
        localizationPlatformRow.Controls.Add(_localizationPlatformBox);
        localizationPlatformRow.Controls.Add(new Label
        {
            Text = UiText.Get("Legacy_0035"),
            AutoSize = true, Padding = new Padding(8, 5, 0, 0),
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft YaHei UI", 8.5F)
        });
        localizationHeader.Controls.Add(localizationFileActions, 0, 0);
        localizationHeader.Controls.Add(_localizationPathLabel, 0, 1);
        localizationHeader.Controls.Add(localizationPlatformRow, 0, 2);

        var chineseHelperPanel = new GroupBox
        {
            Text = UiText.Get("Group_ChineseHelpers"), Dock = DockStyle.Fill, Padding = new Padding(10),
            Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold), Margin = new Padding(4)
        };
        var chineseHelperLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            Padding = Padding.Empty, Margin = Padding.Empty
        };
        chineseHelperLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        chineseHelperLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        chineseHelperLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 42));

        var romNamePanel = new GroupBox
        {
            Text = UiText.Get("Group_RomNameCN"), Dock = DockStyle.Fill, Padding = new Padding(10),
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold), Margin = new Padding(3)
        };
        var localizationInfo = new Label
        {
            Dock = DockStyle.Fill, AutoSize = false, Font = new Font("Microsoft YaHei UI", 9F),
            ForeColor = Color.FromArgb(71, 85, 105),
            Text = UiText.Format("RomNameCN_Description", AppPaths.RomNameCnDirectory)
        };
        var romNameActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false, Padding = new Padding(0, 4, 0, 0), Margin = Padding.Empty
        };
        romNameActions.Controls.Add(CreateActionButton(UiText.Get("RomNameCN_Button_Match"), async () => await ApplyRomNameCnAsync()));
        var romNameSourceLink = new LinkLabel
        {
            Text = UiText.Get("RomNameCN_ProjectLink") + ": https://github.com/yingw/rom-name-cn",
            AutoSize = true, Dock = DockStyle.Top, Font = new Font("Microsoft YaHei UI", 8.5F),
            LinkColor = Color.FromArgb(37, 99, 235), Margin = new Padding(3, 5, 3, 4)
        };
        romNameSourceLink.LinkClicked += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo("https://github.com/yingw/rom-name-cn") { UseShellExecute = true }); }
            catch (Exception ex) { Log(UiText.Get("Legacy_0381") + ex.Message); }
        };
        var romNameInfoPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            Padding = Padding.Empty, Margin = Padding.Empty, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        romNameInfoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        romNameInfoPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        romNameInfoPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        romNameInfoPanel.Controls.Add(localizationInfo, 0, 0);
        romNameInfoPanel.Controls.Add(romNameSourceLink, 0, 1);

        var romNameContent = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            Padding = Padding.Empty, Margin = Padding.Empty
        };
        romNameContent.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        romNameContent.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        romNameContent.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        romNameContent.Controls.Add(romNameInfoPanel, 0, 0);
        romNameContent.Controls.Add(romNameActions, 0, 1);
        romNamePanel.Controls.Add(romNameContent);

        var esDeAdaptPanel = new GroupBox
        {
            Text = UiText.Get("Legacy_0525"), Dock = DockStyle.Fill, Padding = new Padding(10),
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold), Margin = new Padding(3)
        };
        var esDeAdaptContent = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            Padding = Padding.Empty, Margin = Padding.Empty
        };
        esDeAdaptContent.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        esDeAdaptContent.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        esDeAdaptContent.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var esDeAdaptNote = new Label
        {
            Dock = DockStyle.Fill, AutoSize = false, Margin = Padding.Empty,
            Padding = new Padding(2, 2, 2, 6),
            ForeColor = Color.FromArgb(100, 116, 139), Font = new Font("Microsoft YaHei UI", 8.5F),
            Text = UiText.Get("Legacy_0526")
        };
        var esDeAdaptActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false, FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 3, 0, 0), Margin = Padding.Empty
        };
        esDeAdaptActions.Controls.Add(CreateActionButton(UiText.Get("Legacy_0684"), async () => await AdaptEsDeDescriptionsAsync()));
        esDeAdaptActions.Controls.Add(CreateActionButton(UiText.Get("Legacy_0685"), async () => await RestoreEsDeDescriptionsAsync()));
        esDeAdaptContent.Controls.Add(esDeAdaptNote, 0, 0);
        esDeAdaptContent.Controls.Add(esDeAdaptActions, 0, 1);
        esDeAdaptPanel.Controls.Add(esDeAdaptContent);

        chineseHelperLayout.Controls.Add(romNamePanel, 0, 0);
        chineseHelperLayout.Controls.Add(esDeAdaptPanel, 0, 1);
        chineseHelperPanel.Controls.Add(chineseHelperLayout);

        var geminiPanel = new GroupBox
        {
            Text = UiText.Get("Translation_Group_Title"), Dock = DockStyle.Fill, Padding = new Padding(12),
            Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold), Margin = new Padding(4)
        };
        var geminiContent = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1, RowCount = 4, Padding = new Padding(2)
        };
        for (var i = 0; i < 4; i++) geminiContent.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Provider and credentials share one compact settings block.
        var geminiFields = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, RowCount = 5,
            Padding = new Padding(2, 0, 2, 0), Margin = Padding.Empty
        };
        geminiFields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        geminiFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 5; i++)
            geminiFields.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _translationProviderBox.Items.AddRange(new object[] { "Gemini", "BaiduGeneral", "BaiduLlm" });
        // WinForms only raises Format for list items when formatting is enabled.
        // Without this, the ComboBox displays internal provider IDs instead of localized names.
        _translationProviderBox.FormattingEnabled = true;
        _translationProviderBox.Format += (_, e) =>
        {
            if (e.ListItem is string provider)
                e.Value = UiText.Get(provider switch
                {
                    "BaiduGeneral" => "Translation_Provider_Baidu",
                    "BaiduLlm" => "Translation_Provider_BaiduLlm",
                    _ => "Translation_Provider_Gemini"
                });
        };
        var translationFieldFont = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
        _translationProviderBox.Dock = DockStyle.Fill;
        _translationProviderBox.Font = translationFieldFont;
        _translationProviderBox.Margin = new Padding(0, 6, 0, 6);
        _geminiKeyBox.Dock = DockStyle.Fill;
        _geminiKeyBox.Font = translationFieldFont;
        _geminiKeyBox.Margin = new Padding(0, 6, 0, 6);
        _geminiKeyBox.MinimumSize = new Size(180, 28);
        _baiduAppIdBox.Dock = DockStyle.Fill;
        _baiduAppIdBox.Font = translationFieldFont;
        _baiduAppIdBox.Margin = new Padding(0, 6, 0, 6);
        _baiduApiKeyBox.Dock = DockStyle.Fill;
        _baiduApiKeyBox.Font = translationFieldFont;
        _baiduApiKeyBox.Margin = new Padding(0, 6, 0, 6);
        _baiduSecretBox.Dock = DockStyle.Fill;
        _baiduSecretBox.Font = translationFieldFont;
        _baiduSecretBox.Margin = new Padding(0, 6, 0, 6);

        Label AddTranslationField(string labelKey, Control control, int row)
        {
            var label = new Label
            {
                Text = UiText.Get(labelKey), AutoSize = true, Anchor = AnchorStyles.Left,
                Font = translationFieldFont, Margin = new Padding(0), Padding = new Padding(0)
            };
            geminiFields.Controls.Add(label, 0, row);
            geminiFields.Controls.Add(control, 1, row);
            return label;
        }
        AddTranslationField("Translation_Label_Provider", _translationProviderBox, 0);
        var geminiKeyLabel = AddTranslationField("Translation_Label_GeminiApiKey", _geminiKeyBox, 1);
        var baiduAppIdLabel = AddTranslationField("Translation_Label_BaiduAppId", _baiduAppIdBox, 2);
        var baiduApiKeyLabel = AddTranslationField("Translation_Label_BaiduApiKey", _baiduApiKeyBox, 3);
        var baiduSecretLabel = AddTranslationField("Translation_Label_BaiduSecret", _baiduSecretBox, 4);

        void UpdateTranslationCredentialFields()
        {
            var provider = _translationProviderBox.SelectedItem?.ToString() ?? "Gemini";
            var showGemini = provider.Equals("Gemini", StringComparison.OrdinalIgnoreCase);
            var showBaiduGeneral = provider.Equals("BaiduGeneral", StringComparison.OrdinalIgnoreCase);
            var showBaiduLlm = provider.Equals("BaiduLlm", StringComparison.OrdinalIgnoreCase);
            geminiKeyLabel.Visible = _geminiKeyBox.Visible = showGemini;
            baiduAppIdLabel.Visible = _baiduAppIdBox.Visible = showBaiduGeneral || showBaiduLlm;
            baiduApiKeyLabel.Visible = _baiduApiKeyBox.Visible = showBaiduLlm;
            baiduSecretLabel.Visible = _baiduSecretBox.Visible = showBaiduGeneral;
        }
        _translationProviderBox.SelectedIndexChanged += (_, _) => UpdateTranslationCredentialFields();
        if (_translationProviderBox.SelectedIndex < 0)
            _translationProviderBox.SelectedItem = "Gemini";
        UpdateTranslationCredentialFields();

        var translationLanguageRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, RowCount = 1, Padding = new Padding(2, 0, 2, 0), Margin = Padding.Empty
        };
        translationLanguageRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        translationLanguageRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        translationLanguageRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        translationLanguageRow.Controls.Add(new Label
        {
            Text = UiText.Get("Legacy_0549"), AutoSize = true, Anchor = AnchorStyles.Left,
            Font = translationFieldFont, Margin = new Padding(0), Padding = new Padding(0)
        }, 0, 0);
        _translationLanguageBox.Items.AddRange(new object[]
        {
            UiText.Get("Legacy_0550"), UiText.Get("Legacy_0551"), "English", UiText.Get("Legacy_0552"), "한국어", "Español", "Français", "Deutsch", "Português", "Русский", "العربية", "हिन्दी", "ไทย", "Tiếng Việt", "Bahasa Indonesia", "Türkçe", "Italiano", "Nederlands", "Polski", "Українська", "Svenska", "Ελληνικά", "עברית"
        });
        _translationLanguageBox.Format += (_, e) => { if (e.ListItem is string value) e.Value = UiText.Normalize(value); };
        _translationLanguageBox.Dock = DockStyle.Fill;
        _translationLanguageBox.Font = translationFieldFont;
        _translationLanguageBox.Margin = new Padding(0, 6, 0, 6);
        _translationLanguageBox.IntegralHeight = false;
        translationLanguageRow.Controls.Add(_translationLanguageBox, 1, 0);
        var geminiActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false, Padding = new Padding(0, 3, 0, 0), Margin = Padding.Empty
        };
        geminiActions.Controls.Add(CreateActionButton(UiText.Get("Button_SaveApiSettings"), async () => await SaveTranslationSettingsAsync()));
        var geminiNote = new Label
        {
            Dock = DockStyle.Top, AutoSize = true, AutoEllipsis = false, Margin = Padding.Empty,
            Padding = new Padding(4, 7, 4, 4), TextAlign = ContentAlignment.TopLeft,
            ForeColor = Color.FromArgb(100, 116, 139), Font = new Font("Microsoft YaHei UI", 8.5F),
            Text = UiText.Get("Legacy_0038")
        };
        void UpdateGeminiNoteWidth()
        {
            var availableWidth = geminiPanel.ClientSize.Width - geminiPanel.Padding.Horizontal - 24;
            if (availableWidth > 0)
                geminiNote.MaximumSize = new Size(availableWidth, 0);
        }
        geminiPanel.SizeChanged += (_, _) => UpdateGeminiNoteWidth();
        geminiContent.SizeChanged += (_, _) => UpdateGeminiNoteWidth();
        UpdateGeminiNoteWidth();
        geminiContent.Controls.Add(translationLanguageRow, 0, 0);
        geminiContent.Controls.Add(geminiFields, 0, 1);
        geminiContent.Controls.Add(geminiActions, 0, 2);
        geminiContent.Controls.Add(geminiNote, 0, 3);
        geminiPanel.Controls.Add(geminiContent);
        localizationLayout.Controls.Add(geminiPanel, 0, 0);
        localizationLayout.Controls.Add(chineseHelperPanel, 1, 0);

        var localizationFooter = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 48, ColumnCount = 2, RowCount = 1,
            Padding = new Padding(0, 5, 0, 3), BackColor = Color.FromArgb(241, 245, 249)
        };
        localizationFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        localizationFooter.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var localizationMainActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true,
            FlowDirection = FlowDirection.LeftToRight, Margin = Padding.Empty
        };
        localizationMainActions.Controls.Add(CreateActionButton(UiText.Get("Legacy_0553"), async () => await TranslateDescriptionsAsync()));
        _cancelTranslationButton = CreateActionButton(UiText.Get("Legacy_0554"), () =>
        {
            if (_translationCancellation is { IsCancellationRequested: false } cancellation)
            {
                Log(UiText.Get("Legacy_0169"));
                cancellation.Cancel();
                _statusLabel.Text = UiText.Get("Legacy_0555");
            }
            return Task.CompletedTask;
        });
        _cancelTranslationButton.Enabled = false;
        localizationMainActions.Controls.Add(_cancelTranslationButton);

        localizationFooter.ColumnCount = 1;
        localizationFooter.ColumnStyles.Clear();
        localizationFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        localizationFooter.Controls.Add(localizationMainActions, 0, 0);

        localizationPage.Controls.Add(localizationLayout);
        localizationPage.Controls.Add(localizationFooter);
        localizationPage.Controls.Add(localizationHeader);

        var sourcePage = CreatePage("source", UiText.Get("Legacy_0556"), UiText.Get("Legacy_0176"));
        var sourceLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(2),
            BackColor = Color.Transparent
        };
        sourceLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sourceLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        var sourceSplit = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        sourceSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 440));
        sourceSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var providerList = new ListView
        {
            Dock = DockStyle.Fill, View = View.List, CheckBoxes = false, FullRowSelect = true,
            MultiSelect = false, HideSelection = false, ShowItemToolTips = true,
            BorderStyle = BorderStyle.None, Font = new Font("Microsoft YaHei UI", 10F)
        };
        providerList.Items.AddRange(SourceProviderCatalog.All.Select(source =>
            new ListViewItem(UiText.Normalize(source.Name + (source.Name is "IGDB" or "MobyGames" ? UiText.Get("Legacy_0557") : source.IsAvailable ? "" : UiText.Get("Legacy_0386"))))
            {
                Tag = source,
                ForeColor = source.IsAvailable ? SystemColors.WindowText : SystemColors.GrayText,
                ToolTipText = source.IsAvailable ? source.Name : UiText.Get(source.UnavailableReason)
            }).ToArray());
        var providerGroup = new GroupBox
        {
            Text = UiText.Get("Legacy_0558"), Dock = DockStyle.Fill,
            Padding = new Padding(8), Font = new Font("Microsoft YaHei UI", 9F)
        };
        var providerGroupLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            Padding = Padding.Empty, Margin = Padding.Empty
        };
        providerGroupLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        providerGroupLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        providerGroupLayout.Controls.Add(new Label
        {
            Text = UiText.Get("Legacy_0046"), Dock = DockStyle.Fill,
            AutoSize = false, AutoEllipsis = false,
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft YaHei UI", 8.5F),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(2, 0, 0, 0)
        }, 0, 0);
        providerGroupLayout.Controls.Add(providerList, 0, 1);
        providerGroup.Controls.Add(providerGroupLayout);
        var providerSettingsHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0), BackColor = Color.FromArgb(248, 249, 251) };
        sourceSplit.Controls.Add(providerGroup, 0, 0);
        sourceSplit.Controls.Add(providerSettingsHost, 1, 0);
        sourceLayout.Controls.Add(sourceSplit, 0, 0);
        var sourceSaveBar = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 6, 4, 0) };
        var sourceSaveButton = CreateActionButton(UiText.Get("Legacy_0559"), async () =>
        {
            await SaveSourceSettingsAsync();
            _statusLabel.Text = UiText.Get("Legacy_0071");
            Log(UiText.Get("Legacy_0177"));
        });
        sourceSaveButton.Size = new Size(150, 34);
        sourceSaveBar.Controls.Add(sourceSaveButton);
        sourceLayout.Controls.Add(sourceSaveBar, 0, 1);
        sourcePage.Controls.Add(sourceLayout);
        _sourceSettingsHost = providerSettingsHost;
        _providerList = providerList;
        providerList.ItemSelectionChanged += (_, e) =>
        {
            // ListViewItemSelectionChangedEventArgs.Item is nullable in
            // the WinForms annotations; capture it only after validation.
            if (e.IsSelected &&
                e.Item is { } selectedItem &&
                selectedItem.Tag is SourceProviderInfo source &&
                !source.IsAvailable)
            {
                if (IsHandleCreated)
                    BeginInvoke(new Action(() => selectedItem.Selected = false));
            }
        };
        providerList.SelectedIndexChanged += (_, _) =>
        {
            if (providerList.SelectedItems.Count == 0 ||
                providerList.SelectedItems[0].Tag is not SourceProviderInfo source ||
                !source.IsAvailable) return;
            if (providerSettingsHost.Controls.Count > 0 && providerSettingsHost.Controls[0] is SourceSettingsForm settingsPanel)
            {
                settingsPanel.SelectProvider(source.Name);
                UiText.ApplyLanguage(settingsPanel);
            }
        };
        _scrapeProviderBox.SelectedIndexChanged += async (_, _) =>
        {
            UpdateMiximageButtonAvailability();
            if (_isSwitchingScrapeProvider) return;
            if (IsDirectoryPlatformUnknown())
            {
                if (!string.IsNullOrWhiteSpace(_currentFolder) && _games.Count > 0)
                {
                    _isSwitchingScrapeProvider = true;
                    try
                    {
                        var provider = GetActiveMetadataProvider();
                        if (!await PrepareProviderWorkspaceAsync(provider))
                            SetCurrentGamelistPath(AppPaths.GetGamelistPath(
                                GetGameDataFolderName(), provider));
                    }
                    catch (Exception ex)
                    {
                        Log(UiText.Get("Legacy_0389") + ex.Message);
                        ShowMessage(this, ex.Message, UiText.Get("Legacy_0702"),
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    finally
                    {
                        _isSwitchingScrapeProvider = false;
                    }
                }
                else
                {
                    SetCurrentGamelistPath("");
                }
                return;
            }
            if (string.IsNullOrWhiteSpace(_currentFolder) || _games.Count == 0 ||
                !PlatformDefinition.All.Any(platform => platform.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase)))
            {
                if (PlatformDefinition.All.Any(platform => platform.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase)))
                    SetCurrentGamelistPath(AppPaths.GetGamelistPath(GetGameDataFolderName(_directoryScrapePlatformId), GetActiveMetadataProvider()));
                return;
            }

            _isSwitchingScrapeProvider = true;
            try
            {
                var provider = GetActiveMetadataProvider();
                if (!await PrepareProviderWorkspaceAsync(provider))
                    return;


            }
            catch (Exception ex)
            {
                Log(UiText.Get("Legacy_0389") + ex.Message);
                ShowMessage(this, ex.Message, UiText.Get("Legacy_0702"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _isSwitchingScrapeProvider = false;
            }
        };

        var networkPage = CreatePage("network", UiText.Get("Nav_OtherSettings"), UiText.Get("Page_OtherSettings_Description"));
        var networkPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 14, 0, 0), AutoScroll = true };
        var networkCard = new GroupBox
        {
            Text = UiText.Get("Group_GeneralNetwork"), Dock = DockStyle.Top, Height = 390, Padding = new Padding(16),
            Font = new Font("Microsoft YaHei UI", 10F)
        };
        _uiLanguageBox.Items.AddRange(new object[] { UiText.Get("Language_Simplified"), UiText.Get("Language_TraditionalTaiwan"), UiText.Get("Language_English") });
        _networkProxyType.Items.AddRange(new object[] { "NONE", "HTTP", "HTTPS", "SOCKS5" });
        _networkProxyType.FormattingEnabled = true;
        _networkProxyType.Format += (_, e) =>
        {
            if (e.ListItem is string value)
                e.Value = UiText.Get(value switch { "NONE" => "Proxy_None", "HTTP" => "Proxy_HTTP", "HTTPS" => "Proxy_HTTPS", "SOCKS5" => "Proxy_SOCKS5", _ => value });
        };
        var networkFields = new TableLayoutPanel { Dock = DockStyle.Top, Height = 264, ColumnCount = 2, RowCount = 6 };
        networkFields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        networkFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 6; i++) networkFields.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        networkFields.Controls.Add(new Label { Text = UiText.Get("Label_UiLanguage"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        networkFields.Controls.Add(_uiLanguageBox, 1, 0);
        networkFields.Controls.Add(new Label { Text = UiText.Get("Label_ProxyType"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        networkFields.Controls.Add(_networkProxyType, 1, 1);
        networkFields.Controls.Add(new Label { Text = UiText.Get("Label_ProxyAddress"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        networkFields.Controls.Add(_networkProxyAddress, 1, 2);
        networkFields.Controls.Add(new Label { Text = UiText.Get("Label_ProxyPort"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 3);
        networkFields.Controls.Add(_networkProxyPort, 1, 3);
        networkFields.Controls.Add(new Label { Text = UiText.Get("Label_ProxyUsername"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 4);
        networkFields.Controls.Add(_networkProxyUsername, 1, 4);
        networkFields.Controls.Add(new Label { Text = UiText.Get("Label_ProxyPassword"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 5);
        networkFields.Controls.Add(_networkProxyPassword, 1, 5);
        var networkSave = CreateActionButton(UiText.Get("Button_SaveSettings"), async () => await SaveNetworkSettingsInlineAsync());
        networkSave.Dock = DockStyle.None;
        networkSave.AutoSize = false;
        networkSave.Size = new Size(150, 34);
        networkSave.Anchor = AnchorStyles.Left;
        networkCard.Controls.Add(networkFields);
        var networkSaveHost = new Panel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(0, 4, 0, 0) };
        networkSaveHost.Controls.Add(networkSave);
        networkCard.Controls.Add(networkSaveHost);
        networkPanel.Controls.Add(networkCard);
        networkPage.Controls.Add(networkPanel);

        // About page: keep project information and upstream acknowledgements
        // together, with direct links to each service's official website.
        var aboutPage = CreatePage("about", UiText.Get("Nav_About"), UiText.Get("Page_About_Description"));
        var aboutScroll = new Panel
        {
            Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(16, 12, 16, 12),
            BackColor = Color.FromArgb(248, 249, 251)
        };
        var aboutLayout = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.Top, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = Padding.Empty, Margin = Padding.Empty
        };
        void CenterAboutContent()
        {
            var availableWidth = Math.Max(0, aboutScroll.ClientSize.Width - aboutScroll.Padding.Horizontal);
            aboutLayout.Location = new Point(
                aboutScroll.Padding.Left + Math.Max(0, (availableWidth - aboutLayout.Width) / 2),
                aboutScroll.Padding.Top);
        }
        aboutScroll.Resize += (_, _) => CenterAboutContent();
        aboutLayout.SizeChanged += (_, _) => CenterAboutContent();

        const int aboutColumnsWidth = 1160;
        const int aboutColumnWidth = 570;
        const int aboutColumnHeight = 580;
        var logoPanel = new Panel
        {
            Width = aboutColumnsWidth, Height = 82, Margin = new Padding(4, 0, 4, 4),
            BackColor = Color.Transparent
        };
        var authorLogo = new PictureBox
        {
            Image = AuthorLogo, SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(180, 78), BackColor = Color.Transparent, Anchor = AnchorStyles.None
        };
        logoPanel.Controls.Add(authorLogo);
        void CenterAboutLogo()
        {
            authorLogo.Location = new Point(
                Math.Max(0, (logoPanel.ClientSize.Width - authorLogo.Width) / 2),
                Math.Max(0, (logoPanel.ClientSize.Height - authorLogo.Height) / 2));
        }
        logoPanel.Resize += (_, _) => CenterAboutLogo();
        CenterAboutLogo();
        aboutLayout.Controls.Add(logoPanel);

        var aboutColumns = new TableLayoutPanel
        {
            Width = aboutColumnsWidth, Height = aboutColumnHeight,
            ColumnCount = 2, RowCount = 1,
            Margin = new Padding(4, 4, 4, 10), Padding = Padding.Empty
        };
        aboutColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        aboutColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        aboutColumns.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var overviewSection = new GroupBox
        {
            Text = UiText.Get("About_Title"), Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 8, 0), Padding = new Padding(12),
            Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold)
        };
        var overviewContent = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = false, AutoScroll = false,
            FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new Padding(6, 8, 6, 4), Margin = Padding.Empty
        };
        void AddOverviewText(string value, bool heading = false)
        {
            var label = new Label
            {
                AutoSize = true, Text = value,
                MaximumSize = new Size(aboutColumnWidth - 54, 0),
                Font = heading ? new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold) : new Font("Microsoft YaHei UI", 9F),
                ForeColor = Color.FromArgb(51, 65, 85),
                Margin = heading ? new Padding(2, 9, 2, 3) : new Padding(2, 2, 2, 5)
            };
            overviewContent.Controls.Add(label);
        }
        void AddOverviewLink(string caption, string url)
        {
            var link = new LinkLabel
            {
                Text = caption, AutoSize = true, MaximumSize = new Size(aboutColumnWidth - 54, 0),
                Font = new Font("Microsoft YaHei UI", 9F), Margin = new Padding(2, 5, 2, 4)
            };
            link.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            overviewContent.Controls.Add(link);
        }
        AddOverviewText(UiText.Get("About_Author"));
        AddOverviewText(UiText.Get("About_Project"));
        AddOverviewText(UiText.Get("About_Section_Overview"), heading: true);
        AddOverviewText(UiText.Get("About_Description"));
        AddOverviewText(UiText.Get("About_Section_License"), heading: true);
        AddOverviewText(UiText.Get("About_License"));
        AddOverviewText(UiText.Get("About_ThirdPartyDisclaimer"));
        AddOverviewLink(UiText.Get("About_GitHubLink"), "https://github.com/chaosxplay/GameMetadataManager");
        AddOverviewLink(UiText.Get("About_LicenseLink"), "https://github.com/chaosxplay/GameMetadataManager/blob/main/LICENSE");
        overviewSection.Controls.Add(overviewContent);
        aboutColumns.Controls.Add(overviewSection, 0, 0);

        var thanksSection = new GroupBox
        {
            Text = UiText.Get("About_Section_Thanks"), Dock = DockStyle.Fill,
            Margin = new Padding(8, 0, 0, 0), Padding = new Padding(12),
            Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold)
        };
        var thanksLayout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = false, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(4, 4, 4, 4)
        };
        void AddThanksLink(string text, string url)
        {
            var link = new LinkLabel
            {
                Text = text, AutoSize = true, MaximumSize = new Size(aboutColumnWidth - 54, 0),
                Font = new Font("Microsoft YaHei UI", 9F), Margin = new Padding(2, 5, 2, 5)
            };
            link.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            thanksLayout.Controls.Add(link);
        }
        AddThanksLink(UiText.Get("About_Thanks_Skyscraper"), "https://github.com/Gemba/Skyscraper");
        AddThanksLink(UiText.Get("About_Thanks_ScreenScraper"), "https://www.screenscraper.fr/");
        AddThanksLink(UiText.Get("About_Thanks_TheGamesDB"), "https://thegamesdb.net/");
        AddThanksLink(UiText.Get("About_Thanks_LaunchBox"), "https://gamesdb.launchbox-app.com/");
        AddThanksLink(UiText.Get("About_Thanks_ArcadeDB"), "https://adb.arcadeitalia.net/");
        AddThanksLink(UiText.Get("About_Thanks_Libretro"), "https://github.com/libretro-thumbnails");
        AddThanksLink(UiText.Get("About_Thanks_SteamGridDB"), "https://www.steamgriddb.com/");
        AddThanksLink(UiText.Get("About_Thanks_IGDB"), "https://www.igdb.com/");
        AddThanksLink(UiText.Get("About_Thanks_MobyGames"), "https://www.mobygames.com/");
        AddThanksLink(UiText.Get("About_Thanks_Steam"), "https://store.steampowered.com/");
        AddThanksLink(UiText.Get("About_Thanks_GOG"), "https://www.gog.com/");
        AddThanksLink(UiText.Get("About_Thanks_GameTDB"), "https://www.gametdb.com/");
        AddThanksLink(UiText.Get("About_Thanks_HFSDB"), "https://db.hfsplay.fr/");
        thanksSection.Controls.Add(thanksLayout);
        aboutColumns.Controls.Add(thanksSection, 1, 0);
        aboutLayout.Controls.Add(aboutColumns);
        aboutLayout.Width = aboutColumnsWidth;
        var thanksNote = new Label
        {
            AutoSize = true, MaximumSize = new Size(aboutColumnsWidth, 0), Margin = new Padding(4, 0, 4, 6),
            Text = UiText.Get("About_Thanks_Footer"),
            ForeColor = Color.FromArgb(100, 116, 139), Font = new Font("Microsoft YaHei UI", 8.5F)
        };
        aboutLayout.Controls.Add(thanksNote);
        aboutScroll.Controls.Add(aboutLayout);
        CenterAboutContent();
        aboutPage.Controls.Add(aboutScroll);

        AddNavigation("game-select", UiText.Get("Nav_GameScrape"));
        AddNavigation("list", UiText.Get("Nav_GameList"));
        AddNavigation("localization", UiText.Get("Nav_Localization"));
        AddNavigation("source", UiText.Get("Nav_Sources"));
        AddNavigation("network", UiText.Get("Nav_OtherSettings"));
        AddNavigation("about", UiText.Get("Nav_About"));

        var status = new StatusStrip
        {
            BackColor = Color.White,
            ForeColor = Color.FromArgb(71, 85, 105),
            SizingGrip = false,
            Padding = new Padding(8, 2, 8, 2)
        };
        status.Items.Add(_statusLabel);
        status.Items.Add(_progressBar);
        status.Items.Add(new ToolStripStatusLabel(UiText.Get("Legacy_0044"))
        { Spring = true, TextAlign = ContentAlignment.MiddleRight });

        root.Controls.Add(pageHost);
        root.Controls.Add(navigation);
        _videoPlayerParkingHost.Controls.Add(_videoPlayer);
        root.Controls.Add(_videoPlayerParkingHost);
        _videoPlayerParkingHost.SendToBack();
        var logPanel = new Panel { Dock = DockStyle.Bottom, Height = 142, Padding = new Padding(12, 6, 12, 8), BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
        var logHeader = new Label { Text = UiText.Get("Legacy_0560"), Dock = DockStyle.Top, Height = 24, ForeColor = Color.Black, BackColor = Color.White, Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold) };
        logPanel.Controls.Add(_runtimeLog);
        logPanel.Controls.Add(logHeader);
        Controls.Add(root);
        Controls.Add(logPanel);
        Controls.Add(status);
        Log(UiText.Get("Legacy_0073"));
        navigation.SelectedIndex = 0;
        ShowPage("game-select");
    }
}
