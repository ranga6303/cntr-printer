namespace PrintManagement.Printing.Tests;

public class PageTests
{
    [Fact]
    public void SelectionPreservesFirstOccurrenceBeforeReversing()
    {
        var selection = new PageSelection(PageSelectionMode.CUSTOM, "5,1-6, 3", "2,4-5", PageParity.ODD, PageOrder.REVERSE);
        Assert.Equal(new[] { 3, 1 }, PageSelectionParser.Parse(selection, 6));
        Assert.Equal(new[] { 2, 4 }, PageSelectionParser.Parse(new(Parity: PageParity.EVEN), 5));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1-6")]
    [InlineData("2-1")]
    [InlineData("1,,2")]
    [InlineData("1-2-3")]
    [InlineData("")]
    [InlineData("1")]
    public void InvalidOrEmptySelection(string text) =>
        Assert.Throws<ArgumentException>(() => PageSelectionParser.Parse(new(PageSelectionMode.CUSTOM, text, "1"), 5));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(9)]
    [InlineData(16)]
    public void FitsWithoutOverlapOrDistortion(int n)
    {
        var command = new PrintCommand("a", "p", "file", PagesPerSheet: n);
        var placements = Enumerable.Range(0, n).Select(i =>
            PageLayoutCalculator.Calculate(new(1200, 1800, 300, 600), 144, 72, command, i)).ToArray();
        foreach (var p in placements)
        {
            Assert.Equal(p.Width, p.Height);
            Assert.InRange(p.X, 0, 1200 - p.Width);
            Assert.InRange(p.Y, 0, 1800 - p.Height);
            Assert.Single(placements, q => Math.Abs(q.X - p.X) < p.Width && Math.Abs(q.Y - p.Y) < p.Height);
        }
    }

    [Fact]
    public void ExactScalingCannotClip()
    {
        var command = new PrintCommand("a", "p", "file", Scaling: ScalingMode.ACTUAL_SIZE);
        var area = new PrintableArea(600, 600, 300, 300);
        Assert.Throws<ArgumentException>(() => PageLayoutCalculator.Calculate(area, 216, 72, command, 0));
        Assert.Equal(new Placement(75, 225, 450, 150), PageLayoutCalculator.Calculate(area, 216, 72,
            command with { Scaling = ScalingMode.CUSTOM_PERCENTAGE, ScalePercentage = 50 }, 0));
    }
}
