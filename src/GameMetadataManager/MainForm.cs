using System.Globalization;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm : Form
{
    private readonly MediaDownloadService _mediaDownloadService;
    private readonly MediaDiscoveryService _mediaDiscoveryService;
    private readonly GameInfoDiscoveryService _gameInfoDiscoveryService;
    private readonly DescriptionTranslationService _descriptionTranslationService = new();
    private readonly ProviderWorkspaceService _providerWorkspaceService;
    private readonly SettingsStore _settingsStore = new();
    private readonly GamelistXmlStore _xmlStore = new();
    private readonly GamelistImportService _gamelistImportService;
    private readonly PlatformWorkspaceService _platformWorkspaceService;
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
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly Panel _metadataEditor = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
    private readonly List<GameMetadata> _games = [];
    private readonly Dictionary<string, Dictionary<string, string>> _originalMetadataValues = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TextBox> _metadataInputs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Label> _metadataLabels = new(StringComparer.Ordinal);
    private GameMetadata? _displayedMetadataGame;
    private bool _updatingMetadataEditor;
    private Button? _cancelTranslationButton;
    private string _currentFolder = "";
    private string _romRootFolder = "";
    private string _currentGamelistPath = "";
    private string _directoryScrapePlatformId = "";
    private int _platformSelectionVersion;
    private int _lastPlatformSelectionIndex;
    private bool _isRestoringPlatformSelection;

    public MainForm()
    {
        AppPaths.EnsureDirectories();
        _romLibraryScanService = new RomLibraryScanService(new RomScanner(), _xmlStore);
        _gamelistImportService = new GamelistImportService(_xmlStore);
        _platformWorkspaceService = new PlatformWorkspaceService(_xmlStore);
        _mediaDownloadService = new MediaDownloadService(
            game => GetGameDataFolderName(GetScrapePlatformId(game)),
            game => GamelistWorkspaceService.GetGameRomRelativeDirectory(game, _romRootFolder),
            Log);
        _screenScraperBatchService = new ScreenScraperBatchService(_mediaDownloadService);
        _mediaDiscoveryService = new MediaDiscoveryService(
            game => GetScrapePlatformId(game),
            game => GetGameDataFolderName(GetScrapePlatformId(game)),
            game => GamelistWorkspaceService.GetGameRomRelativeDirectory(game, _romRootFolder),
            () => UiText.Get("Legacy_0437"),
            Log);
        _providerCandidateMatchingService = new ProviderCandidateMatchingService(
            Log,
            (game, provider) => _manualReviewSelections.TryGetValue(
                BuildManualReviewKey(game.Id, provider), out var selectedId) ? selectedId : null);
        _catalogProviderLookupService = new CatalogProviderLookupService(_providerCandidateMatchingService);
        _pcStoreLookupService = new PcStoreLookupService(_providerCandidateMatchingService);
        _theGamesDbCandidateSearchService = new TheGamesDbCandidateSearchService(Log);
        _theGamesDbLookupService = new TheGamesDbLookupService(_theGamesDbCandidateSearchService);
        _externalProviderLookupService = new ExternalProviderLookupService(
            _launchBoxLookupService, _theGamesDbLookupService, _artworkSourceLookupService,
            _pcStoreLookupService, _catalogProviderLookupService);
        _supplementalCandidateSearchService = new SupplementalCandidateSearchService();
        _supplementalCandidatePreviewService = new SupplementalCandidatePreviewService(Log);
        _gameInfoDiscoveryService = new GameInfoDiscoveryService(
            GetScrapePlatformId, GetGameDataFolderName, Log);
        _providerWorkspaceService = new ProviderWorkspaceService(
            _xmlStore,
            GetScrapePlatformId,
            GetGameDataFolderName,
            Log);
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

    private static string? ResolvePlatformId(string? value) =>
        PlatformResolutionService.ResolvePlatformId(
            value, UiText.Normalize(UiText.Get("Legacy_0533")));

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

    private void ShowNotReady(string feature) =>
        ShowMessage(this, UiText.Format("MainForm_Message_132", feature), UiText.Get("Legacy_0624"), MessageBoxButtons.OK, MessageBoxIcon.Information);

    private static string GetPlatformCategoryKey(string platformId) =>
        PlatformResolutionService.GetPlatformCategoryKey(platformId);

    private sealed record PlatformChoice(string Id, string Name, bool IsHeader = false)
    {
        public override string ToString() => Name;
    }
}
