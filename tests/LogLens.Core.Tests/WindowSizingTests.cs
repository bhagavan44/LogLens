using LogLens.Core.Layout;

namespace LogLens.Core.Tests;

public class WindowSizingTests
{
    [Theory]
    [InlineData(1.0, 1280, 800)]
    [InlineData(1.5, 1920, 1200)]
    [InlineData(2.0, 2560, 1600)]
    public void The_window_opens_at_the_same_size_in_dips_at_any_scale(double scale, int width, int height)
    {
        var size = WindowSizing.Initial(scale, 5120, 2880);

        Assert.Equal(new PixelSize(width, height), size);
    }

    [Fact]
    public void The_window_never_opens_larger_than_the_work_area()
    {
        // A 1366 x 728 work area at 100 %: the preferred 1280 x 800 loses height.
        var size = WindowSizing.Initial(1.0, 1366, 728);

        Assert.Equal(new PixelSize(1280, 728), size);
    }

    [Fact]
    public void A_small_screen_at_a_high_scale_gets_the_whole_work_area()
    {
        // 1280 x 680 work area at 200 % is only 640 x 340 DIPs: smaller than the minimum, so the work area is the limit.
        var size = WindowSizing.Initial(2.0, 1280, 680);

        Assert.Equal(new PixelSize(1280, 680), size);
        Assert.Equal(size, WindowSizing.Minimum(2.0, 1280, 680));
    }

    [Theory]
    [InlineData(1.0, 640, 420)]
    [InlineData(1.25, 800, 525)]
    [InlineData(1.5, 960, 630)]
    [InlineData(2.0, 1280, 840)]
    public void The_minimum_is_stated_in_dips(double scale, int width, int height)
    {
        Assert.Equal(new PixelSize(width, height), WindowSizing.Minimum(scale, 5120, 2880));
    }

    [Fact]
    public void The_opening_size_is_never_below_the_minimum()
    {
        var minimum = WindowSizing.Minimum(1.5, 3840, 2160);
        var size = WindowSizing.Initial(1.5, 3840, 2160);

        Assert.True(size.Width >= minimum.Width);
        Assert.True(size.Height >= minimum.Height);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void A_nonsense_scale_counts_as_100_percent(double scale)
    {
        Assert.Equal(new PixelSize(1280, 800), WindowSizing.Initial(scale, 5120, 2880));
        Assert.Equal(new PixelSize(640, 420), WindowSizing.Minimum(scale, 5120, 2880));
    }
}

public class DialogSizingTests
{
    [Fact]
    public void A_dialog_keeps_the_size_it_wants_when_the_window_has_room()
    {
        Assert.Equal(720, DialogSizing.Fit(720, 1100, 280));
    }

    [Fact]
    public void A_dialog_shrinks_to_the_room_there_is()
    {
        Assert.Equal(560, DialogSizing.Fit(720, 560, 280));
    }

    [Fact]
    public void A_dialog_stops_shrinking_at_its_floor()
    {
        Assert.Equal(280, DialogSizing.Fit(720, 150, 280));
    }

    [Fact]
    public void A_floor_above_the_wanted_size_does_not_make_the_dialog_larger()
    {
        Assert.Equal(200, DialogSizing.Fit(200, 100, 280));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Unknown_room_leaves_the_wanted_size_alone(double available)
    {
        Assert.Equal(720, DialogSizing.Fit(720, available, 280));
    }
}
