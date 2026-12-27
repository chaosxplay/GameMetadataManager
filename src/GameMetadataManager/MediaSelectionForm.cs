using GameMetadataManager.Services;

namespace GameMetadataManager;

internal sealed class MediaSelectionForm : Form
{
    private readonly CheckedListBox _mediaList = new()
    {
        Dock = DockStyle.Fill,
        CheckOnClick = true,
        IntegralHeight = false,
        FormattingEnabled = true
    };
    private readonly CheckBox _overwriteExisting = new()
    {
        Text = UiText.Get("MediaSelection_OverwriteExisting"),
        AutoSize = true,
        Checked = false,
        Left = 10,
        Top = 8
    };

    public bool OverwriteExisting => _overwriteExisting.Checked;

    public IReadOnlyList<ScreenScraperMediaDefinition> SelectedMedia =>
        _mediaList.CheckedItems.Cast<ScreenScraperMediaDefinition>().ToArray();

    public MediaSelectionForm(IEnumerable<string>? selectedKeys = null)
    {
        Text = UiText.Get("MediaSelection_Title");
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(440, 420);
        Font = new Font("Microsoft YaHei UI", 9F);

        var labels = new Dictionary<string, string>
        {
            ["image"] = "MediaSelection_Category_Image",
            ["box3d"] = "SourceCategory_Box3D",
            ["physicalmedia"] = "SourceCategory_PhysicalMedia",
            ["screenshot"] = "MediaSelection_Category_Screenshot",
            ["titlescreen"] = "MediaSelection_Category_Titlescreen",
            ["wheel"] = "MediaSelection_Category_Wheel",
            ["wheel-carbon"] = "SourceCategory_WheelCarbon",
            ["wheel-steel"] = "SourceCategory_WheelSteel",
            ["steamgrid"] = "SourceCategory_SteamGrid",
            ["bezel-16-9"] = "SourceCategory_Bezel",
            ["support-texture"] = "SourceCategory_PhysicalMediaTexture",
            ["fanart"] = "MediaSelection_Category_Fanart",
            ["video"] = "MediaSelection_Category_Video",
            ["manual"] = "MediaSelection_Category_Manual"
        };
        var selected = selectedKeys?
            .Select(key => key.Equals("cover", StringComparison.OrdinalIgnoreCase) ? "image" : key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var media in ScreenScraperMediaDefinition.All)
            _mediaList.Items.Add(media, selected is null
                ? media.Key is "image" or "box3d" or "physicalmedia" or "screenshot" or "titlescreen"
                : selected.Contains(media.Key));

        _mediaList.Format += (_, e) =>
        {
            if (e.ListItem is ScreenScraperMediaDefinition media && labels.TryGetValue(media.Key, out var key))
                e.Value = UiText.Get(key);
        };

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(8),
            FlowDirection = FlowDirection.RightToLeft, WrapContents = false
        };
        var download = new Button { Text = UiText.Get("MediaSelection_Button_Download"), Width = 110, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = UiText.Get("MediaSelection_Button_Cancel"), Width = 90, DialogResult = DialogResult.Cancel };
        var all = new Button { Text = UiText.Get("MediaSelection_Button_SelectAll"), Width = 80 };
        all.Click += (_, _) =>
        {
            for (var i = 0; i < _mediaList.Items.Count; i++) _mediaList.SetItemChecked(i, true);
        };
        var none = new Button { Text = UiText.Get("MediaSelection_Button_Clear"), Width = 80 };
        none.Click += (_, _) =>
        {
            for (var i = 0; i < _mediaList.Items.Count; i++) _mediaList.SetItemChecked(i, false);
        };
        actions.Controls.Add(download);
        actions.Controls.Add(cancel);
        actions.Controls.Add(all);
        actions.Controls.Add(none);

        var options = new Panel { Dock = DockStyle.Top, Height = 34 };
        options.Controls.Add(_overwriteExisting);
        Controls.Add(_mediaList);
        Controls.Add(actions);
        Controls.Add(options);
        GmmTheme.Apply(this);
        AcceptButton = download;
        CancelButton = cancel;
        UiText.ApplyLanguage(this);
    }
}