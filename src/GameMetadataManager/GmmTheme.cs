using System.Drawing;
using System.Windows.Forms;

namespace GameMetadataManager;

internal static class GmmTheme
{
    private static readonly Color Surface = Color.White;
    private static readonly Color TextPrimary = Color.FromArgb(31, 41, 55);
    private static readonly Color TextSecondary = Color.FromArgb(100, 116, 139);
    private static readonly Color Accent = Color.FromArgb(37, 99, 235);
    private static readonly Color Muted = Color.FromArgb(226, 232, 240);

    public static void Apply(Form form)
    {
        form.Font = new Font("Microsoft YaHei UI", 9F);
        form.BackColor = Color.FromArgb(244, 246, 250);
        ApplyControls(form.Controls);
    }

    private static void ApplyControls(Control.ControlCollection controls)
    {
        foreach (Control control in controls)
        {
            switch (control)
            {
                case Button button:
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderSize = 0;
                    button.Font = new Font("Microsoft YaHei UI", 9F);
                    button.Cursor = Cursors.Hand;
                    button.Height = Math.Max(button.Height, 34);
                    if (button.Text.Contains(UiText.Get("Button_Cancel"), StringComparison.Ordinal) ||
                        button.Text.Contains(UiText.Get("MediaSelection_Button_Clear"), StringComparison.Ordinal))
                    {
                        button.BackColor = Muted;
                        button.ForeColor = TextPrimary;
                    }
                    else if (button.Text.Contains(UiText.Get("Legacy_0853"), StringComparison.Ordinal))
                    {
                        button.BackColor = Color.FromArgb(254, 226, 226);
                        button.ForeColor = Color.FromArgb(153, 27, 27);
                    }
                    else
                    {
                        button.BackColor = Accent;
                        button.ForeColor = Color.White;
                    }
                    break;
                case GroupBox group:
                    group.ForeColor = TextPrimary;
                    group.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
                    break;
                case Label label:
                    label.ForeColor = TextSecondary;
                    break;
                case TextBox textBox:
                    textBox.BackColor = Surface;
                    textBox.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case ComboBox combo:
                    combo.BackColor = Surface;
                    break;
                case ListView list:
                    list.BackColor = Surface;
                    list.BorderStyle = BorderStyle.FixedSingle;
                    break;
            }
            if (control.HasChildren)
                ApplyControls(control.Controls);
        }
    }
}
