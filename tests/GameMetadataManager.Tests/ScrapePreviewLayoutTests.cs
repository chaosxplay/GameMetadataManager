using System.Drawing;
using System.Windows.Forms;
using GameMetadataManager;
using Xunit;

namespace GameMetadataManager.Tests;

public sealed class ScrapePreviewLayoutTests
{
    [Fact]
    public void Apply_WrapsCardsAndKeepsScrollExtentVerticalOnly()
    {
        using var panel = new Panel
        {
            Size = new Size(700, 420),
            Padding = new Padding(10),
            AutoScroll = true
        };
        var header = new Label
        {
            Tag = "ScrapePreviewHeader",
            Size = new Size(600, 28),
            Margin = new Padding(2, 8, 2, 4)
        };
        var first = CreateCard();
        var second = CreateCard();
        var third = CreateCard();
        panel.Controls.AddRange([header, first, second, third]);

        ScrapePreviewLayout.Apply(panel);

        Assert.Equal(0, panel.AutoScrollMinSize.Width);
        Assert.True(header.Width > 0);
        Assert.True(first.Top == second.Top);
        Assert.True(third.Top > first.Top);
        Assert.True(first.Right <= panel.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
        Assert.True(second.Right <= panel.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
        Assert.True(third.Right <= panel.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
    }

    [Fact]
    public void Apply_ResizesHeaderToCurrentClientWidth()
    {
        using var panel = new Panel
        {
            Size = new Size(900, 500),
            Padding = new Padding(10),
            AutoScroll = true
        };
        var header = new Label
        {
            Tag = "ScrapePreviewHeader",
            Size = new Size(600, 28),
            Margin = new Padding(2, 8, 2, 4)
        };
        panel.Controls.Add(header);

        ScrapePreviewLayout.Apply(panel);

        Assert.Equal(
            panel.ClientSize.Width - panel.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - header.Margin.Horizontal,
            header.Width);
        Assert.Equal(0, panel.AutoScrollMinSize.Width);
    }

    private static Panel CreateCard() => new()
    {
        Size = new Size(240, 200),
        Margin = new Padding(6)
    };
}
