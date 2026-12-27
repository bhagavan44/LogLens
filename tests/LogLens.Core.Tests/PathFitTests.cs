using LogLens.Core.Layout;

namespace LogLens.Core.Tests;

public sealed class PathFitTests
{
    [Theory]
    [InlineData(100, 0)] // all of it fits, without the button
    [InlineData(99, 2)] // hiding one makes room for the button only
    [InlineData(50, 3)]
    [InlineData(1, 3)] // the current folder stays
    public void The_first_parts_give_way_and_the_last_one_stays(double available, int hidden)
        => Assert.Equal(hidden, PathFit.HiddenParts([20, 20, 30, 30], hiddenButton: 25, available));

    [Fact]
    public void No_path_hides_nothing() => Assert.Equal(0, PathFit.HiddenParts([], 25, 0));
}
