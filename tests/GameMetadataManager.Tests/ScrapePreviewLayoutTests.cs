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
        Assert.True(first.Right <= panel.ClientSize.Width - panel.Padding.Right);
        Assert.True(second.Right <= panel.ClientSize.Width - panel.Padding.Right);
        Assert.True(third.Right <= panel.ClientSize.Width - panel.Padding.Right);
    }

    [Fact]
    public void Apply_FitsFiveCardsWithoutReservingAnExtraScrollbarLane()
    {
        using var panel = new Panel
        {
            // 1280px client width minus 20px padding leaves exactly 1260px.
            // Five 240px cards with 6px margins on each side need 1260px.
            Size = new Size(1280, 520),
            Padding = new Padding(10),
            AutoScroll = true
        };
        var cards = Enumerable.Range(0, 6).Select(_ => CreateCard()).ToArray();
        panel.Controls.AddRange(cards);

        ScrapePreviewLayout.Apply(panel);

        Assert.All(cards.Take(5), card => Assert.Equal(cards[0].Top, card.Top));
        Assert.True(cards[5].Top > cards[0].Top);
        Assert.Equal(0, panel.AutoScrollMinSize.Width);
        Assert.True(cards[4].Right <= panel.ClientSize.Width - panel.Padding.Right);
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
            panel.ClientSize.Width - panel.Padding.Horizontal - header.Margin.Horizontal,
            header.Width);
        Assert.Equal(0, panel.AutoScrollMinSize.Width);
    }

    private static Panel CreateCard() => new()
    {
        Size = new Size(240, 200),
        Margin = new Padding(6)
    };
}
