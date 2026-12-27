using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed class ManualGameSearchForm : Form
{
    private readonly TextBox _searchTextBox = new()
    {
        Dock = DockStyle.Fill,
        Font = new Font("Microsoft YaHei UI", 10F)
    };
    private readonly ComboBox _providerBox = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Dock = DockStyle.Fill
    };
    private readonly ComboBox _platformBox = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Dock = DockStyle.Fill
    };
    private readonly Label _heading;
    private readonly Label _validationHint;
    private readonly Button _searchButton;
    private int _lastPlatformSelectionIndex = -1;

    public bool BatchCancellationRequested { get; private set; }

    public string SearchTerm => _searchTextBox.Text.Trim();
    public string SelectedProvider => _providerBox.SelectedItem?.ToString() ?? "";
    public string SelectedPlatformId =>
        (_platformBox.SelectedItem as PlatformListItem)?.Id ?? "";

    public ManualGameSearchForm(
        IReadOnlyList<string> providers,
        string initialProvider,
        string initialSearchTerm,
        string? initialPlatformId = null,
        bool allowBatchCancellation = false)
    {
        ArgumentNullException.ThrowIfNull(providers);
        if (providers.Count == 0)
            throw new ArgumentException("At least one enabled provider is required.", nameof(providers));

        Text = UiText.Format("PendingReview_Search_Title", initialProvider);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(660, 300);
        MinimumSize = new Size(660, 300);
        Font = new Font("Microsoft YaHei UI", 9F);

        _heading = new Label
        {
            Dock = DockStyle.Top,
            Height = 48,
            Padding = new Padding(12, 10, 8, 4),
            Text = UiText.Format("PendingReview_Search_Heading", initialProvider),
            AutoEllipsis = true
        };

        foreach (var provider in providers.Distinct(StringComparer.OrdinalIgnoreCase))
            _providerBox.Items.Add(provider);
        var providerIndex = Enumerable.Range(0, _providerBox.Items.Count)
            .FirstOrDefault(index => string.Equals(
                _providerBox.Items[index]?.ToString(), initialProvider, StringComparison.OrdinalIgnoreCase), -1);
        _providerBox.SelectedIndex = providerIndex >= 0 ? providerIndex : 0;

        _platformBox.Items.AddRange(
            PlatformListCatalog.CreatePlatformChoices(UiText.Get).Cast<object>().ToArray());
        MainForm.ConfigurePlatformListItemRendering(_platformBox);
        var platformIndex = Enumerable.Range(0, _platformBox.Items.Count)
            .FirstOrDefault(index => _platformBox.Items[index] is PlatformListItem choice &&
                !choice.IsHeader && choice.Id.Equals(
                    initialPlatformId ?? "", StringComparison.OrdinalIgnoreCase), -1);
        _platformBox.SelectedIndex = platformIndex;
        _lastPlatformSelectionIndex = platformIndex;

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 104,
            Padding = new Padding(12, 2, 12, 4),
            ColumnCount = 2,
            RowCount = 2
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fields.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        fields.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        fields.Controls.Add(new Label
        {
            Text = UiText.Get("PendingReview_Search_Provider"),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        fields.Controls.Add(_providerBox, 1, 0);
        fields.Controls.Add(new Label
        {
            Text = UiText.Get("PendingReview_Search_Platform"),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);
        fields.Controls.Add(_platformBox, 1, 1);

        var searchLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            Padding = new Padding(12, 2, 8, 0),
            Text = UiText.Get("PendingReview_Search_Label")
        };
        var inputPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12, 4, 12, 8)
        };
        _searchTextBox.Text = initialSearchTerm;
        _searchTextBox.SelectAll();
        inputPanel.Controls.Add(_searchTextBox);

        _validationHint = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 24,
            Padding = new Padding(12, 2, 8, 0),
            ForeColor = Color.Firebrick
        };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8),
            WrapContents = false
        };
        var cancelButton = new Button
        {
            Text = UiText.Get("Dialog_MatchSelection_Cancel"),
            DialogResult = DialogResult.Cancel,
            AutoSize = true
        };
        var stopBatchButton = new Button
        {
            Text = UiText.Get("PendingReview_Search_StopBatch"),
            AutoSize = true,
            Visible = allowBatchCancellation
        };
        stopBatchButton.Click += (_, _) =>
        {
            BatchCancellationRequested = true;
            DialogResult = DialogResult.Abort;
            Close();
        };
        _searchButton = new Button
        {
            Text = UiText.Get("PendingReview_Search_Button"),
            AutoSize = true
        };
        _searchButton.Click += (_, _) => AcceptSearch();
        buttons.Controls.Add(cancelButton);
        if (allowBatchCancellation) buttons.Controls.Add(stopBatchButton);
        buttons.Controls.Add(_searchButton);

        _providerBox.SelectedIndexChanged += (_, _) =>
        {
            // Provider identifiers are never carried across provider changes.
            _platformBox.SelectedIndex = -1;
            _lastPlatformSelectionIndex = -1;
            UpdateProviderPresentation();
        };
        _platformBox.SelectedIndexChanged += (_, _) =>
        {
            if (_platformBox.SelectedItem is PlatformListItem { IsHeader: true })
            {
                _platformBox.SelectedIndex = _lastPlatformSelectionIndex;
                return;
            }
            _lastPlatformSelectionIndex = _platformBox.SelectedIndex;
            UpdateSearchAvailability();
        };

        Controls.Add(inputPanel);
        Controls.Add(_validationHint);
        Controls.Add(searchLabel);
        Controls.Add(fields);
        Controls.Add(_heading);
        Controls.Add(buttons);
        AcceptButton = _searchButton;
        CancelButton = cancelButton;
        UpdateProviderPresentation();
    }

    private void UpdateProviderPresentation()
    {
        var provider = SelectedProvider;
        Text = UiText.Format("PendingReview_Search_Title", provider);
        _heading.Text = UiText.Format("PendingReview_Search_Heading", provider);
        UpdateSearchAvailability();
    }

    private void UpdateSearchAvailability()
    {
        var provider = SelectedProvider;
        var platformId = SelectedPlatformId;
        var requiresPlatform = SupplementalSearchPlatformPolicy.RequiresPlatform(provider);
        var supported = SupplementalSearchPlatformPolicy.AllowsPlatformSelection(provider, platformId);
        _searchButton.Enabled = !string.IsNullOrWhiteSpace(provider) &&
            (!requiresPlatform || !string.IsNullOrWhiteSpace(platformId)) && supported;
        _validationHint.Text = !supported
            ? UiText.Get("PendingReview_Search_PlatformUnsupported")
            : requiresPlatform && string.IsNullOrWhiteSpace(platformId)
                ? UiText.Get("PendingReview_Search_PlatformRequired")
                : !string.IsNullOrWhiteSpace(platformId) &&
                  !SupplementalSearchPlatformPolicy.SupportsPlatformFilter(provider)
                    ? UiText.Get("PendingReview_Search_PlatformClassificationOnly")
                    : "";
    }

    private void AcceptSearch()
    {
        if (string.IsNullOrWhiteSpace(SearchTerm))
        {
            MessageBox.Show(this, UiText.Get("PendingReview_Search_Empty"),
                UiText.Get("Legacy_0422"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            _searchTextBox.Focus();
            return;
        }

        UpdateSearchAvailability();
        if (!_searchButton.Enabled) return;
        DialogResult = DialogResult.OK;
        Close();
    }
}
