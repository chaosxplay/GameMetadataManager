using GameMetadataManager.Services;

namespace GameMetadataManager;

internal sealed class SourceSettingsForm : UserControl
{
    public AppSettings Settings => _settings;
    private readonly AppSettings _settings;
    private readonly ListBox _regionPriorityList = new()
    {
        Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None,
        BackColor = Color.White, Font = new Font("Microsoft YaHei UI", 9F)
    };
    private readonly CheckedListBox _categoryList = new()
    {
        Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false,
        BorderStyle = BorderStyle.None, BackColor = Color.White,
        Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular)
    };
    private readonly Panel _credentialFieldsHost = new() { Dock = DockStyle.Fill, Padding = new Padding(4) };
    private readonly Label _providerDescriptionLabel = new()
    {
        Dock = DockStyle.Fill, AutoSize = false, AutoEllipsis = false,
        ForeColor = Color.FromArgb(71, 85, 105),
        Font = new Font("Microsoft YaHei UI", 9F),
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(4, 2, 4, 4)
    };
    private readonly Dictionary<string, TextBox> _credentialBoxes = new(StringComparer.OrdinalIgnoreCase);
    private bool _loadingCategories;
    private bool _loadingRegionPriority;
    private string? _activeProvider = "ScreenScraper";

    private sealed record SourceCategory(string Key, string Label)
    {
        public override string ToString() => UiText.Get(Label);
    }

    private sealed record RegionPriorityOption(string Key, string Label)
    {
        public override string ToString() => UiText.Get(Label);
    }

    public SourceSettingsForm(AppSettings settings)
    {
        _settings = settings;
        Dock = DockStyle.Fill;
        Font = new Font("Microsoft YaHei UI", 9F);
        _settings.OutputFolder = AppPaths.GameDataDirectory;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = false,
            Padding = Padding.Empty, Margin = Padding.Empty,
            ColumnCount = 1, RowCount = 2,
            BackColor = Color.FromArgb(248, 249, 251)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 42));

        var categoryGroup = new GroupBox
        {
            Text = UiText.Get("SourceSettings_Group_Categories"), Dock = DockStyle.Fill,
            Margin = Padding.Empty, Padding = new Padding(8),
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular),
            ForeColor = Color.FromArgb(45, 55, 72)
        };
        var categoryLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3,
            Padding = Padding.Empty, Margin = Padding.Empty
        };
        categoryLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        categoryLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        categoryLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        categoryLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        categoryLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        categoryLayout.Controls.Add(_providerDescriptionLabel, 0, 0);
        categoryLayout.SetColumnSpan(_providerDescriptionLabel, 2);
        categoryLayout.Controls.Add(_categoryList, 0, 1);
        categoryLayout.Controls.Add(BuildRegionPriorityPanel(), 1, 1);
        var categoryHint = new Label
        {
            Dock = DockStyle.Fill, ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft YaHei UI", 8F),
            Text = UiText.Get("SourceSettings_CategoryHint"),
            TextAlign = ContentAlignment.MiddleLeft
        };
        categoryLayout.Controls.Add(categoryHint, 0, 2);
        categoryLayout.SetColumnSpan(categoryHint, 2);
        categoryGroup.Controls.Add(categoryLayout);

        var credentials = new GroupBox
        {
            Text = UiText.Get("SourceSettings_Group_Credentials"), Dock = DockStyle.Fill,
            Margin = Padding.Empty, Padding = new Padding(8),
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular),
            ForeColor = Color.FromArgb(45, 55, 72)
        };
        credentials.Controls.Add(_credentialFieldsHost);

        root.Controls.Add(categoryGroup, 0, 0);
        root.Controls.Add(credentials, 0, 1);
        Controls.Add(root);
        BackColor = Color.FromArgb(248, 249, 251);
        BuildCredentialFields();
        LoadProviderCategories();
        UiText.ApplyLanguage(this);
    }

    public void SelectProvider(string provider)
    {
        if (string.IsNullOrWhiteSpace(provider) || !SourceProviderCatalog.IsAvailable(provider) ||
            string.Equals(_activeProvider, provider, StringComparison.OrdinalIgnoreCase)) return;
        SaveProviderCategories();
        SaveRegionPriority();
        SaveCurrentProviderCredentials();
        _activeProvider = provider;
        BuildCredentialFields();
        LoadProviderCategories();
    }

    public void SaveChanges()
    {
        SaveProviderCategories();
        SaveRegionPriority();
        SaveCurrentProviderCredentials();
        _settings.OutputFolder = AppPaths.GameDataDirectory;
    }

    public void ApplyNetworkSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings.ProxyType = settings.ProxyType;
        _settings.ProxyAddress = settings.ProxyAddress;
        _settings.ProxyPort = settings.ProxyPort;
        _settings.ProxyUsername = settings.ProxyUsername;
        _settings.ProxyPassword = settings.ProxyPassword;
    }

    private Control BuildRegionPriorityPanel()
    {
        var group = new GroupBox
        {
            Text = UiText.Get("SourceSettings_Group_RegionPriority"),
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = new Padding(6),
            Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular),
            ForeColor = Color.FromArgb(45, 55, 72)
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            Padding = Padding.Empty, Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
        layout.Controls.Add(_regionPriorityList, 0, 0);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = Padding.Empty, Margin = Padding.Empty
        };
        var up = new Button
        {
            Text = UiText.Get("SourceSettings_Button_MoveUp"),
            Width = 72, Height = 30, Margin = new Padding(2)
        };
        up.Click += (_, _) => MoveSelectedRegionPriority(-1);
        var down = new Button
        {
            Text = UiText.Get("SourceSettings_Button_MoveDown"),
            Width = 72, Height = 30, Margin = new Padding(2)
        };
        down.Click += (_, _) => MoveSelectedRegionPriority(1);
        buttons.Controls.Add(up);
        buttons.Controls.Add(down);
        layout.Controls.Add(buttons, 1, 0);
        group.Controls.Add(layout);
        return group;
    }

    private void LoadRegionPriority(string provider)
    {
        _loadingRegionPriority = true;
        try
        {
            _regionPriorityList.Items.Clear();
            var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["mainland"] = "SourceSettings_Region_Mainland",
                ["taiwan"] = "SourceSettings_Region_Taiwan",
                ["japan"] = "SourceSettings_Region_Japan",
                ["world"] = "SourceSettings_Region_World",
                ["usa"] = "SourceSettings_Region_USA",
                ["europe"] = "SourceSettings_Region_Europe",
                ["other"] = "SourceSettings_Region_Other"
            };
            foreach (var key in RegionVersionPriority.GetOrder(_settings, provider))
                _regionPriorityList.Items.Add(new RegionPriorityOption(key, labels[key]));
            if (_regionPriorityList.Items.Count > 0) _regionPriorityList.SelectedIndex = 0;
        }
        finally { _loadingRegionPriority = false; }
    }

    private void SaveRegionPriority()
    {
        if (_loadingRegionPriority || string.IsNullOrWhiteSpace(_activeProvider)) return;
        _settings.SourceRegionPriorities[_activeProvider] = _regionPriorityList.Items
            .Cast<RegionPriorityOption>().Select(item => item.Key).ToList();
    }

    private void MoveSelectedRegionPriority(int offset)
    {
        var index = _regionPriorityList.SelectedIndex;
        var target = index + offset;
        if (index < 0 || target < 0 || target >= _regionPriorityList.Items.Count) return;
        var selected = _regionPriorityList.Items[index];
        _regionPriorityList.BeginUpdate();
        _regionPriorityList.Items.RemoveAt(index);
        _regionPriorityList.Items.Insert(target, selected);
        _regionPriorityList.SelectedIndex = target;
        _regionPriorityList.EndUpdate();
        SaveRegionPriority();
    }

    private void BuildCredentialFields()
    {
        _credentialFieldsHost.SuspendLayout();
        _credentialFieldsHost.Controls.Clear();
        _credentialBoxes.Clear();
        var provider = _activeProvider ?? "ScreenScraper";
        var definitions = provider switch
        {
            "ScreenScraper" => new[] { ("UserName", "Credential_Username", false), ("UserPassword", "Credential_Password", true) },
            "IGDB" => new[] { ("ClientId", "Credential_ClientId", false), ("ClientSecret", "Credential_ClientSecret", true) },
            "MobyGames" => new[] { ("ApiKey", "Credential_ApiKey", true) },
            "TheGamesDB" => new[] { ("ApiKey", "API Key", true) },
            "ArcadeDB" => Array.Empty<(string, string, bool)>(),
            "GitHub Raw" => Array.Empty<(string, string, bool)>(),
            "GameTDB" => Array.Empty<(string, string, bool)>(),
            "LaunchBox" => new[] { ("DatabasePath", "Credential_MetadataDbPath", false) },
            "GOG" => Array.Empty<(string, string, bool)>(),
            "Steam" => Array.Empty<(string, string, bool)>(),
            "SteamGridDB" => new[] { ("ApiKey", "API Key", true) },
            "HFSDB" => Array.Empty<(string, string, bool)>(),
            _ => new[] { ("ApiKey", "API Key", true) }
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = definitions.Length + 1,
            Padding = new Padding(4, 6, 4, 4), Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < definitions.Length; i++)
        {
            var (key, label, secret) = definitions[i];
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            var box = new TextBox
            {
                Dock = DockStyle.Fill, UseSystemPasswordChar = secret,
                PlaceholderText = UiText.Get(label), Font = new Font("Microsoft YaHei UI", 9F)
            };
            if (_settings.ApiCredentials.TryGetValue(provider + "." + key, out var saved)) box.Text = saved;
            _credentialBoxes[key] = box;
            if (provider == "LaunchBox" && key == "DatabasePath")
            {
                box.PlaceholderText = UiText.Get("SourceSettings_LaunchBoxDbPlaceholder");
                box.DoubleClick += (_, _) =>
                {
                    using var dialog = new OpenFileDialog
                    {
                        Title = UiText.Get("SourceSettings_LaunchBoxDbDialogTitle"),
                        Filter = UiText.Get("SourceSettings_LaunchBoxDbFilter"),
                        CheckFileExists = true
                    };
                    if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
                        box.Text = dialog.FileName;
                };
            }
            layout.Controls.Add(new Label { Text = UiText.Get(label) + ":", AutoSize = true, Anchor = AnchorStyles.Left }, 0, i);
            layout.Controls.Add(box, 1, i);
        }
        var noteKey = provider switch
        {
            "ScreenScraper" => "SourceSettings_Note_ScreenScraper",
            "TheGamesDB" => "SourceSettings_Note_TheGamesDB",
            "IGDB" => "",
            "MobyGames" => "SourceSettings_Note_MobyGames",
            "ArcadeDB" => "SourceSettings_Note_ArcadeDB",
            "GitHub Raw" => "SourceSettings_Note_GitHubRaw",
            "GameTDB" => "SourceSettings_Note_GameTDB",
            "LaunchBox" => "SourceSettings_Note_LaunchBox",
            "GOG" => "SourceSettings_Note_GOG",
            "Steam" => "SourceSettings_Note_Steam",
            "SteamGridDB" => "SourceSettings_Note_SteamGridDB",
            "HFSDB" => "SourceSettings_Note_HFSDB",
            _ => "SourceSettings_Note_Default"
        };
        var note = noteKey;
        layout.RowCount = definitions.Length + (string.IsNullOrWhiteSpace(note) ? 1 : 2);
        var testButtonRow = definitions.Length;
        if (!string.IsNullOrWhiteSpace(note))
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            var noteLabel = new Label
            {
                Text = UiText.Get(note), Dock = DockStyle.Fill, ForeColor = Color.FromArgb(100, 116, 139),
                Font = new Font("Microsoft YaHei UI", 8.5F), TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = false, Padding = new Padding(2, 2, 2, 2)
            };
            layout.Controls.Add(noteLabel, 0, testButtonRow);
            void UpdateNoteWidth()
            {
                var width = _credentialFieldsHost.ClientSize.Width - 28;
                if (width > 0) noteLabel.MaximumSize = new Size(width, 0);
            }
            _credentialFieldsHost.SizeChanged += (_, _) => UpdateNoteWidth();
            layout.SizeChanged += (_, _) => UpdateNoteWidth();
            UpdateNoteWidth();
            layout.SetColumnSpan(noteLabel, 2);
            testButtonRow++;
        }

        var testButton = new Button
        {
            Text = UiText.Get("SourceSettings_Button_TestConnection"),
            Width = 110,
            Height = 30,
            Anchor = AnchorStyles.Left,
            Font = new Font("Microsoft YaHei UI", 9F)
        };
        testButton.Click += async (_, _) => await TestActiveProviderAsync(testButton);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.Controls.Add(testButton, 1, testButtonRow);
        _credentialFieldsHost.Controls.Add(layout);
        _credentialFieldsHost.ResumeLayout();
        UiText.ApplyLanguage(_credentialFieldsHost);
    }

    private async Task TestActiveProviderAsync(Button button)
    {
        SaveCurrentProviderCredentials();
        var provider = _activeProvider ?? "ScreenScraper";
        button.Enabled = false;
        var oldText = button.Text;
        button.Text = UiText.Get("SourceSettings_Button_Testing");
        try
        {
            string message;
            switch (provider)
            {
                case "ScreenScraper":
                    using (var client = new ScreenScraperClient(_settings))
                        message = await client.TestConnectionAsync(_settings.ApiCredentials);
                    break;
                case "TheGamesDB":
                    using (var client = new TheGamesDbClient(_settings))
                        message = await client.TestApiKeyAsync();
                    break;
                case "IGDB":
                    using (var client = new IgdbClient(_settings))
                        message = await client.TestConnectionAsync();
                    break;
                case "MobyGames":
                    using (var client = new MobyGamesClient(_settings))
                        message = await client.TestConnectionAsync();
                    break;
                case "GitHub Raw":
                    using (var http = NetworkHttpClientFactory.Create(_settings, TimeSpan.FromMinutes(1)))
                    using (var response = await http.GetAsync("https://raw.githubusercontent.com/libretro-thumbnails/libretro-thumbnails/master/README.md", HttpCompletionOption.ResponseHeadersRead))
                    {
                        response.EnsureSuccessStatusCode();
                        message = UiText.Get("SourceSettings_Result_GitHubRaw");
                    }
                    break;
                case "LaunchBox":
                    using (var launchBox = new LaunchBoxClient(_settings))
                    using (var launchBoxHttp = NetworkHttpClientFactory.Create(_settings, TimeSpan.FromMinutes(10)))
                    {
                        var databasePath = await launchBox.EnsureDatabaseAsync(launchBoxHttp);
                        message = UiText.Format("SourceSettings_Result_LaunchBoxDb", databasePath);
                    }
                    break;
                case "GOG":
                    using (var gogHttp = NetworkHttpClientFactory.Create(_settings, TimeSpan.FromMinutes(1)))
                    using (var gogResponse = await gogHttp.GetAsync("https://embed.gog.com/games/ajax/filtered?mediaType=game&limit=1&search=The%20Witcher", HttpCompletionOption.ResponseHeadersRead))
                    {
                        gogResponse.EnsureSuccessStatusCode();
                        message = UiText.Get("SourceSettings_Result_GOG");
                    }
                    break;
                case "Steam":
                    using (var steamHttp = NetworkHttpClientFactory.Create(_settings, TimeSpan.FromMinutes(1)))
                    using (var steamResponse = await steamHttp.GetAsync("https://store.steampowered.com/api/storesearch/?term=Portal&l=english&cc=US", HttpCompletionOption.ResponseHeadersRead))
                    {
                        steamResponse.EnsureSuccessStatusCode();
                        message = UiText.Get("SourceSettings_Result_Steam");
                    }
                    break;
                case "SteamGridDB":
                    var steamGridKey = _credentialBoxes.TryGetValue("ApiKey", out var steamGridKeyBox) ? steamGridKeyBox.Text.Trim() : "";
                    if (string.IsNullOrWhiteSpace(steamGridKey)) throw new InvalidOperationException(UiText.Get("SourceSettings_Error_SteamGridDBKey"));
                    using (var gridHttp = NetworkHttpClientFactory.Create(_settings, TimeSpan.FromMinutes(1)))
                    using (var gridRequest = new HttpRequestMessage(HttpMethod.Get, "https://www.steamgriddb.com/api/v2/search/autocomplete/Portal"))
                    {
                        gridRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", steamGridKey);
                        using var gridResponse = await gridHttp.SendAsync(gridRequest);
                        gridResponse.EnsureSuccessStatusCode();
                        message = UiText.Get("SourceSettings_Result_SteamGridDB");
                    }
                    break;
                case "GameTDB":
                    using (var http = NetworkHttpClientFactory.Create(_settings, TimeSpan.FromMinutes(1)))
                    using (var response = await http.GetAsync("https://www.gametdb.com/DS", HttpCompletionOption.ResponseHeadersRead))
                    {
                        response.EnsureSuccessStatusCode();
                        message = UiText.Get("SourceSettings_Result_GameTDB");
                    }
                    break;
                case "ArcadeDB":
                    if (LocalizedMessageBox.Show(this,
                        UiText.Get("SourceSettings_ArcadeDB_Consent"),
                        UiText.Get("SourceSettings_ArcadeDB_ConsentTitle"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    {
                        message = UiText.Get("SourceSettings_ArcadeDB_ContactFirst");
                        break;
                    }
                    using (var client = new ArcadeDbClient(_settings))
                    {
                        var result = await client.LookupRomSetAsync("arcade", "pacman.zip");
                        message = result is null
                            ? UiText.Get("SourceSettings_ArcadeDB_NoTestRecord")
                            : UiText.Get("SourceSettings_ArcadeDB_TestRecord");
                    }
                    break;
                default:
                    throw new NotSupportedException(UiText.Format("SourceSettings_Error_TestNotSupported", provider));
            }

            LocalizedMessageBox.Show(this, message, UiText.Format("SourceSettings_Title_ConnectionTest", provider),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            LocalizedMessageBox.Show(this, ex.Message, UiText.Format("SourceSettings_Title_ConnectionTestFailed", provider),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            button.Text = oldText;
            button.Enabled = true;
        }
    }

    private void SaveCurrentProviderCredentials()
    {
        var provider = _activeProvider;
        if (string.IsNullOrWhiteSpace(provider)) return;
        foreach (var pair in _credentialBoxes)
        {
            var key = provider + "." + pair.Key;
            var value = pair.Value.Text.Trim();
            if (string.IsNullOrWhiteSpace(value)) _settings.ApiCredentials.Remove(key);
            else _settings.ApiCredentials[key] = value;
        }
    }

    private void LoadProviderCategories()
    {
        var provider = _activeProvider;
        if (string.IsNullOrWhiteSpace(provider)) return;
        _loadingCategories = true;
        try
        {
            _categoryList.Items.Clear();
            LoadRegionPriority(provider);
            var definition = SourceProviderCatalog.Find(provider);
            if (definition is null || !definition.IsAvailable)
            {
                _providerDescriptionLabel.Text = "";
                return;
            }

            _providerDescriptionLabel.Text = UiText.Get(definition.Description);
            foreach (var category in definition.Categories)
                _categoryList.Items.Add(new SourceCategory(category.Key, category.Label));

            var supported = definition.Categories.Select(category => category.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_settings.SourceDataCategories.TryGetValue(provider, out var dataCategories))
                selected.UnionWith(dataCategories);
            else if (supported.Contains("metadata"))
                selected.Add("metadata");

            if (_settings.SourceMediaCategories.TryGetValue(provider, out var mediaCategories))
                selected.UnionWith(mediaCategories.Select(key =>
                    key.Equals("cover", StringComparison.OrdinalIgnoreCase) ? "image" : key));
            else selected.UnionWith(provider switch
            {
                "ScreenScraper" => new[] { "image", "box3d", "physicalmedia", "screenshot", "titlescreen" },
                "TheGamesDB" or "ArcadeDB" or "IGDB" or "MobyGames" =>
                    new[] { "image", "screenshot" },
                "GitHub Raw" => new[] { "image", "screenshot", "titlescreen" },
                "GameTDB" => new[] { "image" },
                "LaunchBox" => new[] { "image", "box3d", "physicalmedia", "screenshot", "titlescreen", "wheel", "fanart" },
                "GOG" or "Steam" => new[] { "image", "screenshot", "fanart" },
                "SteamGridDB" => new[] { "image", "fanart", "wheel", "marquee" },
                _ => Array.Empty<string>()
            });

            selected.IntersectWith(supported);
            for (var i = 0; i < _categoryList.Items.Count; i++)
                if (_categoryList.Items[i] is SourceCategory category)
                    _categoryList.SetItemChecked(i, selected.Contains(category.Key));
        }
        finally { _loadingCategories = false; }
    }

    private void SaveProviderCategories()
    {
        if (_loadingCategories || string.IsNullOrWhiteSpace(_activeProvider)) return;
        var supported = SourceProviderCatalog.Find(_activeProvider)?.Categories
            .Select(category => category.Key).ToHashSet(StringComparer.OrdinalIgnoreCase)
            ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var selected = _categoryList.CheckedItems.Cast<SourceCategory>()
            .Select(category => category.Key).Where(supported.Contains).ToArray();
        _settings.SourceDataCategories[_activeProvider] = selected.Where(key => key == "metadata").ToList();
        _settings.SourceMediaCategories[_activeProvider] = selected.Where(key => key != "metadata").ToList();
    }
}
