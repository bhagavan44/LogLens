namespace LogLens.Core.Collections;

/// <summary>
/// Turns a touch or pen drag into whole rows to scroll. The drag arrives as many small pixel movements, so the part of a row that has not
/// yet been scrolled is carried into the next movement; the list then follows the finger without jumping a row per event. The same maths as
/// <see cref="WheelAccumulator"/>, but in device-independent pixels instead of wheel units. Pure maths, unit-tested.
/// </summary>
public sealed class PanAccumulator
{
    private double _pending;

    /// <summary>
    /// Adds one movement and returns the whole rows to scroll now: positive scrolls down the list, negative up, 0 while the movement is
    /// still less than a row. Dragging the content up (the finger moving up) shows later rows, so the sign is the opposite of the drag's.
    /// Moving the other way drops what was left over, so a reversal responds at once.
    /// </summary>
    /// <param name="translationY">How far the finger moved since the last event, in pixels; positive is down.</param>
    /// <param name="rowHeight">Height of one row, in the same pixels.</param>
    public int Add(double translationY, double rowHeight)
    {
        if (translationY == 0 || rowHeight <= 0 || double.IsNaN(translationY))
        {
            return 0;
        }

        // Carried in pixels, not rows: sums of fractions such as 8 / 24 fall a hair short of a whole row, sums of pixels do not.
        var movement = -translationY;
        if (Math.Sign(_pending) == -Math.Sign(movement))
        {
            _pending = 0;
        }

        _pending += movement;
        var whole = (int)Math.Truncate(_pending / rowHeight);
        _pending -= whole * rowHeight;
        return whole;
    }

    /// <summary>Forgets the movement carried over: a new drag began, or the list hit its first or last row.</summary>
    public void Reset() => _pending = 0;
}
