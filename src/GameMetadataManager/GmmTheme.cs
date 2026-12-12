using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GameMetadataManager;

internal static class GmmTheme
{
    public static readonly Color TitleBar = ColorTranslator.FromHtml("#535353");
    public static readonly Color TextPrimary = ColorTranslator.FromHtml("#f0f0f0");
    public static readonly Color TextDisabled = ColorTranslator.FromHtml("#878787");
    public static readonly Color TabSelected = ColorTranslator.FromHtml("#535353");
    public static readonly Color TabUnselected = ColorTranslator.FromHtml("#424242");
    public static readonly Color PageBackground = ColorTranslator.FromHtml("#262626");
    public static readonly Color InputBackground = ColorTranslator.FromHtml("#454545");
    public static readonly Color ButtonBackground = ColorTranslator.FromHtml("#535353");
    public static readonly Color ButtonHover = ColorTranslator.FromHtml("#454545");
    public static readonly Color Border = ColorTranslator.FromHtml("#7a7a7a");
    public static readonly Color MediaBackground = ColorTranslator.FromHtml("#424242");
    public static readonly Color DialogTitleBar = ColorTranslator.FromHtml("#c9c9c9");
    public static readonly Color DialogBackground = ColorTranslator.FromHtml("#535353");

    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

    public static void Apply(Form form, bool mainWindow = false)
    {
        form.Font = new Font("Microsoft YaHei UI", 9F);
        form.BackColor = mainWindow ? PageBackground : DialogBackground;
        form.ForeColor = TextPrimary;

        void ApplyCaption()
        {
            if (!form.IsHandleCreated) return;
            var caption = ColorToDwm(mainWindow ? TitleBar : DialogTitleBar);
            var text = ColorToDwm(mainWindow ? TextPrimary : PageBackground);
            var border = ColorToDwm(mainWindow ? Border : DialogTitleBar);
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

        if (form.ContextMenuStrip is not null)
            ApplyToolStrip(form.ContextMenuStrip);
    }

    private static int ColorToDwm(Color color) =>
        color.R | (color.G << 8) | (color.B << 16);

    private static void ApplyControls(Control.ControlCollection controls, bool mainWindow)
    {
        foreach (Control control in controls)
        {
            control.ForeColor = TextPrimary;

            switch (control)
            {
                case TabControl tabs:
                    tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
                    tabs.SizeMode = TabSizeMode.Fixed;
                    tabs.DrawItem += (_, e) =>
                    {
                        var selected = e.Index == tabs.SelectedIndex;
                        using var brush = new SolidBrush(selected ? TabSelected : TabUnselected);
                        e.Graphics.FillRectangle(brush, e.Bounds);
                        TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabs.Font,
                            e.Bounds, TextPrimary, TextFormatFlags.HorizontalCenter |
                            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    };
                    tabs.BackColor = PageBackground;
                    break;

                case Button button:
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderSize = 1;
                    button.FlatAppearance.BorderColor = Border;
                    button.FlatAppearance.MouseOverBackColor = ButtonHover;
                    button.FlatAppearance.MouseDownBackColor = InputBackground;
                    button.BackColor = ButtonBackground;
                    button.ForeColor = TextPrimary;
                    button.Cursor = Cursors.Hand;
                    button.Font = new Font("Microsoft YaHei UI", 9F);
                    button.MouseEnter += (_, _) => { if (button.Enabled) button.BackColor = ButtonHover; };
                    button.MouseLeave += (_, _) => button.BackColor = ButtonBackground;
                    button.EnabledChanged += (_, _) => button.ForeColor = button.Enabled ? TextPrimary : TextDisabled;
                    button.Resize += (_, _) => SetRoundedRegion(button);
                    SetRoundedRegion(button);
                    break;

                case GroupBox group:
                    group.BackColor = mainWindow ? PageBackground : DialogBackground;
                    group.ForeColor = TextPrimary;
                    group.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
                    break;

                case Label label:
                    label.ForeColor = label.Enabled ? TextPrimary : TextDisabled;
                    if (label.BackColor == Color.Transparent)
                        label.BackColor = Color.Transparent;
                    break;

                case TextBox textBox:
                    textBox.BackColor = InputBackground;
                    textBox.ForeColor = TextPrimary;
                    textBox.BorderStyle = BorderStyle.FixedSingle;
                    textBox.EnabledChanged += (_, _) => textBox.ForeColor = textBox.Enabled ? TextPrimary : TextDisabled;
                    break;

                case ComboBox combo:
                    combo.BackColor = InputBackground;
                    combo.ForeColor = TextPrimary;
                    combo.FlatStyle = FlatStyle.Flat;
                    combo.EnabledChanged += (_, _) => combo.ForeColor = combo.Enabled ? TextPrimary : TextDisabled;
                    break;

                case ListView list:
                    list.BackColor = InputBackground;
                    list.ForeColor = TextPrimary;
                    list.BorderStyle = BorderStyle.FixedSingle;
                    list.OwnerDraw = false;
                    break;

                case CheckedListBox checkedList:
                    checkedList.BackColor = InputBackground;
                    checkedList.ForeColor = TextPrimary;
                    checkedList.BorderStyle = BorderStyle.FixedSingle;
                    break;

                case TreeView tree:
                    tree.BackColor = InputBackground;
                    tree.ForeColor = TextPrimary;
                    break;

                case DataGridView grid:
                    grid.BackgroundColor = PageBackground;
                    grid.GridColor = Border;
                    grid.EnableHeadersVisualStyles = false;
                    grid.ColumnHeadersDefaultCellStyle.BackColor = TabUnselected;
                    grid.ColumnHeadersDefaultCellStyle.ForeColor = TextPrimary;
                    grid.DefaultCellStyle.BackColor = InputBackground;
                    grid.DefaultCellStyle.ForeColor = TextPrimary;
                    grid.DefaultCellStyle.SelectionBackColor = TabSelected;
                    grid.DefaultCellStyle.SelectionForeColor = TextPrimary;
                    grid.RowHeadersDefaultCellStyle.BackColor = TabUnselected;
                    grid.RowHeadersDefaultCellStyle.ForeColor = TextPrimary;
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
                    split.BackColor = PageBackground;
                    split.Panel1.BackColor = PageBackground;
                    split.Panel2.BackColor = PageBackground;
                    break;

                case FlowLayoutPanel flow:
                    flow.BackColor = mainWindow ? PageBackground : DialogBackground;
                    break;

                case TableLayoutPanel table:
                    table.BackColor = mainWindow ? PageBackground : DialogBackground;
                    break;

                case Panel panel:
                    panel.BackColor = mainWindow ? PageBackground : DialogBackground;
                    break;
            }

            if (control is not Button && control is not TextBox && control is not ComboBox &&
                control is not ListView && control is not CheckedListBox && control is not TreeView &&
                control is not DataGridView && control is not RichTextBox &&
                control is not TabControl && control is not GroupBox &&
                control is not Label && control is not ToolStrip)
            {
                if (control is not Panel && control is not FlowLayoutPanel && control is not TableLayoutPanel &&
                    control is not SplitContainer && control.BackColor != Color.Transparent)
                    control.BackColor = mainWindow ? PageBackground : DialogBackground;
            }

            if (control.ContextMenuStrip is not null)
                ApplyToolStrip(control.ContextMenuStrip);
            if (control.HasChildren)
                ApplyControls(control.Controls, mainWindow);
        }
    }

    private static void ApplyToolStrip(ToolStrip strip)
    {
        strip.RenderMode = ToolStripRenderMode.Professional;
        strip.BackColor = TabUnselected;
        strip.ForeColor = TextPrimary;
        strip.Renderer = new ToolStripProfessionalRenderer(new DarkColorTable());
        foreach (ToolStripItem item in strip.Items)
        {
            item.ForeColor = TextPrimary;
            if (item is ToolStripDropDownItem dropDown)
                foreach (ToolStripItem child in dropDown.DropDownItems)
                    child.ForeColor = TextPrimary;
        }
    }

    private static void SetRoundedRegion(Button button)
    {
        if (button.Width < 2 || button.Height < 2) return;
        using var path = new GraphicsPath();
        const int radius = 7;
        var d = radius * 2;
        path.AddArc(0, 0, d, d, 180, 90);
        path.AddArc(button.Width - d - 1, 0, d, d, 270, 90);
        path.AddArc(button.Width - d - 1, button.Height - d - 1, d, d, 0, 90);
        path.AddArc(0, button.Height - d - 1, d, d, 90, 90);
        path.CloseFigure();
        button.Region?.Dispose();
        button.Region = new Region(path);
    }

    private sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => DialogBackground;
        public override Color ImageMarginGradientBegin => TabUnselected;
        public override Color ImageMarginGradientMiddle => TabUnselected;
        public override Color ImageMarginGradientEnd => TabUnselected;
        public override Color MenuBorder => Border;
        public override Color MenuItemBorder => Border;
        public override Color MenuItemSelected => InputBackground;
        public override Color MenuItemSelectedGradientBegin => InputBackground;
        public override Color MenuItemSelectedGradientEnd => InputBackground;
        public override Color MenuItemPressedGradientBegin => ButtonBackground;
        public override Color MenuItemPressedGradientEnd => ButtonBackground;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => TabUnselected;
    }
}
