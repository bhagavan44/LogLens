namespace LogLens.Core.Collections;

/// <summary>
/// Turns mouse-wheel deltas into whole rows to scroll. A classic wheel sends 120 units a notch, but precision wheels and touchpads send many
/// small deltas (10, 30, …) as the finger moves. Rounding each of those on its own would scroll a full row per event and race through the
/// list, so the fraction left over from one event is carried into the next. Pure maths, unit-tested; the controls only feed it deltas.
/// </summary>
public sealed class WheelAccumulator
{
    /// <summary>Wheel units in one notch of a classic wheel.</summary>
    public const int NotchDelta = 120;

    /// <summary>Rows a notch scrolls, like a text editor.</summary>
    public const int RowsPerNotch = 3;

    private double _pending;

    /// <summary>
    /// Adds one wheel event and returns the whole rows to scroll now: positive scrolls down, negative up, 0 while the movement is still less
    /// than a row. Turning the wheel the other way drops what was left over, so a reversal responds at once.
    /// </summary>
    /// <param name="delta">The event's wheel delta; positive is away from the user (up). Not always whole: platforms that count in lines report parts of one.</param>
    public int Add(double delta)
    {
        if (delta == 0 || !double.IsFinite(delta))
        {
            return 0;
        }

        var rows = -delta * RowsPerNotch / NotchDelta; // multiply first: 90 / 120 is exact, 30 / 120 * 3 may not be
        if (Math.Sign(_pending) == -Math.Sign(rows))
        {
            _pending = 0;
        }

        _pending += rows;
        var whole = (int)Math.Truncate(_pending);
        _pending -= whole;
        return whole;
    }

    /// <summary>Forgets the movement carried over, for example when the list hit its first or last row.</summary>
    public void Reset() => _pending = 0;
}
