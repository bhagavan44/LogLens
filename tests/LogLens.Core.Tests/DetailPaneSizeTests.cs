using LogLens.Core.Collections;

namespace LogLens.Core.Tests;

public sealed class DetailPaneSizeTests
{
    [Theory]
    [InlineData(1280, 512)]  // two fifths
    [InlineData(500, 280)]   // never under its minimum
    [InlineData(2560, 640)]  // nor, by itself, over its maximum
    public void Left_alone_it_takes_two_fifths_of_the_window(double available, double expected)
        => Assert.Equal(expected, DetailPaneSize.Width(null, available));

    [Theory]
    [InlineData(400, 1280, 400)]
    [InlineData(900, 2560, 900)]   // a chosen width may pass the automatic maximum
    [InlineData(900, 1000, 680)]   // but leaves the list its room
    [InlineData(100, 1280, 280)]
    [InlineData(600, 500, 280)]    // a window with no room for both keeps the pane at its minimum
    public void A_chosen_width_is_kept_as_far_as_the_window_allows(double chosen, double available, double expected)
        => Assert.Equal(expected, DetailPaneSize.Width(chosen, available));
}
