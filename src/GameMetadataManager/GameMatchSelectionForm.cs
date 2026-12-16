using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed class GameMatchSelectionForm : Form
{
    private readonly ListView _results = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        GridLines = true,
        MultiSelect = false
    };
    private readonly Button _acceptButton = new()
    {
        Text = UiText.Get("Dialog_MatchSelection_Accept"),
        DialogResult = DialogResult.None,
        AutoSize = true,
        Enabled = false
    };

    public ScreenScraperGame? SelectedGame =>
        _results.SelectedItems.Count > 0
            ? _results.SelectedItems[0].Tag as ScreenScraperGame
            : null;

    public GameMatchSelectionForm(IReadOnlyList<ScreenScraperGame> games, string searchTerm, string provider = "ScreenScraper")
    {
        Text = UiText.Format("Dialog_MatchSelection_Title", provider);
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(820, 420);
        Size = new Size(1050, 560);
        Font = new Font("Microsoft YaHei UI", 9F);
        _results.Columns.Add(UiText.Get("Dialog_MatchSelection_Column_GameName"), 300);
        _results.Columns.Add(UiText.Get("Dialog_MatchSelection_Column_Country"), 150);
        _results.Columns.Add(UiText.Get("Dialog_MatchSelection_Column_Language"), 130);
        _results.Columns.Add(UiText.Get("Dialog_MatchSelection_Column_ReleaseDate"), 120);
        _results.Columns.Add(UiText.Get("Dialog_MatchSelection_Column_Players"), 90);
        foreach (var game in games)
        {
            var item = new ListViewItem(game.Name) { Tag = game };
            item.SubItems.Add(game.CountryVersion);
            item.SubItems.Add(game.LanguageVersion);
            item.SubItems.Add(game.ReleaseDate);
            item.SubItems.Add(game.Players);
            _results.Items.Add(item);
        }
        _results.SelectedIndexChanged += (_, _) => _acceptButton.Enabled = _results.SelectedItems.Count > 0;
        _results.DoubleClick += (_, _) => AcceptSelection();
        var heading = new Label
        {
            Dock = DockStyle.Top, Height = 42, Padding = new Padding(10, 12, 8, 4),
            Text = UiText.Format("Dialog_MatchSelection_Heading", searchTerm, games.Count), AutoEllipsis = true
        };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8), WrapContents = false
        };
        _acceptButton.Click += (_, _) => AcceptSelection();
        var cancelButton = new Button { Text = UiText.Get("Dialog_MatchSelection_Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        buttons.Controls.Add(cancelButton);
        buttons.Controls.Add(_acceptButton);
        Controls.Add(_results);
        Controls.Add(buttons);
        Controls.Add(heading);
        AcceptButton = _acceptButton;
        CancelButton = cancelButton;
    }

    private void AcceptSelection()
    {
        if (SelectedGame is null) return;
        DialogResult = DialogResult.OK;
        Close();
    }
}
