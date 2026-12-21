namespace GameMetadataManager;

public sealed class ManualGameSearchForm : Form
{
    private readonly TextBox _searchTextBox = new()
    {
        Dock = DockStyle.Fill,
        Font = new Font("Microsoft YaHei UI", 10F)
    };

    public string SearchTerm => _searchTextBox.Text.Trim();

    public ManualGameSearchForm(string provider, string initialSearchTerm)
    {
        Text = UiText.Format("PendingReview_Search_Title", provider);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(620, 190);
        Font = new Font("Microsoft YaHei UI", 9F);

        var heading = new Label
        {
            Dock = DockStyle.Top,
            Height = 54,
            Padding = new Padding(12, 12, 12, 4),
            Text = UiText.Format("PendingReview_Search_Heading", provider),
            AutoEllipsis = true
        };
        var searchLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            Padding = new Padding(12, 2, 8, 0),
            Text = UiText.Get("PendingReview_Search_Label")
        };
        _searchTextBox.Text = initialSearchTerm;
        _searchTextBox.SelectAll();

        var inputPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12, 4, 12, 8)
        };
        inputPanel.Controls.Add(_searchTextBox);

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
        var skipButton = new Button
        {
            Text = UiText.Get("PendingReview_Search_Skip"),
            DialogResult = DialogResult.Retry,
            AutoSize = true
        };
        var searchButton = new Button
        {
            Text = UiText.Get("PendingReview_Search_Button"),
            AutoSize = true
        };
        searchButton.Click += (_, _) => AcceptSearch();
        buttons.Controls.Add(cancelButton);
        buttons.Controls.Add(skipButton);
        buttons.Controls.Add(searchButton);

        Controls.Add(inputPanel);
        Controls.Add(searchLabel);
        Controls.Add(heading);
        Controls.Add(buttons);
        AcceptButton = searchButton;
        CancelButton = cancelButton;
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

        DialogResult = DialogResult.OK;
        Close();
    }
}
