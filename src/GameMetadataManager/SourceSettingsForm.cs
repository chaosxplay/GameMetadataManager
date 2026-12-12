using GameMetadataManager.Services;

namespace GameMetadataManager;

internal sealed class SourceSettingsForm : UserControl
{
    public AppSettings Settings => _settings;
    private readonly AppSettings _settings;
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
    private string? _activeProvider = "ScreenScraper";

    private sealed record SourceCategory(string Key, string Label)
    {
        public override string ToString() => UiText.Display(Label);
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
            Text = "资料类别（仅对当前来源生效）", Dock = DockStyle.Fill,
            Margin = Padding.Empty, Padding = new Padding(8),
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular),
            ForeColor = Color.FromArgb(45, 55, 72)
        };
        var categoryLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3,
            Padding = Padding.Empty, Margin = Padding.Empty
        };
        categoryLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        categoryLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        categoryLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        categoryLayout.Controls.Add(_providerDescriptionLabel, 0, 0);
        categoryLayout.Controls.Add(_categoryList, 0, 1);
        categoryLayout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill, ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft YaHei UI", 8F),
            Text = "仅显示当前来源实际支持的资料类型；勾选需要获取的项目。",
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 2);
        categoryGroup.Controls.Add(categoryLayout);

        var credentials = new GroupBox
        {
            Text = "当前来源凭据", Dock = DockStyle.Fill,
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
        SaveCurrentProviderCredentials();
        _activeProvider = provider;
        BuildCredentialFields();
        LoadProviderCategories();
    }

    public void SaveChanges()
    {
        SaveProviderCategories();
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

    private void BuildCredentialFields()
    {
        _credentialFieldsHost.SuspendLayout();
        _credentialFieldsHost.Controls.Clear();
        _credentialBoxes.Clear();
        var provider = _activeProvider ?? "ScreenScraper";
        var definitions = provider switch
        {
            "ScreenScraper" => new[] { ("UserName", "账号", false), ("UserPassword", "密码", true) },
            "IGDB" => new[] { ("ClientId", "Client ID", false), ("ClientSecret", "Client Secret", true) },
            "MobyGames" => new[] { ("ApiKey", "API Key", true) },
            "TheGamesDB" => new[] { ("ApiKey", "API Key", true) },
            "ArcadeDB" => Array.Empty<(string, string, bool)>(),
            "GitHub Raw" => Array.Empty<(string, string, bool)>(),
            "GameTDB" => Array.Empty<(string, string, bool)>(),
            "LaunchBox" => new[] { ("DatabasePath", "Metadata DB 路径", false) },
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
                PlaceholderText = UiText.Display(label), Font = new Font("Microsoft YaHei UI", 9F)
            };
            if (_settings.ApiCredentials.TryGetValue(provider + "." + key, out var saved)) box.Text = saved;
            _credentialBoxes[key] = box;
            if (provider == "LaunchBox" && key == "DatabasePath")
            {
                box.PlaceholderText = UiText.Display("双击选择 LaunchBox\\Metadata\\LaunchBox.Metadata.db");
                box.DoubleClick += (_, _) =>
                {
                    using var dialog = new OpenFileDialog
                    {
                        Title = UiText.Display("选择 LaunchBox Metadata 数据库"),
                        Filter = "LaunchBox Metadata 数据库|LaunchBox.Metadata.db;*.db|SQLite 数据库|*.db|所有文件|*.*",
                        CheckFileExists = true
                    };
                    if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
                        box.Text = dialog.FileName;
                };
            }
            layout.Controls.Add(new Label { Text = UiText.Display(label + "："), AutoSize = true, Anchor = AnchorStyles.Left }, 0, i);
            layout.Controls.Add(box, 1, i);
        }
        var note = provider switch
        {
            "ScreenScraper" => "个人 ScreenScraper 会员账号和密码为可选项；留空也可使用基础刮削功能。强烈建议注册免费账号，注册用户每天有 20,000 次请求额度。",
            "TheGamesDB" => "需要在 TheGamesDB 官网申请 API Key；GMM 会使用其平台目录匹配平台 ID。",
            "IGDB" => "",
            "MobyGames" => "需要 MobyGames API 订阅提供的 API Key；当前接入将使用 API v2。",
            "ArcadeDB" => "无需 API Key。仅支持 Arcade/MAME ROM-set；使用前请按服务说明联系维护者。",
            "GitHub Raw" => "无需 API Key。直接从 libretro-thumbnails 官方 GitHub 仓库按平台和 ROM 文件名查找 PNG。",
            "GameTDB" => "无需 API Key。支持 NDS、3DS、Wii 和 GameCube；从 ROM 头部读取 Game Code / Disc ID 后精确查找官方封面。Wii U、Switch 正在评估可靠的 Title ID 读取方式。",
            "LaunchBox" => "无需账号或 API Key。首次使用时自动下载 LaunchBox 官方 Metadata.zip 并缓存数据库（下载量可能超过 100 MB）；也可双击输入框选择本机 LaunchBox.Metadata.db。",
            "GOG" => "无需 API Key。通过 GOG 商店目录搜索游戏并读取公开商品资料和图片；GOG 未提供面向第三方的正式公开刮削 API，接口可能调整。",
            "Steam" => "无需 API Key。使用 Valve Steam 商店搜索与 appdetails 接口读取 PC 游戏资料、封面和截图；不是 SteamDB 网页爬取。",
            "SteamGridDB" => "需要免费的 SteamGridDB API Key。提供 Grid 封面、Hero 背景、Logo 和 Icon 等社区图片；不提供完整游戏文字资料。",
            "HFSDB" => "HFSDB 尚未接入实际查询和媒体下载功能。",
            _ => "请填写该来源提供的 API 凭据。"
        };
        layout.RowCount = definitions.Length + (string.IsNullOrWhiteSpace(note) ? 1 : 2);
        var testButtonRow = definitions.Length;
        if (!string.IsNullOrWhiteSpace(note))
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            var noteLabel = new Label
            {
                Text = UiText.Display(note), Dock = DockStyle.Fill, ForeColor = Color.FromArgb(100, 116, 139),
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
            Text = UiText.Display("测试连接"),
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
        GmmTheme.Apply(_credentialFieldsHost.Controls);
        UiText.ApplyLanguage(_credentialFieldsHost);
    }

    private async Task TestActiveProviderAsync(Button button)
    {
        SaveCurrentProviderCredentials();
        var provider = _activeProvider ?? "ScreenScraper";
        button.Enabled = false;
        var oldText = button.Text;
        button.Text = UiText.Display("正在测试…");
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
                        message = "libretro-thumbnails 官方 GitHub Raw 服务连接成功。";
                    }
                    break;
                case "LaunchBox":
                    using (var launchBox = new LaunchBoxClient(_settings))
                    using (var launchBoxHttp = NetworkHttpClientFactory.Create(_settings, TimeSpan.FromMinutes(10)))
                    {
                        var databasePath = await launchBox.EnsureDatabaseAsync(launchBoxHttp);
                        message = "LaunchBox Metadata 数据库可读取。\r\n" + databasePath;
                    }
                    break;
                case "GOG":
                    using (var gogHttp = NetworkHttpClientFactory.Create(_settings, TimeSpan.FromMinutes(1)))
                    using (var gogResponse = await gogHttp.GetAsync("https://embed.gog.com/games/ajax/filtered?mediaType=game&limit=1&search=The%20Witcher", HttpCompletionOption.ResponseHeadersRead))
                    {
                        gogResponse.EnsureSuccessStatusCode();
                        message = "GOG 商店目录连接成功。";
                    }
                    break;
                case "Steam":
                    using (var steamHttp = NetworkHttpClientFactory.Create(_settings, TimeSpan.FromMinutes(1)))
                    using (var steamResponse = await steamHttp.GetAsync("https://store.steampowered.com/api/storesearch/?term=Portal&l=english&cc=US", HttpCompletionOption.ResponseHeadersRead))
                    {
                        steamResponse.EnsureSuccessStatusCode();
                        message = "Steam 商店搜索接口连接成功。";
                    }
                    break;
                case "SteamGridDB":
                    var steamGridKey = _credentialBoxes.TryGetValue("ApiKey", out var steamGridKeyBox) ? steamGridKeyBox.Text.Trim() : "";
                    if (string.IsNullOrWhiteSpace(steamGridKey)) throw new InvalidOperationException("请先填写 SteamGridDB API Key。");
                    using (var gridHttp = NetworkHttpClientFactory.Create(_settings, TimeSpan.FromMinutes(1)))
                    using (var gridRequest = new HttpRequestMessage(HttpMethod.Get, "https://www.steamgriddb.com/api/v2/search/autocomplete/Portal"))
                    {
                        gridRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", steamGridKey);
                        using var gridResponse = await gridHttp.SendAsync(gridRequest);
                        gridResponse.EnsureSuccessStatusCode();
                        message = "SteamGridDB API Key 有效，接口连接成功。";
                    }
                    break;
                case "GameTDB":
                    using (var http = NetworkHttpClientFactory.Create(_settings, TimeSpan.FromMinutes(1)))
                    using (var response = await http.GetAsync("https://www.gametdb.com/DS", HttpCompletionOption.ResponseHeadersRead))
                    {
                        response.EnsureSuccessStatusCode();
                        message = "GameTDB 数据库连接成功。";
                    }
                    break;
                case "ArcadeDB":
                    if (MessageBox.Show(this,
                        UiText.Display("Arcade Database 维护者要求软件作者在使用前先联系维护者。\r\n\r\n你是否已经通过 arcadedatabase@gmail.com 联系并告知 GMM 将使用该服务？"),
                        UiText.Display("ArcadeDB 使用确认"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    {
                        message = "请先联系 Arcade Database 维护者，再测试或使用该资料来源。";
                        break;
                    }
                    using (var client = new ArcadeDbClient(_settings))
                    {
                        var result = await client.LookupRomSetAsync("arcade", "pacman.zip");
                        message = result is null
                            ? "ArcadeDB 服务连接成功，但未返回 pacman 测试记录。"
                            : "ArcadeDB 连接成功，已取得 pacman 测试记录。";
                    }
                    break;
                default:
                    throw new NotSupportedException($"{provider} 尚未接入可用的连接测试。");
            }

            MessageBox.Show(this, UiText.Display(message), provider + " " + UiText.Display("连接测试"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, UiText.Display(ex.Message), provider + " " + UiText.Display("连接测试失败"),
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
            var definition = SourceProviderCatalog.Find(provider);
            if (definition is null || !definition.IsAvailable)
            {
                _providerDescriptionLabel.Text = "";
                return;
            }

            _providerDescriptionLabel.Text = UiText.Display(definition.Description);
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
                "ScreenScraper" => new[] { "image", "screenshot", "titlescreen" },
                "TheGamesDB" or "ArcadeDB" or "IGDB" or "MobyGames" =>
                    new[] { "image", "screenshot" },
                "GitHub Raw" => new[] { "image", "screenshot", "titlescreen" },
                "GameTDB" => new[] { "image" },
                "LaunchBox" => new[] { "image", "screenshot", "titlescreen", "wheel", "fanart" },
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
