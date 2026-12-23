using System.Diagnostics;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private readonly ComboBox _networkProxyType = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly ComboBox _uiLanguageBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    private readonly TextBox _networkProxyAddress = new() { Width = 300, PlaceholderText = UiText.Get("MainForm_ProxyAddressPlaceholder") };
    private readonly TextBox _networkProxyPort = new() { Width = 100, PlaceholderText = UiText.Get("Legacy_0531") };
    private readonly TextBox _networkProxyUsername = new() { Width = 220, PlaceholderText = UiText.Get("Legacy_0532") };
    private readonly TextBox _networkProxyPassword = new() { Width = 220, UseSystemPasswordChar = true, PlaceholderText = UiText.Get("Legacy_0532") };
    private Panel? _sourceSettingsHost;
    private ListView? _providerList;
    private bool _isSwitchingScrapeProvider;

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
        var translationProvider = settings.ApiCredentials.TryGetValue("Translation.Provider", out var configuredTranslationProvider)
            ? configuredTranslationProvider : "Gemini";
        _translationProviderBox.SelectedItem = translationProvider.Equals("BaiduLlm", StringComparison.OrdinalIgnoreCase)
            ? "BaiduLlm"
            : translationProvider.Equals("BaiduGeneral", StringComparison.OrdinalIgnoreCase) ||
              translationProvider.Equals("Baidu", StringComparison.OrdinalIgnoreCase)
                ? "BaiduGeneral" : "Gemini";
        if (settings.ApiCredentials.TryGetValue("Gemini.ApiKey", out var geminiKey))
            _geminiKeyBox.Text = geminiKey;
        if (settings.ApiCredentials.TryGetValue("Baidu.AppId", out var baiduAppId))
            _baiduAppIdBox.Text = baiduAppId;
        if (settings.ApiCredentials.TryGetValue("Baidu.ApiKey", out var baiduApiKey))
            _baiduApiKeyBox.Text = baiduApiKey;
        if (settings.ApiCredentials.TryGetValue("Baidu.Secret", out var baiduSecret))
            _baiduSecretBox.Text = baiduSecret;
        if (!string.IsNullOrEmpty(settings.LastPlatformId))
        {
            var savedPlatform = PlatformDefinition.All.FirstOrDefault(p => p.Id.Equals(settings.LastPlatformId, StringComparison.OrdinalIgnoreCase));
            if (savedPlatform is not null)
            {
                _platformBox.SelectedItem = _platformBox.Items.Cast<PlatformListItem>()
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
}
