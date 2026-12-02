using GameMetadataManager.Services;

namespace GameMetadataManager;

internal sealed class SourceSettingsForm : Form
{
    private readonly AppSettings _settings;
    private readonly TextBox _outputFolder = new() { Dock = DockStyle.Fill };
    private readonly ComboBox _proxyType = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly TextBox _proxyAddress = new() { Dock = DockStyle.Fill, PlaceholderText = "例如：127.0.0.1 或 proxy.example.com" };
    private readonly TextBox _proxyPort = new() { Dock = DockStyle.Fill, PlaceholderText = "例如：7890" };
    private readonly TextBox _proxyUsername = new() { Dock = DockStyle.Fill, PlaceholderText = "可选" };
    private readonly TextBox _proxyPassword = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true, PlaceholderText = "可选，保存时加密" };
    private readonly ComboBox _provider = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly TextBox _credentialName = new() { Width = 145, PlaceholderText = "字段名称，如 UserName" };
    private readonly TextBox _credential = new() { Width = 245, UseSystemPasswordChar = true, PlaceholderText = "密钥 / 密码" };
    private readonly ListView _credentialList = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
        GridLines = true, MultiSelect = false
    };

    public SourceSettingsForm(AppSettings settings)
    {
        _settings = settings;
        Text = "资料来源与网络设置";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(760, 690);
        Font = new Font("Microsoft YaHei UI", 9F);

        _outputFolder.Text = string.IsNullOrWhiteSpace(settings.OutputFolder)
            ? AppPaths.GameDataDirectory
            : settings.OutputFolder;
        _proxyType.Items.AddRange(new object[] { "不使用代理", "HTTP", "HTTPS", "SOCKS5" });
        _proxyType.SelectedItem = settings.ProxyType.ToUpperInvariant() switch
        {
            "NONE" or "DIRECT" => "不使用代理",
            "HTTPS" => "HTTPS",
            "SOCKS5" => "SOCKS5",
            _ => "HTTP"
        };
        _proxyAddress.Text = settings.ProxyAddress;
        _proxyPort.Text = settings.ProxyPort > 0 ? settings.ProxyPort.ToString() : "";
        _proxyUsername.Text = settings.ProxyUsername;
        _proxyPassword.Text = settings.ProxyPassword;
        foreach (var name in new[] { "ScreenScraper", "IGDB", "MobyGames", "TheGamesDB", "ArcadeDB", "HFSDB" })
            _provider.Items.Add(name);
        _provider.SelectedIndex = 0;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1,
            RowCount = 3
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 330));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var general = new GroupBox { Text = "常规与网络", Dock = DockStyle.Fill, Padding = new Padding(10) };
        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 6 };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        fields.Controls.Add(new Label { Text = "媒体输出目录：", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        fields.Controls.Add(_outputFolder, 1, 0);
        var browse = new Button { Text = "浏览…", Dock = DockStyle.Fill };
        browse.Click += (_, _) =>
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "选择 GameData 媒体输出根目录",
                UseDescriptionForTitle = true,
                SelectedPath = Directory.Exists(_outputFolder.Text) ? _outputFolder.Text : AppPaths.GameDataDirectory
            };
            if (Directory.Exists(_outputFolder.Text)) dialog.SelectedPath = _outputFolder.Text;
            if (dialog.ShowDialog(this) == DialogResult.OK) _outputFolder.Text = dialog.SelectedPath;
        };
        fields.Controls.Add(browse, 2, 0);
        fields.Controls.Add(new Label { Text = "代理类型：", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        fields.Controls.Add(_proxyType, 1, 1);
        fields.Controls.Add(new Label { Text = "支持 HTTP / HTTPS / SOCKS5", AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left }, 2, 1);
        fields.Controls.Add(new Label { Text = "代理服务器 IP / URL：", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        fields.Controls.Add(_proxyAddress, 1, 2);
        fields.Controls.Add(new Label { Text = "IP、域名或 URL", AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left }, 2, 2);
        fields.Controls.Add(new Label { Text = "端口：", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 3);
        fields.Controls.Add(_proxyPort, 1, 3);
        fields.Controls.Add(new Label { Text = "1–65535", AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left }, 2, 3);
        fields.Controls.Add(new Label { Text = "代理用户名：", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 4);
        fields.Controls.Add(_proxyUsername, 1, 4);
        fields.Controls.Add(new Label { Text = "代理密码：", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 5);
        fields.Controls.Add(_proxyPassword, 1, 5);
        general.Controls.Add(fields);

        var credentials = new GroupBox { Text = "API 凭据（仅保存在本机）", Dock = DockStyle.Fill, Padding = new Padding(10) };
        var credentialLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        credentialLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        credentialLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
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
        var mapping = new Button { Text = "平台系统映射…", Width = 120, Height = 28 };
        mapping.Click += (_, _) =>
        {
            ApplyProxySettings();
            using var dialog = new ScreenScraperMappingForm(_settings);
            dialog.ShowDialog(this);
        };
        credentialBar.Controls.Add(mapping);
        _credentialList.Columns.Add("资料来源", 155);
        _credentialList.Columns.Add("凭据字段", 180);
        _credentialList.Columns.Add("凭据状态", 150);
        credentialLayout.Controls.Add(credentialBar, 0, 0);
        credentialLayout.Controls.Add(_credentialList, 0, 1);
        credentials.Controls.Add(credentialLayout);
        RefreshCredentialRows();

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false, Padding = new Padding(0, 8, 0, 0)
        };
        var save = new Button { Text = "保存", Width = 100, DialogResult = DialogResult.OK };
        save.Click += (_, _) =>
        {
            _settings.OutputFolder = _outputFolder.Text.Trim();
            ApplyProxySettings();
        };
        var cancel = new Button { Text = "取消", Width = 100, DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);

        root.Controls.Add(general, 0, 0);
        root.Controls.Add(credentials, 0, 1);
        root.Controls.Add(buttons, 0, 2);
        Controls.Add(root);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void ApplyProxySettings()
    {
        _settings.ProxyType = _proxyType.SelectedItem?.ToString() switch
        {
            "不使用代理" => "NONE",
            "HTTPS" => "HTTPS",
            "SOCKS5" => "SOCKS5",
            _ => "HTTP"
        };
        _settings.ProxyAddress = _proxyAddress.Text.Trim();
        _settings.ProxyPort = int.TryParse(_proxyPort.Text.Trim(), out var port) ? port : 0;
        _settings.ProxyUsername = _proxyUsername.Text.Trim();
        _settings.ProxyPassword = _proxyPassword.Text;
    }

    private async Task TestScreenScraperAsync()
    {
        try
        {
            ApplyProxySettings();
            using var client = new ScreenScraperClient(_settings);
            var message = await client.TestAccountAsync(_settings.ApiCredentials);
            MessageBox.Show(this, message, "ScreenScraper 测试", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "ScreenScraper 连接失败",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void AddOrUpdateCredential()
    {
        var provider = _provider.SelectedItem?.ToString();
        var secret = _credential.Text.Trim();
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(secret))
        {
            MessageBox.Show(this, "请选择资料来源并输入 API 凭据。", "信息不完整",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var keyName = _credentialName.Text.Trim();
        if (string.IsNullOrWhiteSpace(keyName))
        {
            MessageBox.Show(this, "请填写凭据字段名称，例如 UserName、UserPassword、DeveloperId 或 DeveloperPassword。",
                "缺少字段名称", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
            foreach (var credentialKey in _settings.ApiCredentials.Keys.OrderBy(key => key))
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
