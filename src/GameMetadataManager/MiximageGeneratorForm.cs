using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed class MiximageGeneratorForm : Form
{
    private readonly ComboBox _resolution = CreateCombo("640×480", "1280×960", "1920×1440");
    private readonly ComboBox _horizontalFit = CreateCombo();
    private readonly ComboBox _verticalFit = CreateCombo();
    private readonly ComboBox _aspectThreshold = CreateCombo();
    private readonly ComboBox _blankAreaFill = CreateCombo();
    private readonly ComboBox _scaling = CreateCombo();
    private readonly ComboBox _boxSize = CreateCombo();
    private readonly ComboBox _physicalMediaSize = CreateCombo();

    private readonly CheckBox _includeMarquee = CreateCheckBox("Miximage_IncludeMarquee");
    private readonly CheckBox _includeBox = CreateCheckBox("Miximage_IncludeBox");
    private readonly CheckBox _coverFallback = CreateCheckBox("Miximage_CoverFallback");
    private readonly CheckBox _includePhysicalMedia = CreateCheckBox("Miximage_IncludePhysical");
    private readonly CheckBox _removeLetterboxes = CreateCheckBox("Miximage_RemoveLetterboxes");
    private readonly CheckBox _removePillarboxes = CreateCheckBox("Miximage_RemovePillarboxes");
    private readonly CheckBox _rotateHorizontalBoxes = CreateCheckBox("Miximage_RotateHorizontalBoxes");
    private readonly CheckBox _overwrite = CreateCheckBox("Miximage_Overwrite");
    private readonly CheckBox _generateAfterScrape = CreateCheckBox("Miximage_AfterScrape");
    private readonly CheckBox _exportToEsDe = CreateCheckBox("Miximage_ExportToEsDe");
    private readonly TextBox _esDeMediaRoot = new() { ReadOnly = true, Dock = DockStyle.Fill };

    public MiximageOptions Options => new()
    {
        Width = _resolution.SelectedIndex switch { 0 => 640, 2 => 1920, _ => 1280 },
        Height = _resolution.SelectedIndex switch { 0 => 480, 2 => 1440, _ => 960 },
        HorizontalScreenshotFit = (MiximageScreenshotFit)Math.Max(0, _horizontalFit.SelectedIndex),
        VerticalScreenshotFit = (MiximageScreenshotFit)Math.Max(0, _verticalFit.SelectedIndex),
        UseHighAspectThreshold = _aspectThreshold.SelectedIndex != 1,
        BlankAreaFill = _blankAreaFill.SelectedIndex == 1
            ? MiximageBlankAreaFill.Black : MiximageBlankAreaFill.Frame,
        ScreenshotScaling = _scaling.SelectedIndex == 1
            ? MiximageScaling.Smooth : MiximageScaling.Sharp,
        BoxSize = (MiximageAssetSize)Math.Clamp(_boxSize.SelectedIndex, 0, 2),
        PhysicalMediaSize = (MiximageAssetSize)Math.Clamp(_physicalMediaSize.SelectedIndex, 0, 2),
        IncludeMarquee = _includeMarquee.Checked,
        IncludeBox = _includeBox.Checked,
        UseCoverFallback = _coverFallback.Checked,
        IncludePhysicalMedia = _includePhysicalMedia.Checked,
        RemoveLetterboxes = _removeLetterboxes.Checked,
        RemovePillarboxes = _removePillarboxes.Checked,
        RotateHorizontalBoxes = _rotateHorizontalBoxes.Checked,
        OverwriteExisting = _overwrite.Checked,
        GenerateAfterScrape = _generateAfterScrape.Checked,
        ExportToEsDeMediaRoot = _exportToEsDe.Checked,
        EsDeMediaRoot = _esDeMediaRoot.Text.Trim()
    };

    public MiximageGeneratorForm(MiximageOptions? options = null)
    {
        options ??= new MiximageOptions();
        Text = UiText.Get("Miximage_Title");
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Font = new Font("Microsoft YaHei UI", 9F);
        ClientSize = new Size(700, 760);
        MinimumSize = new Size(700, 760);

        _horizontalFit.Items.AddRange(new object[]
        {
            UiText.Get("Miximage_Fit_Crop"), UiText.Get("Miximage_Fit_Contain"), UiText.Get("Miximage_Fit_Stretch")
        });
        _verticalFit.Items.AddRange(new object[]
        {
            UiText.Get("Miximage_Fit_Crop"), UiText.Get("Miximage_Fit_Contain"), UiText.Get("Miximage_Fit_Stretch")
        });
        _aspectThreshold.Items.AddRange(new object[]
        {
            UiText.Get("Miximage_Threshold_High"), UiText.Get("Miximage_Threshold_Low")
        });
        _blankAreaFill.Items.AddRange(new object[]
        {
            UiText.Get("Miximage_Fill_Frame"), UiText.Get("Miximage_Fill_Black")
        });
        _scaling.Items.AddRange(new object[]
        {
            UiText.Get("Miximage_Scaling_Sharp"), UiText.Get("Miximage_Scaling_Smooth")
        });
        _boxSize.Items.AddRange(new object[]
        {
            UiText.Get("Miximage_Size_Small"), UiText.Get("Miximage_Size_Medium"), UiText.Get("Miximage_Size_Large")
        });
        _physicalMediaSize.Items.AddRange(new object[]
        {
            UiText.Get("Miximage_Size_Small"), UiText.Get("Miximage_Size_Medium"), UiText.Get("Miximage_Size_Large")
        });

        _resolution.SelectedIndex = options.Width switch { 640 when options.Height == 480 => 0, 1920 when options.Height == 1440 => 2, _ => 1 };
        _horizontalFit.SelectedIndex = Enum.IsDefined(options.HorizontalScreenshotFit) ? (int)options.HorizontalScreenshotFit : 0;
        _verticalFit.SelectedIndex = Enum.IsDefined(options.VerticalScreenshotFit) ? (int)options.VerticalScreenshotFit : 1;
        _aspectThreshold.SelectedIndex = options.UseHighAspectThreshold ? 0 : 1;
        _blankAreaFill.SelectedIndex = options.BlankAreaFill == MiximageBlankAreaFill.Black ? 1 : 0;
        _scaling.SelectedIndex = options.ScreenshotScaling == MiximageScaling.Smooth ? 1 : 0;
        _boxSize.SelectedIndex = Enum.IsDefined(options.BoxSize) ? (int)options.BoxSize : 1;
        _physicalMediaSize.SelectedIndex = Enum.IsDefined(options.PhysicalMediaSize) ? (int)options.PhysicalMediaSize : 1;
        _includeMarquee.Checked = options.IncludeMarquee;
        _includeBox.Checked = options.IncludeBox;
        _coverFallback.Checked = options.UseCoverFallback;
        _includePhysicalMedia.Checked = options.IncludePhysicalMedia;
        _removeLetterboxes.Checked = options.RemoveLetterboxes;
        _removePillarboxes.Checked = options.RemovePillarboxes;
        _rotateHorizontalBoxes.Checked = options.RotateHorizontalBoxes;
        _overwrite.Checked = options.OverwriteExisting;
        _generateAfterScrape.Checked = options.GenerateAfterScrape;
        _exportToEsDe.Checked = options.ExportToEsDeMediaRoot;
        _esDeMediaRoot.Text = options.EsDeMediaRoot ?? string.Empty;

        BuildLayout();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 4,
            BackColor = Color.FromArgb(248, 249, 251)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 330));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));

        var settingsGroup = new GroupBox
        {
            Text = UiText.Get("Miximage_Settings"), Dock = DockStyle.Fill,
            Padding = new Padding(12), Font = new Font(Font, FontStyle.Bold)
        };
        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 8,
            Padding = new Padding(4), Font = new Font(Font, FontStyle.Regular)
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < 8; row++)
            fields.RowStyles.Add(new RowStyle(SizeType.Percent, 12.5f));

        AddField(fields, 0, "Miximage_Resolution", _resolution);
        AddField(fields, 1, "Miximage_HorizontalFit", _horizontalFit);
        AddField(fields, 2, "Miximage_VerticalFit", _verticalFit);
        AddField(fields, 3, "Miximage_AspectThreshold", _aspectThreshold);
        AddField(fields, 4, "Miximage_BlankFill", _blankAreaFill);
        AddField(fields, 5, "Miximage_Scaling", _scaling);
        AddField(fields, 6, "Miximage_BoxSize", _boxSize);
        AddField(fields, 7, "Miximage_PhysicalSize", _physicalMediaSize);
        settingsGroup.Controls.Add(fields);

        var assetGroup = new GroupBox
        {
            Text = UiText.Get("Miximage_Assets"), Dock = DockStyle.Fill,
            Padding = new Padding(12), Font = new Font(Font, FontStyle.Bold)
        };
        var checks = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5,
            Padding = new Padding(6), Font = new Font(Font, FontStyle.Regular)
        };
        checks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        checks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (var row = 0; row < 5; row++)
            checks.RowStyles.Add(new RowStyle(SizeType.Percent, 20));
        checks.Controls.Add(_includeMarquee, 0, 0);
        checks.Controls.Add(_includeBox, 1, 0);
        checks.Controls.Add(_coverFallback, 0, 1);
        checks.Controls.Add(_includePhysicalMedia, 1, 1);
        checks.Controls.Add(_removeLetterboxes, 0, 2);
        checks.Controls.Add(_removePillarboxes, 1, 2);
        checks.Controls.Add(_rotateHorizontalBoxes, 0, 3);
        checks.Controls.Add(_overwrite, 1, 3);
        checks.Controls.Add(_generateAfterScrape, 0, 4);
        assetGroup.Controls.Add(checks);

        var exportGroup = new GroupBox
        {
            Text = UiText.Get("Miximage_ExportGroup"), Dock = DockStyle.Fill,
            Padding = new Padding(10), Font = new Font(Font, FontStyle.Bold)
        };
        var exportLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2,
            Padding = new Padding(4), Font = new Font(Font, FontStyle.Regular)
        };
        exportLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        exportLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        exportLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        exportLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        exportLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        exportLayout.Controls.Add(_exportToEsDe, 0, 0);
        exportLayout.SetColumnSpan(_exportToEsDe, 3);
        exportLayout.Controls.Add(new Label
        {
            Text = UiText.Get("Miximage_EsDeMediaRoot"), Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft, AutoSize = true
        }, 0, 1);
        exportLayout.Controls.Add(_esDeMediaRoot, 1, 1);
        var browse = new Button
        {
            Text = UiText.Get("Miximage_Browse"), Dock = DockStyle.Fill,
            Height = 28, Margin = new Padding(4, 0, 0, 0)
        };
        browse.Click += (_, _) =>
        {
            using var picker = new FolderBrowserDialog
            {
                Description = UiText.Get("Miximage_ChooseEsDeMediaRoot"),
                UseDescriptionForTitle = true,
                SelectedPath = Directory.Exists(_esDeMediaRoot.Text) ? _esDeMediaRoot.Text : string.Empty
            };
            if (picker.ShowDialog(this) == DialogResult.OK)
                _esDeMediaRoot.Text = picker.SelectedPath;
        };
        exportLayout.Controls.Add(browse, 2, 1);
        exportGroup.Controls.Add(exportLayout);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false, Padding = new Padding(0, 8, 0, 0)
        };
        var save = new Button
        {
            Text = UiText.Get("Miximage_Start"),
            Width = 130, Height = 34, Margin = new Padding(6, 0, 0, 0)
        };
        save.Click += (_, _) =>
        {
            if (_exportToEsDe.Checked && !Directory.Exists(_esDeMediaRoot.Text))
            {
                MessageBox.Show(this, UiText.Get("Miximage_InvalidEsDeRoot"), Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        var cancel = new Button
        {
            Text = UiText.Get("Miximage_DialogCancel"), DialogResult = DialogResult.Cancel,
            Width = 110, Height = 34, Margin = new Padding(6, 0, 0, 0)
        };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);

        root.Controls.Add(settingsGroup, 0, 0);
        root.Controls.Add(assetGroup, 0, 1);
        root.Controls.Add(exportGroup, 0, 2);
        root.Controls.Add(buttons, 0, 3);
        Controls.Add(root);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private static void AddField(TableLayoutPanel table, int row, string labelKey, ComboBox combo)
    {
        combo.Dock = DockStyle.Fill;
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.Margin = new Padding(4, 3, 4, 3);
        table.Controls.Add(new Label
        {
            Text = UiText.Get(labelKey), AutoSize = true, Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(4, 3, 4, 3)
        }, 0, row);
        table.Controls.Add(combo, 1, row);
    }

    private static ComboBox CreateCombo(params string[] items)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        if (items.Length > 0) combo.Items.AddRange(items.Cast<object>().ToArray());
        return combo;
    }

    private static CheckBox CreateCheckBox(string resourceKey) => new()
    {
        Text = UiText.Get(resourceKey), AutoSize = true, Margin = new Padding(4, 8, 4, 8)
    };
}
