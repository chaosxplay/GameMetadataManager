using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GameMetadataManager;

internal static class GmmTheme
{
    // Neutral graphite palette. The supplied colors guide the overall tone;
    // individual controls use layered shades for clearer visual hierarchy.
    public static readonly Color TitleBar = ColorTranslator.FromHtml("#303030");
    public static readonly Color TextPrimary = ColorTranslator.FromHtml("#F0F0F0");
    public static readonly Color TextSecondary = ColorTranslator.FromHtml("#B8B8B8");
    public static readonly Color TextDisabled = ColorTranslator.FromHtml("#878787");
    public static readonly Color PageBackground = ColorTranslator.FromHtml("#262626");
    public static readonly Color Surface = ColorTranslator.FromHtml("#2E2E2E");
    public static readonly Color SurfaceRaised = ColorTranslator.FromHtml("#383838");
    public static readonly Color InputBackground = ColorTranslator.FromHtml("#353535");
    public static readonly Color ButtonBackground = ColorTranslator.FromHtml("#414141");
    public static readonly Color ButtonHover = ColorTranslator.FromHtml("#4A4A4A");
    public static readonly Color ButtonPressed = ColorTranslator.FromHtml("#363636");
    public static readonly Color Border = ColorTranslator.FromHtml("#555555");
    public static readonly Color Divider = ColorTranslator.FromHtml("#3D3D3D");
    public static readonly Color Selection = ColorTranslator.FromHtml("#505050");
    public static readonly Color SelectionText = TextPrimary;
    public static readonly Color MediaBackground = ColorTranslator.FromHtml("#303030");
    public static readonly Color DialogTitleBar = TitleBar;
    public static readonly Color DialogBackground = ColorTranslator.FromHtml("#2B2B2B");

    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

    public static void Apply(Control.ControlCollection controls) =>
        ApplyControls(controls, mainWindow: false);

    public static void Apply(Form form, bool mainWindow = false)
    {
        form.Font = new Font("Microsoft YaHei UI", 9F);
        form.BackColor = mainWindow ? PageBackground : DialogBackground;
        form.ForeColor = TextPrimary;

        void ApplyCaption()
        {
            if (!form.IsHandleCreated) return;
            var caption = ColorToDwm(mainWindow ? TitleBar : DialogTitleBar);
            var text = ColorToDwm(TextPrimary);
            var border = ColorToDwm(Border);
            try
            {
                DwmSetWindowAttribute(form.Handle, DwmwaCaptionColor, ref caption, sizeof(int));
                DwmSetWindowAttribute(form.Handle, DwmwaTextColor, ref text, sizeof(int));
                DwmSetWindowAttribute(form.Handle, DwmwaBorderColor, ref border, sizeof(int));
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        form.HandleCreated += (_, _) => ApplyCaption();
        ApplyCaption();
        ApplyControls(form.Controls, mainWindow);
        if (form.ContextMenuStrip is not null) ApplyToolStrip(form.ContextMenuStrip);
    }

    private static int ColorToDwm(Color color) =>
        color.R | (color.G << 8) | (color.B << 16);

    private static void ApplyControls(Control.ControlCollection controls, bool mainWindow)
    {
        foreach (Control control in controls)
        {
            switch (control)
            {
                case TabControl tabs:
                    ApplyTabs(tabs);
                    break;

                case Button button:
                    ApplyButton(button);
                    break;

                case TabPage tabPage:
                    tabPage.BackColor = PageBackground;
                    tabPage.ForeColor = TextPrimary;
                    break;

                case GroupBox group:
                    group.BackColor = Surface;
                    group.ForeColor = TextPrimary;
                    group.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
                    break;

                case LinkLabel link:
                    link.LinkColor = ColorTranslator.FromHtml("#A8C7E8");
                    link.ActiveLinkColor = ColorTranslator.FromHtml("#D0E2F5");
                    link.VisitedLinkColor = ColorTranslator.FromHtml("#B5A6D8");
                    break;

                case Label label:
                    label.ForeColor = label.Enabled ? TextPrimary : TextDisabled;
                    break;

                case TextBox textBox:
                    textBox.BackColor = InputBackground;
                    textBox.ForeColor = TextPrimary;
                    textBox.BorderStyle = BorderStyle.FixedSingle;
                    textBox.EnabledChanged += (_, _) =>
                        textBox.ForeColor = textBox.Enabled ? TextPrimary : TextDisabled;
                    break;

                case ComboBox combo:
                    combo.BackColor = InputBackground;
                    combo.ForeColor = TextPrimary;
                    combo.FlatStyle = FlatStyle.Flat;
                    combo.DrawMode = DrawMode.OwnerDrawFixed;
                    combo.DrawItem += (_, e) => DrawComboItem(combo, e);
                    combo.EnabledChanged += (_, _) =>
                        combo.ForeColor = combo.Enabled ? TextPrimary : TextDisabled;
                    break;

                case ListView list:
                    list.BackColor = InputBackground;
                    list.ForeColor = TextPrimary;
                    list.BorderStyle = BorderStyle.FixedSingle;
                    list.HideSelection = false;
                    break;

                case CheckedListBox checkedList:
                    checkedList.BackColor = InputBackground;
                    checkedList.ForeColor = TextPrimary;
                    checkedList.BorderStyle = BorderStyle.FixedSingle;
                    break;

                case TreeView tree:
                    tree.BackColor = InputBackground;
                    tree.ForeColor = TextPrimary;
                    tree.BorderStyle = BorderStyle.FixedSingle;
                    break;

                case DataGridView grid:
                    ApplyGrid(grid);
                    break;

                case RichTextBox richText:
                    richText.BackColor = InputBackground;
                    richText.ForeColor = TextPrimary;
                    richText.BorderStyle = BorderStyle.FixedSingle;
                    break;

                case ToolStrip strip:
                    ApplyToolStrip(strip);
                    break;

                case SplitContainer split:
                    split.BackColor = Divider;
                    split.Panel1.BackColor = Surface;
                    split.Panel2.BackColor = Surface;
                    break;

                case FlowLayoutPanel flow:
                    flow.BackColor = Surface;
                    break;

                case TableLayoutPanel table:
                    table.BackColor = Surface;
                    break;

                case Panel panel:
                    panel.BackColor = Surface;
                    break;

                case CheckBox checkBox:
                    checkBox.ForeColor = TextPrimary;
                    checkBox.BackColor = Color.Transparent;
                    checkBox.EnabledChanged += (_, _) =>
                        checkBox.ForeColor = checkBox.Enabled ? TextPrimary : TextDisabled;
                    break;

                case RadioButton radio:
                    radio.ForeColor = TextPrimary;
                    radio.BackColor = Color.Transparent;
                    radio.EnabledChanged += (_, _) =>
                        radio.ForeColor = radio.Enabled ? TextPrimary : TextDisabled;
                    break;

                case ProgressBar:
                    // Keep the native progress indicator; its colors are controlled by Windows.
                    break;

                default:
                    if (control.BackColor != Color.Transparent)
                        control.BackColor = Surface;
                    control.ForeColor = TextPrimary;
                    break;
            }

            if (control.ContextMenuStrip is not null) ApplyToolStrip(control.ContextMenuStrip);
            if (control.HasChildren) ApplyControls(control.Controls, mainWindow);
        }
    }

    private static void ApplyButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.MouseOverBackColor = ButtonHover;
        button.FlatAppearance.MouseDownBackColor = ButtonPressed;
        button.BackColor = ButtonBackground;
        button.ForeColor = TextPrimary;
        button.Cursor = Cursors.Hand;
        button.Font = new Font("Microsoft YaHei UI", 9F);
        button.Padding = new Padding(8, 2, 8, 2);
        button.UseVisualStyleBackColor = false;
        button.EnabledChanged += (_, _) =>
        {
            button.ForeColor = button.Enabled ? TextPrimary : TextDisabled;
            button.BackColor = button.Enabled ? ButtonBackground : SurfaceRaised;
        };
        button.MouseEnter += (_, _) =>
        {
            if (button.Enabled) button.BackColor = ButtonHover;
        };
        button.MouseLeave += (_, _) =>
            button.BackColor = button.Enabled ? ButtonBackground : SurfaceRaised;
    }

    private static void ApplyTabs(TabControl tabs)
    {
        tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
        tabs.SizeMode = TabSizeMode.Fixed;
        tabs.ItemSize = new Size(124, 36);
        tabs.Multiline = false;
        tabs.Padding = new Point(14, 5);
        tabs.BackColor = PageBackground;
        tabs.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= tabs.TabPages.Count) return;
            var selected = e.Index == tabs.SelectedIndex;
            var bounds = e.Bounds;
            using var background = new SolidBrush(selected ? SurfaceRaised : Surface);
            e.Graphics.FillRectangle(background, bounds);

            if (selected)
            {
                using var marker = new SolidBrush(ColorTranslator.FromHtml("#B0B0B0"));
                e.Graphics.FillRectangle(marker, bounds.Left + 12, bounds.Bottom - 3,
                    Math.Max(1, bounds.Width - 24), 2);
            }

            var textColor = selected ? TextPrimary : TextSecondary;
            TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabs.Font,
                Rectangle.Inflate(bounds, -4, -1), textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        };
    }

    private static void DrawComboItem(ComboBox combo, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        using var background = new SolidBrush(selected ? Selection : InputBackground);
        e.Graphics.FillRectangle(background, e.Bounds);
        var text = combo.GetItemText(combo.Items[e.Index]);
        TextRenderer.DrawText(e.Graphics, text, combo.Font,
            Rectangle.Inflate(e.Bounds, -5, 0),
            combo.Enabled ? SelectionText : TextDisabled,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        e.DrawFocusRectangle();
    }

    private static void ApplyGrid(DataGridView grid)
    {
        grid.BackgroundColor = Surface;
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.GridColor = Divider;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.ColumnHeadersDefaultCellStyle.BackColor = SurfaceRaised;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = TextPrimary;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = SurfaceRaised;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = TextPrimary;
        grid.DefaultCellStyle.BackColor = InputBackground;
        grid.DefaultCellStyle.ForeColor = TextPrimary;
        grid.DefaultCellStyle.SelectionBackColor = Selection;
        grid.DefaultCellStyle.SelectionForeColor = SelectionText;
        grid.RowHeadersDefaultCellStyle.BackColor = SurfaceRaised;
        grid.RowHeadersDefaultCellStyle.ForeColor = TextSecondary;
        grid.RowHeadersDefaultCellStyle.SelectionBackColor = SurfaceRaised;
        grid.RowHeadersDefaultCellStyle.SelectionForeColor = TextPrimary;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Surface;
        grid.AlternatingRowsDefaultCellStyle.ForeColor = TextPrimary;
    }

    private static void ApplyToolStrip(ToolStrip strip)
    {
        strip.RenderMode = ToolStripRenderMode.Professional;
        strip.BackColor = Surface;
        strip.ForeColor = TextPrimary;
        strip.GripStyle = ToolStripGripStyle.Hidden;
        strip.Renderer = new ToolStripProfessionalRenderer(new DarkColorTable());
        foreach (ToolStripItem item in strip.Items)
        {
            item.ForeColor = TextPrimary;
            if (item is ToolStripDropDownItem dropDown)
                foreach (ToolStripItem child in dropDown.DropDownItems)
                    child.ForeColor = TextPrimary;
        }
    }

    private sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => DialogBackground;
        public override Color ImageMarginGradientBegin => DialogBackground;
        public override Color ImageMarginGradientMiddle => DialogBackground;
        public override Color ImageMarginGradientEnd => DialogBackground;
        public override Color MenuBorder => Border;
        public override Color MenuItemBorder => Border;
        public override Color MenuItemSelected => Selection;
        public override Color MenuItemSelectedGradientBegin => Selection;
        public override Color MenuItemSelectedGradientEnd => Selection;
        public override Color MenuItemPressedGradientBegin => ButtonPressed;
        public override Color MenuItemPressedGradientEnd => ButtonPressed;
        public override Color SeparatorDark => Divider;
        public override Color SeparatorLight => Divider;
        public override Color ToolStripGradientBegin => Surface;
        public override Color ToolStripGradientMiddle => Surface;
        public override Color ToolStripGradientEnd => Surface;
        public override Color ToolStripBorder => Divider;
        public override Color ButtonSelectedHighlight => Selection;
        public override Color ButtonSelectedHighlightBorder => Border;
        public override Color ButtonPressedHighlight => ButtonPressed;
        public override Color ButtonPressedHighlightBorder => Border;
    }
}
