using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

internal sealed class ScreenScraperMappingForm : Form
{
    private readonly AppSettings _settings;
    private readonly string _proxyAddress;
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AutoGenerateColumns = false,
        RowHeadersVisible = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false
    };
    private readonly DataGridViewComboBoxColumn _systemColumn = new()
    {
        HeaderText = "ScreenScraper 系统",
        Width = 330,
        DisplayMember = nameof(ScreenScraperSystem.Name),
        ValueMember = nameof(ScreenScraperSystem.Id),
        FlatStyle = FlatStyle.Flat
    };
    private readonly Button _refreshButton = new() { Text = "从 ScreenScraper 获取系统列表", AutoSize = true };
    private readonly Label _status = new() { AutoSize = true, ForeColor = SystemColors.GrayText };
    private List<ScreenScraperSystem> _systems = [];

    public ScreenScraperMappingForm(AppSettings settings, string proxyAddress)
    {
        _settings = settings;
        _proxyAddress = proxyAddress;
        Text = "ScreenScraper 平台系统映射";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(760, 560);
        Size = new Size(900, 680);
        Font = new Font("Microsoft YaHei UI", 9F);

        _systems.Add(new ScreenScraperSystem("", "— 未选择 —", ""));
        foreach (var mapping in settings.ScreenScraperSystemIds)
            if (!_systems.Any(system => system.Id == mapping.Value))
                _systems.Add(new ScreenScraperSystem(mapping.Value, $"已保存映射（ID {mapping.Value}）", ""));
        _systemColumn.DataSource = _systems;

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "GMM 平台 ID", DataPropertyName = nameof(PlatformDefinition.Id),
            ReadOnly = true, Width = 145
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "平台名称", DataPropertyName = nameof(PlatformDefinition.DisplayName),
            ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        });
        _grid.Columns.Add(_systemColumn);

        foreach (var platform in PlatformDefinition.All)
        {
            var index = _grid.Rows.Add();
            _grid.Rows[index].Cells[0].Value = platform.Id;
            _grid.Rows[index].Cells[1].Value = platform.DisplayName;
            _grid.Rows[index].Cells[2].Value =
                settings.ScreenScraperSystemIds.TryGetValue(platform.Id, out var systemId) ? systemId : "";
        }

        var top = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, Height = 48, Padding = new Padding(8),
            WrapContents = false
        };
        _refreshButton.Click += async (_, _) => await RefreshSystemsAsync();
        top.Controls.Add(_refreshButton);
        top.Controls.Add(new Label
        {
            Text = "请按实际系统选择对应 ID；两套平台 ID 并不通用。",
            AutoSize = true, Margin = new Padding(12, 8, 0, 0),
            ForeColor = SystemColors.GrayText
        });

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(8),
            FlowDirection = FlowDirection.RightToLeft, WrapContents = false
        };
        var save = new Button { Text = "保存映射", Width = 110, DialogResult = DialogResult.OK };
        save.Click += (_, _) => SaveMappings();
        var cancel = new Button { Text = "取消", Width = 100, DialogResult = DialogResult.Cancel };
        bottom.Controls.Add(save);
        bottom.Controls.Add(cancel);
        bottom.Controls.Add(_status);

        Controls.Add(_grid);
        Controls.Add(top);
        Controls.Add(bottom);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private async Task RefreshSystemsAsync()
    {
        _refreshButton.Enabled = false;
        _status.Text = "正在获取 ScreenScraper 系统列表…";
        try
        {
            using var client = new ScreenScraperClient(_proxyAddress);
            var fetched = await client.GetSystemsAsync(_settings.ApiCredentials);
            var selected = _grid.Rows.Cast<DataGridViewRow>()
                .ToDictionary(row => row.Cells[0].Value?.ToString() ?? "",
                    row => row.Cells[2].Value?.ToString() ?? "", StringComparer.OrdinalIgnoreCase);

            _systems = [new ScreenScraperSystem("", "— 未选择 —", "")];
            _systems.AddRange(fetched);
            foreach (var oldId in selected.Values.Where(value => !string.IsNullOrWhiteSpace(value)))
                if (!_systems.Any(system => system.Id == oldId))
                    _systems.Add(new ScreenScraperSystem(oldId, $"已保存映射（ID {oldId}）", ""));

            _systemColumn.DataSource = null;
            _systemColumn.DataSource = _systems;
            foreach (DataGridViewRow row in _grid.Rows)
            {
                var platformId = row.Cells[0].Value?.ToString() ?? "";
                row.Cells[2].Value = selected.TryGetValue(platformId, out var id) ? id : "";
            }
            _status.Text = $"已载入 {fetched.Count} 个 ScreenScraper 系统";
        }
        catch (Exception ex)
        {
            _status.Text = "获取失败";
            MessageBox.Show(this, ex.Message, "获取 ScreenScraper 系统列表失败",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { _refreshButton.Enabled = true; }
    }

    private void SaveMappings()
    {
        _settings.ScreenScraperSystemIds.Clear();
        foreach (DataGridViewRow row in _grid.Rows)
        {
            var platformId = row.Cells[0].Value?.ToString();
            var systemId = row.Cells[2].Value?.ToString();
            if (!string.IsNullOrWhiteSpace(platformId) && !string.IsNullOrWhiteSpace(systemId))
                _settings.ScreenScraperSystemIds[platformId] = systemId;
        }
    }
}
