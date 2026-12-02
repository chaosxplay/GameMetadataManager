namespace GameMetadataManager;

public sealed class MainForm : Form
{
    private readonly ListView _gamesList = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        GridLines = true,
        MultiSelect = false
    };

    public MainForm()
    {
        Text = "游戏资料管理器 - Game Metadata Manager";
        MinimumSize = new Size(1000, 680);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 9F);
        BuildInterface();
    }

    private void BuildInterface()
    {
        var menu = new MenuStrip();
        var fileMenu = new ToolStripMenuItem("文件");
        fileMenu.DropDownItems.Add("退出", null, (_, _) => Close());
        var settingsMenu = new ToolStripMenuItem("设置");
        settingsMenu.DropDownItems.Add("资料来源设置");
        var helpMenu = new ToolStripMenuItem("帮助");
        helpMenu.DropDownItems.Add("关于", null, (_, _) =>
            MessageBox.Show(
                "游戏资料管理器 (Game Metadata Manager)\n独立的多来源游戏资料与媒体管理工具。",
                "关于",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information));
        menu.Items.AddRange([fileMenu, settingsMenu, helpMenu]);
        MainMenuStrip = menu;

        var toolbar = new ToolStrip
        {
            GripStyle = ToolStripGripStyle.Hidden,
            ImageScalingSize = new Size(20, 20),
            Padding = new Padding(6, 4, 6, 4)
        };
        toolbar.Items.Add(new ToolStripLabel("平台目录："));
        var pathLabel = new ToolStripLabel("尚未选择");
        toolbar.Items.Add(pathLabel);
        toolbar.Items.Add(new ToolStripSeparator());
        var scanButton = new ToolStripButton("扫描游戏")
        {
            ToolTipText = "扫描功能将在后续版本实现",
            Enabled = false
        };
        var fetchButton = new ToolStripButton("获取资料")
        {
            ToolTipText = "资料来源接入将在后续版本实现",
            Enabled = false
        };
        toolbar.Items.AddRange([scanButton, fetchButton]);

        var header = new Label
        {
            Text = "游戏资料",
            Dock = DockStyle.Top,
            Height = 38,
            Font = new Font(Font, FontStyle.Bold),
            Padding = new Padding(10, 8, 0, 0)
        };

        _gamesList.Columns.Add("游戏名称", 280);
        _gamesList.Columns.Add("平台", 100);
        _gamesList.Columns.Add("ROM 文件", 280);
        _gamesList.Columns.Add("资料来源", 140);
        _gamesList.Columns.Add("状态", 100);

        var detailsTabs = new TabControl { Dock = DockStyle.Fill };
        detailsTabs.TabPages.Add(CreateInfoTab("基本资料",
            "选择左侧游戏后，在此查看和编辑游戏资料。"));
        detailsTabs.TabPages.Add(CreateInfoTab("媒体",
            "管理封面、截图、标题画面、视频、说明书等媒体。"));
        detailsTabs.TabPages.Add(CreateInfoTab("来源",
            "查看 ScreenScraper、IGDB、MobyGames 等来源的资料。"));

        var rightPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        rightPanel.Controls.Add(detailsTabs);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Size = new Size(1200, 700),
            SplitterDistance = 430,
            FixedPanel = FixedPanel.Panel1,
            Panel1MinSize = 260,
            Panel2MinSize = 400
        };
        split.Panel1.Controls.Add(_gamesList);
        split.Panel2.Controls.Add(rightPanel);

        var status = new StatusStrip();
        status.Items.Add(new ToolStripStatusLabel("就绪"));
        status.Items.Add(new ToolStripStatusLabel("独立 API 架构 · 不依赖 Skyscraper")
        {
            Spring = true,
            TextAlign = ContentAlignment.MiddleRight
        });

        Controls.Add(split);
        Controls.Add(header);
        Controls.Add(toolbar);
        Controls.Add(menu);
        Controls.Add(status);
        MainMenuStrip = menu;
    }

    private static TabPage CreateInfoTab(string title, string description)
    {
        var page = new TabPage(title);
        page.Controls.Add(new Label
        {
            Text = description,
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = 54,
            Padding = new Padding(12),
            ForeColor = SystemColors.GrayText
        });
        return page;
    }
}
