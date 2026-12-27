using LogLens.Core.Layout;

namespace LogLens.Core.Tests;

public sealed class TabDragTests
{
    [Theory]
    [InlineData(0, 50, 0)] // where it was picked up
    [InlineData(0, 149, 0)] // not yet past the middle of the neighbour
    [InlineData(0, 151, 1)]
    [InlineData(0, 260, 2)]
    [InlineData(0, 5000, 2)] // past the last tab
    [InlineData(2, 149, 1)]
    [InlineData(2, 40, 0)]
    [InlineData(2, -80, 0)] // before the first tab
    public void A_tab_passes_its_neighbours_at_their_middle(int dragged, double pointer, int expected)
        => Assert.Equal(expected, TabDrag.Target([100, 100, 100], dragged, pointer));

    [Theory]
    [InlineData(80, 240)]
    [InlineData(240, 80)]
    [InlineData(100, 101)]
    public void Tabs_of_different_widths_do_not_swap_back_under_a_pointer_that_stays(double dragged, double other)
    {
        for (var pointer = 0; pointer < dragged + other; pointer++)
        {
            if (TabDrag.Target([dragged, other], 0, pointer) == 1)
            {
                Assert.Equal(1, TabDrag.Target([other, dragged], 1, pointer));
            }

            if (TabDrag.Target([other, dragged], 1, pointer) == 0)
            {
                Assert.Equal(0, TabDrag.Target([dragged, other], 0, pointer));
            }
        }
    }

    [Fact]
    public void A_tab_alone_stays() => Assert.Equal(0, TabDrag.Target([100], 0, 900));
}
