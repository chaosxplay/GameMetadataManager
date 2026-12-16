using GameMetadataManager.Services;

namespace GameMetadataManager;

internal sealed class NetworkSettingsForm : Form
{
    private readonly AppSettings _settings;
    private readonly ComboBox _proxyType = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, FormattingEnabled = true };
    private readonly TextBox _proxyAddress = new() { Dock = DockStyle.Fill, PlaceholderText = UiText.Get("Network_Placeholder_Address") };
    private readonly TextBox _proxyPort = new() { Dock = DockStyle.Fill, PlaceholderText = UiText.Get("Network_Placeholder_Port") };
    private readonly TextBox _proxyUsername = new() { Dock = DockStyle.Fill, PlaceholderText = UiText.Get("Network_Placeholder_Optional") };
    private readonly TextBox _proxyPassword = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true, PlaceholderText = UiText.Get("Network_Placeholder_OptionalEncrypted") };

    public NetworkSettingsForm(AppSettings settings)
    {
        _settings = settings;
        Text = UiText.Get("Network_Title");
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(600, 340);
        Font = new Font("Microsoft YaHei UI", 9F);

        _proxyType.Items.AddRange(new object[] { "NONE", "HTTP", "HTTPS", "SOCKS5" });
        _proxyType.SelectedItem = settings.ProxyType.ToUpperInvariant() switch
        {
            "NONE" or "DIRECT" => "NONE",
            "HTTPS" => "HTTPS",
            "SOCKS5" => "SOCKS5",
            _ => "HTTP"
        };
        _proxyType.Format += (_, e) =>
        {
            if (e.ListItem is string key)
                e.Value = UiText.Get(key switch
                {
                    "NONE" => "Proxy_None",
                    "HTTP" => "Proxy_HTTP",
                    "HTTPS" => "Proxy_HTTPS",
                    "SOCKS5" => "Proxy_SOCKS5",
                    _ => key
                });
        };
        _proxyAddress.Text = settings.ProxyAddress;
        _proxyPort.Text = settings.ProxyPort > 0 ? settings.ProxyPort.ToString() : "";
        _proxyUsername.Text = settings.ProxyUsername;
        _proxyPassword.Text = settings.ProxyPassword;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 1, RowCount = 2 };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        var group = new GroupBox { Text = UiText.Get("Network_Group_ProxyServer"), Dock = DockStyle.Fill, Padding = new Padding(12) };
        var fields = new TableLayoutPanel { Dock = DockStyle.Top, Height = 230, ColumnCount = 3, RowCount = 5 };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 135));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        for (var i = 0; i < 5; i++) fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        fields.Controls.Add(new Label { Text = UiText.Get("Label_ProxyType"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        fields.Controls.Add(_proxyType, 1, 0);
        fields.Controls.Add(new Label { Text = UiText.Get("Network_Hint_Protocols"), AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left }, 2, 0);
        fields.Controls.Add(new Label { Text = UiText.Get("Label_ProxyAddress"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        fields.Controls.Add(_proxyAddress, 1, 1);
        fields.Controls.Add(new Label { Text = UiText.Get("Network_Hint_Host"), AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left }, 2, 1);
        fields.Controls.Add(new Label { Text = UiText.Get("Label_ProxyPort"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        fields.Controls.Add(_proxyPort, 1, 2);
        fields.Controls.Add(new Label { Text = UiText.Get("Network_Hint_PortRange"), AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left }, 2, 2);
        fields.Controls.Add(new Label { Text = UiText.Get("Label_ProxyUsername"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 3);
        fields.Controls.Add(_proxyUsername, 1, 3);
        fields.Controls.Add(new Label { Text = UiText.Get("Label_ProxyPassword"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 4);
        fields.Controls.Add(_proxyPassword, 1, 4);
        group.Controls.Add(fields);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 8, 0, 0) };
        var save = new Button { Text = UiText.Get("Network_Button_Save"), Width = 100, DialogResult = DialogResult.OK };
        save.Click += (_, _) => ApplySettings();
        var cancel = new Button { Text = UiText.Get("Network_Button_Cancel"), Width = 100, DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        root.Controls.Add(group, 0, 0);
        root.Controls.Add(buttons, 0, 1);
        Controls.Add(root);
        GmmTheme.Apply(this);
        UiText.ApplyLanguage(this);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void ApplySettings()
    {
        _settings.ProxyType = _proxyType.SelectedItem?.ToString() switch
        {
            "NONE" => "NONE",
            "HTTPS" => "HTTPS",
            "SOCKS5" => "SOCKS5",
            _ => "HTTP"
        };
        _settings.ProxyAddress = _proxyAddress.Text.Trim();
        _settings.ProxyPort = int.TryParse(_proxyPort.Text.Trim(), out var port) ? port : 0;
        _settings.ProxyUsername = _proxyUsername.Text.Trim();
        _settings.ProxyPassword = _proxyPassword.Text;
    }
}