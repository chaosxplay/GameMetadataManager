using GameMetadataManager.Services;

namespace GameMetadataManager;

internal sealed class SourceSettingsForm : Form
{
    private readonly AppSettings _settings;
    private readonly TextBox _outputFolder = new() { Dock = DockStyle.Fill };
    private readonly ComboBox _provider = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly TextBox _credentialName = new() { Width = 145, PlaceholderText = "字段名称，如 UserName" };
    private readonly TextBox _credential = new() { Width = 245, UseSystemPasswordChar = true, PlaceholderText = "密钥 / 密码" };
    private readonly ListView _credentialList = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
        GridLines = true, MultiSelect = false
    };
    private readonly CheckedListBox _categoryList = new()
    {
        Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false,
        BorderStyle = BorderStyle.FixedSingle
    };
    private bool _loadingCategories;
    private string? _activeProvider;

    private sealed record SourceCategory(string Key, string Label)
    {
        public override string ToString() => Label;
    }

    public SourceSettingsForm(AppSettings settings)
    {
        _settings = settings;
        Text = "资料来源设置";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(760, 660);
        Font = new Font("Microsoft YaHei UI", 9F);

        _outputFolder.Text = string.IsNullOrWhiteSpace(settings.OutputFolder)
            ? AppPaths.GameDataDirectory : settings.OutputFolder;
        foreach (var name in new[] { "ScreenScraper", "IGDB", "MobyGames", "TheGamesDB", "ArcadeDB", "HFSDB" })
            _provider.Items.Add(name);
        _provider.SelectedIndex = 0;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var output = new GroupBox { Text = "媒体管理", Dock = DockStyle.Fill, Padding = new Padding(10) };
        var outputLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        outputLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        outputLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        outputLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        outputLayout.Controls.Add(new Label { Text = "媒体输出目录：", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        outputLayout.Controls.Add(_outputFolder, 1, 0);
        var browse = new Button { Text = "浏览…", Dock = DockStyle.Fill };
        browse.Click += (_, _) =>
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "选择 GameData 媒体输出根目录",
                UseDescriptionForTitle = true,
                SelectedPath = Directory.Exists(_outputFolder.Text) ? _outputFolder.Text : AppPaths.GameDataDirectory
            };
            if (dialog.ShowDialog(this) == DialogResult.OK) _outputFolder.Text = dialog.SelectedPath;
        };
        outputLayout.Controls.Add(browse, 2, 0);
        output.Controls.Add(outputLayout);

        var credentials = new GroupBox { Text = "API 凭据（个人凭据仅保存在本机并加密）", Dock = DockStyle.Fill, Padding = new Padding(10) };
        var credentialLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        credentialLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        credentialLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
        credentialLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
        var credentialBar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
        credentialBar.Controls.Add(_provider);
        credentialBar.Controls.Add(_credentialName);
        credentialBar.Controls.Add(_credential);
        var add = new Button { Text = "添加 / 更新", Width = 100, Height = 28 };
        add.Click += (_, _) => AddOrUpdateCredential();
        credentialBar.Controls.Add(add);
        var remove = new Button { Text = "删除所选", Width = 90, Height = 28 };
        remove.Click += (_, _) => RemoveCredential();
        credentialBar.Controls.Add(remove);
        var test = new Button { Text = "测试 ScreenScraper", Width = 135, Height = 28 };
        test.Click += async (_, _) => await TestScreenScraperAsync();
        credentialBar.Controls.Add(test);
        _credentialList.Columns.Add("资料来源", 155);
        _credentialList.Columns.Add("凭据字段", 180);
        _credentialList.Columns.Add("凭据状态", 150);
        credentialLayout.Controls.Add(credentialBar, 0, 0);
        credentialLayout.Controls.Add(_credentialList, 0, 1);

        var categoryGroup = new GroupBox
        {
            Text = "当前资料来源的获取内容（分别保存）",
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold)
        };
        var categoryLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        categoryLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        categoryLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        foreach (var category in new[]
        {
            new SourceCategory("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型、评分等）"),
            new SourceCategory("image", "游戏封面"),
            new SourceCategory("screenshot", "游戏截图"),
            new SourceCategory("titlescreen", "标题画面"),
            new SourceCategory("wheel", "Wheel 标志"),
            new SourceCategory("marquee", "Marquee 标志"),
            new SourceCategory("fanart", "Fan Art 背景图"),
            new SourceCategory("video", "游戏预览视频"),
            new SourceCategory("manual", "游戏说明书")
        }) _categoryList.Items.Add(category);
        categoryLayout.Controls.Add(_categoryList, 0, 0);
        categoryLayout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft YaHei UI", 8F),
            Text = "各资料来源独立记忆选择；实际可获取类别以该来源 API 支持情况为准。尚未接入 API 的来源暂只保存偏好。",
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);
        categoryGroup.Controls.Add(categoryLayout);
        credentialLayout.Controls.Add(categoryGroup, 0, 2);
        credentials.Controls.Add(credentialLayout);
        _provider.SelectedIndexChanged += (_, _) => ChangeProviderCategories();
        RefreshCredentialRows();
        LoadProviderCategories();

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 8, 0, 0) };
        var save = new Button { Text = "保存", Width = 100, DialogResult = DialogResult.OK };
        save.Click += (_, _) =>
        {
            _settings.OutputFolder = _outputFolder.Text.Trim();
            SaveProviderCategories();
        };
        var cancel = new Button { Text = "取消", Width = 100, DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);

        root.Controls.Add(output, 0, 0);
        root.Controls.Add(credentials, 0, 1);
        root.Controls.Add(buttons, 0, 2);
        Controls.Add(root);
        GmmTheme.Apply(this);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void ChangeProviderCategories()
    {
        if (_loadingCategories) return;
        SaveProviderCategories();
        LoadProviderCategories();
    }

    private void LoadProviderCategories()
    {
        var provider = _provider.SelectedItem?.ToString();
        if (string.IsNullOrWhiteSpace(provider)) return;
        _loadingCategories = true;
        try
        {
            _activeProvider = provider;
            var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_settings.SourceDataCategories.TryGetValue(provider, out var dataCategories))
                selected.UnionWith(dataCategories);
            else
                selected.Add("metadata");

            if (_settings.SourceMediaCategories.TryGetValue(provider, out var mediaCategories))
                selected.UnionWith(mediaCategories.Select(key =>
                    key.Equals("cover", StringComparison.OrdinalIgnoreCase) ? "image" : key));
            else
                selected.UnionWith(provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase)
                    ? new[] { "image", "screenshot", "titlescreen" }
                    : new[] { "image", "screenshot" });
            for (var i = 0; i < _categoryList.Items.Count; i++)
            {
                if (_categoryList.Items[i] is SourceCategory category)
                    _categoryList.SetItemChecked(i, selected.Contains(category.Key));
            }
        }
        finally { _loadingCategories = false; }
    }

    private void SaveProviderCategories()
    {
        if (_loadingCategories || string.IsNullOrWhiteSpace(_activeProvider)) return;
        var selected = _categoryList.CheckedItems
            .Cast<SourceCategory>()
            .Select(category => category.Key)
            .ToArray();
        _settings.SourceDataCategories[_activeProvider] = selected
            .Where(key => key == "metadata").ToList();
        _settings.SourceMediaCategories[_activeProvider] = selected
            .Where(key => key != "metadata").ToList();
    }

    private async Task TestScreenScraperAsync()
    {
        try
        {
            using var client = new ScreenScraperClient(_settings);
            var message = await client.TestAccountAsync(_settings.ApiCredentials);
            MessageBox.Show(this, message, "ScreenScraper 测试", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "ScreenScraper 连接失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void AddOrUpdateCredential()
    {
        var provider = _provider.SelectedItem?.ToString();
        var secret = _credential.Text.Trim();
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(secret))
        {
            MessageBox.Show(this, "请选择资料来源并输入 API 凭据。", "信息不完整", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var keyName = _credentialName.Text.Trim();
        if (string.IsNullOrWhiteSpace(keyName))
        {
            MessageBox.Show(this, "请填写凭据字段名称，例如 UserName 或 UserPassword。",
                "缺少字段名称", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (provider == "ScreenScraper" &&
            (keyName.Equals("DeveloperId", StringComparison.OrdinalIgnoreCase) ||
             keyName.Equals("DeveloperPassword", StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this,
                "ScreenScraper 开发者凭据由 GMM 发布版本统一提供，无需个人申请或填写。这里仅配置个人账号的 UserName / UserPassword。",
                "无需填写开发者凭据", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        _settings.ApiCredentials[provider + "." + keyName] = secret;
        _credential.Clear();
        RefreshCredentialRows();
    }

    private void RemoveCredential()
    {
        if (_credentialList.SelectedItems.Count == 0) return;
        var credentialKey = _credentialList.SelectedItems[0].Tag?.ToString();
        if (credentialKey is null) return;
        _settings.ApiCredentials.Remove(credentialKey);
        RefreshCredentialRows();
    }

    private void RefreshCredentialRows()
    {
        _credentialList.BeginUpdate();
        try
        {
            _credentialList.Items.Clear();
            foreach (var credentialKey in _settings.ApiCredentials.Keys
                .Where(key => !key.Equals("ScreenScraper.DeveloperId", StringComparison.OrdinalIgnoreCase) &&
                              !key.Equals("ScreenScraper.DeveloperPassword", StringComparison.OrdinalIgnoreCase))
                .OrderBy(key => key))
            {
                var separator = credentialKey.IndexOf('.');
                var provider = separator > 0 ? credentialKey[..separator] : credentialKey;
                var field = separator > 0 ? credentialKey[(separator + 1)..] : "默认凭据";
                var item = new ListViewItem(provider) { Tag = credentialKey };
                item.SubItems.Add(field);
                item.SubItems.Add("已保存（加密）");
                _credentialList.Items.Add(item);
            }
        }
        finally { _credentialList.EndUpdate(); }
    }
}
