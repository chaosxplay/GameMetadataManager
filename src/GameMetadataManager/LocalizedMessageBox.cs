using System.Drawing;
using System.Windows.Forms;

namespace GameMetadataManager;

internal static class LocalizedMessageBox
{
    public static DialogResult Show(
        IWin32Window? owner,
        string text,
        string caption,
        MessageBoxButtons buttons,
        MessageBoxIcon icon,
        MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
    {
        var message = UiText.Normalize(text);
        var title = UiText.Normalize(caption);
        using var form = new Form
        {
            Text = string.IsNullOrWhiteSpace(title) ? "Game Metadata Manager" : title,
            StartPosition = owner is null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            AutoScaleMode = AutoScaleMode.Font,
            Font = SystemFonts.MessageBoxFont,
            BackColor = SystemColors.Control,
            ClientSize = new Size(620, 220)
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 14, 16, 12),
            ColumnCount = 1,
            RowCount = 2
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var systemIcon = GetIcon(icon);
        if (systemIcon is not null)
        {
            content.Controls.Add(new PictureBox
            {
                Image = systemIcon.ToBitmap(),
                Size = new Size(40, 40),
                SizeMode = PictureBoxSizeMode.CenterImage,
                Margin = new Padding(0, 2, 14, 0)
            }, 0, 0);
        }

        var textSize = TextRenderer.MeasureText(
            message, form.Font, new Size(510, 2000),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
        var messageBox = new TextBox
        {
            Text = message,
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = form.BackColor,
            ForeColor = SystemColors.ControlText,
            ScrollBars = textSize.Height > 390 ? ScrollBars.Vertical : ScrollBars.None,
            WordWrap = true,
            TabStop = true,
            Dock = DockStyle.Fill,
            Height = Math.Clamp(textSize.Height + 8, 72, 390),
            Margin = Padding.Empty
        };
        content.Controls.Add(messageBox, 1, 0);
        root.Controls.Add(content, 0, 0);

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 12, 0, 0),
            Margin = Padding.Empty
        };

        var buttonSpecs = GetButtons(buttons);
        var createdButtons = new List<Button>();
        foreach (var spec in buttonSpecs)
        {
            var button = new Button
            {
                Text = spec.Label,
                DialogResult = spec.Result,
                Size = new Size(100, 32),
                Margin = new Padding(6, 0, 0, 0),
                UseVisualStyleBackColor = true
            };
            buttonPanel.Controls.Add(button);
            createdButtons.Add(button);
        }
        root.Controls.Add(buttonPanel, 0, 1);
        form.Controls.Add(root);

        var defaultIndex = defaultButton switch
        {
            MessageBoxDefaultButton.Button2 => 1,
            MessageBoxDefaultButton.Button3 => 2,
            _ => 0
        };
        if (createdButtons.Count > 0)
        {
            var selected = createdButtons[createdButtons.Count - 1 - Math.Clamp(defaultIndex, 0, createdButtons.Count - 1)];
            form.AcceptButton = selected;
            form.Shown += (_, _) => selected.Focus();
        }
        form.CancelButton = createdButtons.FirstOrDefault(button => button.DialogResult == DialogResult.Cancel);

        var clientHeight = Math.Clamp(Math.Max(150, textSize.Height + 92), 190, 500);
        form.ClientSize = new Size(620, clientHeight);

        return owner is null ? form.ShowDialog() : form.ShowDialog(owner);
    }

    private static Icon? GetIcon(MessageBoxIcon icon) => icon switch
    {
        MessageBoxIcon.Error => SystemIcons.Error,
        MessageBoxIcon.Question => SystemIcons.Question,
        MessageBoxIcon.Warning => SystemIcons.Warning,
        MessageBoxIcon.Information => SystemIcons.Information,
        _ => null
    };

    private static IReadOnlyList<(string Label, DialogResult Result)> GetButtons(MessageBoxButtons buttons) =>
        buttons switch
        {
            MessageBoxButtons.OKCancel =>
            [
                (UiText.Get("Button_Cancel"), DialogResult.Cancel),
                (UiText.Get("Button_OK"), DialogResult.OK)
            ],
            MessageBoxButtons.YesNo =>
            [
                (UiText.Get("Button_No"), DialogResult.No),
                (UiText.Get("Button_Yes"), DialogResult.Yes)
            ],
            MessageBoxButtons.YesNoCancel =>
            [
                (UiText.Get("Button_Cancel"), DialogResult.Cancel),
                (UiText.Get("Button_No"), DialogResult.No),
                (UiText.Get("Button_Yes"), DialogResult.Yes)
            ],
            MessageBoxButtons.RetryCancel =>
            [
                (UiText.Get("Button_Cancel"), DialogResult.Cancel),
                (UiText.Get("Button_Retry"), DialogResult.Retry)
            ],
            MessageBoxButtons.AbortRetryIgnore =>
            [
                (UiText.Get("Button_Ignore"), DialogResult.Ignore),
                (UiText.Get("Button_Retry"), DialogResult.Retry),
                (UiText.Get("Button_Abort"), DialogResult.Abort)
            ],
            _ =>
            [
                (UiText.Get("Button_OK"), DialogResult.OK)
            ]
        };
}
