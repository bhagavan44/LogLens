namespace LogLens.ViewModels;

/// <summary>How the live state next to the Tail button is coloured. The text always says the state too (UX-5).</summary>
public enum TailTone
{
    /// <summary>Nothing to flag: not following, or still loading.</summary>
    None,

    /// <summary>Following the file and up to date.</summary>
    Live,

    /// <summary>Following, but not showing new events right now: paused, waiting for the file, or reconnecting.</summary>
    Attention,
}
