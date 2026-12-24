using LogLens.Core.Collections;

namespace LogLens.Core.Tests;

public sealed class WrapLayoutTests
{
    [Fact]
    public void Items_that_fit_stay_on_one_line()
    {
        var (slots, width, height) = WrapLayout.Arrange([(40, 20), (60, 30)], 200, 8, 6);

        Assert.Equal([new WrapSlot(0, 0, 40, 30), new WrapSlot(48, 0, 60, 30)], slots);
        Assert.Equal(108, width);
        Assert.Equal(30, height);
    }

    [Fact]
    public void An_item_that_does_not_fit_starts_the_next_line()
    {
        var (slots, width, height) = WrapLayout.Arrange([(40, 20), (60, 30), (50, 20)], 110, 8, 6);

        Assert.Equal(new WrapSlot(0, 36, 50, 20), slots[2]);
        Assert.Equal(108, width);
        Assert.Equal(56, height);
    }

    [Fact]
    public void Nothing_reaches_past_the_available_width_however_narrow()
    {
        (double, double)[] items = [(120, 30), (160, 32), (80, 30), (400, 30), (60, 30)];

        foreach (var available in new double[] { 50, 130, 300, 1280 })
        {
            var (slots, width, _) = WrapLayout.Arrange(items, available, 8, 6);

            Assert.All(slots, s => Assert.True(s.X >= 0 && s.X + s.Width <= available, $"{s} past {available}"));
            Assert.True(width <= available);
        }
    }

    [Fact]
    public void A_collapsed_item_takes_no_space()
    {
        var (slots, width, height) = WrapLayout.Arrange([(40, 20), (0, 0), (60, 20)], 108, 8, 6);

        Assert.Equal(48, slots[2].X);
        Assert.Equal(0, slots[2].Y);
        Assert.Equal(108, width);
        Assert.Equal(20, height);
    }

    [Fact]
    public void Arranging_in_the_measured_width_gives_the_same_lines()
    {
        (double, double)[] items = [(41.333, 20), (60.667, 20), (50, 20)];
        var measured = WrapLayout.Arrange(items, 120, 8, 6);

        var arranged = WrapLayout.Arrange(items, measured.Width - 0.3, 8, 6);

        Assert.Equal(measured.Slots.Select(s => s.Y), arranged.Slots.Select(s => s.Y));
    }

    [Fact]
    public void Nothing_to_place_takes_no_room()
    {
        var (slots, width, height) = WrapLayout.Arrange([(0, 0)], 100, 8, 6);

        Assert.Single(slots);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }
}
