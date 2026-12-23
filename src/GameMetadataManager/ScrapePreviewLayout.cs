using System.Drawing;
using System.Windows.Forms;

namespace GameMetadataManager;

internal static class ScrapePreviewLayout
{
    private const int CardSpacingFallback = 0;

    public static void Apply(Panel panel)
    {
        if (panel.IsDisposed || panel.ClientSize.Width <= 0) return;

        var scrollOffset = Math.Max(0, -panel.AutoScrollPosition.Y);
        var padding = panel.Padding;
        // Reserve the vertical scrollbar lane before laying out children. This
        // keeps every child inside the client width even when vertical scrolling
        // becomes necessary during this layout pass.
        var contentWidth = Math.Max(1,
            panel.ClientSize.Width - padding.Horizontal - SystemInformation.VerticalScrollBarWidth);
        var contentRight = padding.Left + contentWidth;

        panel.SuspendLayout();
        try
        {
            panel.AutoScrollPosition = Point.Empty;
            panel.AutoScrollMinSize = Size.Empty;

            var x = padding.Left;
            var y = padding.Top;
            var rowHeight = 0;
            var rowHasCards = false;

            foreach (Control control in panel.Controls)
            {
                var margin = control.Margin;
                if (control is Label { Tag: "ScrapePreviewHeader" } header)
                {
                    if (rowHasCards)
                    {
                        y += rowHeight;
                        rowHeight = 0;
                        rowHasCards = false;
                    }

                    header.Width = Math.Max(1, contentWidth - margin.Horizontal);
                    header.Location = new Point(padding.Left + margin.Left, y + margin.Top);
                    y += margin.Vertical + header.Height;
                    x = padding.Left;
                    continue;
                }

                if (control is Panel)
                {
                    var requiredWidth = margin.Left + control.Width + margin.Right;
                    if (rowHasCards && x + requiredWidth > contentRight)
                    {
                        y += rowHeight;
                        x = padding.Left;
                        rowHeight = 0;
                        rowHasCards = false;
                    }

                    control.Location = new Point(x + margin.Left, y + margin.Top);
                    x += requiredWidth;
                    rowHeight = Math.Max(rowHeight, margin.Top + control.Height + margin.Bottom);
                    rowHasCards = true;
                    continue;
                }

                if (rowHasCards)
                {
                    y += rowHeight;
                    x = padding.Left;
                    rowHeight = 0;
                    rowHasCards = false;
                }

                control.Location = new Point(padding.Left + margin.Left, y + margin.Top);
                y += margin.Vertical + control.Height;
            }

            if (rowHasCards) y += rowHeight;
            var contentHeight = Math.Max(0, y + padding.Bottom);
            // A zero width extent makes horizontal scrolling impossible; the
            // panel's children are positioned within contentWidth above.
            panel.AutoScrollMinSize = new Size(0, contentHeight);
        }
        finally
        {
            panel.ResumeLayout(true);
        }

        if (scrollOffset > 0)
            panel.AutoScrollPosition = new Point(0, scrollOffset);
        panel.Invalidate();
    }
}
