using LogLens.Core.Collections;

namespace LogLens.Core.Tests;

public class PanAccumulatorTests
{
    private const double Row = 24;

    [Fact]
    public void Dragging_the_content_up_shows_later_rows()
    {
        var pan = new PanAccumulator();

        Assert.Equal(3, pan.Add(-3 * Row, Row)); // finger moves up: scroll down the list
        Assert.Equal(-3, pan.Add(3 * Row, Row)); // finger moves down: scroll up
    }

    [Fact]
    public void Small_movements_add_up_instead_of_each_scrolling_a_row()
    {
        var pan = new PanAccumulator();
        var total = 0;

        // 24 movements of 3 px is 72 px: three rows of 24, not twenty-four.
        for (var i = 0; i < 24; i++)
        {
            total += pan.Add(-3, Row);
        }

        Assert.Equal(3, total);
    }

    [Fact]
    public void Movement_below_a_row_waits_and_is_not_lost()
    {
        var pan = new PanAccumulator();

        Assert.Equal(0, pan.Add(-16, Row));
        Assert.Equal(1, pan.Add(-16, Row)); // 32 px in all: one row, 8 px carried
        Assert.Equal(0, pan.Add(-8, Row));
        Assert.Equal(1, pan.Add(-8, Row));
    }

    [Fact]
    public void Reversing_drops_what_was_carried_so_the_list_answers_at_once()
    {
        var pan = new PanAccumulator();

        Assert.Equal(0, pan.Add(-20, Row)); // 20 px toward the next row
        Assert.Equal(-1, pan.Add(30, Row)); // not 20 px of the old direction to work off first
    }

    [Fact]
    public void Reset_forgets_the_carried_movement()
    {
        var pan = new PanAccumulator();
        pan.Add(-20, Row);

        pan.Reset();

        Assert.Equal(0, pan.Add(-10, Row));
    }

    [Theory]
    [InlineData(0.0, 24.0)]
    [InlineData(-10.0, 0.0)]
    [InlineData(-10.0, -24.0)]
    [InlineData(double.NaN, 24.0)]
    public void Nothing_to_scroll_for_a_zero_or_nonsense_movement(double translation, double rowHeight)
    {
        Assert.Equal(0, new PanAccumulator().Add(translation, rowHeight));
    }
}
