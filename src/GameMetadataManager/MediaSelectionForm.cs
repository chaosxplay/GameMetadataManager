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
        Text = "覆盖已存在的本地媒体文件",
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
        Text = "选择要下载的游戏媒体";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(440, 420);
        Font = new Font("Microsoft YaHei UI", 9F);

        var labels = new Dictionary<string, string>
        {
            ["image"] = "游戏封面（正面盒图）",
            ["screenshot"] = "游戏截图",
            ["titlescreen"] = "标题画面",
            ["wheel"] = "Wheel 标志",
            ["marquee"] = "Marquee 标志",
            ["fanart"] = "Fan Art 背景图",
            ["video"] = "游戏预览视频（MP4）",
            ["manual"] = "游戏说明书（PDF）"
        };
        var selected = selectedKeys?
            .Select(key => key.Equals("cover", StringComparison.OrdinalIgnoreCase) ? "image" : key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var media in ScreenScraperMediaDefinition.All)
            _mediaList.Items.Add(media, selected is null
                ? media.Key is "image" or "screenshot" or "titlescreen"
                : selected.Contains(media.Key));

        _mediaList.Format += (_, e) =>
        {
            if (e.ListItem is ScreenScraperMediaDefinition media && labels.TryGetValue(media.Key, out var label))
                e.Value = UiText.Display(label);
        };

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(8),
            FlowDirection = FlowDirection.RightToLeft, WrapContents = false
        };
        var download = new Button { Text = "开始下载", Width = 110, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "取消", Width = 90, DialogResult = DialogResult.Cancel };
        var all = new Button { Text = "全选", Width = 80 };
        all.Click += (_, _) =>
        {
            for (var i = 0; i < _mediaList.Items.Count; i++) _mediaList.SetItemChecked(i, true);
        };
        var none = new Button { Text = "清空", Width = 80 };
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
