using LogLens.Core.Collections;

namespace LogLens.Core.Tests;

public class WheelAccumulatorTests
{
    [Fact]
    public void A_classic_notch_scrolls_three_rows_in_the_wheel_direction()
    {
        var wheel = new WheelAccumulator();

        Assert.Equal(3, wheel.Add(-120)); // toward the user: down the list
        Assert.Equal(-3, wheel.Add(120)); // away from the user: up
    }

    [Fact]
    public void Several_notches_in_one_event_scroll_that_many_rows()
    {
        Assert.Equal(6, new WheelAccumulator().Add(-240));
    }

    [Fact]
    public void Small_deltas_add_up_instead_of_each_scrolling_a_row()
    {
        var wheel = new WheelAccumulator();
        var total = 0;

        // 12 events of 10 units is 120 units: one notch, so three rows, not twelve.
        for (var i = 0; i < 12; i++)
        {
            total += wheel.Add(-10);
        }

        Assert.Equal(3, total);
    }

    [Fact]
    public void Movement_below_a_row_waits_and_is_not_lost()
    {
        var wheel = new WheelAccumulator();

        Assert.Equal(0, wheel.Add(-20)); // half a row
        Assert.Equal(1, wheel.Add(-20)); // the second half arrives
        Assert.Equal(0, wheel.Add(-20));
    }

    [Fact]
    public void A_fraction_carries_over_after_whole_rows_are_taken()
    {
        var wheel = new WheelAccumulator();

        Assert.Equal(1, wheel.Add(-50)); // 1.25 rows: one now, a quarter kept
        Assert.Equal(1, wheel.Add(-30)); // 0.25 + 0.75 = one more
    }

    [Fact]
    public void Reversing_direction_drops_what_was_left_over()
    {
        var wheel = new WheelAccumulator();
        Assert.Equal(0, wheel.Add(-30)); // three quarters of a row down

        // Without the reset this would net to nothing, so the first upward event would not move the list.
        Assert.Equal(-1, wheel.Add(40));
    }

    [Fact]
    public void Reset_forgets_the_carried_movement()
    {
        var wheel = new WheelAccumulator();
        wheel.Add(-30);

        wheel.Reset();

        Assert.Equal(0, wheel.Add(-30));
    }

    [Fact]
    public void A_zero_delta_changes_nothing()
    {
        var wheel = new WheelAccumulator();
        wheel.Add(-30);

        Assert.Equal(0, wheel.Add(0));
        Assert.Equal(1, wheel.Add(-20));
    }

    [Fact]
    public void Parts_of_a_unit_add_up_and_what_is_no_number_is_ignored()
    {
        var wheel = new WheelAccumulator();
        var total = 0;
        for (var i = 0; i < 16; i++)
        {
            total += wheel.Add(-7.5);
            total += wheel.Add(double.NaN);
            total += wheel.Add(double.PositiveInfinity);
        }

        Assert.Equal(3, total);
    }

    [Fact]
    public void Extreme_deltas_do_not_overflow()
    {
        var wheel = new WheelAccumulator();

        Assert.True(wheel.Add(int.MinValue) > 0);
        Assert.True(wheel.Add(int.MaxValue) < 0);
    }
}
