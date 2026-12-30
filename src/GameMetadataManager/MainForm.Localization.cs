using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private readonly ComboBox _translationProviderBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly TextBox _geminiKeyBox = new() { UseSystemPasswordChar = true, PlaceholderText = "Gemini API Key" };
    private readonly TextBox _baiduAppIdBox = new() { PlaceholderText = "Baidu App ID" };
    private readonly TextBox _baiduApiKeyBox = new() { UseSystemPasswordChar = true, PlaceholderText = "Baidu API Key" };
    private readonly TextBox _baiduSecretBox = new() { UseSystemPasswordChar = true, PlaceholderText = "Baidu Secret Key" };

    private readonly ComboBox _translationLanguageBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly LocalizedLabel _localizationPathLabel = new() { AutoEllipsis = true };
    private readonly ComboBox _localizationPlatformBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    private CancellationTokenSource? _translationCancellation;
    private int _lastLocalizationPlatformSelectionIndex;
    private string _localizationPlatformId = "";
    private bool _isRestoringLocalizationPlatformSelection;

    private bool SetLocalizationPlatform(string? platformId)
    {
        var previousIndex = _localizationPlatformBox.SelectedIndex;
        var index = 0;
        if (!string.IsNullOrWhiteSpace(platformId))
        {
            for (var i = 1; i < _localizationPlatformBox.Items.Count; i++)
            {
                if (_localizationPlatformBox.Items[i] is PlatformListItem choice &&
                    choice.Id.Equals(platformId, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
        }
        _localizationPlatformBox.SelectedIndex = index;
        // WinForms raises SelectedIndexChanged synchronously when the index changes.
        // Callers only need to apply the selection explicitly when no event was raised.
        return previousIndex != index;
    }

    private void ApplyLocalizationPlatformSelection()
    {
        var selected = _localizationPlatformBox.SelectedItem as PlatformListItem;
        var platformId = selected is not null &&
            PlatformDefinition.All.Any(platform => platform.Id.Equals(
                selected.Id, StringComparison.OrdinalIgnoreCase))
            ? selected.Id
            : "";

        if (!string.IsNullOrWhiteSpace(platformId) &&
            TryGetArcadeRomFolderName(_romRootFolder, out _) &&
            !platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase))
        {
            SetLocalizationPlatform("arcade");
            return;
        }

        // Translation-page selection is local to translation/save workflows.
        // It must never mutate the scraping-page directory platform or game IDs.
        _localizationPlatformId = platformId;
        if (string.IsNullOrWhiteSpace(platformId)) return;

        var platformName = PlatformDefinition.All.First(platform =>
            platform.Id.Equals(platformId, StringComparison.OrdinalIgnoreCase)).DisplayName;
        Log(UiText.Format("MainForm_Message_010", platformName, platformId));
        _statusLabel.Text = UiText.Format("MainForm_Message_011", platformName);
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
            var sourceDirectory = Path.GetDirectoryName(dialog.FileName) ?? "";
            var platformDirectory = Directory.GetParent(sourceDirectory)?.Name;
            var inferredPlatformId = PlatformResolutionService.ResolvePlatformId(
                platformDirectory, UiText.Normalize(UiText.Get("Legacy_0533")));
            var knownGamePlatforms = _games.Select(game => game.PlatformId)
                .Where(id => !string.IsNullOrWhiteSpace(id) && !id.Equals("unknown", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var selectedLocalizationPlatform = inferredPlatformId ??
                (knownGamePlatforms.Length == 1 ? knownGamePlatforms[0] : null);
            _localizationPlatformId = selectedLocalizationPlatform ?? "";
            if (!SetLocalizationPlatform(selectedLocalizationPlatform))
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

    private async Task SaveTranslationSettingsAsync()
    {
        var provider = _translationProviderBox.SelectedItem?.ToString() ?? "Gemini";
        var geminiKey = _geminiKeyBox.Text.Trim();
        var baiduAppId = _baiduAppIdBox.Text.Trim();
        var baiduApiKey = _baiduApiKeyBox.Text.Trim();
        var baiduSecret = _baiduSecretBox.Text.Trim();
        var useBaiduGeneral = provider.Equals("BaiduGeneral", StringComparison.OrdinalIgnoreCase);
        var useBaiduLlm = provider.Equals("BaiduLlm", StringComparison.OrdinalIgnoreCase);
        if (useBaiduGeneral &&
            (string.IsNullOrWhiteSpace(baiduAppId) || string.IsNullOrWhiteSpace(baiduSecret)))
        {
            ShowMessage(this, UiText.Get("Baidu_Error_MissingCredentials"),
                UiText.Get("Legacy_0081"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (useBaiduLlm &&
            (string.IsNullOrWhiteSpace(baiduAppId) || string.IsNullOrWhiteSpace(baiduApiKey)))
        {
            ShowMessage(this, UiText.Get("BaiduLlm_Error_MissingCredentials"),
                UiText.Get("Legacy_0081"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (provider.Equals("Gemini", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(geminiKey))
        {
            ShowMessage(this, UiText.Get("Legacy_0080"), UiText.Get("Legacy_0081"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var settings = await _settingsStore.LoadAsync();
        settings.ApiCredentials["Translation.Provider"] = provider;
        SetCredential(settings, "Gemini.ApiKey", geminiKey);
        SetCredential(settings, "Baidu.AppId", baiduAppId);
        SetCredential(settings, "Baidu.ApiKey", baiduApiKey);
        SetCredential(settings, "Baidu.Secret", baiduSecret);
        settings.TranslationTargetLanguage = _translationLanguageBox.SelectedIndex switch
        {
            1 => "zh-TW", 2 => "en", 3 => "ja", 4 => "ko",
            5 => "es", 6 => "fr", 7 => "de", 8 => "pt", 9 => "ru",
            10 => "ar", 11 => "hi", 12 => "th", 13 => "vi", 14 => "id",
            15 => "tr", 16 => "it", 17 => "nl", 18 => "pl", 19 => "uk",
            20 => "sv", 21 => "el", 22 => "he", _ => "zh-CN"
        };
        await _settingsStore.SaveAsync(settings);

        // Verify the encrypted credentials can be read back before reporting success.
        var verifiedSettings = await _settingsStore.LoadAsync();
        var verified = useBaiduGeneral
            ? verifiedSettings.ApiCredentials.TryGetValue("Baidu.AppId", out var verifiedAppId) &&
              verifiedSettings.ApiCredentials.TryGetValue("Baidu.Secret", out var verifiedGeneralSecret) &&
              string.Equals(verifiedAppId, baiduAppId, StringComparison.Ordinal) &&
              string.Equals(verifiedGeneralSecret, baiduSecret, StringComparison.Ordinal)
            : useBaiduLlm
                ? verifiedSettings.ApiCredentials.TryGetValue("Baidu.ApiKey", out var verifiedApiKey) &&
                  string.Equals(verifiedApiKey, baiduApiKey, StringComparison.Ordinal)
                : verifiedSettings.ApiCredentials.TryGetValue("Gemini.ApiKey", out var verifiedKey) &&
                  string.Equals(verifiedKey, geminiKey, StringComparison.Ordinal);
        if (!verified || !verifiedSettings.ApiCredentials.TryGetValue("Translation.Provider", out var savedProvider) ||
            !savedProvider.Equals(provider, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(UiText.Get("Translation_Error_CredentialVerification") +
                Environment.NewLine + AppPaths.SettingsFilePath);

        var providerDisplayName = GetTranslationProviderDisplayName(provider);
        Log(UiText.Format("Translation_Log_SettingsSaved", providerDisplayName));
        Log(UiText.Get("Translation_Log_CredentialsVerified"));
        _statusLabel.Text = UiText.Get("Legacy_0082");
    }

    private static string GetTranslationProviderDisplayName(string provider) => UiText.Get(provider switch
    {
        "Baidu" or "BaiduGeneral" => "Translation_Provider_Baidu",
        "BaiduLlm" => "Translation_Provider_BaiduLlm",
        _ => "Translation_Provider_Gemini"
    });

    private static void SetCredential(AppSettings settings, string key, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            settings.ApiCredentials.Remove(key);
        else
            settings.ApiCredentials[key] = value;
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

        // The provider dropdown is the user's active choice for this run. Previously
        // this workflow only read the last-saved setting, so changing the dropdown
        // and immediately starting translation could silently continue using Gemini.
        var selectedProvider = _translationProviderBox.SelectedItem?.ToString();
        if (selectedProvider is "Gemini" or "BaiduGeneral" or "BaiduLlm")
        {
            settings.ApiCredentials["Translation.Provider"] = selectedProvider;
            await _settingsStore.SaveAsync(settings);
            var providerDisplayName = GetTranslationProviderDisplayName(selectedProvider);
            Log(UiText.Format("Translation_Log_ProviderSelected", providerDisplayName));
        }

        var targetLanguageIndex = settings.TranslationTargetLanguage switch
        {
            "zh-TW" => 1, "en" => 2, "ja" => 3, "ko" => 4,
            "es" => 5, "fr" => 6, "de" => 7, "pt" => 8, "ru" => 9,
            "ar" => 10, "hi" => 11, "th" => 12, "vi" => 13, "id" => 14,
            "tr" => 15, "it" => 16, "nl" => 17, "pl" => 18, "uk" => 19,
            "sv" => 20, "el" => 21, "he" => 22, _ => 0
        };
        var targetLanguage = _translationLanguageBox.Items.Count > targetLanguageIndex
            ? _translationLanguageBox.Items[targetLanguageIndex]?.ToString() ?? UiText.Get("Legacy_0550")
            : UiText.Get("Legacy_0550");
        var targets = DescriptionTranslationService.GetGamesNeedingTranslation(
            _games, settings.TranslationTargetLanguage);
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
        var skipped = DescriptionTranslationService.CountAlreadyTranslated(
            _games, settings.TranslationTargetLanguage);
        var failed = new List<string>();
        try
        {
            var activeProvider = settings.ApiCredentials.TryGetValue("Translation.Provider", out var configuredProvider)
                ? GetTranslationProviderDisplayName(configuredProvider)
                : GetTranslationProviderDisplayName("Gemini");
            Log(UiText.Format("MainForm_Message_015", activeProvider, targetLanguage));
            translated = await _descriptionTranslationService.TranslateAsync(
                targets, settings, targetLanguage, settings.TranslationTargetLanguage,
                (index, total, gameName) =>
                    _statusLabel.Text = UiText.Format("MainForm_Message_016", activeProvider, index, total, gameName),
                gameName => Log(UiText.Format("MainForm_Message_017", gameName)),
                (gameName, exception) =>
                {
                    failed.Add(gameName + "：" + exception.Message);
                    Log(UiText.Format("MainForm_Message_018", gameName, exception.Message));
                },
                cancellationToken);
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
        if (string.IsNullOrWhiteSpace(_localizationPlatformId) && string.IsNullOrWhiteSpace(_currentGamelistPath))
        {
            ShowMessage(this, UiText.Get("UnknownPlatformBatch_NoPlatformData"),
                UiText.Get("UnknownPlatformBatch_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (string.IsNullOrWhiteSpace(_currentGamelistPath))
        {
            var platformId = _localizationPlatformId;
            if (PlatformDefinition.All.Any(platform =>
                    platform.Id.Equals(platformId, StringComparison.OrdinalIgnoreCase)))
            {
                var storageFolder = string.IsNullOrWhiteSpace(_romRootFolder)
                    ? platformId
                    : IsDirectoryPlatformUnknown()
                        ? PlatformResolutionService.GetUnknownDirectoryDataFolderName(_romRootFolder)
                        : PlatformResolutionService.GetGameDataFolderName(
                            platformId, _romRootFolder, platformId);
                SetCurrentGamelistPath(AppPaths.GetGamelistPath(
                    storageFolder, GetActiveMetadataProvider()));
            }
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

        IReadOnlyList<GameMetadata> gamesToSave = _games;
        if (IsProviderGamelistPath(_currentGamelistPath))
        {
            var provider = GetActiveMetadataProvider();
            // The selected translation gamelist already defines the workspace.
            // Do not re-derive its storage namespace from the scraping-page selector.
            gamesToSave = _games.Where(game =>
                string.IsNullOrWhiteSpace(game.Source) ||
                game.Source.Equals(provider, StringComparison.OrdinalIgnoreCase)).ToArray();
        }
        else if (string.IsNullOrWhiteSpace(_localizationPlatformId))
        {
            ShowMessage(this, UiText.Get("UnknownPlatformBatch_NoPlatformData"),
                UiText.Get("UnknownPlatformBatch_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (IsProviderGamelistPath(_currentGamelistPath) && !gamesToSave.Any(game => game.HasProviderMetadata))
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
                var updated = await _xmlStore.UpdateLocalizationAsync(_currentGamelistPath, gamesToSave,
                    romRootPath: _romRootFolder, unmatchedRomPaths: unmatchedRomPaths);
                Log(UiText.Format("MainForm_Message_024", updated));
                LogUnmatchedGamelistRomPaths("localization save", unmatchedRomPaths);
            }
            else
            {
                await _xmlStore.ExportAsync(_currentGamelistPath, gamesToSave, romRootPath: _romRootFolder);
                Log(UiText.Get("Legacy_0391"));
            }
            SetCurrentGamelistPath(_currentGamelistPath);
            RefreshGameRows();
            _statusLabel.Text = UiText.Format("MainForm_Message_025", gamesToSave.Count);
            Log(UiText.Format("MainForm_Message_026", _currentGamelistPath, gamesToSave.Count));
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
}
