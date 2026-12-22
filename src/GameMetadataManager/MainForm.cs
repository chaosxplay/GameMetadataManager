using System.Globalization;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed class MainForm : Form
{
    private static readonly Image GameBasicInfoIcon = LoadEmbeddedIcon("GameMetadataManager.Resources.game-basic-info.png");
    private static readonly Image GameManualIcon = LoadEmbeddedIcon("GameMetadataManager.Resources.game-manual.png");
    private static readonly Image AuthorLogo = LoadEmbeddedIcon("GameMetadataManager.Resources.ChaosXplay-logo.png");
    private readonly RomScanner _scanner = new();
    private readonly Panel _videoPlayerParkingHost = new() { Size = new Size(1, 1), Location = new Point(-2, -2), Visible = true };
    private readonly WebView2VideoPlayer _videoPlayer = new() { Dock = DockStyle.Fill };
    private Task? _videoPlayerInitializationTask;
    private string? _activeVideoPath;
    private Panel? _activeVideoHost;
    private Label? _activeVideoOverlay;
    private readonly SettingsStore _settingsStore = new();
    private readonly GamelistXmlStore _xmlStore = new();
    private readonly RomNameCnStore _romNameCnStore = new();
    private readonly ListView _gamesList = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
        GridLines = true, MultiSelect = true
    };
    private readonly ListView _romFilesList = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
        GridLines = true, MultiSelect = true, CheckBoxes = true
    };
    private readonly FlowLayoutPanel _scrapeResultsPanel = new() { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(10), BackColor = Color.FromArgb(235, 238, 242) };
    private readonly LocalizedLabel _folderLabel = new() { AutoSize = true, Text = UiText.Get("Runtime_FolderNotSelected") };
    private readonly ComboBox _platformBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly LocalizedStatusLabel _statusLabel = new(UiText.Get("Legacy_0530"));
    private readonly ToolStripProgressBar _progressBar = new() { Visible = false, Width = 180 };
    private readonly TextBox _runtimeLog = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.White, ForeColor = Color.Black, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 8.5F) };
    private readonly TextBox _geminiKeyBox = new() { UseSystemPasswordChar = true, PlaceholderText = "Gemini API Key" };
    private readonly ComboBox _translationLanguageBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly LocalizedLabel _localizationPathLabel = new() { AutoEllipsis = true };
    private readonly ComboBox _localizationPlatformBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    private readonly ComboBox _networkProxyType = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly ComboBox _uiLanguageBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    private readonly TextBox _networkProxyAddress = new() { Width = 300, PlaceholderText = UiText.Get("MainForm_ProxyAddressPlaceholder") };
    private readonly TextBox _networkProxyPort = new() { Width = 100, PlaceholderText = UiText.Get("Legacy_0531") };
    private readonly TextBox _networkProxyUsername = new() { Width = 220, PlaceholderText = UiText.Get("Legacy_0532") };
    private readonly TextBox _networkProxyPassword = new() { Width = 220, UseSystemPasswordChar = true, PlaceholderText = UiText.Get("Legacy_0532") };
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly Panel _metadataEditor = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
    private readonly List<GameMetadata> _games = [];
    private readonly Dictionary<string, string> _manualReviewSelections = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _manualReviewSearchTerms = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _manualReviewApplied = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<string, string>> _originalMetadataValues = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TextBox> _metadataInputs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Label> _metadataLabels = new(StringComparer.Ordinal);
    private GameMetadata? _displayedMetadataGame;
    private bool _updatingMetadataEditor;
    private CancellationTokenSource? _batchLookupCancellation;
    private CancellationTokenSource? _selectedScrapeCancellation;
    private CancellationTokenSource? _translationCancellation;
    private Button? _cancelScrapeButton;
    private Button? _fuzzySearchButton;
    private Button? _cancelTranslationButton;
    private readonly Dictionary<Control, bool> _busyControlStates = new();
    private Panel? _sourceSettingsHost;
    private ListView? _providerList;
    private readonly ComboBox _scrapeProviderBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    private string _currentFolder = "";
    private string _romRootFolder = "";
    private string _currentGamelistPath = "";
    private bool _isSwitchingScrapeProvider;
    private bool _hasLoadedGamelistForListEditor;
    private LocalizedLabel? _listPathLabel;
    private LocalizedLabel? _listCountLabel;
    private string _directoryScrapePlatformId = "";
    private int _lastPlatformSelectionIndex;
    private bool _isRestoringPlatformSelection;

    public MainForm()
    {
        AppPaths.EnsureDirectories();
        UpdateWindowTitle();
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? System.Drawing.SystemIcons.Application;
        MinimumSize = new Size(1000, 680);
        Size = new Size(1500, 1000);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 9F);
        BuildInterface();
        _videoPlayer.DiagnosticMessage += message => Log(message);
        FormClosed += (_, _) => DisposeVideoPlayer();
        UiText.ApplyLanguage(this);
        UpdateWindowTitle(); // Keep the title independent from general control localization.
        Shown += async (_, _) =>
        {
            Program.WriteStartupTrace(UiText.Get("Startup_MainWindowShown"));
            try
            {
                await LoadSettingsAsync();
                Program.WriteStartupTrace(UiText.Get("Startup_SettingsInitialized"));
                await EnsureVideoPlayerInitializedAsync();
            }
            catch (Exception ex)
            {
                Program.ReportFatalError(new InvalidOperationException(UiText.Get("Startup_MainWindowInitializationFailed"), ex));
                Close();
            }
        };
    }

    private void UpdateWindowTitle()
    {
        var version = typeof(MainForm).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(version))
        {
            version = version.Split('+', 2)[0];
        }
        Text = UiText.Format("AppTitleVersion", string.IsNullOrWhiteSpace(version) ? "v1.2.0" : $"v{version}");
    }

    private void BuildInterface()
    {
        var platformCategories = new[]
        {
            "PlatformCategory_Arcade",
            "PlatformCategory_Nintendo",
            "PlatformCategory_Sega",
            "PlatformCategory_Sony",
            "PlatformCategory_Microsoft",
            "PlatformCategory_OtherConsoles",
            "PlatformCategory_Computers",
            "PlatformCategory_OtherEmerging"
        };
        var platformsByCategory = PlatformDefinition.All
            .GroupBy(platform => GetPlatformCategoryKey(platform.Id))
            .ToDictionary(group => group.Key, group => group
                .OrderBy(platform => platform.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ToArray(), StringComparer.Ordinal);
        foreach (var categoryKey in platformCategories)
        {
            if (!platformsByCategory.TryGetValue(categoryKey, out var categoryPlatforms) ||
                categoryPlatforms.Length == 0)
                continue;

            _platformBox.Items.Add(new PlatformChoice("", UiText.Get(categoryKey), true));
            foreach (var platform in categoryPlatforms)
                _platformBox.Items.Add(new PlatformChoice(platform.Id, platform.DisplayName));
        }
        _platformBox.Items.Insert(0, new PlatformChoice("", UiText.Get("Legacy_0533")));
        _platformBox.DrawMode = DrawMode.OwnerDrawFixed;
        _platformBox.ItemHeight = Math.Max(_platformBox.Font.Height + 4, 20);
        _platformBox.DrawItem += (_, e) =>
        {
            if (e.Index >= _platformBox.Items.Count) return;
            e.DrawBackground();
            var choice = e.Index >= 0
                ? _platformBox.Items[e.Index] as PlatformChoice
                : _platformBox.SelectedItem as PlatformChoice;
            if (choice is null) return;

            if (choice.IsHeader)
            {
                using var background = new SolidBrush(Color.FromArgb(235, 239, 244));
                e.Graphics.FillRectangle(background, e.Bounds);
                using var headerFont = new Font(_platformBox.Font, FontStyle.Bold);
                TextRenderer.DrawText(e.Graphics, UiText.Normalize(choice.Name), headerFont,
                    e.Bounds, Color.FromArgb(71, 85, 105),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            else
            {
                TextRenderer.DrawText(e.Graphics, UiText.Normalize(choice.Name), e.Font ?? _platformBox.Font,
                    e.Bounds, e.ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            e.DrawFocusRectangle();
        };
        _platformBox.SelectedIndex = 0;
        _platformBox.SelectedIndexChanged += async (_, _) =>
        {
            if (_isRestoringPlatformSelection) return;
            if (TryGetArcadeRomFolderName(_currentFolder, out _))
            {
                var arcadeChoice = _platformBox.Items.Cast<PlatformChoice>()
                    .FirstOrDefault(choice => choice.Id.Equals("arcade", StringComparison.OrdinalIgnoreCase));
                if (arcadeChoice is not null && !ReferenceEquals(_platformBox.SelectedItem, arcadeChoice))
                {
                    _isRestoringPlatformSelection = true;
                    _platformBox.SelectedItem = arcadeChoice;
                    _isRestoringPlatformSelection = false;
                }
                return;
            }
            if (_platformBox.SelectedItem is PlatformChoice { IsHeader: true })
            {
                _isRestoringPlatformSelection = true;
                _platformBox.SelectedIndex = _lastPlatformSelectionIndex;
                _isRestoringPlatformSelection = false;
                return;
            }

            _lastPlatformSelectionIndex = _platformBox.SelectedIndex;
            await ApplySelectedPlatformToGamesAsync();
            RefreshScrapeProviderChoices();
        };
        foreach (var platform in PlatformDefinition.All)
            _localizationPlatformBox.Items.Add(new PlatformChoice(platform.Id, platform.DisplayName));
        _localizationPlatformBox.Items.Insert(0, new PlatformChoice("", UiText.Get("Platform_AutoDetectOrChoose")));
        _localizationPlatformBox.FormattingEnabled = true;
        _localizationPlatformBox.Format += (_, e) => { if (e.ListItem is PlatformChoice choice) e.Value = UiText.Normalize(choice.Name); };
        _localizationPlatformBox.SelectedIndex = 0;
        _localizationPlatformBox.SelectedIndexChanged += (_, _) => ApplyLocalizationPlatformSelection();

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
        _romFilesList.Columns.Add(UiText.Get("Legacy_0674"), 900);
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
            else _scrapeResultsPanel.Controls.Clear();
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
            if (navigation.SelectedTab?.Tag is string key) ShowPage(key);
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
        void ResizeRomFileColumn()
{
    if (_romFilesList.Columns.Count == 1 && _romFilesList.ClientSize.Width > 0)
        _romFilesList.Columns[0].Width = Math.Max(120, _romFilesList.ClientSize.Width - 4);
}
_romFilesList.SizeChanged += (_, _) => ResizeRomFileColumn();
_romFilesList.HandleCreated += (_, _) => ResizeRomFileColumn();
        var scrapeSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 6, Panel1MinSize = 0, Panel2MinSize = 0, FixedPanel = FixedPanel.Panel1 };
        scrapeSplit.Panel1.Controls.Add(_romFilesList);
        scrapeSplit.Panel2.Controls.Add(_scrapeResultsPanel);
        ConfigureSplitterInitialRatio(scrapeSplit, 0.40);
        gamePage.Controls.Add(scrapeSplit);
        gamePage.Controls.Add(romFooter);
        gamePage.Controls.Add(folderBar);
        gamePage.Controls.Add(gameActions);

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
            Text = UiText.Get("MainForm_GeminiTranslationTitle"), Dock = DockStyle.Fill, Padding = new Padding(12),
            Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold), Margin = new Padding(4)
        };
        var geminiContent = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1, RowCount = 4, Padding = new Padding(2)
        };
        for (var i = 0; i < 4; i++) geminiContent.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Keep the API key label and textbox in one compact, fixed-height row.
        var geminiFields = new TableLayoutPanel
        {
            Dock = DockStyle.Top, Height = 46, ColumnCount = 2, RowCount = 1,
            Padding = new Padding(2, 0, 2, 0), Margin = Padding.Empty
        };
        geminiFields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        geminiFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        geminiFields.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _geminiKeyBox.Dock = DockStyle.Fill;
        _geminiKeyBox.Margin = new Padding(0, 6, 0, 6);
        _geminiKeyBox.MinimumSize = new Size(180, 28);
        geminiFields.Controls.Add(new Label
        {
            Text = UiText.Get("Legacy_0686"), AutoSize = true, Anchor = AnchorStyles.Left,
            Margin = new Padding(0), Padding = new Padding(0)
        }, 0, 0);
        geminiFields.Controls.Add(_geminiKeyBox, 1, 0);

        var translationLanguageRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, MinimumSize = new Size(0, 48), Height = 48,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false, Padding = new Padding(2, 7, 0, 8), Margin = Padding.Empty
        };
        translationLanguageRow.Controls.Add(new Label
        {            Text = UiText.Get("Legacy_0549"), AutoSize = true, Margin = new Padding(0, 5, 8, 0)
        });
        _translationLanguageBox.Items.AddRange(new object[]
        {
            UiText.Get("Legacy_0550"), UiText.Get("Legacy_0551"), "English", UiText.Get("Legacy_0552"), "한국어", "Español", "Français", "Deutsch", "Português", "Русский", "العربية", "हिन्दी", "ไทย", "Tiếng Việt", "Bahasa Indonesia", "Türkçe", "Italiano", "Nederlands", "Polski", "Українська", "Svenska", "Ελληνικά", "עברית"
        });
        _translationLanguageBox.Format += (_, e) => { if (e.ListItem is string value) e.Value = UiText.Normalize(value); };
        _translationLanguageBox.Margin = new Padding(0, 1, 0, 2);
        _translationLanguageBox.IntegralHeight = false;
        translationLanguageRow.Controls.Add(_translationLanguageBox);
        var geminiActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false, Padding = new Padding(0, 3, 0, 0), Margin = Padding.Empty
        };
        geminiActions.Controls.Add(CreateActionButton(UiText.Get("Button_SaveApiSettings"), async () => await SaveGeminiSettingsAsync()));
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
        geminiContent.Controls.Add(geminiFields, 0, 0);
        geminiContent.Controls.Add(translationLanguageRow, 0, 1);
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
            if (_isSwitchingScrapeProvider) return;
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


    private static DialogResult ShowMessage(IWin32Window? owner, string text) =>
        LocalizedMessageBox.Show(owner, text, "Game Metadata Manager",
            MessageBoxButtons.OK, MessageBoxIcon.None);

    private static DialogResult ShowMessage(IWin32Window? owner, string text, string caption,
        MessageBoxButtons buttons, MessageBoxIcon icon) =>
        LocalizedMessageBox.Show(owner, text, caption, buttons, icon);

    private static DialogResult ShowMessage(IWin32Window? owner, string text, string caption,
        MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton) =>
        LocalizedMessageBox.Show(owner, text, caption, buttons, icon, defaultButton);

    private sealed class LocalizedLabel : Label
    {
        [AllowNull]
        public override string Text
        {
            get => base.Text ?? string.Empty;
            set => base.Text = UiText.Normalize(value);
        }
    }

    private sealed class LocalizedStatusLabel : ToolStripStatusLabel
    {
        public LocalizedStatusLabel(string text) : base(text) { }

        [AllowNull]
        public override string Text
        {
            get => base.Text ?? string.Empty;
            set => base.Text = UiText.Normalize(value);
        }
    }

    private void Log(string message)
    {
        message = UiText.Normalize(message);
        if (IsDisposed) return;
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        if (_runtimeLog.InvokeRequired)
        {
            try { _runtimeLog.BeginInvoke(new Action(() => Log(message))); } catch (InvalidOperationException) { }
            return;
        }
        _runtimeLog.AppendText(line + Environment.NewLine);
    }

    private static Button CreateActionButton(string text, Func<Task> action)
    {
        var button = new Button
        {
            Text = text, AutoSize = true, Height = 36, MinimumSize = new Size(124, 36),
            Margin = new Padding(5, 4, 5, 4), Padding = new Padding(12, 0, 12, 0),
            FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(226, 232, 240),
            ForeColor = Color.FromArgb(51, 65, 85), Font = new Font("Microsoft YaHei UI", 9F), Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = 0;
        button.Click += async (_, _) =>
        {
            try { await action(); }
            catch (Exception ex) { if (button.FindForm() is MainForm main) main.Log(UiText.Get("Legacy_0561") + ex.Message); ShowMessage(button.FindForm(), ex.Message, UiText.Get("Legacy_0562"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        return button;
    }

    private static Control CreateFeatureCard(string title, string description, string buttonText, Func<Task> action)
    {
        var card = new GroupBox
        {
            Text = title, Dock = DockStyle.Fill, Margin = new Padding(8), Padding = new Padding(12),
            Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold)
        };
        var label = new Label
        {
            Text = description, Dock = DockStyle.Fill, Font = new Font("Microsoft YaHei UI", 9F),
            ForeColor = Color.FromArgb(71, 85, 105), Padding = new Padding(4, 8, 4, 4)
        };
        var button = CreateActionButton(buttonText, action);
        button.Dock = DockStyle.Bottom;
        button.Width = 150;
        card.Controls.Add(label);
        card.Controls.Add(button);
        return card;
    }

    private async Task SaveNetworkSettingsInlineAsync()
    {
        var portText = _networkProxyPort.Text.Trim();
        if (!string.IsNullOrWhiteSpace(portText) &&
            (!int.TryParse(portText, out var parsedPort) || parsedPort is < 1 or > 65535))
        {
            ShowMessage(this, UiText.Get("Legacy_0042"), UiText.Get("Legacy_0563"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var settings = await _settingsStore.LoadAsync();
        var selectedLanguage = _uiLanguageBox.SelectedIndex switch { 1 => "zh-TW", 2 => "en", _ => "zh-CN" };
        var languageChanged = !string.Equals(settings.UiLanguage, selectedLanguage, StringComparison.OrdinalIgnoreCase);
        settings.UiLanguage = selectedLanguage;
        settings.ProxyType = _networkProxyType.SelectedItem?.ToString() switch
        {
            "NONE" => "NONE",
            "HTTPS" => "HTTPS",
            "SOCKS5" => "SOCKS5",
            _ => "HTTP"
        };
        settings.ProxyAddress = _networkProxyAddress.Text.Trim();
        settings.ProxyPort = int.TryParse(portText, out var port) ? port : 0;
        settings.ProxyUsername = _networkProxyUsername.Text.Trim();
        settings.ProxyPassword = _networkProxyPassword.Text;
        await _settingsStore.SaveAsync(settings);
        ApplyNetworkSettingsToOpenPanels(settings);
        Log(UiText.Get("Log_SettingsSaved"));
        _statusLabel.Text = UiText.Get("Status_SettingsSaved");
        if (languageChanged)
        {
            if (ShowMessage(this, UiText.Get("Prompt_LanguageRestart"),
                    UiText.Get("Dialog_LanguageRestartTitle"), MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question, MessageBoxDefaultButton.Button1) == DialogResult.Yes)
            {
                var executablePath = Environment.ProcessPath ?? Application.ExecutablePath;
                Process.Start(new ProcessStartInfo(executablePath) { UseShellExecute = true });
                Application.Exit();
            }
            else
            {
                Log(UiText.Get("Legacy_0387"));
                _statusLabel.Text = UiText.Get("Legacy_0043");
            }
        }
    }

    private void ApplyNetworkSettingsToOpenPanels(AppSettings settings)
    {        if (_sourceSettingsHost?.Controls.Count > 0 &&
            _sourceSettingsHost.Controls[0] is SourceSettingsForm sourceSettings)
        {
            sourceSettings.ApplyNetworkSettings(settings);
        }
    }

    private async Task OpenNetworkSettingsAsync()
    {
        try
        {
            var settings = await _settingsStore.LoadAsync();
            using var dialog = new NetworkSettingsForm(settings);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await _settingsStore.SaveAsync(settings);
            ApplyNetworkSettingsToOpenPanels(settings);
            _statusLabel.Text = UiText.Get("Legacy_0565");
        }
        catch (Exception ex)
        {
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0566"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task SaveSourceSettingsAsync()
    {
        if (_sourceSettingsHost?.Controls.Count == 0 ||
            _sourceSettingsHost?.Controls[0] is not SourceSettingsForm settingsPanel)
            return;

        settingsPanel.SaveChanges();
        var selectedSource = _providerList?.SelectedItems.Count > 0 &&
            _providerList.SelectedItems[0].Tag is SourceProviderInfo source && source.IsAvailable
                ? source.Name : "ScreenScraper";
        settingsPanel.Settings.LastSelectedMetadataSource = selectedSource;
        await _settingsStore.SaveAsync(settingsPanel.Settings);
    }

    private static bool IsProviderSupportedOnPlatform(string provider, string platformId)
    {
        if (string.IsNullOrWhiteSpace(platformId)) return true;
        return provider switch
        {
            "GameTDB" => platformId is "nds" or "3ds" or "wii" or "gc",
            "ArcadeDB" => platformId is "arcade",
            "GitHub Raw" => ArtworkSourceClient.SupportsLibretroPlatform(platformId),
            "Steam" or "GOG" => platformId is "dos" or "scummvm" or "windows",
            _ => true
        };
    }

    private void RefreshScrapeProviderChoices()
    {
        if (_scrapeProviderBox.IsDisposed) return;
        var platformId = ResolvePlatformId(_platformBox.Text) ?? _directoryScrapePlatformId;
        var available = SourceProviderCatalog.Available
            .Where(source => IsProviderSupportedOnPlatform(source.Name, platformId))
            .Select(source => source.Name).ToArray();
        var previous = _scrapeProviderBox.SelectedItem?.ToString();
        _scrapeProviderBox.BeginUpdate();
        try
        {
            _scrapeProviderBox.Items.Clear();
            _scrapeProviderBox.Items.AddRange(available.Cast<object>().ToArray());
            var selectedIndex = previous is null ? -1 : Array.FindIndex(available,
                provider => provider.Equals(previous, StringComparison.OrdinalIgnoreCase));
            _scrapeProviderBox.SelectedIndex = selectedIndex >= 0 ? selectedIndex : 0;
        }
        finally { _scrapeProviderBox.EndUpdate(); }
    }

    private async Task LoadSettingsAsync()
    {
        var settings = await _settingsStore.LoadAsync();
        _uiLanguageBox.SelectedIndex = settings.UiLanguage switch { "zh-TW" => 1, "en" => 2, _ => 0 };
        _translationLanguageBox.SelectedIndex = settings.TranslationTargetLanguage switch
        {
            "zh-TW" => 1, "en" => 2, "ja" => 3, "ko" => 4,
            "es" => 5, "fr" => 6, "de" => 7, "pt" => 8, "ru" => 9,
            "ar" => 10, "hi" => 11, "th" => 12, "vi" => 13, "id" => 14,
            "tr" => 15, "it" => 16, "nl" => 17, "pl" => 18, "uk" => 19,
            "sv" => 20, "el" => 21, "he" => 22, _ => 0
        };
        if (_providerList is not null)
        {
            var selectedProvider = _providerList.Items.Cast<ListViewItem>()
                .FirstOrDefault(item => item.Tag is SourceProviderInfo source &&
                    source.IsAvailable && source.Name.Equals(settings.LastSelectedMetadataSource,
                        StringComparison.OrdinalIgnoreCase))
                ?? _providerList.Items.Cast<ListViewItem>()
                    .First(item => item.Tag is SourceProviderInfo source && source.Name == "ScreenScraper");
            selectedProvider.Selected = true;
            selectedProvider.Focused = true;
            RefreshScrapeProviderChoices();
        }
        if (_sourceSettingsHost is not null && _sourceSettingsHost.Controls.Count == 0)
        {
            var sourcePanel = new SourceSettingsForm(settings) { Dock = DockStyle.Fill };
            _sourceSettingsHost.Controls.Add(sourcePanel);
            sourcePanel.SelectProvider(_providerList?.SelectedItems.Count > 0 ? _providerList.SelectedItems[0].Text : "ScreenScraper");
        }
        Log(UiText.Get("Legacy_0567") + AppPaths.SettingsFilePath);
        Log(UiText.Get("Legacy_0568") + (string.IsNullOrWhiteSpace(settings.LastRomFolder) ? UiText.Get("Legacy_0569") : settings.LastRomFolder));
        var restoreLastFolder = !string.IsNullOrWhiteSpace(settings.LastRomFolder) &&
            Directory.Exists(settings.LastRomFolder);
        if (restoreLastFolder)
        {
            _currentFolder = Path.GetFullPath(settings.LastRomFolder);
            _romRootFolder = _currentFolder;
            _folderLabel.Text = _currentFolder;
        }
        _networkProxyType.SelectedItem = settings.ProxyType.ToUpperInvariant() switch
        {
            "NONE" or "DIRECT" => "NONE",
            "HTTPS" => "HTTPS",
            "SOCKS5" => "SOCKS5",
            _ => "HTTP"
        };
        _networkProxyAddress.Text = settings.ProxyAddress;
        _networkProxyPort.Text = settings.ProxyPort > 0 ? settings.ProxyPort.ToString() : "";
        _networkProxyUsername.Text = settings.ProxyUsername;
        _networkProxyPassword.Text = settings.ProxyPassword;
        if (settings.ApiCredentials.TryGetValue("Gemini.ApiKey", out var geminiKey))
            _geminiKeyBox.Text = geminiKey;
        if (!string.IsNullOrEmpty(settings.LastPlatformId))
        {
            var savedPlatform = PlatformDefinition.All.FirstOrDefault(p => p.Id.Equals(settings.LastPlatformId, StringComparison.OrdinalIgnoreCase));
            if (savedPlatform is not null)
            {
                _platformBox.SelectedItem = _platformBox.Items.Cast<PlatformChoice>()
                    .FirstOrDefault(choice => choice.Id.Equals(savedPlatform.Id, StringComparison.OrdinalIgnoreCase));
                _directoryScrapePlatformId = savedPlatform.Id;
            }
        }

        if (restoreLastFolder)
        {
            Log(UiText.Get("Legacy_0098") + _currentFolder);
            await ScanAsync();
        }
        else
        {
            _currentFolder = "";
            _romRootFolder = "";
            _folderLabel.Text = UiText.Get("Runtime_FolderNotSelected");
            Log(UiText.Get("Legacy_0099"));
        }
    }

    private async Task ChooseFolderAndScanAsync()
    {
        using var dialog = new FolderBrowserDialog { Description = UiText.Get("Legacy_0040"), UseDescriptionForTitle = true };
        if (Directory.Exists(_currentFolder)) dialog.SelectedPath = _currentFolder;
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _currentFolder = Path.GetFullPath(dialog.SelectedPath);
        _romRootFolder = _currentFolder;
        // Persist the folder immediately, before scanning. This prevents a failed,
        // cancelled, or interrupted scan from losing the user's latest selection.
        try
        {
            await _settingsStore.SaveLastRomFolderAsync(_currentFolder);
        }
        catch (Exception ex)
        {
            Log(UiText.Format("Runtime_SaveLastRomFolderFailed", ex.Message));
            ShowMessage(this, UiText.Format("Runtime_SaveLastRomFolderFailed", ex.Message),
                UiText.Get("Runtime_SaveSettingsFailedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        _directoryScrapePlatformId = "";
        _platformBox.SelectedIndex = 0;
        SetCurrentGamelistPath("");
        _folderLabel.Text = _currentFolder;
        Log(UiText.Get("Dialog_SelectRomFolderTitle") + _currentFolder);
        await ScanAsync();
    }

    private static readonly IReadOnlyDictionary<string, string> PlatformAliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["FC"] = "fc",
            ["Famicom"] = "fc",
            ["Nintendo FC"] = "fc",
            ["NES"] = "fc",
            ["SFC"] = "sfc",
            ["Super NES"] = "sfc",
            ["Super Famicom"] = "sfc",
            ["Super Nintendo"] = "sfc",
            ["Mega-CD"] = "megacd",
            ["Mega CD"] = "megacd",
            ["Sega CD"] = "megacd",
            ["Sega 32X"] = "megadrive32x",
            ["32X"] = "megadrive32x",
            ["Symbian"] = "symbian",
            ["DOSBox"] = "dos",
            ["PC DOS"] = "dos",
            ["PC Windows"] = "windows",
            ["Windows PC"] = "windows",
            ["MD"] = "megadrive",
            ["GENESIS"] = "megadrive",
            ["MegaDrive"] = "megadrive",
            ["Mega Drive"] = "megadrive",
            ["Sega Mega Drive"] = "megadrive",
            ["Sega Genesis"] = "megadrive",
            ["PS"] = "ps",
            ["PSX"] = "ps",
            ["PlayStation"] = "ps",
            ["PSV"] = "psvita",
            ["PS Vita"] = "psvita",
            ["Game Watch"] = "gameandwatch",
            ["Game & Watch"] = "gameandwatch",
            ["Lynx"] = "atarilynx",
            ["Atari Lynx"] = "atarilynx",
            ["N-Gage"] = "symbian",
            ["Nokia N-Gage"] = "symbian",
            ["Neo Geo Pocket"] = "ngp",
            ["NeoGeo Pocket"] = "ngp",
            ["Neo Geo Pocket Color"] = "ngpc",
            ["NeoGeo Pocket Color"] = "ngpc",
            ["WonderSwan"] = "wonderswan",
            ["WonderSwan Color"] = "wonderswancolor",
            ["Bandai WonderSwan"] = "wonderswan",
            ["Bandai WonderSwan Color"] = "wonderswancolor",
            ["ScummVM"] = "scummvm",
            ["TIC-80"] = "tic80",
            ["PrBoom"] = "prboom"
        };

    private static string? ResolvePlatformId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals(UiText.Normalize(UiText.Get("Legacy_0533")), StringComparison.OrdinalIgnoreCase)) return null;
        var trimmed = value.Trim();
        if (PlatformAliases.TryGetValue(trimmed, out var aliasId)) return aliasId;
        if (EsDeSystemCatalog.TryResolvePlatformId(trimmed, out var esdePlatformId) &&
            PlatformDefinition.All.Any(platform => platform.Id.Equals(esdePlatformId, StringComparison.OrdinalIgnoreCase)))
            return esdePlatformId;
        var match = PlatformDefinition.All.FirstOrDefault(platform =>
            platform.Id.Equals(trimmed, StringComparison.OrdinalIgnoreCase) ||
            platform.DisplayName.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
        return match?.Id;
    }

    private static bool HasScreenScraperMemberAccount(AppSettings settings)
    {
        var hasUserName = settings.ApiCredentials.TryGetValue("ScreenScraper.UserName", out var userName) &&
            !string.IsNullOrWhiteSpace(userName);
        var hasPassword = settings.ApiCredentials.TryGetValue("ScreenScraper.UserPassword", out var userPassword) &&
            !string.IsNullOrWhiteSpace(userPassword);
        if (hasUserName != hasPassword)
            throw new InvalidOperationException(UiText.Get("Legacy_0388"));
        return hasUserName && hasPassword;
    }

    private string GetScrapePlatformId(GameMetadata game)
    {
        // Arcade ROM collections can be stored in separate folders (cps1, mame,
        // fbneo, neogeo, etc.), but all metadata providers must query them as arcade.
        if (TryGetArcadeRomFolderName(_currentFolder, out _))
            return "arcade";

        var selected = ResolvePlatformId(_platformBox.Text);
        var id = selected ?? (string.IsNullOrWhiteSpace(_directoryScrapePlatformId) ? game.PlatformId : _directoryScrapePlatformId);
        return PlatformDefinition.All.Any(platform => platform.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ? id : "";
    }

    private string GetGameDataFolderName(string? fallbackPlatformId = null)
    {
        // Keep the user's arcade collection folder name as the local data namespace,
        // while provider lookups continue to use the unified "arcade" platform ID.
        if (TryGetArcadeRomFolderName(_romRootFolder, out var arcadeFolderName))
            return arcadeFolderName;

        if (PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase)))
            return _directoryScrapePlatformId;

        if (!string.IsNullOrWhiteSpace(fallbackPlatformId) &&
            PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(fallbackPlatformId, StringComparison.OrdinalIgnoreCase)))
            return fallbackPlatformId;

        return string.IsNullOrWhiteSpace(fallbackPlatformId) ? "" : fallbackPlatformId;
    }

    private static string NormalizeRomPathForComparison(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return path.Replace('\\', '/').TrimStart('.', '/');
        }
    }

    private string GetGameRomDisplayPath(GameMetadata game)
    {
        var romPath = game.RomPath;
        if (string.IsNullOrWhiteSpace(romPath))
            romPath = game.FileName;

        string relativePath;
        if (!string.IsNullOrWhiteSpace(_romRootFolder) && Path.IsPathRooted(romPath))
        {
            try
            {
                var root = Path.GetFullPath(_romRootFolder);
                var fullRomPath = Path.GetFullPath(romPath);
                relativePath = Path.GetRelativePath(root, fullRomPath);
                if (Path.IsPathRooted(relativePath) ||
                    relativePath.Equals("..", StringComparison.Ordinal) ||
                    relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                    relativePath.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                    relativePath = game.FileName;
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
            {
                relativePath = game.FileName;
            }
        }
        else if (!Path.IsPathRooted(romPath))
        {
            relativePath = romPath;
        }
        else
        {
            relativePath = game.FileName;
        }

        relativePath = relativePath.Replace('/', '\\');
        if (relativePath.StartsWith(".\\", StringComparison.Ordinal))
            return relativePath;
        return ".\\" + relativePath.TrimStart('\\');
    }

    private string GetGameListDisplayName(GameMetadata game)
    {
        var name = game.Name ?? "";
        var romPath = game.RomPath;
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(romPath))
            return name;

        try
        {
            var normalizedPath = romPath.Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar);
            var parentName = Path.GetFileName(Path.GetDirectoryName(normalizedPath) ?? "");
            if (!string.IsNullOrWhiteSpace(parentName))
            {
                var suffix = " (" + parentName + ")";
                if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return name[..^suffix.Length];
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            // Keep the provider's original title if the ROM path cannot be parsed.
        }

        return name;
    }

    private string GetGameRomRelativeDirectory(GameMetadata game)
    {
        if (string.IsNullOrWhiteSpace(_romRootFolder) || string.IsNullOrWhiteSpace(game.RomPath))
            return "";

        try
        {
            var root = Path.GetFullPath(_romRootFolder);
            var romPath = Path.GetFullPath(game.RomPath);
            var relative = Path.GetRelativePath(root, romPath);
            if (Path.IsPathRooted(relative) ||
                relative.Equals("..", StringComparison.Ordinal) ||
                relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                return "";

            return Path.GetDirectoryName(relative) ?? "";
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return "";
        }
    }

    private int _platformSelectionVersion;

    private async Task ApplySelectedPlatformToGamesAsync()
    {
        var platformId = ResolvePlatformId(_platformBox.Text);
        if (platformId is null || _games.Count == 0 ||
            _directoryScrapePlatformId.Equals(platformId, StringComparison.OrdinalIgnoreCase))
            return;

        var version = ++_platformSelectionVersion;
        _directoryScrapePlatformId = platformId;
        foreach (var game in _games)
            game.PlatformId = platformId;

        SetLocalizationPlatform(platformId);
        var targetPath = AppPaths.GetGamelistPath(GetGameDataFolderName(platformId), GetActiveMetadataProvider());
        SetCurrentGamelistPath(targetPath);

        if (File.Exists(targetPath))
        {
            try
            {
                var previousGames = _games
                    .Select(game => (Game: game, Key: NormalizeRomPathForComparison(game.RomPath)))
                    .Where(item => item.Key.Length > 0)
                    .GroupBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                    .Where(group => group.Count() == 1)
                    .ToDictionary(group => group.Key, group => group.Single().Game,
                        StringComparer.OrdinalIgnoreCase);
                var loaded = await _xmlStore.LoadAsync(targetPath, romRootPath: _romRootFolder);
                if (version != _platformSelectionVersion ||
                    !string.Equals(ResolvePlatformId(_platformBox.Text), platformId, StringComparison.OrdinalIgnoreCase))
                    return;

                foreach (var game in loaded)
                {
                    game.PlatformId = platformId;
                    var key = NormalizeRomPathForComparison(game.RomPath);
                    if (previousGames.TryGetValue(key, out var previous))
                    {
                        // Workspace gamelists are stored under GameData/<platform>,
                        // but their ROM paths are relative to the selected ROM root.
                        // Reattach the freshly scanned absolute path and file details
                        // before replacing the scanned game objects.
                        game.RomPath = previous.RomPath;
                        game.FileName = previous.FileName;
                        game.FileSizeBytes = previous.FileSizeBytes;
                        game.ScreenScraperGameId = previous.ScreenScraperGameId;
                        game.ScreenScraperSystemId = previous.ScreenScraperSystemId;
                        game.Source = previous.Source;
                    }
                }

        _games.Clear();
                _games.AddRange(loaded);
                _originalMetadataValues.Clear();
                _romFilesList.BeginUpdate();
                try
                {
                    _romFilesList.Items.Clear();
                    foreach (var game in GetGamesInDisplayOrder())
                        _romFilesList.Items.Add(new ListViewItem(GetGameRomDisplayPath(game)) { Tag = game, Checked = true });
                }
                finally { _romFilesList.EndUpdate(); }

                RefreshGameRows();
                Log(UiText.Format("MainForm_Message_003", platformId, loaded.Count, targetPath));
                _statusLabel.Text = UiText.Format("MainForm_Message_004", platformId, loaded.Count);
            }
            catch (Exception ex)
            {
                Log(UiText.Format("MainForm_Message_005", targetPath, ex.Message));
                ShowMessage(this, ex.Message, UiText.Get("Legacy_0690"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        else
        {
            RefreshGameRows();
            Log(UiText.Format("MainForm_Message_006", platformId, targetPath));
            _statusLabel.Text = UiText.Format("MainForm_Message_007", platformId);
        }

        var settings = await _settingsStore.LoadAsync();
        settings.LastPlatformId = platformId;
        await _settingsStore.SaveAsync(settings);
    }

    private string GetActiveMetadataProvider()
    {
        var provider = _scrapeProviderBox.SelectedItem?.ToString();
        return !string.IsNullOrWhiteSpace(provider) && SourceProviderCatalog.IsAvailable(provider)
            ? provider
            : "ScreenScraper";
    }

    private bool EnsureScrapePlatformSelected(IEnumerable<GameMetadata> games)
    {
        if (games.All(game => !string.IsNullOrWhiteSpace(GetScrapePlatformId(game)))) return true;
        ShowMessage(this, UiText.Get("Legacy_0102"), UiText.Get("Legacy_0571"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        _tabs.SelectedIndex = 0;
        _platformBox.Focus();
        return false;
    }

    private static readonly HashSet<string> ArcadeRomFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        // Names are normalized (letters/digits only) before lookup.
        "arcade", "atomiswave", "consolearcade", "cps", "cps1", "cps2", "cps3",
        "fba", "fbneo", "fbalpha", "finalburnalpha", "finalburnneo", "mame",
        "mameadvmame", "model2", "model3", "naomi", "naomi2", "naomigd",
        "neogeo", "pcarcade", "stv", "triforce", "typex", "hbmame", "raine"
    };

    private static bool TryGetArcadeRomFolderName(string folder, out string folderName)
    {
        folderName = "";
        if (string.IsNullOrWhiteSpace(folder)) return false;

        string current;
        try { current = Path.GetFullPath(folder); }
        catch { return false; }

        while (!string.IsNullOrWhiteSpace(current))
        {
            var candidate = Path.GetFileName(Path.TrimEndingDirectorySeparator(current));
            var normalized = new string(candidate.Where(char.IsLetterOrDigit).ToArray());
            if (ArcadeRomFolderNames.Contains(normalized) ||
                normalized.StartsWith("mame", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("fbneo", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("fbalpha", StringComparison.OrdinalIgnoreCase))
            {
                folderName = candidate;
                return true;
            }

            var parent = Directory.GetParent(current)?.FullName;
            if (string.IsNullOrWhiteSpace(parent) ||
                parent.Equals(current, StringComparison.OrdinalIgnoreCase))
                break;
            current = parent;
        }

        return false;
    }

    private static string? InferPlatformIdFromFolderName(string folder)
    {
        if (TryGetArcadeRomFolderName(folder, out _))
            return "arcade";

        var folderName = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        var normalized = new string(folderName.Where(char.IsLetterOrDigit).ToArray());
        var alias = PlatformAliases.FirstOrDefault(pair =>
            new string(pair.Key.Where(char.IsLetterOrDigit).ToArray())
                .Equals(normalized, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(alias.Value)) return alias.Value;
        if (EsDeSystemCatalog.TryResolvePlatformId(folderName, out var esdePlatformId) &&
            PlatformDefinition.All.Any(platform => platform.Id.Equals(esdePlatformId, StringComparison.OrdinalIgnoreCase)))
            return esdePlatformId;
        var match = PlatformDefinition.All.FirstOrDefault(platform =>
            platform.Id.Equals(folderName, StringComparison.OrdinalIgnoreCase) ||
            new string(platform.DisplayName.Where(char.IsLetterOrDigit).ToArray())
                .Equals(normalized, StringComparison.OrdinalIgnoreCase));
        return match?.Id;
    }

    private async Task ScanAsync()
    {
        if (string.IsNullOrWhiteSpace(_currentFolder)) return;
        SetBusy(true, UiText.Get("Legacy_0693"));
        // Scrape operations reuse this ToolStripProgressBar with task-specific maxima.
        // ROM scanning reports a percentage (0-100), so restore its full range before
        // receiving progress updates from RomScanner.
        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = 100;
        _progressBar.Value = 0;
        _games.Clear();
        _gamesList.Items.Clear();
        _romFilesList.Items.Clear();
        try
        {
            var isArcadeRomFolder = TryGetArcadeRomFolderName(_currentFolder, out _);
            var requestedPlatformId = isArcadeRomFolder ? "arcade" : ResolvePlatformId(_platformBox.Text);
            var folderPlatformId = InferPlatformIdFromFolderName(_currentFolder);
            var progress = new Progress<int>(value =>
                _progressBar.Value = Math.Clamp(value, _progressBar.Minimum, _progressBar.Maximum));
            // Scan all supported extensions first. Per-ROM platform detection remains intact;
            // the directory platform is used only for ScreenScraper system resolution.
            var found = await _scanner.ScanAsync(_currentFolder, null, progress);
            // A manually selected directory platform must also be assigned to ambiguous
            // extensions (for example .bin/.iso/.zip) so platform-specific name tables work.
            if (!string.IsNullOrWhiteSpace(requestedPlatformId))
            {
                foreach (var game in found)
                    if (string.IsNullOrWhiteSpace(game.PlatformId) ||
                        game.PlatformId.Equals("unknown", StringComparison.OrdinalIgnoreCase))
                        game.PlatformId = requestedPlatformId;
            }
            if (isArcadeRomFolder)
            {
                // The folder determines the collection type. Do not let .zip-based
                // per-ROM detection split Neo Geo or CPS titles into separate systems.
                foreach (var game in found)
                    game.PlatformId = "arcade";
            }
            var detectedPlatform = found.Where(game => !string.IsNullOrWhiteSpace(game.PlatformId) && game.PlatformId != "unknown")
                .GroupBy(game => game.PlatformId, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(group => group.Count()).FirstOrDefault()?.Key;
            var previouslySelectedPlatform = PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase))
                ? _directoryScrapePlatformId : null;
            _directoryScrapePlatformId = isArcadeRomFolder
                ? "arcade"
                : requestedPlatformId ?? folderPlatformId ?? detectedPlatform ?? previouslySelectedPlatform ?? "";
            if (isArcadeRomFolder ||
                _platformBox.SelectedItem is not PlatformChoice currentPlatform || string.IsNullOrWhiteSpace(currentPlatform.Id))
            {
                var detectedChoice = _platformBox.Items.Cast<PlatformChoice>()
                    .FirstOrDefault(choice => choice.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase));
                _platformBox.SelectedItem = detectedChoice ?? _platformBox.Items[0];
            }
            Log(UiText.Get("Legacy_0572") + (string.IsNullOrWhiteSpace(_directoryScrapePlatformId) ? UiText.Get("Runtime_PlatformUndetermined") : _directoryScrapePlatformId));
            _games.AddRange(found);

            // Keep the localization page bound to the same scanned game set and
            // restore its platform choice even when the selected item did not change.
            SetLocalizationPlatform(_directoryScrapePlatformId);
            ApplyLocalizationPlatformSelection();

            SetCurrentGamelistPath(PlatformDefinition.All.Any(platform => platform.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase))
                ? AppPaths.GetGamelistPath(GetGameDataFolderName(_directoryScrapePlatformId), GetActiveMetadataProvider()) : "");
            var imported = 0;
            if (!string.IsNullOrWhiteSpace(_currentGamelistPath) && File.Exists(_currentGamelistPath))
            {
                var unmatchedRomPaths = new List<string>();
                imported = await _xmlStore.ImportAsync(_currentGamelistPath, _games,
                    romRootPath: _romRootFolder, unmatchedRomPaths: unmatchedRomPaths);
                Log(UiText.Format("MainForm_Message_008", imported));
                LogUnmatchedGamelistRomPaths("startup import", unmatchedRomPaths);
            }
            else if (!string.IsNullOrWhiteSpace(_currentGamelistPath))
            {
                var provider = GetActiveMetadataProvider();
                SetCurrentGamelistPath("");
                // Restoring a ROM folder at startup should not interrupt the user
                // with an informational dialog when this provider has no gamelist yet.
                // Keep the explanation in the runtime log and show the empty-file state in the UI.
                Log(UiText.Format("MainForm_Message_086", provider));
            }
            if (PlatformDefinition.All.Any(platform => platform.Id.Equals(
                    _directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase)))
            RefreshGameRows();
            foreach (var game in GetGamesInDisplayOrder())
            {
                var item = new ListViewItem(GetGameRomDisplayPath(game)) { Tag = game, Checked = true };
                _romFilesList.Items.Add(item);
            }
            Log(UiText.Get("Legacy_0694") + _games.Count + UiText.Get("Legacy_0695") + (string.IsNullOrWhiteSpace(_currentGamelistPath) ? UiText.Get("Legacy_0573") : _currentGamelistPath));
            if (string.IsNullOrWhiteSpace(_directoryScrapePlatformId) && _games.Count > 0)
            {
                _statusLabel.Text = UiText.Get("Legacy_0103");
                ShowMessage(this, UiText.Get("Legacy_0104"), UiText.Get("Legacy_0574"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                _platformBox.Focus();
            }
            _statusLabel.Text = UiText.Format("MainForm_Message_009", _games.Count);
            try
            {
                await _settingsStore.SaveLastRomFolderAsync(_currentFolder, _directoryScrapePlatformId);
            }
            catch (Exception ex)
            {
                Log(UiText.Format("Runtime_SaveLastRomFolderFailed", ex.Message));
            }
        }
        catch (Exception ex) { ShowMessage(this, ex.Message, UiText.Get("Legacy_0575"), MessageBoxButtons.OK, MessageBoxIcon.Error); _statusLabel.Text = UiText.Get("Legacy_0575"); }
        finally { SetBusy(false); }
    }

    private async Task ApplyRomNameCnAsync()
    {
        if (_games.Count == 0)
        {
            ShowMessage(this, UiText.Get("RomNameCN_NoGames_Prompt"), UiText.Get("RomNameCN_NoGames_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Imported gamelists can have an unrecognised XML folder name. Resolve that
        // case from the explicit UI choice, the directory choice, or a single
        // unambiguous platform already detected in the scanned ROM set.
        var selectedPlatformId = ResolvePlatformId(_localizationPlatformBox.Text);
        var directoryPlatformId = PlatformDefinition.All.Any(p =>
            p.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase))
            ? _directoryScrapePlatformId : null;
        var knownPlatforms = _games.Select(g => g.PlatformId)
            .Where(id => !string.IsNullOrWhiteSpace(id) && !id.Equals("unknown", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var inferredFolderPlatformId = InferPlatformIdFromFolderName(_currentFolder);
        var fallbackPlatformId = selectedPlatformId ?? directoryPlatformId ??
            (knownPlatforms.Length == 1 ? knownPlatforms[0] : null) ?? inferredFolderPlatformId;

        var unknownGames = _games.Where(g => string.IsNullOrWhiteSpace(g.PlatformId) ||
            g.PlatformId.Equals("unknown", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (unknownGames.Length > 0 && !string.IsNullOrWhiteSpace(fallbackPlatformId))
        {
            foreach (var game in unknownGames) game.PlatformId = fallbackPlatformId;
            Log(UiText.Format("RomNameCN_Log_AssignUnknown", unknownGames.Length, fallbackPlatformId));
        }
        else if (unknownGames.Length > 0)
        {
            ShowMessage(this,
                UiText.Format("RomNameCN_UnknownPlatform_Prompt", unknownGames.Length),
                UiText.Get("RomNameCN_UnknownPlatform_Title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _localizationPlatformBox.Focus();
            return;
        }

        SetBusy(true, UiText.Get("RomNameCN_Status_Matching"));
        try
        {
            var platformIds = _games.Select(game => game.PlatformId)
                .Where(id => !string.IsNullOrWhiteSpace(id) && !id.Equals("unknown", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            Log(UiText.Format("RomNameCN_Log_UsingLocalTables", string.Join(", ", platformIds)));
            var result = await Task.Run(() => _romNameCnStore.ApplyLocalTables(_games));
            RefreshGameRows();
            _statusLabel.Text = UiText.Format("RomNameCN_Status_Applied", result.Applied);
            var missingDetails = result.MissingPlatforms.Count == 0
                ? UiText.Get("RomNameCN_Missing_None")
                : string.Join(", ", result.MissingPlatforms.Select(id =>
                {
                    if (id == UiText.Get("Platform_Unrecognized")) return UiText.Get("RomNameCN_Missing_UnknownPlatform");
                    var csvNames = RomNameCnStore.GetCsvFileNames(id);
                    var platform = PlatformDefinition.All.FirstOrDefault(item =>
                        item.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                    return csvNames.Count > 0
                        ? UiText.Format("RomNameCN_Missing_WithFiles", string.Join(", ", csvNames), UiText.Normalize(platform?.DisplayName ?? id))
                        : UiText.Format("RomNameCN_Missing_NoTable", id);
                }));
            Log(UiText.Format("RomNameCN_Log_Result", result.Applied, result.TablesLoaded, result.TablesMissing, result.UnmatchedGames));
            var saveAnswer = ShowMessage(this, UiText.Format("RomNameCN_Result_Prompt", result.Applied, result.TablesLoaded, result.TablesMissing, result.UnmatchedGames, result.AmbiguousRows, missingDetails, AppPaths.RomNameCnDirectory),
                UiText.Get("RomNameCN_Result_Title"), MessageBoxButtons.YesNo,
                result.TablesMissing > 0 || result.AmbiguousRows > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1);
            if (saveAnswer == DialogResult.Yes)
                await SaveLocalizationGamelistAsync();
        }
        catch (Exception ex)
        {
            _statusLabel.Text = UiText.Get("RomNameCN_Status_Failed");
            Log(UiText.Get("RomNameCN_Log_Error") + ex.Message);
            ShowMessage(this, ex.Message, UiText.Get("RomNameCN_Error_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            SetBusy(false);
        }
    }


    private void SetCurrentGamelistPath(string? path)
    {
        _currentGamelistPath = path?.Trim() ?? "";
        _hasLoadedGamelistForListEditor = !string.IsNullOrWhiteSpace(_currentGamelistPath) &&
            File.Exists(_currentGamelistPath);
        var currentFileText = _hasLoadedGamelistForListEditor
            ? UiText.Get("Legacy_0570") + _currentGamelistPath
            : UiText.Get("Legacy_0570") + UiText.Get("MainForm_NoGamelistLoaded");
        _localizationPathLabel.Text = currentFileText;
        if (_listPathLabel is not null)
            _listPathLabel.Text = UiText.Format("MainForm_Message_001",
                _hasLoadedGamelistForListEditor ? _currentGamelistPath : UiText.Get("MainForm_NoGamelistLoaded"));
    }

    private void SetLocalizationPlatform(string? platformId)
    {
        var index = 0;
        if (!string.IsNullOrWhiteSpace(platformId))
        {
            for (var i = 1; i < _localizationPlatformBox.Items.Count; i++)
            {
                if (_localizationPlatformBox.Items[i] is PlatformChoice choice &&
                    choice.Id.Equals(platformId, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
        }
        _localizationPlatformBox.SelectedIndex = index;
    }

    private void ApplyLocalizationPlatformSelection()
    {
        if (_localizationPlatformBox.SelectedItem is not PlatformChoice selected ||
            string.IsNullOrWhiteSpace(selected.Id) || _games.Count == 0)
            return;

        if (TryGetArcadeRomFolderName(_currentFolder, out _) &&
            !selected.Id.Equals("arcade", StringComparison.OrdinalIgnoreCase))
        {
            SetLocalizationPlatform("arcade");
            return;
        }

        _directoryScrapePlatformId = selected.Id;
        foreach (var game in _games)
            game.PlatformId = selected.Id;

        Log(UiText.Format("MainForm_Message_010", selected.Name, selected.Id));
        _statusLabel.Text = UiText.Format("MainForm_Message_011", selected.Name);
    }

    private async Task SelectLocalizationGamelistAsync()
    {
        using var dialog = new OpenFileDialog
        {
            Title = UiText.Get("Legacy_0096"),
            Filter = UiText.Get("Legacy_0409"),
            InitialDirectory = Directory.Exists(_currentFolder) ? _currentFolder : AppPaths.GameDataDirectory,
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var loaded = await _xmlStore.LoadAsync(dialog.FileName, romRootPath: _romRootFolder);
        _games.Clear();
            _games.AddRange(loaded);
            _originalMetadataValues.Clear();
            SetCurrentGamelistPath(dialog.FileName);
            _currentFolder = Path.GetDirectoryName(dialog.FileName) ?? "";
            _folderLabel.Text = UiText.Get("Legacy_0097") + Path.GetFileName(dialog.FileName);

            var inferredPlatformId = InferPlatformIdFromFolderName(_currentFolder);
            var knownGamePlatforms = _games.Select(game => game.PlatformId)
                .Where(id => !string.IsNullOrWhiteSpace(id) && !id.Equals("unknown", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var selectedLocalizationPlatform = inferredPlatformId ??
                (knownGamePlatforms.Length == 1 ? knownGamePlatforms[0] : null);
            _directoryScrapePlatformId = selectedLocalizationPlatform ?? "";
            SetLocalizationPlatform(selectedLocalizationPlatform);
            ApplyLocalizationPlatformSelection();

            _localizationPathLabel.Text = UiText.Get("Legacy_0570") + _currentGamelistPath;
            RefreshGameRows();
            Log(UiText.Format("MainForm_Message_012", dialog.FileName, loaded.Count));
            _statusLabel.Text = UiText.Format("MainForm_Message_013", loaded.Count);
            ShowMessage(this,
                UiText.Format("MainForm_Message_014", loaded.Count),
                UiText.Get("Legacy_0579"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Log(UiText.Get("Legacy_0389") + ex.Message);
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0702"),
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task SaveGeminiSettingsAsync()
    {
        var key = _geminiKeyBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(key))
        {
            ShowMessage(this, UiText.Get("Legacy_0080"), UiText.Get("Legacy_0081"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var settings = await _settingsStore.LoadAsync();
        settings.ApiCredentials["Gemini.ApiKey"] = key;
        settings.TranslationTargetLanguage = _translationLanguageBox.SelectedIndex switch
        {
            1 => "zh-TW", 2 => "en", 3 => "ja", 4 => "ko",
            5 => "es", 6 => "fr", 7 => "de", 8 => "pt", 9 => "ru",
            10 => "ar", 11 => "hi", 12 => "th", 13 => "vi", 14 => "id",
            15 => "tr", 16 => "it", 17 => "nl", 18 => "pl", 19 => "uk",
            20 => "sv", 21 => "el", 22 => "he", _ => "zh-CN"
        };
        await _settingsStore.SaveAsync(settings);

        // Verify the encrypted DPAPI credential can be read back before reporting
        // success. Never write the API key itself to the log.
        var verifiedSettings = await _settingsStore.LoadAsync();
        if (!verifiedSettings.ApiCredentials.TryGetValue("Gemini.ApiKey", out var verifiedKey) ||
            !string.Equals(verifiedKey, key, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                UiText.Get("Legacy_0086") + Environment.NewLine + AppPaths.SettingsFilePath);
        }

        _geminiKeyBox.Text = verifiedKey;
        Log(UiText.Get("Legacy_0112"));
        Log("Gemini API Key round-trip verification succeeded; credential value was not logged.");
        _statusLabel.Text = UiText.Get("Legacy_0082");
    }

    private async Task TranslateDescriptionsAsync()
    {
        if (_games.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0083"), UiText.Get("Legacy_0576"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var settings = await _settingsStore.LoadAsync();
        var targetLanguage = settings.TranslationTargetLanguage switch
        {
            "zh-TW" => UiText.Get("Legacy_0551"), "en" => "English", "ja" => UiText.Get("Legacy_0552"),
            "ko" => "한국어", _ => UiText.Get("Legacy_0550")
        };
        var targets = _games.Where(game => !string.IsNullOrWhiteSpace(game.Description) &&
            !IsDescriptionAlreadyInTargetLanguage(game.Description, settings.TranslationTargetLanguage)).ToList();
        if (targets.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0390"), UiText.Get("Legacy_0084"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var translationCancellation = new CancellationTokenSource();
        _translationCancellation = translationCancellation;
        var cancellationToken = translationCancellation.Token;
        SetBusy(true, UiText.Get("Legacy_0085"));
        var translated = 0;
        var skipped = _games.Count(game => !string.IsNullOrWhiteSpace(game.Description) &&
            IsDescriptionAlreadyInTargetLanguage(game.Description, settings.TranslationTargetLanguage));
        var failed = new List<string>();
        try
        {
            if (!settings.ApiCredentials.TryGetValue("Gemini.ApiKey", out var apiKey) || string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException(UiText.Get("Legacy_0086"));
            var model = settings.ApiCredentials.TryGetValue("Gemini.Model", out var configuredModel)
                ? configuredModel : "gemini-3.5-flash-lite";

            Log(UiText.Format("MainForm_Message_015", targetLanguage));
            using var client = new GeminiTranslationClient(settings);
            for (var index = 0; index < targets.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var game = targets[index];
                _statusLabel.Text = UiText.Format("MainForm_Message_016", index + 1, targets.Count, game.Name);
                try
                {
                    game.Description = await client.TranslateDescriptionAsync(
                        apiKey, model, game.Name, game.Description, targetLanguage, cancellationToken);
                    game.HasLocalizedDescription = true;
                    translated++;
                    Log(UiText.Format("MainForm_Message_017", game.Name));
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    failed.Add(game.Name + "：" + ex.Message);
                    Log(UiText.Format("MainForm_Message_018", game.Name, ex.Message));
                }
                if (index + 1 < targets.Count) await Task.Delay(350, cancellationToken);
            }
            RefreshGameRows();
            _statusLabel.Text = UiText.Format("MainForm_Message_019", translated, skipped, failed.Count);
            var report = UiText.Format("MainForm_Message_020", translated, skipped, failed.Count);
            if (failed.Count > 0) report += UiText.Get("Legacy_0411") + string.Join("\r\n", failed.Take(15));
            report += UiText.Get("Legacy_0412");
            var saveAnswer = ShowMessage(this, report, UiText.Get("Legacy_0087"), MessageBoxButtons.YesNo,
                failed.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1);
            if (saveAnswer == DialogResult.Yes)
                await SaveLocalizationGamelistAsync();
        }
        catch (OperationCanceledException)
        {
            RefreshGameRows();
            _statusLabel.Text = UiText.Format("MainForm_Message_021", translated);
            Log(UiText.Format("MainForm_Message_022", translated));
            var report = UiText.Format("MainForm_Message_023", translated);
            if (translated > 0)
            {
                if (ShowMessage(this, report, UiText.Get("Legacy_0581"), MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information, MessageBoxDefaultButton.Button1) == DialogResult.Yes)
                    await SaveLocalizationGamelistAsync();
            }
            else
            {
                ShowMessage(this, report, UiText.Get("Legacy_0581"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            Log(UiText.Get("Legacy_0090") + ex.Message);
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0088"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _translationCancellation = null;
            SetBusy(false);
        }
    }

    private async Task SaveLocalizationGamelistAsync()
    {
        if (_games.Count == 0) return;

        if (string.IsNullOrWhiteSpace(_currentGamelistPath))
        {
            var platformId = _games.Select(game => game.PlatformId)
                .FirstOrDefault(id => PlatformDefinition.All.Any(platform =>
                    platform.Id.Equals(id, StringComparison.OrdinalIgnoreCase)));
            if (!string.IsNullOrWhiteSpace(platformId))
                SetCurrentGamelistPath(AppPaths.GetGamelistPath(GetGameDataFolderName(platformId), GetActiveMetadataProvider()));
        }

        if (string.IsNullOrWhiteSpace(_currentGamelistPath))
        {
            using var dialog = new SaveFileDialog
            {
                Filter = UiText.Get("Legacy_0410"),
                FileName = "gamelist.xml",
                InitialDirectory = Directory.Exists(_currentFolder) ? _currentFolder : AppPaths.GameDataDirectory
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            SetCurrentGamelistPath(dialog.FileName);
        }

        if (IsProviderGamelistPath(_currentGamelistPath) && !_games.Any(game => game.HasProviderMetadata))
        {
            ShowMessage(this, UiText.Format("ProviderGamelist_NoMetadata", GetActiveMetadataProvider()),
                UiText.Get("Dialog_SaveGamelistFailed"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            if (File.Exists(_currentGamelistPath))
            {
                var unmatchedRomPaths = new List<string>();
                var updated = await _xmlStore.UpdateLocalizationAsync(_currentGamelistPath, _games,
                    romRootPath: _romRootFolder, unmatchedRomPaths: unmatchedRomPaths);
                Log(UiText.Format("MainForm_Message_024", updated));
                LogUnmatchedGamelistRomPaths("localization save", unmatchedRomPaths);
            }
            else
            {
                await _xmlStore.ExportAsync(_currentGamelistPath, _games, romRootPath: _romRootFolder);
                Log(UiText.Get("Legacy_0391"));
            }
            SetCurrentGamelistPath(_currentGamelistPath);
            RefreshGameRows();
            _statusLabel.Text = UiText.Format("MainForm_Message_025", _games.Count);
            Log(UiText.Format("MainForm_Message_026", _currentGamelistPath, _games.Count));
            ShowMessage(this, UiText.Format("MainForm_Message_027", _currentGamelistPath),
                UiText.Get("Legacy_0582"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Log(UiText.Get("Legacy_0392") + ex.Message);
            ShowMessage(this, ex.Message, UiText.Get("Dialog_SaveGamelistFailed"),
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LogUnmatchedGamelistRomPaths(string operation, IReadOnlyCollection<string> unmatchedRomPaths)
    {
        if (unmatchedRomPaths.Count == 0) return;

        Log($"Gamelist path diagnostics ({operation}): ROM root='{_romRootFolder}', " +
            $"unmatched XML records={unmatchedRomPaths.Count}: {string.Join(" | ", unmatchedRomPaths.Take(30))}" +
            (unmatchedRomPaths.Count > 30 ? $" | ... and {unmatchedRomPaths.Count - 30} more" : ""));
    }

    private static bool IsDescriptionAlreadyInTargetLanguage(string description, string targetLanguage)
    {
        var hasCjk = description.Any(character => character >= '\u3400' && character <= '\u9FFF');
        return targetLanguage switch
        {
            "zh-CN" => hasCjk,
            "zh-TW" => hasCjk && string.Equals(UiText.ToTraditionalChinese(description), description, StringComparison.Ordinal),
            "ja" => description.Any(character => character is >= '\u3040' and <= '\u30FF'),
            "ko" => description.Any(character => character is >= '\uAC00' and <= '\uD7AF'),
            "en" => !hasCjk && description.Any(char.IsLetter),
            _ => false
        };
    }

    private async Task AdaptEsDeDescriptionsAsync()
    {
        if (string.IsNullOrWhiteSpace(_currentGamelistPath) || !File.Exists(_currentGamelistPath))
        {
            ShowMessage(this, UiText.Get("Legacy_0078"), UiText.Get("Legacy_0079"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var answer = ShowMessage(this,
            UiText.Get("Legacy_0413") +
            UiText.Get("Legacy_0414") +
            UiText.Get("Legacy_0415") +
            UiText.Get("Legacy_0416") +
            UiText.Get("Legacy_0417") +
            _currentGamelistPath,
            UiText.Get("Legacy_0706"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;

        SetBusy(true, UiText.Get("Legacy_0123"));
        try
        {
            var result = await _xmlStore.AdaptDescriptionsForEsDeAsync(_currentGamelistPath);
            if (result.Changed > 0)
            {
                await _xmlStore.ImportAsync(_currentGamelistPath, _games, romRootPath: _romRootFolder);
                RefreshGameRows();
                Log(UiText.Format("MainForm_Message_028", result.Descriptions, result.Changed));
                _statusLabel.Text = UiText.Format("MainForm_Message_029", result.Changed);
                ShowMessage(this,
                    UiText.Format("MainForm_Message_030", result.Descriptions, result.Changed),
                    UiText.Get("Legacy_0583"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                Log(UiText.Format("MainForm_Message_031", result.Descriptions));
                _statusLabel.Text = UiText.Get("Legacy_0584");
                ShowMessage(this, UiText.Format("MainForm_Message_032", result.Descriptions),
                    UiText.Get("Legacy_0585"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            Log(UiText.Get("ESDE_DescriptionCompatibilityFailedPrefix") + ex);
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0586"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }


    private async Task RestoreEsDeDescriptionsAsync()
    {
        if (string.IsNullOrWhiteSpace(_currentGamelistPath) || !File.Exists(_currentGamelistPath))
        {
            ShowMessage(this, UiText.Get("Legacy_0078"), UiText.Get("Legacy_0079"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var answer = ShowMessage(this,
            UiText.Get("Legacy_0418") +
            UiText.Get("Legacy_0419") + _currentGamelistPath,
            UiText.Get("Legacy_0122"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;

        SetBusy(true, UiText.Get("Legacy_0124"));
        try
        {
            var result = await _xmlStore.RestoreDescriptionsForEsDeAsync(_currentGamelistPath);
            if (result.Changed > 0)
            {
                await _xmlStore.ImportAsync(_currentGamelistPath, _games, romRootPath: _romRootFolder);
                RefreshGameRows();
                Log(UiText.Format("MainForm_Message_033", result.Descriptions, result.Changed));
                _statusLabel.Text = UiText.Format("MainForm_Message_034", result.Changed);
                ShowMessage(this,
                    UiText.Format("MainForm_Message_035", result.Descriptions, result.Changed),
                    UiText.Get("Legacy_0587"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                Log(UiText.Format("MainForm_Message_036", result.Descriptions));
                _statusLabel.Text = UiText.Get("Legacy_0588");
                ShowMessage(this, UiText.Format("MainForm_Message_037", result.Descriptions),
                    UiText.Get("Legacy_0589"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            Log(UiText.Get("ESDE_DescriptionRestoreFailedPrefix") + ex);
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0590"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task ApplyPlatformToAllGamesAsync()
    {
        if (_games.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0393"), UiText.Get("Legacy_0576"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (_platformBox.SelectedItem is not PlatformChoice selected ||
            string.IsNullOrWhiteSpace(selected.Id))
        {
            ShowMessage(this, UiText.Get("Legacy_0130"),
                UiText.Get("Legacy_0591"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            _platformBox.Focus();
            return;
        }

        var changed = _games.Count(game =>
            !string.Equals(game.PlatformId, selected.Id, StringComparison.OrdinalIgnoreCase));
        if (changed == 0)
        {
            ShowMessage(this, UiText.Format("MainForm_Message_038", _games.Count, selected.Name),
                UiText.Get("Legacy_0592"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var matchedRecords = _games.Count(game =>
            !string.IsNullOrWhiteSpace(game.ScreenScraperGameId) ||
            !string.IsNullOrWhiteSpace(game.ScreenScraperSystemId));
        var prompt = UiText.Format("MainForm_Message_039", _games.Count, selected.Name, selected.Id) +
            UiText.Format("MainForm_Message_040", changed);
        if (matchedRecords > 0)
            prompt += UiText.Format("MainForm_Message_041", matchedRecords);
        prompt += UiText.Get("Legacy_0420");

        if (ShowMessage(this, prompt, UiText.Get("Legacy_0593"), MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        foreach (var game in _games)
        {
            if (!string.Equals(game.PlatformId, selected.Id, StringComparison.OrdinalIgnoreCase))
            {
                game.PlatformId = selected.Id;
                game.ScreenScraperGameId = "";
                game.ScreenScraperSystemId = "";
            }
        }

        var settings = await _settingsStore.LoadAsync();
        settings.LastPlatformId = selected.Id;
        await _settingsStore.SaveAsync(settings);

        RefreshGameRows();
        _statusLabel.Text = UiText.Format("MainForm_Message_042", _games.Count, selected.Name);
        ShowMessage(this,
            UiText.Format("MainForm_Message_043", _games.Count, selected.Name, selected.Id),
            UiText.Get("Legacy_0594"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task ImportGamelistAsync()
    {
        using var dialog = new OpenFileDialog { Filter = UiText.Get("Legacy_0409"), InitialDirectory = Directory.Exists(_currentFolder) ? _currentFolder : AppPaths.GameDataDirectory };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var previous = _games.Where(game => !string.IsNullOrWhiteSpace(game.RomPath))
                .GroupBy(game => game.RomPath, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() == 1)
                .ToDictionary(group => group.Key, group => group.Single(), StringComparer.OrdinalIgnoreCase);
            var loaded = await _xmlStore.LoadAsync(dialog.FileName, romRootPath: _romRootFolder);
            foreach (var game in loaded)            {
                if (previous.TryGetValue(game.RomPath, out var existing))
                {
                    game.PlatformId = existing.PlatformId;
                    game.ScreenScraperGameId = existing.ScreenScraperGameId;
                    game.ScreenScraperSystemId = existing.ScreenScraperSystemId;
                    game.Source = existing.Source;
                }
            }
        _games.Clear();
            _games.AddRange(loaded);
            SetCurrentGamelistPath(dialog.FileName);
            _currentFolder = Path.GetDirectoryName(dialog.FileName) ?? "";
            _originalMetadataValues.Clear();
            _folderLabel.Text = _currentFolder;
            RefreshGameRows();
            Log(UiText.Format("MainForm_Message_044", dialog.FileName, loaded.Count));
            _statusLabel.Text = UiText.Format("MainForm_Message_045", loaded.Count);
            ShowMessage(this, UiText.Format("MainForm_Message_046", loaded.Count), UiText.Get("Legacy_0579"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { ShowMessage(this, ex.Message, UiText.Get("Legacy_0595"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task PromptSavePlatformGamelistAsync(
        int scrapedCount, string? details = null, string sourceName = "ScreenScraper")
    {
        if (scrapedCount <= 0) return;
        if (!_games.Any(game => game.HasProviderMetadata))
        {
            // A provider may return a match/result without usable basic metadata.
            // In that case, show the scrape report instead of presenting it as a
            // gamelist save failure; there is no provider metadata to export.
            Log(UiText.Format("ProviderGamelist_NoMetadata", sourceName));
            var resultTitle = sourceName.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase)
                ? UiText.Get("Legacy_0423")
                : UiText.Format("ExternalScrape_Title", sourceName);
            var resultMessage = string.IsNullOrWhiteSpace(details)
                ? UiText.Format("ProviderGamelist_NoMetadata", sourceName)
                : details;
            ShowMessage(this, resultMessage, resultTitle,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var platformId = _games.Select(GetScrapePlatformId)
            .FirstOrDefault(id => !string.IsNullOrWhiteSpace(id) &&
                !id.Equals("unknown", StringComparison.OrdinalIgnoreCase));
        var path = "";
        if (!string.IsNullOrWhiteSpace(platformId))
        {
            var sourcePath = AppPaths.GetGamelistPath(GetGameDataFolderName(platformId), sourceName);
            var currentPathIsCustom = sourceName.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(_currentGamelistPath) &&
                !PathBoundaryPolicy.IsSameOrDescendant(
                    _currentGamelistPath,
                    AppPaths.GetPlatformDirectory(GetGameDataFolderName(platformId)));
            path = currentPathIsCustom ? _currentGamelistPath : sourcePath;
        }

        var answer = ShowMessage(this,
            UiText.Format("Dialog_ScrapeCompleted_SavePlatform", scrapedCount,
                string.IsNullOrWhiteSpace(path) ? UiText.Get("Dialog_SavePlatformGamelist_PathPending") : path),
            UiText.Get("Dialog_SavePlatformGamelist_Title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button1);
        if (answer != DialogResult.Yes) return;

        if (string.IsNullOrWhiteSpace(path))
        {
            using var dialog = new SaveFileDialog
            {
                Filter = UiText.Get("Legacy_0410"),
                FileName = "gamelist.xml",
                InitialDirectory = Directory.Exists(_currentFolder) ? _currentFolder : AppPaths.GameDataDirectory
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            path = dialog.FileName;
        }

        try
        {
            await _xmlStore.ExportAsync(path, _games, romRootPath: _romRootFolder);
            SetCurrentGamelistPath(path);
            // The scrape may have created this provider gamelist for the first time.
            // Refresh the list editor now that the file exists and is marked as loaded.
            RefreshGameRows();
            _statusLabel.Text = UiText.Format("MainForm_Message_047", scrapedCount);
            Log(UiText.Format("MainForm_Message_048", path, _games.Count));
        }
        catch (Exception ex)
        {
            _statusLabel.Text = UiText.Get("Dialog_SaveGamelistFailed");
            Log(UiText.Get("Scrape_SaveGamelistFailedPrefix") + ex.Message);
            ShowMessage(this, ex.Message, UiText.Get("Dialog_SaveGamelistFailed"),
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ExportGamelistAsync()
    {
        if (_games.Count == 0) { ShowMessage(this, UiText.Get("Prompt_ScanRomFolderFirst")); return; }
        if (IsProviderGamelistPath(_currentGamelistPath) && !_games.Any(game => game.HasProviderMetadata))
        {
            ShowMessage(this, UiText.Format("ProviderGamelist_NoMetadata", GetActiveMetadataProvider()),
                UiText.Get("Dialog_SaveGamelistFailed"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (string.IsNullOrWhiteSpace(_currentGamelistPath))
        {
            using var dialog = new SaveFileDialog { Filter = UiText.Get("Legacy_0410"), FileName = "gamelist.xml", InitialDirectory = _currentFolder };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            SetCurrentGamelistPath(dialog.FileName);
        }
        if (IsProviderGamelistPath(_currentGamelistPath) && !_games.Any(game => game.HasProviderMetadata))
        {
            ShowMessage(this, UiText.Format("ProviderGamelist_NoMetadata", GetActiveMetadataProvider()),
                UiText.Get("Dialog_SaveGamelistFailed"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        try
        {
            await _xmlStore.ExportAsync(_currentGamelistPath, _games, romRootPath: _romRootFolder);
            SetCurrentGamelistPath(_currentGamelistPath);
            // Reflect edits made in the metadata editor immediately in the game list.
            RefreshGameRows();
            _statusLabel.Text = UiText.Format("MainForm_Message_025", _games.Count);
            Log(UiText.Format("MainForm_Message_049", _currentGamelistPath, _games.Count));
            ShowMessage(this, UiText.Format("MainForm_Message_050", _games.Count, _currentGamelistPath), UiText.Get("Legacy_0582"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { ShowMessage(this, ex.Message, UiText.Get("Legacy_0596"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private IReadOnlyList<GameMetadata> GetGamesInDisplayOrder() =>
        RomPathOrdering.OrderSubdirectoriesFirst(_games, _romRootFolder);

    private void RefreshGameRows()
    {
        var selectedId = _gamesList.SelectedItems.Count > 0
            ? (_gamesList.SelectedItems[0].Tag as GameMetadata)?.Id
            : null;
        _gamesList.BeginUpdate();
        try
        {
            _gamesList.Items.Clear();
            if (_hasLoadedGamelistForListEditor)
            {
                foreach (var game in GetGamesInDisplayOrder())
                {
                    var item = new ListViewItem(GetGameListDisplayName(game)) { Tag = game };
                    item.SubItems.Add(GetGameRomDisplayPath(game));
                    _gamesList.Items.Add(item);
                    if (string.Equals(game.Id, selectedId, StringComparison.Ordinal)) item.Selected = true;
                }
            }
            if (_listPathLabel is not null)
                _listPathLabel.Text = UiText.Format("MainForm_Message_001",
                    _hasLoadedGamelistForListEditor ? _currentGamelistPath : UiText.Get("MainForm_NoGamelistLoaded"));
            if (_listCountLabel is not null)
                _listCountLabel.Text = UiText.Format("MainForm_Message_002", _gamesList.Items.Count);
        }
        finally { _gamesList.EndUpdate(); }
        ShowSelectedGame();
    }

    private async Task DownloadConfiguredMediaAsync(
        GameMetadata game, AppSettings settings, ScreenScraperClient client,
        CancellationToken cancellationToken = default, bool overwriteExisting = false)
    {
        if (string.IsNullOrWhiteSpace(game.ScreenScraperGameId) ||
            string.IsNullOrWhiteSpace(game.ScreenScraperSystemId))
            return;

        var selectedKeys = settings.SourceMediaCategories.TryGetValue("ScreenScraper", out var savedCategories)
            ? savedCategories.ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(["image", "screenshot", "titlescreen"], StringComparer.OrdinalIgnoreCase);
        var mediaItems = ScreenScraperMediaDefinition.All
            .Where(media => selectedKeys.Contains(media.Key))
            .ToArray();
        if (mediaItems.Length == 0) return;

        var fileBaseName = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);

        foreach (var media in mediaItems)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mediaFolder = AppPaths.GetMediaDirectory(GetGameDataFolderName(GetScrapePlatformId(game)),
                "ScreenScraper", media.Key, GetGameRomRelativeDirectory(game));
            Directory.CreateDirectory(mediaFolder);
            // A gamelist may currently point to media downloaded by another provider.
            // Only files inside ScreenScraper's own media directory count as its cache.
            var existingPath = game.Media.TryGetValue(media.Key, out var storedPath)
                ? FindStoredMediaFile(mediaFolder, storedPath)
                : null;
            existingPath ??= FindExistingMediaFile(mediaFolder,
                string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName,
                media.Key);
            if (!overwriteExisting && existingPath is not null)
            {
                game.Media[media.Key] = existingPath;
                Log(UiText.Format("MainForm_Message_052", game.Name, media.Key));
                continue;
            }

            try
            {
                var result = await client.DownloadMediaAsync(
                    media, mediaFolder, fileBaseName, game.ScreenScraperMediaAssets,
                    cancellationToken, overwriteExisting);
                if (result.Downloaded)
                {
                    if (overwriteExisting)
                        RemoveReplacedMediaFile(existingPath, result.FilePath);
                    game.Media[media.Key] = result.FilePath;
                    Log(UiText.Format("MainForm_Message_053", game.Name, media.Key));
                }
                else
                {
                    Log(UiText.Format("MainForm_Message_054", game.Name, media.Key, result.Message));
                }
            }
            catch (ScreenScraperQuotaException ex)
            {
                Log(UiText.Format("MainForm_Message_055", ex.Message));
                throw;
            }
            catch (HttpRequestException ex) when (ex.StatusCode is
                System.Net.HttpStatusCode.TooManyRequests or
                (System.Net.HttpStatusCode)430 or
                (System.Net.HttpStatusCode)431)
            {
                Log(UiText.Format("MainForm_Message_055", ex.Message));
                throw;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Log(UiText.Format("MainForm_Message_056", game.Name, media.Key, ex.Message));
            }
            await Task.Delay(1200, cancellationToken);
        }
    }

    private void ApplyScreenScraperResult(
        GameMetadata game, ScreenScraperGame result, string systemId, AppSettings settings,
        bool overwriteExisting = false)
    {
        var includeMetadata = ProviderMetadataPolicy.ShouldIncludeMetadata(
            "ScreenScraper", settings.SourceDataCategories);
        if (includeMetadata)
        {
            game.HasProviderMetadata |= ProviderMetadataPolicy.HasMetadataContent(
                result.Synopsis, result.Developer, result.Publisher);
            if ((overwriteExisting || !game.HasLocalizedName) &&
                !string.IsNullOrWhiteSpace(result.Name))
                game.Name = result.Name;
            else if (game.HasLocalizedName)
                Log(UiText.Format("MainForm_Message_057", game.Name));

            if ((overwriteExisting || !game.HasLocalizedDescription) &&
                !string.IsNullOrWhiteSpace(result.Synopsis))
                game.Description = result.Synopsis;
            else if (game.HasLocalizedDescription)
                Log(UiText.Format("MainForm_Message_058", game.Name));
            if (!string.IsNullOrWhiteSpace(result.Developer)) game.Developer = result.Developer;
            if (!string.IsNullOrWhiteSpace(result.Publisher)) game.Publisher = result.Publisher;
            if (!string.IsNullOrWhiteSpace(result.ReleaseDate)) game.ReleaseDate = result.ReleaseDate;
            if (!string.IsNullOrWhiteSpace(result.Genre)) game.Genre = result.Genre;
            if (!string.IsNullOrWhiteSpace(result.Players)) game.Players = result.Players;
            if (!string.IsNullOrWhiteSpace(result.Rating))
                game.Rating = NormalizeScreenScraperRating(result.Rating);
        }
        game.ScreenScraperGameId = result.Id;
        game.ScreenScraperSystemId = systemId;
        game.ScreenScraperMediaAssets = result.MediaAssets.ToList();
        game.Source = "ScreenScraper";
    }

    private static string NormalizeScreenScraperRating(string value)
    {
        if (!double.TryParse(value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var score) ||
            score < 0 || score > 20)
            return "";

        // ScreenScraper's "note" is explicitly a score out of 20.
        // Convert 0–20 directly to ES-DE's 0.0–1.0 ratio, then quantize
        // to ES-DE's half-star steps (0.1 in the normalized rating field).
        var normalized = Math.Round(score / 20.0 * 10.0,
            MidpointRounding.AwayFromZero) / 10.0;
        return normalized.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    }

    private GameMetadata? GetSelectedGame() =>
        _gamesList.SelectedItems.Count > 0
            ? _gamesList.SelectedItems[0].Tag as GameMetadata
            : null;

    private void RevealSelectedRom()
    {
        var game = GetSelectedGame();
        if (game is null) return;
        if (!File.Exists(game.RomPath))
        {
            ShowMessage(this, UiText.Get("Legacy_0709") + game.RomPath, UiText.Get("Legacy_0597"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = "/select,\"" + game.RomPath + "\"",
            UseShellExecute = true
        });
    }

    private void OpenSelectedRomFolder()
    {
        var game = GetSelectedGame();
        if (game is null) return;
        var folder = Path.GetDirectoryName(game.RomPath);
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            ShowMessage(this, UiText.Get("Legacy_0710"), UiText.Get("Legacy_0598"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = folder,
            UseShellExecute = true
        });
    }

    private void CopySelectedRomPath()
    {
        var game = GetSelectedGame();
        if (game is null) return;
        Clipboard.SetText(game.RomPath);
        _statusLabel.Text = UiText.Get("Legacy_0149");
    }

    private void RemoveSelectedGame()
    {
        var game = GetSelectedGame();
        if (game is null) return;
        var result = ShowMessage(this,
            UiText.Get("Legacy_0502") + game.Name + UiText.Get("Legacy_0503"),
            UiText.Get("Legacy_0599"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (result != DialogResult.Yes) return;
        _games.Remove(game);
        _metadataEditor.Controls.Clear();
        RefreshGameRows();
        _statusLabel.Text = UiText.Get("Legacy_0600") + game.Name + UiText.Get("Legacy_0711");
    }

    private async Task LookupAllWithScreenScraperAsync()
    {
        if (_games.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0041"), UiText.Get("Legacy_0576"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var pending = _games.Where(game =>
            string.IsNullOrWhiteSpace(game.ScreenScraperGameId) ||
            string.IsNullOrWhiteSpace(game.ScreenScraperSystemId)).ToList();
        if (!EnsureScrapePlatformSelected(pending)) return;
        if (pending.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0152"), UiText.Get("Legacy_0421"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var invalidPlatforms = pending
            .Where(game => string.IsNullOrWhiteSpace(GetScrapePlatformId(game)) ||
                GetScrapePlatformId(game).Equals("unknown", StringComparison.OrdinalIgnoreCase) ||
                !PlatformDefinition.All.Any(platform =>
                    platform.Id.Equals(GetScrapePlatformId(game), StringComparison.OrdinalIgnoreCase)))
            .Select(GetScrapePlatformId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (invalidPlatforms.Length > 0)
        {
            ShowMessage(this,
                UiText.Get("Legacy_0469") +
                string.Join("、", invalidPlatforms) +
                UiText.Get("Legacy_0470"),
                UiText.Get("Legacy_0154"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var confirm = ShowMessage(this,
            UiText.Format("MainForm_Message_059", pending.Count) +
            UiText.Get("Legacy_0471") +
            UiText.Get("Legacy_0472"),
            UiText.Get("Legacy_0155"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.Yes) return;

        using var batchCancellation = new CancellationTokenSource();
        _batchLookupCancellation = batchCancellation;

        var systemIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var platformResolutionErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var delayMilliseconds = 6000;
        var succeeded = 0;
        var notFound = 0;
        var failed = new List<string>();
        var stoppedByQuota = false;

        SetBusy(true, UiText.Get("Legacy_0424"));
        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = pending.Count;
        _progressBar.Value = 0;

        try
        {
            var settings = await _settingsStore.LoadAsync();
            using var client = new ScreenScraperClient(settings);
            ScreenScraperQuota? quota = null;
            if (HasScreenScraperMemberAccount(settings))
            {
                quota = await client.GetUserQuotaAsync(settings.ApiCredentials, batchCancellation.Token);
                client.ConfigureRequestRate(quota.MaxRequestsPerMinute);
                if (quota.MaxRequestsPerDay > 0 && quota.RequestsToday >= quota.MaxRequestsPerDay)
                    throw new InvalidOperationException(
                        UiText.Format("MainForm_Message_060", quota.RequestsToday, quota.MaxRequestsPerDay));
                if (quota.MaxFailedRequestsPerDay > 0 &&
                    quota.FailedRequestsToday >= quota.MaxFailedRequestsPerDay)
                    throw new InvalidOperationException(
                        UiText.Format("MainForm_Message_061", quota.FailedRequestsToday, quota.MaxFailedRequestsPerDay));
                if (quota.MaxRequestsPerMinute > 0)
                    delayMilliseconds = Math.Max(1200,
                        (int)Math.Ceiling(60000d / quota.MaxRequestsPerMinute) + 250);
            }
            else
            {
                client.ConfigureRequestRate(0);
                Log(UiText.Get("Legacy_0425"));
            }

            for (var index = 0; index < pending.Count; index++)
            {
                var game = pending[index];
                try
                {
                    if (!File.Exists(game.RomPath))
                        throw new FileNotFoundException(UiText.Get("Error_RomFileNotFound"), game.RomPath);

                    if (!systemIds.TryGetValue(GetScrapePlatformId(game), out var systemId))
                    {
                        if (platformResolutionErrors.TryGetValue(GetScrapePlatformId(game), out var previousError))
                            throw new InvalidOperationException(previousError);

                        try
                        {
                            systemId = await client.ResolveSystemIdAsync(
                                GetScrapePlatformId(game), settings.ApiCredentials, batchCancellation.Token);
                            systemIds.Add(GetScrapePlatformId(game), systemId);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            platformResolutionErrors[GetScrapePlatformId(game)] = ex.Message;
                            throw;
                        }
                    }

                    _statusLabel.Text = UiText.Format("MainForm_Message_062", index + 1, pending.Count, game.Name);
                    var lookup = await client.LookupGameDetailedAsync(settings.ApiCredentials, game, systemId, batchCancellation.Token);
                    var result = lookup.Game;
                    if (result is null)
                    {
                        notFound++;
                        Log(UiText.Format("MainForm_Message_063", game.Name, GetScrapePlatformId(game)));
                    }
                    else
                    {
                        Log(UiText.Format("MainForm_Message_064", game.Name, GetScrapePlatformId(game), result.MatchMethod, result.MatchedTitle, result.Name, result.MatchScore, result.RunnerUpScore));
                        ApplyScreenScraperResult(game, result, systemId, settings);
                        succeeded++;
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (ScreenScraperQuotaException ex)
                {
                    failed.Add($"{game.Name}：{ex.Message}");
                    stoppedByQuota = true;
                    break;
                }
                catch (HttpRequestException ex) when (ex.StatusCode is
                    System.Net.HttpStatusCode.TooManyRequests or
                    (System.Net.HttpStatusCode)430 or
                    (System.Net.HttpStatusCode)431)
                {
                    failed.Add($"{game.Name}：{ex.Message}");
                    stoppedByQuota = true;
                    break;
                }
                catch (Exception ex)
                {
                    failed.Add($"{game.Name}：{ex.Message}");
                }
                finally
                {
                    _progressBar.Value = Math.Min(_progressBar.Maximum, index + 1);
                }

                if (index + 1 < pending.Count)
                    await Task.Delay(TimeSpan.FromMilliseconds(delayMilliseconds), batchCancellation.Token);
            }
        }
        catch (OperationCanceledException)
        {
            failed.Add(UiText.Get("Legacy_0426"));
        }
        catch (Exception ex)
        {
            failed.Add(UiText.Get("Legacy_0427") + ex.Message);
        }
        finally
        {
            _batchLookupCancellation = null;
            RefreshGameRows();
            SetBusy(false);
        }

        var processed = succeeded + notFound + failed.Count;
        var summary = UiText.Format("MainForm_Message_065", succeeded, notFound, failed.Count, processed, pending.Count);
        if (stoppedByQuota)
            summary += UiText.Get("Legacy_0474");
        if (failed.Count > 0)
            summary += UiText.Get("Legacy_0411") + string.Join("\r\n", failed.Take(25)) +
                (failed.Count > 25 ? UiText.Format("MainForm_Message_066", failed.Count - 25) : "");
        summary += UiText.Get("Legacy_0475");
        _statusLabel.Text = UiText.Format("MainForm_Message_067", succeeded, pending.Count);
        if (succeeded > 0)
            await PromptSavePlatformGamelistAsync(succeeded, summary);
        else
            ShowMessage(this, summary, UiText.Get("Legacy_0423"), MessageBoxButtons.OK,
                stoppedByQuota || failed.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    private async Task LookupSelectedGamesAsync()
    {
        // The ROM checklist is the selection authority on the Game Selection page.
        // Do not read _gamesList.SelectedItems here: that list belongs to another tab
        // and its highlighted rows can be out of sync with the checked ROM entries.
        var selectedGames = _romFilesList.CheckedItems.Cast<ListViewItem>()            .Select(item => item.Tag as GameMetadata)
            .Where(game => game is not null)
            .Cast<GameMetadata>()
            .Distinct()
            .ToList();
        if (selectedGames.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0137"), UiText.Get("Legacy_0601"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (!EnsureScrapePlatformSelected(selectedGames)) return;

        await SaveSourceSettingsAsync();
        var activeProvider = _scrapeProviderBox.SelectedItem?.ToString() ?? "ScreenScraper";
        if (!SourceProviderCatalog.IsAvailable(activeProvider))
        {
            ShowMessage(this, UiText.Format("MainForm_Message_068", activeProvider),
                UiText.Get("Legacy_0422"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (!activeProvider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase))
        {

            // Skyscraper enforces a 35-ROM batch limit for MobyGames.
            // Keep the same limit and never silently omit selected games.
            if (activeProvider.Equals("MobyGames", StringComparison.OrdinalIgnoreCase) &&
                selectedGames.Count > 35)
            {
                var processFirstBatch = ShowMessage(this,
                    UiText.Get("Legacy_0476") +
                    UiText.Format("MainForm_Message_069", selectedGames.Count) +
                    UiText.Get("Legacy_0477"),
                    UiText.Get("Legacy_0478"), MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                    MessageBoxDefaultButton.Button2);
                if (processFirstBatch != DialogResult.Yes) return;
                selectedGames = selectedGames.Take(35).ToList();
            }

            if (!await PrepareProviderWorkspaceAsync(activeProvider)) return;
            using var externalCancellation = new CancellationTokenSource();
            _selectedScrapeCancellation = externalCancellation;
            await LookupSelectedWithExternalProviderAsync(
                selectedGames, activeProvider, externalCancellation.Token);
            return;
        }

        if (!await PrepareProviderWorkspaceAsync("ScreenScraper")) return;
        using var selectedScrapeCancellation = new CancellationTokenSource();
        _selectedScrapeCancellation = selectedScrapeCancellation;
        var cancellationToken = selectedScrapeCancellation.Token;
        if (selectedGames.Count == 1)
        {
            await LookupSelectedWithScreenScraperAsync(selectedGames[0], cancellationToken);
            return;
        }

        SetBusy(true, UiText.Format("MainForm_Message_070", selectedGames.Count));
        var succeeded = 0;
        var matched = 0;
        var notFound = 0;
        var cancelled = false;
        var stoppedByQuota = 0;
        var failures = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var completed = 0;
        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = selectedGames.Count;
        _progressBar.Value = 0;
        try
        {
            var settings = await _settingsStore.LoadAsync();
            using var client = new ScreenScraperClient(settings);
            ScreenScraperQuota? quota = null;
            if (HasScreenScraperMemberAccount(settings))
            {
                quota = await client.GetUserQuotaAsync(settings.ApiCredentials, cancellationToken);
                client.ConfigureRequestRate(quota.MaxRequestsPerMinute);
                if (quota.MaxRequestsPerDay > 0 && quota.RequestsToday >= quota.MaxRequestsPerDay)
                    throw new InvalidOperationException(
                        UiText.Format("MainForm_Message_060", quota.RequestsToday, quota.MaxRequestsPerDay));
                if (quota.MaxFailedRequestsPerDay > 0 &&
                    quota.FailedRequestsToday >= quota.MaxFailedRequestsPerDay)
                    throw new InvalidOperationException(
                        UiText.Format("MainForm_Message_061", quota.FailedRequestsToday, quota.MaxFailedRequestsPerDay));
            }
            else
            {
                client.ConfigureRequestRate(0);
                Log(UiText.Get("Legacy_0425"));
            }

            // Use the member account's authorized thread count when available; otherwise stay single-threaded.
            var workerCount = quota is { MaxThreads: > 0 }
                ? Math.Clamp(quota.MaxThreads, 1, 8)
                : 1;
            Log(UiText.Format("MainForm_Message_071", quota?.MaxThreads ?? 1, workerCount));

            var systemIds = new System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<Task<string>>>(
                StringComparer.OrdinalIgnoreCase);
            using var workerCancellation =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            try
            {
                await Parallel.ForEachAsync(
                    selectedGames,
                    new ParallelOptions
                    {
                        MaxDegreeOfParallelism = workerCount,
                        CancellationToken = workerCancellation.Token
                    },
                    async (game, token) =>
                    {
                        var current = Interlocked.Increment(ref completed);
                        if (!IsDisposed && IsHandleCreated)
                            BeginInvoke(new Action(() =>
                            {
                                _statusLabel.Text = UiText.Format("BatchScrape_Status_Progress", current, selectedGames.Count, game.Name);
                                _progressBar.Value = Math.Min(_progressBar.Maximum, current);
                            }));

                        try
                        {
                            token.ThrowIfCancellationRequested();
                            if (!File.Exists(game.RomPath))
                                throw new FileNotFoundException(UiText.Get("Error_RomFileNotFound"), game.RomPath);

                            var platformId = GetScrapePlatformId(game);
                            var systemTask = systemIds.GetOrAdd(platformId, _ =>
                                new Lazy<Task<string>>(() => client.ResolveSystemIdAsync(
                                    platformId, settings.ApiCredentials, token))).Value;
                            var systemId = await systemTask;
                            var lookup = await client.LookupGameDetailedAsync(
                                settings.ApiCredentials, game, systemId, token);
                            var result = lookup.Game;
                            if (result is null)
                            {
                                Interlocked.Increment(ref notFound);
                                failures.Enqueue(UiText.Format("BatchScrape_Detail_Unmatched", game.Name));
                                Log(UiText.Format("MainForm_Message_063", game.Name, platformId));
                                return;
                            }

                            Log(UiText.Format("MainForm_Message_064", game.Name, platformId, result.MatchMethod, result.MatchedTitle, result.Name, result.MatchScore, result.RunnerUpScore));
                            ApplyScreenScraperResult(game, result, systemId, settings);
                            Interlocked.Increment(ref matched);
                            await DownloadConfiguredMediaAsync(game, settings, client, token);
                            Interlocked.Increment(ref succeeded);
                            Log(UiText.Format("MainForm_Message_072", game.Name));
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (ScreenScraperQuotaException ex)
                        {
                            failures.Enqueue(UiText.Format("BatchScrape_Detail_GameFailed", game.Name, ex.Message));
                            Interlocked.Exchange(ref stoppedByQuota, 1);
                            workerCancellation.Cancel();
                        }
                        catch (HttpRequestException ex) when (ex.StatusCode is
                            System.Net.HttpStatusCode.TooManyRequests or
                            (System.Net.HttpStatusCode)430 or
                            (System.Net.HttpStatusCode)431)
                        {
                            failures.Enqueue(UiText.Format("BatchScrape_Detail_GameFailed", game.Name, ex.Message));
                            Interlocked.Exchange(ref stoppedByQuota, 1);
                            workerCancellation.Cancel();
                        }
                        catch (Exception ex)
                        {
                            failures.Enqueue(UiText.Format("BatchScrape_Detail_GameFailed", game.Name, ex.Message));
                            var quotaError = (ex.Message.Contains(UiText.Get("Legacy_0479"), StringComparison.OrdinalIgnoreCase) || ex.Message.Contains(UiText.GetInvariant("Legacy_0479"), StringComparison.OrdinalIgnoreCase)) ||
                                (ex.Message.Contains(UiText.Get("Legacy_0480"), StringComparison.OrdinalIgnoreCase) || ex.Message.Contains(UiText.GetInvariant("Legacy_0480"), StringComparison.OrdinalIgnoreCase)) ||
                                (ex.Message.Contains(UiText.Get("Legacy_0481"), StringComparison.OrdinalIgnoreCase) || ex.Message.Contains(UiText.GetInvariant("Legacy_0481"), StringComparison.OrdinalIgnoreCase)) ||
                                ex.Message.Contains("HTTP 429", StringComparison.OrdinalIgnoreCase) ||
                                ex.Message.Contains("HTTP 430", StringComparison.OrdinalIgnoreCase) ||
                                ex.Message.Contains("HTTP 431", StringComparison.OrdinalIgnoreCase);
                            if (quotaError)
                            {
                                Interlocked.Exchange(ref stoppedByQuota, 1);
                                workerCancellation.Cancel();
                                Log(UiText.Format("MainForm_Message_073", ex.Message));
                            }
                            else
                            {
                                Log(UiText.Format("MainForm_Message_074", game.Name, ex.Message));
                            }
                        }
                    });
            }
            catch (OperationCanceledException) when (stoppedByQuota != 0)
            {
                // A rate/quota response cancels pending workers; completed results are retained.
            }
        }
        catch (OperationCanceledException)
        {
            cancelled = stoppedByQuota == 0;
            if (cancelled)
                Log(UiText.Format("MainForm_Message_075", matched, succeeded));
        }
        catch (Exception ex)
        {
            failures.Enqueue(UiText.Format("BatchScrape_Detail_BatchTask", ex.Message));
            Log(UiText.Format("BatchScrape_Log_Failed", ex.Message));
        }
        finally
        {
            _selectedScrapeCancellation = null;
            RefreshGameRows();
            SetBusy(false);
        }

        _statusLabel.Text = stoppedByQuota != 0
            ? UiText.Format("BatchScrape_Status_QuotaStopped", matched, selectedGames.Count)
            : cancelled
                ? UiText.Format("BatchScrape_Status_Cancelled", matched, selectedGames.Count)
                : UiText.Format("BatchScrape_Status_Completed", succeeded, notFound, failures.Count);
        var report = stoppedByQuota != 0
            ? UiText.Format("BatchScrape_Report_QuotaStopped", matched, succeeded, notFound, failures.Count)
            : cancelled
                ? UiText.Format("BatchScrape_Report_Cancelled", matched, succeeded, notFound, failures.Count)
                : UiText.Format("BatchScrape_Report_Completed", succeeded, notFound, failures.Count);
        if (!failures.IsEmpty)
            report += Environment.NewLine + Environment.NewLine +
                UiText.Get("BatchScrape_Report_Details") + Environment.NewLine +
                string.Join(Environment.NewLine, failures.Take(20));
        if (matched > 0)
            await PromptSavePlatformGamelistAsync(matched, report);
        else
            ShowMessage(this, report, stoppedByQuota != 0 ? UiText.Get("BatchScrape_Title_QuotaStopped") : cancelled ? UiText.Get("BatchScrape_Title_Cancelled") : UiText.Get("BatchScrape_Title_Results"),
                MessageBoxButtons.OK, stoppedByQuota != 0 || cancelled || !failures.IsEmpty
                    ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    private async Task LookupSelectedWithScreenScraperAsync(GameMetadata game, CancellationToken cancellationToken)
    {
        SetBusy(true, UiText.Get("Legacy_0141"));
        var metadataApplied = false;
        try
        {
            var settings = await _settingsStore.LoadAsync();
            using var client = new ScreenScraperClient(settings);
            var systemId = await client.ResolveSystemIdAsync(
                GetScrapePlatformId(game), settings.ApiCredentials, cancellationToken);
            var lookup = await client.LookupGameDetailedAsync(
                settings.ApiCredentials, game, systemId, cancellationToken);
            var result = lookup.Game;
            if (result is not null)
                Log(UiText.Format("MainForm_Message_064", game.Name, GetScrapePlatformId(game), result.MatchMethod, result.MatchedTitle, result.Name, result.MatchScore, result.RunnerUpScore));
            if (result is null)
            {
                _statusLabel.Text = UiText.Get("Legacy_0486");
                Log(UiText.Format("MainForm_Message_107", "ScreenScraper"));
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
            ApplyScreenScraperResult(game, result, systemId, settings);
            metadataApplied = true;
            await DownloadConfiguredMediaAsync(game, settings, client, cancellationToken);
            RefreshGameRows();
            _statusLabel.Text = UiText.Get("Legacy_0146");
            ShowMessage(this, UiText.Format("MainForm_Message_081", game.Name, result.Id),
                UiText.Get("Legacy_0606"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            await PromptSavePlatformGamelistAsync(1);
        }
        catch (OperationCanceledException)
        {
            RefreshGameRows();
            _statusLabel.Text = UiText.Get("Legacy_0603");
            Log(UiText.Format("MainForm_Message_082", game.Name));
            ShowMessage(this,
                metadataApplied
                    ? UiText.Format("MainForm_Message_083", game.Name)
                    : UiText.Format("MainForm_Message_084", game.Name),
                UiText.Get("Legacy_0603"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            if (metadataApplied)
                await PromptSavePlatformGamelistAsync(1);
        }
        catch (Exception ex)
        {
            _statusLabel.Text = UiText.Get("Legacy_0487");
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0487"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _selectedScrapeCancellation = null;
            SetBusy(false);
        }
    }

    private bool IsProviderGamelistPath(string? path) =>
        ProviderGamelistPathPolicy.IsProviderGamelistPath(
            path,
            PlatformDefinition.All.Select(platform => platform.Id),
            GetGameDataFolderName());

    private async Task<bool> PrepareProviderWorkspaceAsync(string provider)
    {
        // A provider workspace represents the complete platform list, not just
        // the subset selected for the current scrape. Clear and reload every ROM
        // so unselected games cannot retain metadata from the previously active source.
        var platformId = _games.Select(GetScrapePlatformId)
            .FirstOrDefault(id => !string.IsNullOrWhiteSpace(id) &&
                !id.Equals("unknown", StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(platformId)) return false;

        var targetPath = AppPaths.GetGamelistPath(GetGameDataFolderName(platformId), provider);
        if (!string.IsNullOrWhiteSpace(_currentGamelistPath) &&
            Path.GetFullPath(_currentGamelistPath).Equals(
                Path.GetFullPath(targetPath), StringComparison.OrdinalIgnoreCase))
            return true;

        foreach (var game in _games)
        {
            game.HasLocalizedName = false;
            game.HasLocalizedDescription = false;
            game.Name = Path.GetFileNameWithoutExtension(
                string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
            game.Description = "";
            game.Developer = "";
            game.Publisher = "";
            game.ReleaseDate = "";
            game.Genre = "";
            game.Players = "";
            game.Rating = "";
            game.HasProviderMetadata = false;
            game.Media.Clear();
            game.Source = "";
        }

        if (File.Exists(targetPath))
        {
            var imported = await _xmlStore.ImportAsync(targetPath, _games, romRootPath: _romRootFolder);
            Log(UiText.Format("MainForm_Message_085", provider, imported));
        }
        else
        {
            Log(UiText.Format("MainForm_Message_086", provider));
        }

        SetCurrentGamelistPath(File.Exists(targetPath) ? targetPath : "");
        RefreshGameRows();
        return true;
    }

    private sealed record ExternalScrapeResult(
        string Id, string Name, string Description, string Developer, string Publisher,
        string ReleaseDate, string Genre, string Players, string Rating,
        IReadOnlyDictionary<string, string> MediaUrls);

    private async Task LookupSelectedWithExternalProviderAsync(
        IReadOnlyList<GameMetadata> selectedGames, string provider, CancellationToken cancellationToken)
    {
        var succeeded = 0;
        var notFound = 0;
        var failures = new List<string>();
        SetBusy(true, UiText.Format("ExternalScrape_Status_Starting", provider, selectedGames.Count));
        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = selectedGames.Count;
        _progressBar.Value = 0;

        try
        {
            var settings = await _settingsStore.LoadAsync();
            using var mediaHttp = NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(3));
            using var tgdb = provider == "TheGamesDB" ? new TheGamesDbClient(settings) : null;
            using var arcade = provider == "ArcadeDB" ? new ArcadeDbClient(settings) : null;
            using var igdb = provider == "IGDB" ? new IgdbClient(settings) : null;
            using var moby = provider == "MobyGames" ? new MobyGamesClient(settings) : null;
            using var pcStore = provider is "GOG" or "Steam" or "SteamGridDB" ? new PcStoreClient(settings) : null;
            using var launchBox = provider == "LaunchBox" ? new LaunchBoxClient(settings) : null;

            if (provider == "SteamGridDB" &&
                (!settings.ApiCredentials.TryGetValue("SteamGridDB.ApiKey", out var steamGridKey) ||
                 string.IsNullOrWhiteSpace(steamGridKey)))
            {
                var keyMessage = UiText.Get("PcStore_SteamGridDB_ApiKeyRequired");
                Log(keyMessage);
                ShowMessage(this, keyMessage, UiText.Get("Legacy_0491"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (provider == "LaunchBox")
            {
                _statusLabel.Text = UiText.Get("Legacy_0528");
                var databasePath = await launchBox!.EnsureDatabaseAsync(mediaHttp, cancellationToken);
                Log(UiText.Get("Legacy_0493") + databasePath);
            }

            IReadOnlyList<IgdbGame>?[]? igdbCandidatesByGame = null;
            Exception?[]? igdbSearchErrors = null;
            if (provider == "IGDB")
            {
                // Match Skyscraper's maximum of four IGDB workers. Candidate selection
                // remains on the UI thread after the parallel network phase completes.
                igdbCandidatesByGame = new IReadOnlyList<IgdbGame>?[selectedGames.Count];
                igdbSearchErrors = new Exception?[selectedGames.Count];
                _statusLabel.Text = UiText.Format("MainForm_Message_087", selectedGames.Count);
                await Parallel.ForEachAsync(
                    Enumerable.Range(0, selectedGames.Count),
                    new ParallelOptions
                    {
                        MaxDegreeOfParallelism = 4,
                        CancellationToken = cancellationToken
                    },
                    async (index, token) =>
                    {
                        try
                        {
                            var game = selectedGames[index];
                            var platformId = GetScrapePlatformId(game);
                            var searchTerm = _manualReviewSearchTerms.TryGetValue(
                                BuildManualReviewKey(game.Id, provider), out var manualTerm)
                                ? manualTerm : GetExternalSearchTerm(game);
                            igdbCandidatesByGame[index] = await SearchProviderCandidatesAsync(
                                game, searchTerm, platformId,
                                (term, ct) => igdb!.SearchGamesAsync(term, platformId, ct),
                                candidate => candidate.Id, candidate => candidate.Name, token);
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex) { igdbSearchErrors[index] = ex; }
                    });
            }

            for (var index = 0; index < selectedGames.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var game = selectedGames[index];
                try
                {
                    var platformId = GetScrapePlatformId(game);
                    var searchTerm = _manualReviewSearchTerms.TryGetValue(
                        BuildManualReviewKey(game.Id, provider), out var manualTerm)
                        ? manualTerm : GetExternalSearchTerm(game);
                    _statusLabel.Text = UiText.Format("ExternalScrape_Status_Game", provider, index + 1, selectedGames.Count, game.Name);
                    ExternalScrapeResult? result;
                    if (provider == "IGDB")
                    {
                        if (igdbSearchErrors?[index] is Exception searchError)
                            throw searchError;
                        result = CreateIgdbExternalProviderResult(
                            igdbCandidatesByGame?[index] ?? Array.Empty<IgdbGame>(),
                            searchTerm, provider, game, platformId);
                    }
                    else
                    {
                        result = await LookupExternalProviderGameAsync(
                            provider, platformId, searchTerm, game, settings,
                            tgdb, arcade, igdb, moby, pcStore, launchBox, mediaHttp, cancellationToken);
                    }

                    if (result is null)
                    {
                        notFound++;
                        Log(UiText.Format("MainForm_Message_088", provider, game.Name, searchTerm));
                    }
                    else
                    {
                        var overwriteExisting = _manualReviewSelections.ContainsKey(
                            BuildManualReviewKey(game.Id, provider));
                        ApplyExternalProviderResult(game, provider, result, settings, overwriteExisting);
                        await DownloadExternalProviderMediaAsync(
                            game, provider, result.MediaUrls, settings, mediaHttp,
                            cancellationToken, overwriteExisting);
                        succeeded++;
                        Log(UiText.Format("MainForm_Message_089", provider, game.Name, result.Id));
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    failures.Add(UiText.Format("ExternalScrape_Detail_Game", game.Name, UiText.Normalize(ex.Message)));
                    Log(UiText.Format("MainForm_Message_090", provider, game.Name, ex.Message));
                    if (ex is HttpRequestException http &&
                        http.StatusCode is System.Net.HttpStatusCode.Unauthorized or                            System.Net.HttpStatusCode.Forbidden or
                            System.Net.HttpStatusCode.TooManyRequests or
                            System.Net.HttpStatusCode.ServiceUnavailable)
                        break;
                }
                finally
                {
                    _progressBar.Value = Math.Min(_progressBar.Maximum, index + 1);
                }

                if (index + 1 < selectedGames.Count && provider != "MobyGames")
                    await Task.Delay(provider == "TheGamesDB" ? 1200 : 500, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            Log(UiText.Format("MainForm_Message_091", provider));
        }
        catch (Exception ex)
        {
            failures.Add(UiText.Format("ExternalScrape_Detail_TaskInitializationFailed", UiText.Normalize(ex.Message)));
            // Keep the concise message in the result dialog, but write the full
            // exception (including stack and inner exceptions) to the run log.
            Log(UiText.Format("MainForm_Message_092", provider, ex));

        }
        finally
        {
            _selectedScrapeCancellation = null;
            RefreshGameRows();
            SetBusy(false);
        }

        var summary = UiText.Format("ExternalScrape_Report", provider, succeeded, notFound, failures.Count);
        if (failures.Count > 0)
            summary += UiText.Format("ExternalScrape_Report_Details", string.Join(Environment.NewLine, failures.Take(20)));
        if (succeeded > 0)
            await PromptSavePlatformGamelistAsync(succeeded, summary, provider);
        else
            ShowMessage(this, summary, UiText.Format("ExternalScrape_Title", provider),
                MessageBoxButtons.OK, failures.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    private ExternalScrapeResult? CreateIgdbExternalProviderResult(
        IReadOnlyList<IgdbGame> candidates, string searchTerm, string provider,
        GameMetadata original, string platformId)
    {
        if (candidates.Count == 0)
        {
            return null;
        }
        var selected = SelectExternalCandidate(candidates.Select(game =>
            new ScreenScraperGame(game.Id, game.Name, game.Developers, game.Publishers,
                "", game.Rating, FirstNonEmpty(game.Summary, game.Storyline),
                game.ReleaseDate, game.Genres, game.AlternateNames?.ToArray() ?? [],
                ToReviewMediaAssets(game.MediaUrls))).ToArray(), searchTerm, provider,
            GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
        if (selected is null) return null;
        var detail = candidates.First(game => game.Id == selected.Id);
        return new ExternalScrapeResult(detail.Id, detail.Name,
            FirstNonEmpty(detail.Summary, detail.Storyline), detail.Developers,
            detail.Publishers, detail.ReleaseDate, detail.Genres, "",
            detail.Rating, detail.MediaUrls);
    }

    private async Task<ExternalScrapeResult?> LookupExternalProviderGameAsync(
        string provider, string platformId, string searchTerm, GameMetadata original,
        AppSettings settings, TheGamesDbClient? tgdb, ArcadeDbClient? arcade,
        IgdbClient? igdb, MobyGamesClient? moby, PcStoreClient? pcStore, LaunchBoxClient? launchBox, HttpClient mediaHttp,
        CancellationToken cancellationToken)
    {
        if (_manualReviewSearchTerms.TryGetValue(
                BuildManualReviewKey(original.Id, provider), out var manualSearchTerm))
            searchTerm = manualSearchTerm;

        if (provider == "LaunchBox")
        {
            var hasManualSearchTerm = _manualReviewSearchTerms.ContainsKey(
                BuildManualReviewKey(original.Id, provider));
            string? launchBoxSearchTitle = null;
            if (platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase))
            {
                // LaunchBox stores arcade games under their display titles, while
                // MAME ROM filenames are short set names such as "19xxj".
                // Resolve MAME short names from the embedded offline index.
                // This requires no ArcadeDB request and works without network access.
                var mameRomName = string.IsNullOrWhiteSpace(original.FileName)
                    ? original.RomPath : original.FileName;
                if (MameMachineIndex.TryResolveTitle(mameRomName, out var mameTitle))
                {
                    launchBoxSearchTitle = mameTitle;
                    Log(UiText.Format("MainForm_Message_093", searchTerm, launchBoxSearchTitle, MameMachineIndex.Version, MameMachineIndex.Count));
                }
                else
                {
                    Log(UiText.Format("MainForm_Message_094", searchTerm));
                }
            }

            LaunchBoxGame? detail = null;
            if (hasManualSearchTerm)
            {
                detail = await launchBox!.LookupAsync(
                    original, mediaHttp, cancellationToken, searchTerm);
            }
            else if (platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase) &&
                     !string.IsNullOrWhiteSpace(launchBoxSearchTitle))
            {
                var candidates = MameMachineIndex.GetSearchTitleCandidates(
                    string.IsNullOrWhiteSpace(original.FileName) ? original.RomPath : original.FileName);
                foreach (var candidate in candidates)
                {
                    detail = await launchBox!.LookupAsync(
                        original, mediaHttp, cancellationToken, candidate);
                    if (detail is not null)
                    {
                        if (!candidate.Equals(launchBoxSearchTitle, StringComparison.OrdinalIgnoreCase))
                            Log(UiText.Format("MainForm_Message_095", searchTerm, candidate, detail.Name));
                        break;
                    }
                }
            }
            else
            {
                // For normal platforms, let LookupAsync evaluate the complete
                // ROM filename and its safe release-tag variants in one pass.
                detail = await launchBox!.LookupAsync(original, mediaHttp, cancellationToken);
            }
            if (detail is null)
            {
                Log(UiText.Format("MainForm_Message_096", searchTerm, platformId, string.Join(" / ", GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId))));
                return null;
            }
            Log(UiText.Format("MainForm_Message_097", searchTerm, platformId, detail.MatchMethod, detail.MatchedTitle, detail.Name, detail.MatchScore, detail.RunnerUpScore));
            return new ExternalScrapeResult(detail.Id, detail.Name, detail.Description,
                detail.Developer, detail.Publisher, detail.ReleaseDate, detail.Genre,
                detail.Players, detail.Rating, detail.MediaUrls);
        }

        if (provider == "GOG")
        {
            var client = pcStore;
            if (client is null) return null;
            var candidates = await SearchProviderCandidatesAsync(original, searchTerm, platformId,
                (term, token) => client.SearchGogAsync(term, token), candidate => candidate.Id, candidate => candidate.Name, cancellationToken);
            if (candidates.Count == 0)
            {
                return null;
            }
            var selected = SelectExternalCandidate(candidates.Select(candidate =>
                new ScreenScraperGame(candidate.Id, candidate.Name, "", "", "", "", "", "", "", [], [])).ToArray(),
                searchTerm, provider,
                GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
            if (selected is null) return null;
            var detail = await client.GetGogGameAsync(selected.Id, cancellationToken);
            if (detail is null) return null;
            return new ExternalScrapeResult(detail.Id, detail.Name, detail.Description,
                detail.Developer, detail.Publisher, detail.ReleaseDate, detail.Genre,
                detail.Players, detail.Rating, detail.MediaUrls);
        }

        if (provider == "Steam")
        {
            var client = pcStore;
            if (client is null) return null;
            var candidates = await SearchProviderCandidatesAsync(original, searchTerm, platformId,
                (term, token) => client.SearchSteamAsync(term, token), candidate => candidate.Id, candidate => candidate.Name, cancellationToken);
            if (candidates.Count == 0)
            {
                return null;
            }
            var selected = SelectExternalCandidate(candidates.Select(candidate =>
                new ScreenScraperGame(candidate.Id, candidate.Name, "", "", "", "", "", "", "", [], [])).ToArray(),
                searchTerm, provider,
                GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
            if (selected is null) return null;
            var detail = await client.GetSteamGameAsync(selected.Id, cancellationToken);
            if (detail is null) return null;
            return new ExternalScrapeResult(detail.Id, detail.Name, detail.Description,
                detail.Developer, detail.Publisher, detail.ReleaseDate, detail.Genre,
                detail.Players, detail.Rating, detail.MediaUrls);
        }

        if (provider == "SteamGridDB")
        {
            var client = pcStore;
            if (client is null) return null;
            var apiKey = settings.ApiCredentials.TryGetValue("SteamGridDB.ApiKey", out var savedKey)
                ? savedKey : "";
            var categories = settings.SourceMediaCategories.TryGetValue(provider, out var selectedCategories)
                ? selectedCategories : new List<string> { "image", "fanart", "wheel", "marquee" };
            var steamGridSearchTitle = searchTerm;
            if (platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase))
            {
                // Arcade ROM filenames are MAME short names. Resolve them from
                // the embedded offline index before querying SteamGridDB.
                if (MameMachineIndex.TryResolveTitle(original.FileName, out var mameTitle))
                {
                    steamGridSearchTitle = mameTitle;
                    Log(UiText.Format("MainForm_Message_098", searchTerm, steamGridSearchTitle, MameMachineIndex.Version));
                }
                else
                {
                    Log(UiText.Format("MainForm_Message_099", searchTerm));
                }
            }

            var titleCandidates = GameNameMatcher.BuildSearchTerms(
                original, steamGridSearchTitle, platformId);
            var candidates = await SearchProviderCandidatesAsync(original, steamGridSearchTitle, platformId,
                (term, token) => client.SearchSteamGridGamesAsync(term, apiKey, token),
                candidate => candidate.Id, candidate => candidate.Name, cancellationToken);
            var relevantCandidates = _manualReviewSelections.ContainsKey(
                    BuildManualReviewKey(original.Id, provider))
                ? candidates
                : candidates.Where(candidate =>
                    GameNameMatcher.IsPlausibleCandidate(
                        titleCandidates, steamGridSearchTitle, candidate.Name, [candidate.Name])).ToArray();
            if (relevantCandidates.Count == 0)
            {
                return null;
            }

            // Candidate retrieval is provider-specific; candidate relevance,
            // scoring, automatic matching, and manual selection use shared logic.
            var selected = SelectExternalCandidate(relevantCandidates.Select(candidate =>
                new ScreenScraperGame(candidate.Id, candidate.Name, "", "", "", "", "", "", "", [], []))
                .ToArray(), steamGridSearchTitle, provider, titleCandidates, original);
            if (selected is null) return null;

            var media = await client.GetSteamGridMediaByGameIdAsync(
                selected.Id, apiKey, categories, cancellationToken);
            if (media.Count == 0) return null;
            if (!selected.Name.Equals(steamGridSearchTitle, StringComparison.OrdinalIgnoreCase))
                Log(UiText.Format("MainForm_Message_100", steamGridSearchTitle, selected.Name));
            return new ExternalScrapeResult(
                "steamgriddb:" + Path.GetFileNameWithoutExtension(original.FileName),
                selected.Name, "", "", "", "", "", "", "", media);
        }

        if (provider == "GitHub Raw")
        {
            var categories = settings.SourceMediaCategories.TryGetValue(provider, out var savedCategories)
                ? savedCategories
                : new List<string> { "image", "screenshot", "titlescreen" };
            var media = await ArtworkSourceClient.GetLibretroMediaUrlsAsync(
                original, categories, mediaHttp, cancellationToken);
            if (media.Count == 0) return null;
            return new ExternalScrapeResult(Path.GetFileNameWithoutExtension(original.FileName), original.Name,
                "", "", "", "", "", "", "", media);
        }

        if (provider == "GameTDB")
        {
            var url = await ArtworkSourceClient.GetGameTdbCoverUrlAsync(
                original, mediaHttp, cancellationToken, message => Log(message));
            if (string.IsNullOrWhiteSpace(url)) return null;
            var gameId = Path.GetFileNameWithoutExtension(new Uri(url).AbsolutePath);
            var media = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["image"] = url
            };
            return new ExternalScrapeResult(gameId, original.Name,
                "", "", "", "", "", "", "", media);
        }

        if (provider == "TheGamesDB")
        {
            var client = tgdb;
            if (client is null) return null;
            var candidates = await SearchTheGamesDbCandidatesAsync(
                original, searchTerm, platformId, client, cancellationToken,
                _manualReviewSelections.ContainsKey(BuildManualReviewKey(original.Id, provider)));
            if (candidates.Count == 0)
            {
                return null;
            }
            var selected = SelectExternalCandidate(candidates.Select(game =>
                new ScreenScraperGame(game.Id, game.Title, "", "",
                    game.Players, game.Rating, game.Overview, game.ReleaseDate, "",
                    game.AlternateTitles?.ToArray() ?? [], [],
                    game.CountryVersion, game.LanguageVersion)).ToArray(),
                searchTerm, provider,
                GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
            if (selected is null) return null;
            var selectedCandidate = candidates.First(game => game.Id == selected.Id);
            var includeMetadata = ProviderMetadataPolicy.ShouldIncludeMetadata(
                provider, settings.SourceDataCategories);
            var detail = includeMetadata
                ? await client.ResolveGameNamesAsync(selectedCandidate, cancellationToken)
                : selectedCandidate;
            var wantsImages = !settings.SourceMediaCategories.TryGetValue(provider, out var tgdbMediaCategories) ||
                tgdbMediaCategories.Any(category =>
                    category is "image" or "cover" or "screenshot" or "titlescreen" or "wheel" or "marquee" or "fanart");
            var images = wantsImages
                ? await client.GetImagesAsync(detail.Id, cancellationToken)
                : Array.Empty<TheGamesDbImage>();
            var media = MapTheGamesDbImages(images).ToDictionary(
                item => item.Key, item => item.Value, StringComparer.OrdinalIgnoreCase);
            var theGamesDbDescription = string.IsNullOrWhiteSpace(detail.Overview)
                ? "" : detail.Overview + Environment.NewLine + Environment.NewLine + "Data from TheGamesDB.net.";
            return new ExternalScrapeResult(detail.Id, detail.Title, theGamesDbDescription,
                detail.DeveloperIds, detail.PublisherIds, detail.ReleaseDate, detail.GenreIds,
                detail.Players, NormalizeExternalRating(detail.Rating), media);
        }

        if (provider == "ArcadeDB")
        {
            var needsExtendedMedia = settings.SourceMediaCategories.TryGetValue("ArcadeDB", out var arcadeCategories) &&
                arcadeCategories.Any(category =>
                    category.Equals("manual", StringComparison.OrdinalIgnoreCase) ||
                    category.Equals("fanart", StringComparison.OrdinalIgnoreCase) ||
                    category.Equals("wheel", StringComparison.OrdinalIgnoreCase) ||
                    category.Equals("bezel", StringComparison.OrdinalIgnoreCase));
            var hasManualSearchTerm = _manualReviewSearchTerms.ContainsKey(
                BuildManualReviewKey(original.Id, provider));
            var romSearchName = hasManualSearchTerm ? searchTerm :
                (string.IsNullOrWhiteSpace(original.FileName) ? original.RomPath : original.FileName);
            var result = await arcade!.LookupRomSetAsync(
                platformId, romSearchName, needsExtendedMedia, cancellationToken);
            if (!hasManualSearchTerm && result is null && MameMachineIndex.TryGetMachine(
                    string.IsNullOrWhiteSpace(original.FileName) ? original.RomPath : original.FileName,
                    out var mameMachine) &&
                !string.IsNullOrWhiteSpace(mameMachine?.CloneOf))
            {
                Log(UiText.Format("MainForm_Message_101", mameMachine.CloneOf));
                result = await arcade!.LookupRomSetAsync(platformId, mameMachine.CloneOf,
                    needsExtendedMedia, cancellationToken);
            }
            if (result is null)
            {
                return null;
            }
            var arcadeDescription = CleanArcadeHistory(result.Description);
            if (!string.IsNullOrWhiteSpace(result.CopyrightNotice))
                arcadeDescription = string.IsNullOrWhiteSpace(arcadeDescription)
                    ? result.CopyrightNotice
                    : arcadeDescription + Environment.NewLine + Environment.NewLine + result.CopyrightNotice;
            if (!string.IsNullOrWhiteSpace(arcadeDescription))
                arcadeDescription += Environment.NewLine + Environment.NewLine +
                    "Data from Arcade Database by motoschifo (adb.arcadeitalia.net).";
            var arcadeMedia = result.MediaUrls.ToDictionary(
                item => item.Key.Equals("cover", StringComparison.OrdinalIgnoreCase) ? "image" : item.Key,
                item => item.Value, StringComparer.OrdinalIgnoreCase);
            return new ExternalScrapeResult(result.RomSet, result.Title, arcadeDescription,
                "", result.Manufacturer, result.ReleaseYear, result.Genre.Replace(" / ", ", "),
                result.Players, result.Rating, arcadeMedia);
        }

        if (provider == "IGDB")
        {
            var candidates = await SearchProviderCandidatesAsync(original, searchTerm, platformId,
                (term, token) => igdb!.SearchGamesAsync(term, platformId, token), game => game.Id, game => game.Name, cancellationToken);
            if (candidates.Count == 0)
            {
                return null;
            }
            var selected = SelectExternalCandidate(candidates.Select(game =>
                new ScreenScraperGame(game.Id, game.Name, game.Developers, game.Publishers,
                    "", game.Rating, FirstNonEmpty(game.Summary, game.Storyline),
                    game.ReleaseDate, game.Genres, game.AlternateNames?.ToArray() ?? [], [])).ToArray(), searchTerm, provider,
                GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
            if (selected is null) return null;
            var detail = candidates.First(game => game.Id == selected.Id);
            return new ExternalScrapeResult(detail.Id, detail.Name,
                FirstNonEmpty(detail.Summary, detail.Storyline), detail.Developers,
                detail.Publishers, detail.ReleaseDate, detail.Genres, "",
                detail.Rating, detail.MediaUrls);
        }

        if (provider == "MobyGames")
        {
            var client = moby;
            if (client is null) return null;
            var candidates = await SearchProviderCandidatesAsync(original, searchTerm, platformId,
                (term, token) => client.SearchGamesAsync(term, platformId, token), game => game.Id, game => game.Title, cancellationToken);
            if (candidates.Count == 0)
            {
                return null;
            }
            var selected = SelectExternalCandidate(candidates.Select(game =>
                new ScreenScraperGame(game.Id, game.Title, "", "", "", game.Rating,
                    game.Description, game.ReleaseDate, game.Genre, [], [])).ToArray(), searchTerm, provider,
                GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
            if (selected is null) return null;
            var candidate = candidates.First(game => game.Id == selected.Id);
            var candidatePlatform = candidate.Platforms.FirstOrDefault();
            var selectedPlatform = candidatePlatform?.Id ?? "";
            var selectedPlatformName = candidatePlatform?.Name ?? "";
            var detail = await client.GetGameAsync(
                selected.Id, selectedPlatform, selectedPlatformName, cancellationToken);
            if (detail is null) return null;
            var mobyReleaseDate = FirstNonEmpty(candidatePlatform?.ReleaseDate ?? "", detail.ReleaseDate);
            return new ExternalScrapeResult(detail.Id, detail.Title, detail.Description,
                detail.Developer, detail.Publisher, mobyReleaseDate, detail.Genre,
                detail.Players, detail.Rating, detail.MediaUrls);
        }

        throw new NotSupportedException(UiText.Format("MainForm_Message_102", provider));
    }

    private async Task<IReadOnlyList<TheGamesDbGame>> SearchTheGamesDbCandidatesAsync(
        GameMetadata game, string fallbackSearchTerm, string platformId,
        TheGamesDbClient client, CancellationToken cancellationToken,
        bool includeAllCandidates = false)
    {
        var searchTerms = new List<string>();
        void AddTerm(string value)
        {
            var term = GameNameMatcher.CleanTitle(value);
            if (term.Length >= 2 && !searchTerms.Contains(term, StringComparer.OrdinalIgnoreCase))
                searchTerms.Add(term);
        }

        // Keep the raw ROM title first, then search a canonical title with
        // release/language suffixes removed. Natural full-text search can
        // return games matching only one generic word, so add a distinctive
        // trailing-token phrase as a separate recall query (e.g. "Ghost Sparta").
        AddTerm(fallbackSearchTerm);
        var titleVariants = GameNameMatcher.BuildTitleCandidates(fallbackSearchTerm);
        foreach (var variant in titleVariants) AddTerm(variant);
        var canonical = titleVariants.LastOrDefault() ?? fallbackSearchTerm;
        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "with", "from", "into", "onto", "over",
            "under", "this", "that", "a", "an", "of", "to", "in", "on", "at", "by"
        };
        var tokens = System.Text.RegularExpressions.Regex.Split(
                GameNameMatcher.CleanTitle(canonical), @"[^\p{L}\p{N}]+")
            .Where(token => token.Length >= 2 && !ignored.Contains(token))
            .ToArray();
        if (tokens.Length >= 2) AddTerm(string.Join(" ", tokens));
        if (tokens.Length >= 3) AddTerm(string.Join(" ", tokens.TakeLast(2)));

        var results = new List<TheGamesDbGame>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var term in searchTerms)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matches = await client.SearchGamesAsync(term, platformId, cancellationToken);
            var beforeCount = results.Count;
            foreach (var match in matches)
            {
                if (!string.IsNullOrWhiteSpace(match.Id) && seen.Add(match.Id))
                    results.Add(match);
            }
            Log(UiText.Format("MainForm_Message_110", platformId, term,
                matches.Count, results.Count - beforeCount, results.Count));
        }

        // Keep sequel identity and title plausibility in the shared matcher.
        // TheGamesDB supplies aliases; its primary title remains authoritative
        // for installment identity so a generic alias cannot bypass the check.
        if (includeAllCandidates) return results.ToArray();
        return results.Where(candidate =>
        {
            var candidateTitles = (candidate.AlternateTitles ?? Array.Empty<string>())
                .Append(candidate.Title)
                .Where(title => !string.IsNullOrWhiteSpace(title))
                .ToArray();
            return GameNameMatcher.IsPlausibleCandidate(
                searchTerms, canonical, candidate.Title, candidateTitles);
        }).ToArray();
    }

    private ScreenScraperGame? SelectExternalCandidate(
        IReadOnlyList<ScreenScraperGame> candidates, string searchTerm, string provider,
        IReadOnlyList<string>? searchTerms = null, GameMetadata? original = null)
    {
        if (candidates.Count == 0)
        {
            return null;
        }

        if (original is not null && _manualReviewSelections.TryGetValue(
                BuildManualReviewKey(original.Id, provider), out var selectedId))
        {
            var manuallySelected = candidates.FirstOrDefault(candidate =>
                candidate.Id.Equals(selectedId, StringComparison.OrdinalIgnoreCase));
            if (manuallySelected is not null)
            {
                Log(UiText.Format("PendingReview_Log_Confirmed", provider, original.Name, manuallySelected.Name));
                return manuallySelected;
            }
            Log(UiText.Format("PendingReview_Log_CandidateMissing", provider, original.Name, selectedId));
            return null;
        }

        var terms = searchTerms ?? [searchTerm];
        var decision = GameMatchDecisionPolicy.Evaluate(
            candidates, terms, searchTerm,
            candidate => candidate.Name,
            candidate => candidate.AlternateNames);

        if (decision.Kind == GameMatchDecisionKind.NoCandidates)
        {
            Log(UiText.Format("MainForm_Message_104", provider, searchTerm, 0, ""));
            return null;
        }

        var rankingSummary = string.Join("；", decision.RankedCandidates.Take(3)
            .Select((item, index) => UiText.Format(
                "MainForm_Message_103", index + 1, item.Candidate.Name, item.Score, item.MatchedTitle)));
        Log(UiText.Format("MainForm_Message_104", provider,
            searchTerm, decision.RankedCandidates.Count, rankingSummary));

        if (decision.Kind != GameMatchDecisionKind.UniqueExactMatch ||
            decision.Selected is null)
        {
            // Keep the complete provider-neutral candidate set for scoring.
            // Normal scraping skips ambiguous and fuzzy-only results without opening manual selection.
            Log(UiText.Format("MainForm_Message_107", provider));
            return null;
        }

        Log(UiText.Format("MainForm_Message_105", provider, searchTerm,
            decision.Selected.Candidate.Name, decision.Selected.Score));
        return decision.Selected.Candidate;
    }

    private static SupplementalScrapeCandidate ToSupplementalScrapeCandidate(ScreenScraperGame candidate) =>
        new(
            candidate.Id, candidate.Name, candidate.Developer, candidate.Publisher,
            candidate.Players, candidate.Rating, candidate.Synopsis, candidate.ReleaseDate,
            candidate.Genre, candidate.CountryVersion, candidate.LanguageVersion,
            candidate.AlternateNames,
            candidate.MediaAssets
                .Where(asset => IsHttpImageUrl(asset.Url))
                .GroupBy(asset => NormalizeReviewMediaKey(asset.Type), StringComparer.OrdinalIgnoreCase)
                .Where(group => !string.IsNullOrWhiteSpace(group.Key))
                .ToDictionary(group => group.Key, group => group.First().Url, StringComparer.OrdinalIgnoreCase),
            candidate.MatchScore, candidate.MatchedTitle);

    private static string BuildManualReviewKey(string gameId, string provider) =>
        gameId + "\u001f" + provider;

    private static bool IsHttpImageUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https";

    private static string NormalizeReviewMediaKey(string type) => type.Trim().ToLowerInvariant() switch
    {
        "sstitle" or "titlescreen" or "title screen" or "title-screen" or "title" => "titlescreen",
        "box-2d" or "box2d" or "boxart" or "image" or "cover" => "image",
        "ss" or "screenshot" or "snap" or "fanart" => "screenshot",
        "clearlogo" or "logo" or "wheel" => "logo",
        _ => ""
    };

    private static IReadOnlyList<ScreenScraperMediaAsset> ToReviewMediaAssets(
        IReadOnlyDictionary<string, string> mediaUrls) => mediaUrls
        .Where(pair => IsHttpImageUrl(pair.Value))
        .Select(pair => new ScreenScraperMediaAsset(
            pair.Key.Equals("screenshot", StringComparison.OrdinalIgnoreCase) ? "ss" : pair.Key,
            pair.Value, "", "", ""))
        .ToArray();

    private async Task<IReadOnlyList<ScreenScraperGame>> SearchSupplementalCandidatesAsync(
        SupplementalScrapeRequest pending, string searchTerm, AppSettings settings,
        CancellationToken cancellationToken)
    {
        // Match ES-DE's REFINE SEARCH behavior: submit the user's current
        // search string as-is. Do not fan it out into unrelated single-word
        // searches; the user can refine the query and run it again.
        cancellationToken.ThrowIfCancellationRequested();
        var candidates = await SearchSupplementalCandidatesForTermAsync(
            pending, searchTerm.Trim(), settings, cancellationToken);

        // Rank only candidates actually returned by the provider. Never split
        // the user's query into unrelated requests or invent local candidates.
        return candidates
            .Select((candidate, index) => new
            {
                Candidate = candidate,
                Index = index,
                Score = GameNameMatcher.ScoreFuzzySearch(
                    searchTerm, candidate.AlternateNames.Append(candidate.Name))
            })
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Index)
            .Select(item => item.Candidate)
            .ToArray();
    }

    private async Task<IReadOnlyList<ScreenScraperGame>> SearchSupplementalCandidatesForTermAsync(
        SupplementalScrapeRequest pending, string searchTerm, AppSettings settings,
        CancellationToken cancellationToken)
    {
        switch (pending.Provider)
        {
            case "ScreenScraper":
            {
                using var client = new ScreenScraperClient(settings);
                return await client.SearchGamesForPlatformAsync(
                    settings.ApiCredentials, searchTerm, pending.PlatformId, cancellationToken);
            }
            case "TheGamesDB":
            {
                using var client = new TheGamesDbClient(settings);
                var games = await client.SearchGamesAsync(searchTerm, pending.PlatformId, cancellationToken);
                return games.Select(game => new ScreenScraperGame(
                    game.Id, game.Title, "", "", game.Players, game.Rating, game.Overview,
                    game.ReleaseDate, "", game.AlternateTitles?.ToArray() ?? [],
                    [], game.CountryVersion, game.LanguageVersion)).ToArray();
            }
            case "IGDB":
            {
                using var client = new IgdbClient(settings);
                var games = await client.SearchGamesAsync(searchTerm, pending.PlatformId, cancellationToken);
                return games.Select(game => new ScreenScraperGame(
                    game.Id, game.Name, game.Developers, game.Publishers, "", game.Rating,
                    FirstNonEmpty(game.Summary, game.Storyline), game.ReleaseDate, game.Genres,
                    game.AlternateNames?.ToArray() ?? [], ToReviewMediaAssets(game.MediaUrls)))
                    .ToArray();
            }
            case "MobyGames":
            {
                using var client = new MobyGamesClient(settings);
                var games = await client.SearchGamesAsync(searchTerm, pending.PlatformId, cancellationToken);
                return games.Select(game => new ScreenScraperGame(
                    game.Id, game.Title, game.Developer, game.Publisher, game.Players,
                    game.Rating, game.Description, game.ReleaseDate, game.Genre, [],
                    ToReviewMediaAssets(game.MediaUrls))).ToArray();
            }
            case "Steam":
            case "GOG":
            {
                using var client = new PcStoreClient(settings);
                var games = pending.Provider.Equals("Steam", StringComparison.OrdinalIgnoreCase)
                    ? await client.SearchSteamAsync(searchTerm, cancellationToken)
                    : await client.SearchGogAsync(searchTerm, cancellationToken);
                return games.Select(game => new ScreenScraperGame(
                    game.Id, game.Name, "", "", "", "", "", "", "", [], [])).ToArray();
            }
            case "SteamGridDB":
            {
                if (!settings.ApiCredentials.TryGetValue("SteamGridDB.ApiKey", out var apiKey) ||
                    string.IsNullOrWhiteSpace(apiKey))
                    throw new InvalidOperationException(UiText.Get("PcStore_SteamGridDB_ApiKeyRequired"));
                using var client = new PcStoreClient(settings);
                var games = await client.SearchSteamGridGamesAsync(searchTerm, apiKey, cancellationToken);
                return games.Select(game => new ScreenScraperGame(
                    game.Id, game.Name, "", "", "", "", "", "", "", [], [])).ToArray();
            }
            case "ArcadeDB":
            {
                using var client = new ArcadeDbClient(settings);
                var result = await client.LookupRomSetAsync(
                    pending.PlatformId, searchTerm, false, cancellationToken);
                if (result is null) return [];
                return
                [
                    new ScreenScraperGame(result.RomSet, result.Title, result.Manufacturer, "",
                        result.Players, result.Rating, result.Description, result.ReleaseYear,
                        result.Genre, [], ToReviewMediaAssets(result.MediaUrls))
                ];
            }
            case "LaunchBox":
            {
                using var mediaHttp = NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(3));
                using var client = new LaunchBoxClient(settings);
                await client.EnsureDatabaseAsync(mediaHttp, cancellationToken);
                var game = await client.LookupAsync(pending.Game, mediaHttp, cancellationToken, searchTerm);
                if (game is null) return [];
                return
                [
                    new ScreenScraperGame(game.Id, game.Name, game.Developer, game.Publisher,
                        game.Players, game.Rating, game.Description, game.ReleaseDate, game.Genre,
                        [], ToReviewMediaAssets(game.MediaUrls))
                ];
            }
            default:
                throw new NotSupportedException(
                    UiText.Format("SupplementalScrape_ProviderUnsupported", pending.Provider));
        }
    }

    private async Task<SupplementalScrapeRequest> EnrichSupplementalScrapePreviewsAsync(
        SupplementalScrapeRequest pending, AppSettings settings, CancellationToken cancellationToken)
    {
        var candidates = pending.Candidates.ToArray();

        static SupplementalScrapeCandidate AddArtwork(
            SupplementalScrapeCandidate candidate, IReadOnlyDictionary<string, string> media)
        {
            var updatedMedia = candidate.MediaUrls.ToDictionary(
                pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
            foreach (var pair in media)
            {
                var key = NormalizeReviewMediaKey(pair.Key);
                if (key.Length > 0 && IsHttpImageUrl(pair.Value) && !updatedMedia.ContainsKey(key))
                    updatedMedia[key] = pair.Value;
            }
            return candidate with { MediaUrls = updatedMedia };
        }

        try
        {
            if (pending.Provider.Equals("TheGamesDB", StringComparison.OrdinalIgnoreCase))
            {
                using var client = new TheGamesDbClient(settings);
                for (var index = 0; index < candidates.Length; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var detail = await client.GetGameAsync(candidates[index].Id, cancellationToken);
                        if (detail is not null)
                        {
                            candidates[index] = candidates[index] with
                            {
                                Developer = FirstNonEmpty(detail.DeveloperIds, candidates[index].Developer),
                                Publisher = FirstNonEmpty(detail.PublisherIds, candidates[index].Publisher),
                                ReleaseDate = FirstNonEmpty(detail.ReleaseDate, candidates[index].ReleaseDate)
                            };
                        }
                        var images = await client.GetImagesAsync(candidates[index].Id, cancellationToken);
                        var artwork = MapTheGamesDbImages(images);
                        candidates[index] = AddArtwork(candidates[index], artwork);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        Log(UiText.Format("PendingReview_Log_PreviewFailed",
                            pending.Provider, candidates[index].Name));
                    }
                }
            }
            else if (pending.Provider.Equals("Steam", StringComparison.OrdinalIgnoreCase) ||
                     pending.Provider.Equals("GOG", StringComparison.OrdinalIgnoreCase))
            {
                using var client = new PcStoreClient(settings);
                for (var index = 0; index < candidates.Length; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var detail = pending.Provider.Equals("Steam", StringComparison.OrdinalIgnoreCase)
                            ? await client.GetSteamGameAsync(candidates[index].Id, cancellationToken)
                            : await client.GetGogGameAsync(candidates[index].Id, cancellationToken);
                        if (detail is not null)
                        {
                            candidates[index] = candidates[index] with
                            {
                                Developer = FirstNonEmpty(detail.Developer, candidates[index].Developer),
                                Publisher = FirstNonEmpty(detail.Publisher, candidates[index].Publisher),
                                ReleaseDate = FirstNonEmpty(detail.ReleaseDate, candidates[index].ReleaseDate)
                            };
                            candidates[index] = AddArtwork(candidates[index], detail.MediaUrls);
                        }
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        Log(UiText.Format("PendingReview_Log_PreviewFailed",
                            pending.Provider, candidates[index].Name));
                    }
                }
            }
            else if (pending.Provider.Equals("SteamGridDB", StringComparison.OrdinalIgnoreCase))
            {
                if (!settings.ApiCredentials.TryGetValue("SteamGridDB.ApiKey", out var apiKey) ||
                    string.IsNullOrWhiteSpace(apiKey))
                    throw new InvalidOperationException(UiText.Get("PcStore_SteamGridDB_ApiKeyRequired"));

                using var client = new PcStoreClient(settings);
                var categories = new[] { "image", "fanart", "wheel" };
                for (var index = 0; index < candidates.Length; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var artwork = await client.GetSteamGridMediaByGameIdAsync(
                            candidates[index].Id, apiKey, categories, cancellationToken);
                        candidates[index] = AddArtwork(candidates[index], artwork);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        Log(UiText.Format("PendingReview_Log_PreviewFailed",
                            pending.Provider, candidates[index].Name));
                    }
                }
            }
            else if (pending.Provider.Equals("MobyGames", StringComparison.OrdinalIgnoreCase))
            {
                using var client = new MobyGamesClient(settings);
                // Respect the provider's request interval, but attempt every candidate
                // so each one gets the same artwork-selection opportunity.
                for (var index = 0; index < candidates.Length; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var matches = await client.SearchGamesAsync(
                            candidates[index].Name, pending.PlatformId, cancellationToken);
                        var match = matches.FirstOrDefault(game =>
                            game.Id.Equals(candidates[index].Id, StringComparison.OrdinalIgnoreCase));
                        var platform = match?.Platforms.FirstOrDefault();
                        if (platform is null) continue;

                        var detail = await client.GetGameAsync(match!.Id, platform.Id, platform.Name, cancellationToken);
                        if (detail is not null)
                        {
                            candidates[index] = candidates[index] with
                            {
                                Developer = FirstNonEmpty(detail.Developer, candidates[index].Developer),
                                Publisher = FirstNonEmpty(detail.Publisher, candidates[index].Publisher),
                                ReleaseDate = FirstNonEmpty(detail.ReleaseDate, candidates[index].ReleaseDate)
                            };
                            candidates[index] = AddArtwork(candidates[index], detail.MediaUrls);
                        }
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        Log(UiText.Format("PendingReview_Log_PreviewFailed",
                            pending.Provider, candidates[index].Name));
                    }
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            Log(UiText.Format("PendingReview_Log_PreviewFailed",
                pending.Provider, pending.SearchTerm));
        }

        return pending with { Candidates = candidates };
    }

    private static bool SupportsSupplementalSearch(string provider) => provider is
        "ScreenScraper" or "TheGamesDB" or "IGDB" or "MobyGames" or
        "Steam" or "GOG" or "SteamGridDB" or "ArcadeDB" or "LaunchBox";

    private async Task StartSupplementalScrapeForSelectedGameAsync()
    {
        if (_busyControlStates.Count > 0) return;
        if (_romFilesList.SelectedItems.Count != 1 ||
            _romFilesList.SelectedItems[0].Tag is not GameMetadata game)
            return;

        if (!_games.Contains(game)) return;

        var provider = GetActiveMetadataProvider();
        if (!SupportsSupplementalSearch(provider))
        {
            ShowMessage(this, UiText.Format("SupplementalScrape_ProviderUnsupported", provider),
                UiText.Get("Legacy_0422"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (!SourceProviderCatalog.IsAvailable(provider) ||
            !IsProviderSupportedOnPlatform(provider, GetScrapePlatformId(game)))
        {
            ShowMessage(this, UiText.Format("PendingReview_ProviderUnavailable", provider),
                UiText.Get("Legacy_0422"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!EnsureScrapePlatformSelected([game])) return;
        var searchTerm = GetExternalSearchTerm(game);
        if (string.IsNullOrWhiteSpace(searchTerm))
            searchTerm = Path.GetFileNameWithoutExtension(
                string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);

        var request = new SupplementalScrapeRequest(
            game, provider, searchTerm, GetScrapePlatformId(game), []);
        using var supplementalCancellation = new CancellationTokenSource();
        _selectedScrapeCancellation = supplementalCancellation;
        try
        {
            await SupplementalScrapeGameAsync(request, supplementalCancellation.Token);
        }
        catch (OperationCanceledException) when (supplementalCancellation.IsCancellationRequested)
        {
            Log(UiText.Get("Legacy_0426"));
            _statusLabel.Text = UiText.Get("Legacy_0603");
        }
        catch (Exception ex)
        {
            Log(UiText.Format("MainForm_Message_092", provider, ex));
            ShowMessage(this, UiText.Normalize(ex.Message),
                UiText.Format("PendingReview_Search_Title", provider),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _selectedScrapeCancellation = null;
        }
    }

    private async Task SupplementalScrapeGameAsync(
        SupplementalScrapeRequest pending, CancellationToken cancellationToken)
    {
        var reviewSettings = await _settingsStore.LoadAsync();
        var manualSearchTerm = pending.SearchTerm;
        ScreenScraperGame selectedCandidate;
        SupplementalScrapeCandidate? sourceCandidate;

        while (true)
        {
            if (pending.Candidates.Count == 0)
            {
                IReadOnlyList<ScreenScraperGame> manualCandidates;
                while (true)
                {
                    using var searchForm = new ManualGameSearchForm(pending.Provider, manualSearchTerm);
                    if (searchForm.ShowDialog(this) != DialogResult.OK) return;
                    manualSearchTerm = searchForm.SearchTerm;
                    var previousSearchStatus = _statusLabel.Text;
                    try
                    {
                        SetBusy(true, UiText.Format("PendingReview_Status_Searching", pending.Provider));
                        manualCandidates = await SearchSupplementalCandidatesAsync(
                            pending, manualSearchTerm, reviewSettings, cancellationToken);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        ShowMessage(this, UiText.Normalize(ex.Message),
                            UiText.Format("PendingReview_Search_Title", pending.Provider),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    finally
                    {
                        SetBusy(false);
                        _statusLabel.Text = previousSearchStatus;
                    }

                    manualCandidates = manualCandidates
                        .Where(candidate => !string.IsNullOrWhiteSpace(candidate.Id) &&
                                            !string.IsNullOrWhiteSpace(candidate.Name))
                        .Select(candidate => candidate with
                        {
                            Id = candidate.Id.Trim(),
                            Name = candidate.Name.Trim()
                        })
                        .GroupBy(candidate => candidate.Id, StringComparer.OrdinalIgnoreCase)
                        .Select(group => group.First())
                        .ToArray();

                    if (manualCandidates.Count > 0) break;
                    ShowMessage(this, UiText.Format("PendingReview_Search_NoResults", pending.Provider),
                        UiText.Get("Legacy_0422"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                pending = pending with
                {
                    SearchTerm = manualSearchTerm,
                    Candidates = manualCandidates.Select(ToSupplementalScrapeCandidate).ToArray()
                };
            }

            var previousStatus = _statusLabel.Text;
            try
            {
                SetBusy(true, UiText.Format("PendingReview_Status_LoadingPreviews", pending.Provider));
                pending = await EnrichSupplementalScrapePreviewsAsync(
                    pending, reviewSettings, cancellationToken);
            }
            finally
            {
                SetBusy(false);
                _statusLabel.Text = previousStatus;
            }

            var candidates = pending.Candidates.Select(candidate => new ScreenScraperGame(
                candidate.Id, candidate.Name, candidate.Developer, candidate.Publisher,
                candidate.Players, candidate.Rating, candidate.Description, candidate.ReleaseDate,
                candidate.Genre, candidate.AlternateNames.ToArray(),
                candidate.MediaUrls.Select(pair => new ScreenScraperMediaAsset(
                    pair.Key.Equals("screenshot", StringComparison.OrdinalIgnoreCase) ? "ss" : pair.Key,
                    pair.Value, "", "", "")).ToArray(),
                candidate.Region, candidate.Language, "", candidate.MatchedTitle, candidate.MatchScore)).ToArray();

            using var screenshotCache = new CandidateScreenshotCache();
            using var screenshotHttp = NetworkHttpClientFactory.Create(reviewSettings, TimeSpan.FromSeconds(20));
            var cacheStatus = _statusLabel.Text;
            try
            {
                SetBusy(true, UiText.Format("PendingReview_Status_LoadingPreviews", pending.Provider));
                candidates = (await screenshotCache.CacheAsync(
                    candidates, screenshotHttp, cancellationToken)).ToArray();
            }
            finally
            {
                SetBusy(false);
                _statusLabel.Text = cacheStatus;
            }

            var platformName = PlatformDefinition.All.FirstOrDefault(platform =>
                platform.Id.Equals(pending.PlatformId, StringComparison.OrdinalIgnoreCase))?.DisplayName
                ?? pending.PlatformId;
            using var picker = new GameMatchSelectionForm(
                candidates, pending.SearchTerm, pending.Provider, platformName);
            var pickerResult = picker.ShowDialog(this);
            if (picker.RefineSearchRequested)
            {
                // Keep the current query as the starting point and let the user
                // refine it just as in ES-DE's REFINE SEARCH flow.
                manualSearchTerm = pending.SearchTerm;
                pending = pending with { Candidates = [] };
                continue;
            }

            if (pickerResult != DialogResult.OK || picker.SelectedGame is null) return;
            selectedCandidate = picker.SelectedGame;
            sourceCandidate = pending.Candidates.FirstOrDefault(candidate =>
                candidate.Id.Equals(selectedCandidate.Id, StringComparison.OrdinalIgnoreCase)) ??
                pending.Candidates.FirstOrDefault(candidate =>
                    candidate.Name.Equals(selectedCandidate.Name, StringComparison.OrdinalIgnoreCase) &&
                    candidate.Region.Equals(selectedCandidate.CountryVersion, StringComparison.OrdinalIgnoreCase) &&
                    candidate.Language.Equals(selectedCandidate.LanguageVersion, StringComparison.OrdinalIgnoreCase));
            break;
        }

        var selectedGameForScrape = selectedCandidate with
        {
            MediaAssets = sourceCandidate is not null
                ? sourceCandidate.MediaUrls.Select(pair => new ScreenScraperMediaAsset(
                    pair.Key.Equals("screenshot", StringComparison.OrdinalIgnoreCase) ? "ss" : pair.Key,
                    pair.Value, "", "", "")).ToArray()
                : selectedCandidate.MediaAssets.Where(asset => !File.Exists(asset.Url)).ToArray()
        };
        if (!_games.Contains(pending.Game)) return;
        if (!_scrapeProviderBox.Items.Cast<object>().Any(value =>
                value.ToString()?.Equals(pending.Provider, StringComparison.OrdinalIgnoreCase) == true))
        {
            ShowMessage(this, UiText.Format("PendingReview_ProviderUnavailable", pending.Provider),
                UiText.Get("Legacy_0422"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (pending.Provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase))
        {
            _isSwitchingScrapeProvider = true;
            try
            {
                _scrapeProviderBox.SelectedItem = "ScreenScraper";
                if (!await PrepareProviderWorkspaceAsync("ScreenScraper")) return;
            }
            finally { _isSwitchingScrapeProvider = false; }

            SetBusy(true, UiText.Format("PendingReview_Status_Applying", pending.Game.Name));
            var metadataApplied = false;
            try
            {
                using var client = new ScreenScraperClient(reviewSettings);
                ApplyScreenScraperResult(pending.Game, selectedGameForScrape,
                    pending.PlatformId, reviewSettings, overwriteExisting: true);
                metadataApplied = true;
                await DownloadConfiguredMediaAsync(
                    pending.Game, reviewSettings, client, cancellationToken, overwriteExisting: true);
                RefreshGameRows();
                await PromptSavePlatformGamelistAsync(1);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                RefreshGameRows();
                if (metadataApplied)
                    await PromptSavePlatformGamelistAsync(1);
                throw;
            }
            finally
            {
                SetBusy(false);
            }
            return;
        }

        var reviewKey = BuildManualReviewKey(pending.Game.Id, pending.Provider);
        try
        {
            _isSwitchingScrapeProvider = true;
            try
            {
                _scrapeProviderBox.SelectedItem = _scrapeProviderBox.Items.Cast<object>()
                    .First(value => value.ToString()?.Equals(pending.Provider, StringComparison.OrdinalIgnoreCase) == true);
                if (!await PrepareProviderWorkspaceAsync(pending.Provider)) return;
            }
            finally { _isSwitchingScrapeProvider = false; }

            _manualReviewApplied.Remove(reviewKey);
            _manualReviewSelections[reviewKey] = selectedCandidate.Id;
            _manualReviewSearchTerms[reviewKey] = pending.SearchTerm;
            await LookupSelectedWithExternalProviderAsync(
                [pending.Game], pending.Provider, cancellationToken);
            _manualReviewApplied.Remove(reviewKey);
        }
        finally
        {
            _manualReviewSelections.Remove(reviewKey);
            _manualReviewSearchTerms.Remove(reviewKey);
        }
    }


    private async Task<IReadOnlyList<T>> SearchProviderCandidatesAsync<T>(
        GameMetadata game, string fallbackSearchTerm, string platformId,
        Func<string, CancellationToken, Task<IReadOnlyList<T>>> search,
        Func<T, string> getId, Func<T, string> getTitle,
        CancellationToken cancellationToken)
        where T : class
    {
        var terms = GameNameMatcher.BuildSearchTerms(game, fallbackSearchTerm, platformId);
        var results = new List<T>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var term in terms)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matches = await search(term, cancellationToken);
            var beforeCount = results.Count;
            foreach (var match in matches)
            {
                var id = getId(match);
                if (string.IsNullOrWhiteSpace(id) || seen.Add(id))
                    results.Add(match);
            }
            Log(UiText.Format("MainForm_Message_110", platformId, term, matches.Count, results.Count - beforeCount, results.Count));

            // Search every safe title variant before deciding uniqueness. Stopping
            // after an early apparent winner can hide a duplicate regional edition
            // returned by a later query and cause an incomplete candidate set to be selected automatically.
        }
        return results;
    }

    private void ApplyExternalProviderResult(
        GameMetadata game, string provider, ExternalScrapeResult result, AppSettings settings,
        bool overwriteExisting = false)
    {
        var includeMetadata = ProviderMetadataPolicy.ShouldIncludeMetadata(
            provider, settings.SourceDataCategories);
        if (includeMetadata)
        {
            game.HasProviderMetadata |= ProviderMetadataPolicy.HasMetadataContent(
                result.Description, result.Developer, result.Publisher);
            if ((overwriteExisting || (!game.HasLocalizedName && !ContainsCjkText(game.Name))) &&
                !string.IsNullOrWhiteSpace(result.Name))
                game.Name = result.Name;
            else if (game.HasLocalizedName || ContainsCjkText(game.Name))
                Log(UiText.Format("MainForm_Message_057", game.Name));

            if ((overwriteExisting || (!game.HasLocalizedDescription && !ContainsCjkText(game.Description))) &&
                !string.IsNullOrWhiteSpace(result.Description))
                game.Description = result.Description;
            else if (game.HasLocalizedDescription || ContainsCjkText(game.Description))
                Log(UiText.Format("MainForm_Message_058", game.Name));

            if (!string.IsNullOrWhiteSpace(result.Developer)) game.Developer = result.Developer;
            if (!string.IsNullOrWhiteSpace(result.Publisher)) game.Publisher = result.Publisher;
            if (!string.IsNullOrWhiteSpace(result.ReleaseDate)) game.ReleaseDate = result.ReleaseDate;
            if (!string.IsNullOrWhiteSpace(result.Genre)) game.Genre = result.Genre;
            if (!string.IsNullOrWhiteSpace(result.Players)) game.Players = result.Players;
            if (!string.IsNullOrWhiteSpace(result.Rating)) game.Rating = NormalizeExternalRating(result.Rating);
        }

        game.SourceGameIds[provider] = result.Id;
        game.Source = provider;
        var reviewKey = BuildManualReviewKey(game.Id, provider);
        if (_manualReviewSelections.ContainsKey(reviewKey))
            _manualReviewApplied.Add(reviewKey);
    }

    private async Task DownloadExternalProviderMediaAsync(
        GameMetadata game, string provider, IReadOnlyDictionary<string, string> mediaUrls,
        AppSettings settings, HttpClient http, CancellationToken cancellationToken,
        bool overwriteExisting = false)
    {
        var selected = settings.SourceMediaCategories.TryGetValue(provider, out var saved)
            ? saved.ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(["image", "screenshot"], StringComparer.OrdinalIgnoreCase);
        if (selected.Contains("cover")) selected.Add("image");
        var fileBaseName = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);

        foreach (var mediaKey in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!mediaUrls.TryGetValue(mediaKey, out var url) || string.IsNullOrWhiteSpace(url))
                continue;

            var folder = AppPaths.GetMediaDirectory(GetGameDataFolderName(GetScrapePlatformId(game)),
                provider, mediaKey, GetGameRomRelativeDirectory(game));
            Directory.CreateDirectory(folder);
            var existing = game.Media.TryGetValue(mediaKey, out var stored)
                ? FindStoredMediaFile(folder, stored)
                : null;
            existing ??= FindExistingMediaFile(folder, fileBaseName, mediaKey);
            if (!overwriteExisting && existing is not null)
            {
                game.Media[mediaKey] = existing;
                continue;
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                uri.Scheme is not ("http" or "https"))
            {
                Log(UiText.Format("MainForm_Message_112", provider, game.Name, mediaKey));
                continue;
            }

            try
            {
                if (provider.Equals("ArcadeDB", StringComparison.OrdinalIgnoreCase))
                    await Task.Delay(1000, cancellationToken);
                using var response = await http.GetAsync(uri,
                    HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    Log(UiText.Format("MainForm_Message_113", provider, game.Name, mediaKey, (int)response.StatusCode));
                    continue;
                }

                var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                if (bytes.Length == 0) continue;
                var extension = Path.GetExtension(uri.AbsolutePath);
                if (string.IsNullOrWhiteSpace(extension))
                    extension = response.Content.Headers.ContentType?.MediaType switch
                    {
                        "image/jpeg" => ".jpg",
                        "image/png" => ".png",
                        "video/mp4" => ".mp4",
                        "application/pdf" => ".pdf",
                        _ => ".bin"
                    };
                var mediaSuffix = mediaKey.Equals("bezel-4-3", StringComparison.OrdinalIgnoreCase) ||
                    mediaKey.Equals("bezel-16-9", StringComparison.OrdinalIgnoreCase)
                        ? "-" + SanitizeExternalFileName(mediaKey)
                        : "";
                var path = Path.Combine(folder,
                    SanitizeExternalFileName(fileBaseName) + mediaSuffix + extension);
                await File.WriteAllBytesAsync(path, bytes, cancellationToken);
                if (overwriteExisting)
                    RemoveReplacedMediaFile(existing, path);
                game.Media[mediaKey] = path;
                Log(UiText.Format("MainForm_Message_114", provider, game.Name, mediaKey));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { Log(UiText.Format("MainForm_Message_115", provider, game.Name, mediaKey, ex.Message)); }
        }
    }

    private static IReadOnlyDictionary<string, string> MapTheGamesDbImages(
        IReadOnlyList<TheGamesDbImage> images)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var image in images)
        {
            var type = image.Type.ToLowerInvariant();
            var side = image.Side.ToLowerInvariant();
            var key = type switch
            {
                "boxart" when side is "" or "front" => "image",
                "screenshot" => "screenshot",
                "titlescreen" or "title screen" => "titlescreen",
                "clearlogo" or "logo" => "logo",
                "wheel" => "wheel",
                "marquee" or "screenmarquee" => "marquee",
                "banner" => "banner",
                _ => ""
            };
            if (key.Length > 0 && !result.ContainsKey(key))
                result[key] = image.Url;
        }
        return result;
    }

    private static bool ContainsCjkText(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Any(ch =>
            (ch >= '\u3400' && ch <= '\u4DBF') ||
            (ch >= '\u4E00' && ch <= '\u9FFF') ||
            (ch >= '\uF900' && ch <= '\uFAFF'));

    private static string CleanArcadeHistory(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var description = value;
        foreach (var marker in new[] { "- TECHNICAL", "- CONTRIBUTE" })
        {
            var index = description.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (index >= 0) description = description[..index];
        }
        description = System.Text.RegularExpressions.Regex.Replace(
            description, @"^.+\\s\\d+\\syears ago.*$", "",
            System.Text.RegularExpressions.RegexOptions.Multiline);
        description = System.Text.RegularExpressions.Regex.Replace(
            description, @"^.+\\s\\([cC]\\).*\\d{2,4}.*$", "",
            System.Text.RegularExpressions.RegexOptions.Multiline);
        return description.Trim();
    }

    private static string GetExternalSearchTerm(GameMetadata game)
    {
        var raw = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        var terms = GameNameMatcher.BuildSearchTerms(game, raw, game.PlatformId);
        return terms.FirstOrDefault() ?? raw.Trim();
    }

    private static string NormalizeExternalRating(string value)
    {
        if (!double.TryParse(value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var score) ||
            score < 0 || score > 100)
            return "";
        var normalized = score > 1 ? score / 100d : score;
        var rounded = Math.Round(normalized * 10, MidpointRounding.AwayFromZero);
        return (rounded / 10d).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";

    private static void RemoveReplacedMediaFile(string? previousPath, string replacementPath)
    {
        if (string.IsNullOrWhiteSpace(previousPath) ||
            previousPath.Equals(replacementPath, StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            if (File.Exists(previousPath))
                File.Delete(previousPath);
        }
        catch (Exception ex)
        {
            // The replacement is already saved and referenced. A stale file
            // cleanup failure must not turn a successful fuzzy search into an error.
            System.Diagnostics.Debug.WriteLine(
                $"Unable to remove replaced media '{previousPath}': {ex.Message}");
        }
    }

    private static string SanitizeExternalFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(value.Select(ch =>
            invalid.Contains(ch) || ch is '/' or '\\' ? '_' : ch).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(safe) ? "game" : safe;
    }

    private async Task DownloadAllMatchedMediaAsync()
    {
        var matchedGames = _games.Where(game =>
            !string.IsNullOrWhiteSpace(game.ScreenScraperGameId) &&
            !string.IsNullOrWhiteSpace(game.ScreenScraperSystemId)).ToList();
        if (matchedGames.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0074"),
                UiText.Get("Legacy_0075"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var mediaPreferences = await _settingsStore.LoadAsync();
        var defaultCategories = mediaPreferences.SourceMediaCategories.TryGetValue("ScreenScraper", out var savedCategories)
            ? savedCategories : null;
        using var selection = new MediaSelectionForm(defaultCategories);
        if (selection.ShowDialog(this) != DialogResult.OK) return;
        var selectedMedia = selection.SelectedMedia;
        if (selectedMedia.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0076"), UiText.Get("Legacy_0077"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        mediaPreferences.SourceMediaCategories["ScreenScraper"] = selectedMedia.Select(media => media.Key).ToList();
        await _settingsStore.SaveAsync(mediaPreferences);
        Log(UiText.Format("MainForm_Message_116", string.Join(", ", selectedMedia.Select(media => media.Key))));

        var totalOperations = matchedGames.Count * selectedMedia.Count;
        if (ShowMessage(this,
            UiText.Format("MainForm_Message_117", matchedGames.Count, selectedMedia.Count, totalOperations) +
            UiText.Get("Legacy_0496"),
            UiText.Get("Legacy_0158"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        using var batchCancellation = new CancellationTokenSource();
        _batchLookupCancellation = batchCancellation;

        var downloaded = 0;
        var skipped = 0;        var failed = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var stoppedByQuota = false;
        var completed = 0;
        var delayMilliseconds = 6000;
        var downloadConcurrency = 1;

        SetBusy(true, UiText.Get("Legacy_0159"));
        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = Math.Max(1, totalOperations);
        _progressBar.Value = 0;

        try
        {
            var settings = await _settingsStore.LoadAsync();
            if (string.IsNullOrWhiteSpace(settings.OutputFolder))
            {
                settings.OutputFolder = AppPaths.GameDataDirectory;
                await _settingsStore.SaveAsync(settings);
            }

            using var client = new ScreenScraperClient(settings);
            ScreenScraperQuota? quota = null;
            if (HasScreenScraperMemberAccount(settings))
            {
                quota = await client.GetUserQuotaAsync(settings.ApiCredentials, batchCancellation.Token);
                if (quota.MaxRequestsPerDay > 0 && quota.RequestsToday >= quota.MaxRequestsPerDay)
                    throw new InvalidOperationException(
                        UiText.Format("MainForm_Message_060", quota.RequestsToday, quota.MaxRequestsPerDay));
                if (quota.MaxRequestsPerMinute > 0)
                    delayMilliseconds = Math.Max(1200,
                        (int)Math.Ceiling(60000d / quota.MaxRequestsPerMinute) + 250);
            }
            else
            {
                client.ConfigureRequestRate(0);
                Log(UiText.Get("Legacy_0473"));
            }

            // Use the member account's authorized worker count when available; otherwise stay single-threaded.
            downloadConcurrency = quota is { MaxThreads: > 0 }
                ? Math.Clamp(quota.MaxThreads, 1, 8)
                : 1;
            Log(UiText.Format("MainForm_Message_118", quota?.MaxThreads ?? 1, downloadConcurrency));

            var operations = matchedGames
                .SelectMany(game => selectedMedia.Select(media => (Game: game, Media: media)))
                .ToArray();
            using var workerCancellation = CancellationTokenSource.CreateLinkedTokenSource(batchCancellation.Token);
            using var requestStartGate = new SemaphoreSlim(1, 1);
            var lastRequestStart = DateTimeOffset.MinValue;
            var mediaStateLock = new object();

            try
            {
                await Parallel.ForEachAsync(
                    operations,
                    new ParallelOptions
                    {
                        MaxDegreeOfParallelism = downloadConcurrency,
                        CancellationToken = workerCancellation.Token
                    },
                    async (operation, token) =>
                    {
                        var game = operation.Game;
                        var media = operation.Media;
                        var current = Interlocked.Increment(ref completed);
                        if (!IsDisposed && IsHandleCreated)
                            BeginInvoke(new Action(() =>
                            {
                                _statusLabel.Text = UiText.Format("MainForm_Message_119", current, totalOperations, game.Name, media.Key);
                                _progressBar.Value = Math.Min(_progressBar.Maximum, current);
                            }));

                        try
                        {
                            token.ThrowIfCancellationRequested();
                            var platformFolder = Path.Combine(settings.OutputFolder, GetGameDataFolderName(GetScrapePlatformId(game)), "ScreenScraper");
                            var mediaFolder = AppPaths.AppendRomRelativeDirectory(
                                Path.Combine(platformFolder, AppPaths.GetMediaSubdirectory(media.Key)),
                                GetGameRomRelativeDirectory(game));
                            Directory.CreateDirectory(mediaFolder);
                            var existingPath = game.Media.TryGetValue(media.Key, out var savedPath)
                                ? FindStoredMediaFile(mediaFolder, savedPath)
                                : null;
                            existingPath ??= FindExistingMediaFile(mediaFolder,
                                string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName,
                                media.Key);
                            if (existingPath is not null)
                            {
                                lock (mediaStateLock) game.Media[media.Key] = existingPath;
                            }

                            if (!selection.OverwriteExisting && existingPath is not null)
                            {
                                Interlocked.Increment(ref skipped);
                                return;
                            }

                            // Space request starts according to the account's per-minute quota,
                            // but release the gate before downloading so transfers can overlap.
                            await requestStartGate.WaitAsync(token);
                            try
                            {
                                var wait = TimeSpan.FromMilliseconds(delayMilliseconds) -
                                    (DateTimeOffset.UtcNow - lastRequestStart);
                                if (lastRequestStart != DateTimeOffset.MinValue && wait > TimeSpan.Zero)
                                    await Task.Delay(wait, token);
                                lastRequestStart = DateTimeOffset.UtcNow;
                            }
                            finally
                            {
                                requestStartGate.Release();
                            }

                            var fileBaseName = Path.GetFileNameWithoutExtension(
                                string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
                            var result = await client.DownloadMediaAsync(
                                media,
                                mediaFolder,
                                fileBaseName,
                                game.ScreenScraperMediaAssets,
                                token,
                                selection.OverwriteExisting);
                            if (result.Downloaded)
                            {
                                lock (mediaStateLock) game.Media[media.Key] = result.FilePath;
                                Interlocked.Increment(ref downloaded);
                            }
                            else if (result.Message.Contains("CRCOK", StringComparison.OrdinalIgnoreCase) ||
                                     result.Message.Contains("MD5OK", StringComparison.OrdinalIgnoreCase) ||
                                     result.Message.Contains("SHA1OK", StringComparison.OrdinalIgnoreCase))
                            {
                                Interlocked.Increment(ref skipped);
                            }
                            else
                            {
                                Interlocked.Increment(ref skipped);
                                if (result.Message.Contains("NOMEDIA", StringComparison.OrdinalIgnoreCase))
                                    failed.Enqueue(UiText.Format("MainForm_Message_120", game.Name, media.Key));
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch (ScreenScraperQuotaException ex)
                        {
                            failed.Enqueue($"{game.Name} / {media.Key}：{ex.Message}");
                            stoppedByQuota = true;
                            workerCancellation.Cancel();
                        }
                        catch (HttpRequestException ex) when (ex.StatusCode is
                            System.Net.HttpStatusCode.TooManyRequests or
                            (System.Net.HttpStatusCode)430 or
                            (System.Net.HttpStatusCode)431)
                        {
                            failed.Enqueue($"{game.Name} / {media.Key}：{ex.Message}");
                            stoppedByQuota = true;
                            workerCancellation.Cancel();
                        }
                        catch (Exception ex)
                        {
                            failed.Enqueue($"{game.Name} / {media.Key}：{ex.Message}");
                        }
                    });
            }
            catch (OperationCanceledException) when (stoppedByQuota)
            {
                // A quota response cancels pending work; already completed files are retained.
            }
        }
        catch (OperationCanceledException)
        {
            failed.Enqueue(UiText.Get("Legacy_0162"));
        }
        catch (Exception ex)
        {
            failed.Enqueue(UiText.Get("Legacy_0428") + ex.Message);
        }
        finally
        {
            _batchLookupCancellation = null;
            RefreshGameRows();
            SetBusy(false);
        }

        var summary = UiText.Format("MainForm_Message_121", downloaded, skipped, failed.Count);
        if (stoppedByQuota)
            summary += UiText.Get("Legacy_0506");
        if (failed.Count > 0)
            summary += UiText.Get("Legacy_0497") + string.Join("\r\n", failed.Take(30)) +
                (failed.Count > 30 ? UiText.Format("MainForm_Message_066", failed.Count - 30) : "");
        summary += UiText.Get("Legacy_0498");
        _statusLabel.Text = UiText.Format("MainForm_Message_122", downloaded, skipped, failed.Count);
        ShowMessage(this, summary, UiText.Get("Legacy_0610"), MessageBoxButtons.OK,
            stoppedByQuota || failed.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    private async Task DownloadSelectedMediaAsync()
    {
        var game = GetSelectedGame();
        if (game is null) return;

        var mediaPreferences = await _settingsStore.LoadAsync();
        var defaultCategories = mediaPreferences.SourceMediaCategories.TryGetValue("ScreenScraper", out var savedCategories)
            ? savedCategories : null;
        using var selection = new MediaSelectionForm(defaultCategories);
        if (selection.ShowDialog(this) != DialogResult.OK) return;
        var selectedMedia = selection.SelectedMedia;
        if (selectedMedia.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0076"), UiText.Get("Legacy_0077"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        mediaPreferences.SourceMediaCategories["ScreenScraper"] = selectedMedia.Select(media => media.Key).ToList();
        await _settingsStore.SaveAsync(mediaPreferences);
        Log(UiText.Format("MainForm_Message_116", string.Join(", ", selectedMedia.Select(media => media.Key))));

        SetBusy(true, UiText.Get("Legacy_0163"));
        try
        {
            var settings = await _settingsStore.LoadAsync();
            if (string.IsNullOrWhiteSpace(game.ScreenScraperGameId) ||
                string.IsNullOrWhiteSpace(game.ScreenScraperSystemId))
                throw new InvalidOperationException(UiText.Get("Legacy_0164"));

            if (string.IsNullOrWhiteSpace(settings.OutputFolder))
            {
                settings.OutputFolder = AppPaths.GameDataDirectory;
                await _settingsStore.SaveAsync(settings);
            }

            var platformFolder = Path.Combine(settings.OutputFolder, GetGameDataFolderName(GetScrapePlatformId(game)), "ScreenScraper");
            Directory.CreateDirectory(platformFolder);
            var fileBaseName = Path.GetFileNameWithoutExtension(
                string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
            using var client = new ScreenScraperClient(settings);
            var results = new List<ScreenScraperMediaResult>();
            var completed = 0;

            foreach (var media in selectedMedia)
            {
                completed++;
                _statusLabel.Text = UiText.Format("MainForm_Message_123", completed, selectedMedia.Count, media.Key);
                var mediaFolder = AppPaths.AppendRomRelativeDirectory(
                    Path.Combine(platformFolder, AppPaths.GetMediaSubdirectory(media.Key)),
                    GetGameRomRelativeDirectory(game));
                Directory.CreateDirectory(mediaFolder);
                var existingMediaPath = game.Media.TryGetValue(media.Key, out var savedMediaPath)
                    ? FindStoredMediaFile(mediaFolder, savedMediaPath)
                    : null;
                existingMediaPath ??= FindExistingMediaFile(mediaFolder,
                    string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName,
                    media.Key);
                if (existingMediaPath is not null)
                    game.Media[media.Key] = existingMediaPath;

                if (!selection.OverwriteExisting && existingMediaPath is not null)
                {
                    results.Add(new ScreenScraperMediaResult(
                        media.Key, false, UiText.Get("Legacy_0165"), existingMediaPath));
                    continue;
                }

                var result = await client.DownloadMediaAsync(
                    media,
                    mediaFolder,
                    fileBaseName,
                    game.ScreenScraperMediaAssets,
                    overwriteExisting: selection.OverwriteExisting);
                results.Add(result);
                if (result.Downloaded)
                    game.Media[media.Key] = result.FilePath;
            }

            RefreshGameRows();
            var downloaded = results.Count(result => result.Downloaded);
            var report = string.Join(Environment.NewLine,
                results.Select(result => $"{result.Key}：{result.Message}"));
            _statusLabel.Text = UiText.Format("MainForm_Message_124", downloaded, results.Count);
            ShowMessage(this,
                UiText.Format("MainForm_Message_125", downloaded, results.Count - downloaded, report, platformFolder),
                UiText.Get("Legacy_0611"), MessageBoxButtons.OK,
                downloaded > 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            _statusLabel.Text = UiText.Get("Legacy_0612");
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0612"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { SetBusy(false); }
    }

    private static void ConfigureSplitterInitialRatio(SplitContainer splitter, double firstPanelRatio)
    {
        void ApplyDistance()
        {
            if (splitter.IsDisposed || !splitter.IsHandleCreated) return;
            var usable = splitter.ClientSize.Width - splitter.SplitterWidth;
            if (usable <= 0) return;
            var distance = Math.Clamp((int)Math.Round(usable * firstPanelRatio), 1, usable - 1);
            if (splitter.SplitterDistance != distance) splitter.SplitterDistance = distance;
        }
        splitter.HandleCreated += (_, _) => ApplyDistance();
    }

    private static void ConfigureSplitterRatio(SplitContainer splitter, double firstPanelRatio)
    {
        void ApplyDistance()
        {
            if (splitter.IsDisposed || !splitter.IsHandleCreated) return;
            var usable = splitter.ClientSize.Width - splitter.SplitterWidth;
            if (usable <= 0) return;
            var minimum = splitter.Panel1MinSize;
            var maximum = splitter.ClientSize.Width - splitter.SplitterWidth - splitter.Panel2MinSize;
            if (maximum < minimum) return;
            var distance = Math.Clamp((int)Math.Round(usable * firstPanelRatio), minimum, maximum);
            if (splitter.SplitterDistance != distance) splitter.SplitterDistance = distance;
        }
        splitter.HandleCreated += (_, _) => ApplyDistance();
        splitter.SizeChanged += (_, _) => ApplyDistance();
        splitter.ParentChanged += (_, _) => ApplyDistance();
    }

    private void BuildMetadataEditor()
    {
        var fields = new (string Label, string Property, bool Multiline, int Height)[]
        {
            (UiText.Get("Legacy_0534"), nameof(GameMetadata.Name), true, 54),
            (UiText.Get("Legacy_0613"), nameof(GameMetadata.Description), true, 232),
            (UiText.Get("Legacy_0614"), nameof(GameMetadata.Developer), false, 46),
            (UiText.Get("Legacy_0615"), nameof(GameMetadata.Publisher), false, 46),
            (UiText.Get("Legacy_0616"), nameof(GameMetadata.ReleaseDate), false, 46),
            (UiText.Get("Legacy_0617"), nameof(GameMetadata.Genre), false, 46),
            (UiText.Get("Legacy_0728"), nameof(GameMetadata.RatingStars), false, 46),
        };
        var editor = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = fields.Length, Padding = new Padding(10, 8, 12, 8), BackColor = Color.White };
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 172));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, field.Height));
            var fieldLabel = new Label { Text = field.Label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Regular), ForeColor = Color.FromArgb(51, 65, 85), Padding = new Padding(2, 0, 4, 0) };
            _metadataLabels[field.Property] = fieldLabel;
            editor.Controls.Add(fieldLabel, 0, i);
            var input = new TextBox { Dock = DockStyle.Fill, Multiline = field.Multiline, WordWrap = true, AcceptsReturn = field.Multiline, ScrollBars = field.Property == nameof(GameMetadata.Description) ? ScrollBars.Vertical : ScrollBars.None, Font = new Font("Microsoft YaHei UI", 11F), Margin = field.Property == nameof(GameMetadata.Name) ? new Padding(3, 2, 3, 2) : new Padding(3, 5, 3, 5), BorderStyle = BorderStyle.FixedSingle };
            input.TextChanged += (_, _) =>
            {
                if (_updatingMetadataEditor || _displayedMetadataGame is null) return;
                WriteMetadataValue(_displayedMetadataGame, field.Property, input.Text);
                var original = _originalMetadataValues.TryGetValue(_displayedMetadataGame.Id, out var values) && values.TryGetValue(field.Property, out var initial) ? initial : "";
                input.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular);
                _metadataLabels[field.Property].ForeColor = string.Equals(input.Text, original, StringComparison.Ordinal) ? Color.FromArgb(51, 65, 85) : Color.Firebrick;
                _statusLabel.Text = UiText.Get("Legacy_0429");
            };
            _metadataInputs[field.Property] = input;
            if (field.Property == nameof(GameMetadata.Name))
            {
                var nameRow = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
                    Margin = new Padding(3, 2, 3, 2), Padding = Padding.Empty
                };
                nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 136));
                nameRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                var searchButton = CreateActionButton(UiText.Get("Legacy_0618"), async () =>
                {
                    var query = input.Text.Trim();
                    if (string.IsNullOrWhiteSpace(query))
                    {
                        ShowMessage(this, UiText.Get("Legacy_0430"), UiText.Get("Legacy_0619"),
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        input.Focus();
                        return;
                    }
                    var languageNameSuffix = _translationLanguageBox.SelectedIndex switch
                    {
                        1 => UiText.Get("Legacy_0431"),
                        2 => "English name",
                        3 => UiText.Get("Legacy_0432"),
                        4 => "한국 이름",
                        5 => "nombre en español",
                        6 => "nom français",
                        7 => "deutscher Name",
                        8 => "nome em português",
                        9 => "название на русском",
                        10 => "الاسم باللغة العربية",
                        11 => "हिंदी नाम",
                        12 => "ชื่อภาษาไทย",
                        13 => "tên tiếng Việt",
                        14 => "nama bahasa Indonesia",
                        15 => "Türkçe adı",
                        16 => "nome italiano",
                        17 => "Nederlandse naam",
                        18 => "polska nazwa",
                        19 => "українська назва",
                        20 => "svenskt namn",
                        21 => "ελληνικό όνομα",
                        22 => "שם בעברית",
                        _ => UiText.Get("Legacy_0433")
                    };
                    var searchUrl = "https://cn.bing.com/search?q=" +
                        Uri.EscapeDataString(query + " " + languageNameSuffix);
                    try
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = searchUrl,
                            UseShellExecute = true
                        });
                        Log(UiText.Get("Legacy_0499") + languageNameSuffix + "）：" + query);
                    }
                    catch (Exception ex)
                    {
                        ShowMessage(this, UiText.Get("Legacy_0620") + ex.Message, UiText.Get("Legacy_0621"),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    await Task.CompletedTask;
                });
                searchButton.Dock = DockStyle.Fill;
                searchButton.Margin = new Padding(6, 0, 0, 0);
                nameRow.Controls.Add(input, 0, 0);
                nameRow.Controls.Add(searchButton, 1, 0);
                editor.Controls.Add(nameRow, 1, i);
            }
            else
            {
                editor.Controls.Add(input, 1, i);
            }
        }
        _metadataEditor.Controls.Add(editor);
    }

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

    private void RefreshScrapeResultPreview(GameMetadata game)
    {
        _scrapeResultsPanel.SuspendLayout();
        try
        {
            StopActiveVideoPlayback();
            _scrapeResultsPanel.Controls.Clear();
            var order = new[] { "ScreenScraper", "TheGamesDB", "LaunchBox", "ArcadeDB", "GitHubRaw", "SteamGridDB", "IGDB", "MobyGames", "Steam", "GOG", "GameTDB", "HFSDB" };
            var entries = DiscoverGameMediaFiles(game)
                .OrderBy(x => { var i = Array.FindIndex(order, p => p.Equals(x.Provider, StringComparison.OrdinalIgnoreCase)); return i < 0 ? int.MaxValue : i; })
                .ThenBy(x => x.Key.Equals("manual", StringComparison.OrdinalIgnoreCase) || x.Key.Equals("game_manual", StringComparison.OrdinalIgnoreCase) ? 0 :
                    x.Key.Equals("video", StringComparison.OrdinalIgnoreCase) || x.Key.Equals("mixvideo", StringComparison.OrdinalIgnoreCase) ? 2 : 1)
                .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase).ToList();

            var metadataEntries = DiscoverGameInfoEntries(game);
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

    private List<(string Key, string Path, string Provider)> DiscoverGameMediaFiles(GameMetadata game)
    {
        var found = new Dictionary<string, (string Key, string Path, string Provider)>(StringComparer.OrdinalIgnoreCase);
        var platformId = GetScrapePlatformId(game);
        var platformRoot = "";
        if (!string.IsNullOrWhiteSpace(platformId))
        {
            try { platformRoot = AppPaths.GetPlatformDirectory(GetGameDataFolderName(platformId)); }
            catch { }
        }
        var expectedRomDirectory = GetGameRomRelativeDirectory(game);

        foreach (var item in game.Media)
        {
            if (!string.IsNullOrWhiteSpace(item.Value) && File.Exists(item.Value) &&
                (string.IsNullOrWhiteSpace(platformRoot) ||
                 IsMediaPathForRomDirectory(item.Value, platformRoot, expectedRomDirectory)))
            {
                var provider = GetMediaProviderFromPath(item.Value, game, platformId ?? "");
                found[item.Value] = (item.Key, item.Value, provider);
            }
        }

        if (string.IsNullOrWhiteSpace(platformId) || string.IsNullOrWhiteSpace(platformRoot) ||
            !Directory.Exists(platformRoot))
            return found.Values.ToList();

        var baseName = Path.GetFileNameWithoutExtension(string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        if (string.IsNullOrWhiteSpace(baseName)) return found.Values.ToList();
        var safePrefix = baseName + "-";
        var mediaFolders = new HashSet<string>(new[] { "covers", "screenshots", "titlescreens", "wheels", "marquees", "fanart", "bezels", "videos", "manuals" }, StringComparer.OrdinalIgnoreCase);
        var scanRoots = new List<(string Provider, string Root)>();
        foreach (var folder in Directory.EnumerateDirectories(platformRoot))
        {
            var name = Path.GetFileName(folder);
            if (!mediaFolders.Contains(name)) scanRoots.Add((name, folder));
        }

        var screenScraperFiles = mediaFolders
            .SelectMany(folder => Directory.Exists(Path.Combine(platformRoot, folder))
                ? Directory.EnumerateFiles(Path.Combine(platformRoot, folder), "*", SearchOption.AllDirectories)
                : Enumerable.Empty<string>());
        foreach (var path in screenScraperFiles)
        {
            if (!IsMediaPathForRomDirectory(path, platformRoot, expectedRomDirectory))
                continue;
            var fileName = Path.GetFileName(path);
            if (fileName.StartsWith(safePrefix, StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileNameWithoutExtension(fileName).Equals(baseName, StringComparison.OrdinalIgnoreCase))
                found[path] = (InferMediaKey(path), path, "ScreenScraper");
        }

        foreach (var source in scanRoots)
        {
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(source.Root, "*", SearchOption.AllDirectories).ToArray(); }
            catch (Exception ex) { Log(UiText.Get("Legacy_0436") + source.Root + " - " + ex.Message); continue; }
            foreach (var path in files)
            {
                if (!IsMediaPathForRomDirectory(path, platformRoot, expectedRomDirectory))
                    continue;
                var fileName = Path.GetFileName(path);
                if (!fileName.StartsWith(safePrefix, StringComparison.OrdinalIgnoreCase) &&
                    !Path.GetFileNameWithoutExtension(fileName).Equals(baseName, StringComparison.OrdinalIgnoreCase))
                    continue;
                found[path] = (InferMediaKey(path), path, source.Provider);
            }
        }
        foreach (var item in found.Values)
            game.Media[item.Key] = item.Path;
        return found.Values.ToList();
    }

    private static bool IsMediaPathForRomDirectory(string mediaPath, string platformRoot, string expectedRomDirectory)
    {
        try
        {
            var root = Path.GetFullPath(platformRoot);
            var fullPath = Path.GetFullPath(mediaPath);
            var relative = Path.GetRelativePath(root, fullPath);
            if (Path.IsPathRooted(relative) ||
                relative.Equals("..", StringComparison.Ordinal) ||
                relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                return true;

            var segments = relative.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);
            var mediaCategoryIndex = Array.FindIndex(segments, segment =>
                segment.Equals("covers", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("screenshots", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("titlescreens", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("wheels", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("marquees", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("fanart", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("bezels", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("videos", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("manuals", StringComparison.OrdinalIgnoreCase));

            if (mediaCategoryIndex < 0)
                return string.IsNullOrWhiteSpace(expectedRomDirectory);

            var actualDirectorySegments = segments.Skip(mediaCategoryIndex + 1).SkipLast(1);
            var actualDirectory = string.Join(Path.DirectorySeparatorChar.ToString(), actualDirectorySegments);
            var expected = (expectedRomDirectory ?? "")
                .Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
                .Trim(Path.DirectorySeparatorChar);
            return actualDirectory.Equals(expected, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return false;
        }
    }

    private string GetMediaProviderFromPath(string path, GameMetadata game, string platformId)
    {
        var platformRoot = "";
        try { platformRoot = AppPaths.GetPlatformDirectory(GetGameDataFolderName(platformId)); } catch { }
        var directory = Path.GetDirectoryName(path) ?? "";
        if (!string.IsNullOrEmpty(platformRoot) &&
            PathBoundaryPolicy.IsSameOrDescendant(directory, platformRoot))
        {
            var relative = Path.GetRelativePath(platformRoot, directory);
            var first = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
            return first is "." or "" || new[] { "covers", "screenshots", "titlescreens", "wheels", "marquees", "fanart", "bezels", "videos", "manuals" }.Contains(first, StringComparer.OrdinalIgnoreCase)
                ? "ScreenScraper" : first;
        }
        return UiText.Get("Legacy_0437");
    }

    private static string InferMediaKey(string path)
    {
        var directory = new DirectoryInfo(Path.GetDirectoryName(path) ?? "");
        var folder = "";
        while (directory is not null)
        {
            if (new[] { "covers", "screenshots", "titlescreens", "wheels", "marquees", "fanart", "bezels", "videos", "manuals" }
                .Contains(directory.Name, StringComparer.OrdinalIgnoreCase))
            {
                folder = directory.Name.ToLowerInvariant();
                break;
            }
            directory = directory.Parent;
        }
        return folder switch
        {
            "covers" => "cover", "screenshots" => "screenshot", "titlescreens" => "titlescreen",
            "wheels" => "wheel", "marquees" => "marquee", "fanart" => "fanart",
            "bezels" => Path.GetFileNameWithoutExtension(path).EndsWith("-bezel-4-3", StringComparison.OrdinalIgnoreCase) ? "bezel-4-3" :
                Path.GetFileNameWithoutExtension(path).EndsWith("-bezel-16-9", StringComparison.OrdinalIgnoreCase) ? "bezel-16-9" : "bezel",
            "videos" => "video", "manuals" => "manual",
            _ => Path.GetExtension(path).ToLowerInvariant() is ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" ? "video" :
                 Path.GetExtension(path).ToLowerInvariant() is ".pdf" or ".txt" or ".doc" or ".docx" ? "manual" : "media"
        };
    }

    private void AddScrapePreviewHeader(string title) =>
        _scrapeResultsPanel.Controls.Add(new Label { Text = title, AutoSize = false, Width = Math.Max(260, _scrapeResultsPanel.ClientSize.Width - 35), Height = 28, Margin = new Padding(2, 8, 2, 4), Font = new Font(Font, FontStyle.Bold) });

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

    private Dictionary<string, string> DiscoverGameInfoEntries(GameMetadata game)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var platformId = GetScrapePlatformId(game);
        if (string.IsNullOrWhiteSpace(platformId)) return result;

        string platformRoot;
        try { platformRoot = AppPaths.GetPlatformDirectory(GetGameDataFolderName(platformId)); }
        catch { return result; }
        if (!Directory.Exists(platformRoot)) return result;

        var candidates = new List<(string Provider, string GamelistPath)>
        {
            ("ScreenScraper", Path.Combine(platformRoot, "gamelist.xml"))
        };
        foreach (var sourceDirectory in Directory.EnumerateDirectories(platformRoot))
        {
            var sourceName = Path.GetFileName(sourceDirectory);
            var gamelistPath = Path.Combine(sourceDirectory, "gamelist.xml");
            if (File.Exists(gamelistPath))
                candidates.Add((sourceName, gamelistPath));
        }

        var gameRomPath = string.IsNullOrWhiteSpace(game.RomPath) ? game.FileName : game.RomPath;
        var gameRelativeRomPath = GetGameRomPathForGamelistLookup(gameRomPath);
        if (string.IsNullOrWhiteSpace(gameRelativeRomPath)) return result;

        foreach (var candidate in candidates)
        {
            if (!File.Exists(candidate.GamelistPath)) continue;
            try
            {
                var settings = new System.Xml.XmlReaderSettings
                {
                    DtdProcessing = System.Xml.DtdProcessing.Prohibit,
                    XmlResolver = null
                };
                using var reader = System.Xml.XmlReader.Create(candidate.GamelistPath, settings);
                var document = System.Xml.Linq.XDocument.Load(reader);
                var matchingGame = document.Root?.Elements("game").FirstOrDefault(element =>
                {
                    var rom = element.Element("path")?.Value ?? "";
                    return PathsReferToSameRom(rom, gameRelativeRomPath);
                });
                if (matchingGame is not null &&
                    (string.Equals(matchingGame.Element("gmm_metadata")?.Value, "true", StringComparison.OrdinalIgnoreCase) ||
                     new[] { "desc", "developer", "publisher", "releasedate", "genre", "players", "rating" }
                         .Any(field => !string.IsNullOrWhiteSpace(matchingGame.Element(field)?.Value))))
                    result[candidate.Provider] = BuildGameInfoText(matchingGame, Path.GetFileName(gameRomPath));
            }
            catch (Exception ex)
            {
                Log(UiText.Format("MainForm_Message_127", candidate.Provider, ex.Message));
            }
        }
        return result;
    }

    private string GetGameRomPathForGamelistLookup(string romPath)
    {
        if (string.IsNullOrWhiteSpace(romPath)) return "";

        try
        {
            if (!string.IsNullOrWhiteSpace(_romRootFolder) && Path.IsPathRooted(romPath))
            {
                var relative = Path.GetRelativePath(Path.GetFullPath(_romRootFolder), Path.GetFullPath(romPath));
                if (!Path.IsPathRooted(relative) &&
                    !relative.Equals("..", StringComparison.Ordinal) &&
                    !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
                    !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                    return NormalizeGamelistRomPath(relative);
            }

            if (!Path.IsPathRooted(romPath))
                return NormalizeGamelistRomPath(romPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            Log(UiText.Format("MainForm_Message_127", "gamelist.xml", ex.Message));
        }

        return NormalizeGamelistRomPath(Path.GetFileName(romPath));
    }

    private static bool PathsReferToSameRom(string xmlRomPath, string expectedRelativePath)
    {
        if (string.IsNullOrWhiteSpace(xmlRomPath) || string.IsNullOrWhiteSpace(expectedRelativePath))
            return false;

        return NormalizeGamelistRomPath(xmlRomPath)
            .Equals(expectedRelativePath, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeGamelistRomPath(string path)
    {
        var normalized = path.Trim().Replace('\\', '/');
        while (normalized.StartsWith("./", StringComparison.Ordinal))
            normalized = normalized[2..];
        return normalized.TrimStart('/');
    }

    private static string BuildGameInfoText(System.Xml.Linq.XElement element, string fileName)
    {
        var ratingText = element.Element("rating")?.Value ?? "";
        var ratingStars = double.TryParse(ratingText,
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var rating)
            ? Math.Clamp(rating, 0, 1) * 5.0 : 0.0;
        string Value(string name) => element.Element(name)?.Value ?? "";
        var text = UiText.Format("MainForm_Message_128", Value("name"), Environment.NewLine, fileName, Environment.NewLine) +
                   UiText.Format("MainForm_Message_129", Value("releasedate"), Environment.NewLine, Value("developer"), Environment.NewLine) +
                   UiText.Format("MainForm_Message_130", Value("publisher"), Environment.NewLine, Value("genre"), Environment.NewLine) +
                   UiText.Format("MainForm_Message_131", ratingStars, Environment.NewLine, Environment.NewLine, Value("desc"));
        return UiText.Normalize(text);
    }

    private void ShowScrapeText(string title, string content)
    {
        using var viewer = new Form { Text = UiText.Normalize(title), StartPosition = FormStartPosition.CenterParent, Size = new Size(760, 620), MinimumSize = new Size(480, 360), Font = Font };
        viewer.Controls.Add(new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = true, Text = UiText.Normalize(content), BackColor = Color.White });
        viewer.ShowDialog(this);
    }

    private void ShowSelectedGame()
    {
        if (_gamesList.SelectedItems.Count == 0 || _gamesList.SelectedItems[0].Tag is not GameMetadata game)
        {
            StopActiveVideoPlayback();
            _displayedMetadataGame = null;
            _metadataEditor.Visible = false;
            return;
        }
        if (!ReferenceEquals(_displayedMetadataGame, game)) StopActiveVideoPlayback();
        _displayedMetadataGame = game;
        if (!_originalMetadataValues.TryGetValue(game.Id, out var originalValues))
        {
            originalValues = _metadataInputs.Keys.ToDictionary(property => property, property => ReadMetadataValue(game, property), StringComparer.Ordinal);
            _originalMetadataValues[game.Id] = originalValues;
        }
        _updatingMetadataEditor = true;
        _metadataEditor.SuspendLayout();
        try
        {
            foreach (var pair in _metadataInputs)
            {
                var value = ReadMetadataValue(game, pair.Key);
                if (!string.Equals(pair.Value.Text, value, StringComparison.Ordinal)) pair.Value.Text = value;
                var original = originalValues.TryGetValue(pair.Key, out var initial) ? initial : "";
                pair.Value.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular);
                _metadataLabels[pair.Key].ForeColor = string.Equals(value, original, StringComparison.Ordinal) ? Color.FromArgb(51, 65, 85) : Color.Firebrick;
            }
            _metadataEditor.Visible = true;
        }
        finally { _metadataEditor.ResumeLayout(true); _updatingMetadataEditor = false; }
    }
    private static string ReadMetadataValue(GameMetadata game, string property) => property switch
    {
        nameof(GameMetadata.Name) => game.Name,
        nameof(GameMetadata.Description) => game.Description,
        nameof(GameMetadata.Developer) => game.Developer,
        nameof(GameMetadata.Publisher) => game.Publisher,
        nameof(GameMetadata.ReleaseDate) => game.ReleaseDate,
        nameof(GameMetadata.Genre) => game.Genre,
        nameof(GameMetadata.Players) => game.Players,
        nameof(GameMetadata.RatingStars) => game.RatingStars.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
        _ => ""
    };

    private static void WriteMetadataValue(GameMetadata game, string property, string value)
    {
        switch (property)
        {
            case nameof(GameMetadata.Name): game.Name = value; break;
            case nameof(GameMetadata.Description): game.Description = value; break;
            case nameof(GameMetadata.Developer): game.Developer = value; break;
            case nameof(GameMetadata.Publisher): game.Publisher = value; break;
            case nameof(GameMetadata.ReleaseDate): game.ReleaseDate = value; break;
            case nameof(GameMetadata.Genre): game.Genre = value; break;
            case nameof(GameMetadata.Players): game.Players = value; break;
            case nameof(GameMetadata.RatingStars):
                if (double.TryParse(value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var stars))
                    game.RatingStars = stars;
                break;
        }
    }

    private void SetBusy(bool busy, string? message = null)
    {
        UseWaitCursor = busy;
        var workspace = Controls.OfType<Panel>().FirstOrDefault();
        if (workspace is not null)
        {
            if (busy)
            {
                if (_busyControlStates.Count == 0)
                    CaptureControlEnabledStates(workspace);
                ApplyBusyControlState(workspace, true);
            }
            else
            {
                RestoreControlEnabledStates();
            }
        }
        _progressBar.Visible = busy;
        _progressBar.Style = busy ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks;
        if (message is not null) { _statusLabel.Text = message; Log(message); }
    }

    private void CaptureControlEnabledStates(Control control)
    {
        _busyControlStates[control] = control.Enabled;
        foreach (Control child in control.Controls)
            CaptureControlEnabledStates(child);
    }

    private void RestoreControlEnabledStates()
    {
        foreach (var state in _busyControlStates)
            if (!state.Key.IsDisposed)
                state.Key.Enabled = state.Value;
        _busyControlStates.Clear();
    }

    private bool ContainsCancellationButton(Control control) =>
        ReferenceEquals(control, _cancelScrapeButton) ||
        ReferenceEquals(control, _cancelTranslationButton) ||
        control.Controls.Cast<Control>().Any(ContainsCancellationButton);

    private void ApplyBusyControlState(Control control, bool busy)
    {
        if (ReferenceEquals(control, _cancelScrapeButton))
        {
            control.Enabled = busy && _selectedScrapeCancellation is not null;
            return;
        }
        if (ReferenceEquals(control, _cancelTranslationButton))
        {
            control.Enabled = busy && _translationCancellation is not null;
            return;
        }

        if (!control.Controls.Cast<Control>().Any(ContainsCancellationButton))
        {
            control.Enabled = !busy;
            return;
        }

        // Keep only the ancestor chain of the two cancel buttons enabled so
        // the user can stop an active operation while the rest of the UI is locked.
        control.Enabled = true;
        foreach (Control child in control.Controls)
            ApplyBusyControlState(child, busy);
    }

    // game.Media is a shared per-game dictionary, but media files are stored in
    // provider-specific directories. A path from LaunchBox/IGDB/etc. must never
    // satisfy ScreenScraper's local-cache check (or vice versa).
    private static string? FindStoredMediaFile(string mediaFolder, string storedPath)
    {
        if (string.IsNullOrWhiteSpace(mediaFolder) || string.IsNullOrWhiteSpace(storedPath))
            return null;

        try
        {
            var fullFolder = Path.GetFullPath(mediaFolder);
            var fullPath = Path.GetFullPath(storedPath);
            var relativePath = Path.GetRelativePath(fullFolder, fullPath);
            if (Path.IsPathRooted(relativePath) ||
                relativePath.Equals("..", StringComparison.Ordinal) ||
                relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                relativePath.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                return null;

            return File.Exists(fullPath) && new FileInfo(fullPath).Length > 0
                ? fullPath
                : null;
        }
        catch
        {
            return null;
        }
    }

    private static string? FindExistingMediaFile(string mediaFolder, string romFileName, string mediaKey)
    {
        if (!Directory.Exists(mediaFolder)) return null;
        var baseName = Path.GetFileNameWithoutExtension(romFileName);
        var invalid = Path.GetInvalidFileNameChars();
        var safeBaseName = new string(baseName.Select(ch =>
            invalid.Contains(ch) || ch is '/' or '\\' ? '_' : ch).ToArray()).Trim();
        var safeMediaKey = new string(mediaKey.Select(ch =>
            invalid.Contains(ch) || ch is '/' or '\\' ? '_' : ch).ToArray()).Trim();
        var safeName = string.IsNullOrWhiteSpace(safeBaseName) ? "game" : safeBaseName;
        if (mediaKey.Equals("bezel", StringComparison.OrdinalIgnoreCase))
        {
            var fourByThree = Directory.EnumerateFiles(mediaFolder, safeName + "-bezel-4-3.*")
                .FirstOrDefault(path => new FileInfo(path).Length > 0);
            var sixteenByNine = Directory.EnumerateFiles(mediaFolder, safeName + "-bezel-16-9.*")
                .FirstOrDefault(path => new FileInfo(path).Length > 0);
            return fourByThree is not null && sixteenByNine is not null ? fourByThree : null;
        }
        var mediaSuffix = mediaKey.Equals("bezel-4-3", StringComparison.OrdinalIgnoreCase) ||
            mediaKey.Equals("bezel-16-9", StringComparison.OrdinalIgnoreCase)
                ? "-" + safeMediaKey
                : "";
        var currentPattern = safeName + mediaSuffix + ".*";
        var currentMatch = Directory.EnumerateFiles(mediaFolder, currentPattern)
            .Where(path => new FileInfo(path).Length > 0)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        if (currentMatch is not null) return currentMatch;

        // Backward compatibility: recognize files created by older GMM builds
        // that appended the media category to the ROM filename.
        var legacyPattern = safeName + "-" + (string.IsNullOrWhiteSpace(safeMediaKey) ? "media" : safeMediaKey) + ".*";
        return Directory.EnumerateFiles(mediaFolder, legacyPattern)
            .Where(path => new FileInfo(path).Length > 0)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        >= 1_073_741_824 => $"{bytes / 1_073_741_824d:0.##} GB",
        >= 1_048_576 => $"{bytes / 1_048_576d:0.##} MB",
        >= 1024 => $"{bytes / 1024d:0.##} KB",
        _ => $"{bytes} B"
    };
    private void ShowNotReady(string feature) =>
        ShowMessage(this, UiText.Format("MainForm_Message_132", feature), UiText.Get("Legacy_0624"), MessageBoxButtons.OK, MessageBoxIcon.Information);

    private static string GetPlatformCategoryKey(string platformId)
    {
        var id = platformId.ToLowerInvariant();

        if (id is "arcade" or "daphne")
            return "PlatformCategory_Arcade";

        if (id is "fc" or "sfc" or "n64" or "gc" or "wii" or "wiiu" or "switch" or
            "gb" or "gbc" or "gba" or "nds" or "3ds" or "virtualboy" or "gameandwatch" or
            "fds" or "pokemonmini" or "satellaview" or "sgb" or "sufami")
            return "PlatformCategory_Nintendo";

        if (id is "megadrive" or "mastersystem" or "gamegear" or "saturn" or "dreamcast" or
            "megacd" or "megadrive32x" or "sg-1000")
            return "PlatformCategory_Sega";

        if (id is "ps" or "ps2" or "ps3" or "ps4" or "psp" or "psvita" or "pspminis")
            return "PlatformCategory_Sony";

        if (id is "xbox" or "xbox360" or "xboxone")
            return "PlatformCategory_Microsoft";

        if (id is "adam" or "amiga" or "amstradcpc" or "apple2" or "apple2gs" or
            "archimedes" or "atari800" or "atarist" or "atarixe" or "bbcmicro" or
            "c64" or "coco" or "dos" or "dragon32" or "electron" or "fm7" or
            "fmtowns" or "macintosh" or "msx" or "msx2" or "msxturbor" or
            "moto" or "pc" or "pc88" or "pc98" or "plus4" or "samcoupe" or
            "spectravideo" or "steam" or "ti99" or "trs-80" or "vic20" or
            "windows" or "windows3x" or "x1" or "x68000" or "zx81" or
            "zxnext" or "zxspectrum")
            return "PlatformCategory_Computers";

        if (id is "android" or "arduboy" or "chailove" or "easyrpg" or "flash" or
            "fpinball" or "j2me" or "love" or "lowresnx" or "lutro" or "mess" or
            "mugen" or "openbor" or "palm" or "pico8" or "prboom" or "scummvm" or
            "solarus" or "symbian" or "tic80" or "vircon32" or "vpinball" or
            "wasm4" or "zmachine")
            return "PlatformCategory_OtherEmerging";

        // Any newly added ES-DE platform remains visible even before it receives
        // a more specific classification.
        return "PlatformCategory_OtherConsoles";
    }

    private sealed record PlatformChoice(string Id, string Name, bool IsHeader = false)
    {
        public override string ToString() => Name;
    }
}
