using System.Globalization;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm : Form
{
    private readonly RomLibraryScanService _romLibraryScanService;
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
    private readonly TextBox _geminiKeyBox = new() { UseSystemPasswordChar = true, PlaceholderText = "Gemini API Key" };
    private readonly ComboBox _networkProxyType = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly ComboBox _uiLanguageBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    private readonly TextBox _networkProxyAddress = new() { Width = 300, PlaceholderText = UiText.Get("MainForm_ProxyAddressPlaceholder") };
    private readonly TextBox _networkProxyPort = new() { Width = 100, PlaceholderText = UiText.Get("Legacy_0531") };
    private readonly TextBox _networkProxyUsername = new() { Width = 220, PlaceholderText = UiText.Get("Legacy_0532") };
    private readonly TextBox _networkProxyPassword = new() { Width = 220, UseSystemPasswordChar = true, PlaceholderText = UiText.Get("Legacy_0532") };
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly Panel _metadataEditor = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
    private readonly List<GameMetadata> _games = [];
    private readonly Dictionary<string, Dictionary<string, string>> _originalMetadataValues = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TextBox> _metadataInputs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Label> _metadataLabels = new(StringComparer.Ordinal);
    private GameMetadata? _displayedMetadataGame;
    private bool _updatingMetadataEditor;
    private Button? _cancelTranslationButton;
    private readonly Dictionary<Control, bool> _busyControlStates = new();
    private Panel? _sourceSettingsHost;
    private ListView? _providerList;
    private string _currentFolder = "";
    private string _romRootFolder = "";
    private string _currentGamelistPath = "";
    private bool _isSwitchingScrapeProvider;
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

    private string GetScrapePlatformId(GameMetadata game) =>
        PlatformResolutionService.GetScrapePlatformId(
            game, _currentFolder, _platformBox.Text, _directoryScrapePlatformId,
            UiText.Normalize(UiText.Get("Legacy_0533")));

    private string GetGameDataFolderName(string? fallbackPlatformId = null) =>
        PlatformResolutionService.GetGameDataFolderName(
            fallbackPlatformId, _romRootFolder, _directoryScrapePlatformId);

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
                var loaded = await _platformWorkspaceService.LoadExistingGamelistAsync(
                    targetPath, _games, platformId, _romRootFolder);
                if (version != _platformSelectionVersion ||
                    !string.Equals(ResolvePlatformId(_platformBox.Text), platformId, StringComparison.OrdinalIgnoreCase))
                    return;

                _games.Clear();
                _games.AddRange(loaded);
                _originalMetadataValues.Clear();
                _romFilesList.BeginUpdate();
                try
                {
                    _romFilesList.Items.Clear();
                    foreach (var game in GamelistWorkspaceService.GetGamesInDisplayOrder(_games, _romRootFolder))
                        _romFilesList.Items.Add(new ListViewItem(GamelistWorkspaceService.GetGameRomDisplayPath(game, _romRootFolder)) { Tag = game, Checked = true });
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

    private static bool TryGetArcadeRomFolderName(string folder, out string folderName) =>
        PlatformResolutionService.TryGetArcadeRomFolderName(folder, out folderName);

    private static string? InferPlatformIdFromFolderName(string folder) =>
        PlatformResolutionService.InferPlatformIdFromFolderName(folder);

    private async Task ScanAsync()
    {
        if (string.IsNullOrWhiteSpace(_currentFolder)) return;
        SetBusy(true, UiText.Get("Legacy_0693"));
        // Scrape operations reuse this ToolStripProgressBar with task-specific maxima.
        // ROM scanning reports a percentage (0-100), so restore its full range before
        // receiving progress updates from the scan service.
        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = 100;
        _progressBar.Value = 0;
        _games.Clear();
        _gamesList.Items.Clear();
        _romFilesList.Items.Clear();
        try
        {
            var progress = new Progress<int>(value =>
                _progressBar.Value = Math.Clamp(value, _progressBar.Minimum, _progressBar.Maximum));
            var result = await _romLibraryScanService.ScanAsync(
                _currentFolder,
                _platformBox.Text,
                _directoryScrapePlatformId,
                _romRootFolder,
                GetActiveMetadataProvider(),
                UiText.Normalize(UiText.Get("Legacy_0533")),
                progress);

            _directoryScrapePlatformId = result.DirectoryPlatformId;
            if (result.IsArcadeRomFolder ||
                _platformBox.SelectedItem is not PlatformChoice currentPlatform ||
                string.IsNullOrWhiteSpace(currentPlatform.Id))
            {
                var detectedChoice = _platformBox.Items.Cast<PlatformChoice>()
                    .FirstOrDefault(choice => choice.Id.Equals(
                        _directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase));
                _platformBox.SelectedItem = detectedChoice ?? _platformBox.Items[0];
            }

            Log(UiText.Get("Legacy_0572") +
                (string.IsNullOrWhiteSpace(_directoryScrapePlatformId)
                    ? UiText.Get("Runtime_PlatformUndetermined")
                    : _directoryScrapePlatformId));
            _games.AddRange(result.Games);

            // Keep the localization page bound to the same scanned game set and
            // restore its platform choice even when the selected item did not change.
            SetLocalizationPlatform(_directoryScrapePlatformId);
            ApplyLocalizationPlatformSelection();
            SetCurrentGamelistPath(result.GamelistPath);

            if (result.ImportedExistingGamelist)
            {
                Log(UiText.Format("MainForm_Message_008", result.ImportedCount));
                LogUnmatchedGamelistRomPaths("startup import", result.UnmatchedRomPaths);
            }
            else if (result.MissingProviderGamelist)
            {
                var provider = GetActiveMetadataProvider();
                // Restoring a ROM folder at startup should not interrupt the user
                // with an informational dialog when this provider has no gamelist yet.
                // Keep the explanation in the runtime log and show the empty-file state in the UI.
                Log(UiText.Format("MainForm_Message_086", provider));
            }

            if (PlatformDefinition.All.Any(platform => platform.Id.Equals(
                    _directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase)))
                RefreshGameRows();

            foreach (var game in GamelistWorkspaceService.GetGamesInDisplayOrder(_games, _romRootFolder))
            {
                var item = new ListViewItem(
                    GamelistWorkspaceService.GetGameRomDisplayPath(game, _romRootFolder))
                    { Tag = game, Checked = true };
                _romFilesList.Items.Add(item);
            }

            Log(UiText.Get("Legacy_0694") + _games.Count + UiText.Get("Legacy_0695") +
                (string.IsNullOrWhiteSpace(_currentGamelistPath)
                    ? UiText.Get("Legacy_0573")
                    : _currentGamelistPath));
            if (string.IsNullOrWhiteSpace(_directoryScrapePlatformId) && _games.Count > 0)
            {
                _statusLabel.Text = UiText.Get("Legacy_0103");
                ShowMessage(this, UiText.Get("Legacy_0104"), UiText.Get("Legacy_0574"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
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
        catch (Exception ex)
        {
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0575"),
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            _statusLabel.Text = UiText.Get("Legacy_0575");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void LogUnmatchedGamelistRomPaths(string operation, IReadOnlyCollection<string> unmatchedRomPaths)
    {
        if (unmatchedRomPaths.Count == 0) return;

        Log($"Gamelist path diagnostics ({operation}): ROM root='{_romRootFolder}', " +
            $"unmatched XML records={unmatchedRomPaths.Count}: {string.Join(" | ", unmatchedRomPaths.Take(30))}" +
            (unmatchedRomPaths.Count > 30 ? $" | ... and {unmatchedRomPaths.Count - 30} more" : ""));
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
                                GamelistWorkspaceService.GetGameRomRelativeDirectory(game, _romRootFolder));
                            Directory.CreateDirectory(mediaFolder);
                            var existingPath = game.Media.TryGetValue(media.Key, out var savedPath)
                                ? MediaDownloadService.FindStoredMediaFile(mediaFolder, savedPath)
                                : null;
                            existingPath ??= MediaDownloadService.FindExistingMediaFile(mediaFolder,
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
                    GamelistWorkspaceService.GetGameRomRelativeDirectory(game, _romRootFolder));
                Directory.CreateDirectory(mediaFolder);
                var existingMediaPath = game.Media.TryGetValue(media.Key, out var savedMediaPath)
                    ? MediaDownloadService.FindStoredMediaFile(mediaFolder, savedMediaPath)
                    : null;
                existingMediaPath ??= MediaDownloadService.FindExistingMediaFile(mediaFolder,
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

    private void ShowNotReady(string feature) =>
        ShowMessage(this, UiText.Format("MainForm_Message_132", feature), UiText.Get("Legacy_0624"), MessageBoxButtons.OK, MessageBoxIcon.Information);

    private static string GetPlatformCategoryKey(string platformId) =>
        PlatformResolutionService.GetPlatformCategoryKey(platformId);

    private sealed record PlatformChoice(string Id, string Name, bool IsHeader = false)
    {
        public override string ToString() => Name;
    }
}
