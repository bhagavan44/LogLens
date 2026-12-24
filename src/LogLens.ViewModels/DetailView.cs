namespace LogLens.ViewModels;

/// <summary>The views of the detail pane (FR-D1 … FR-D5, FR-X1, FR-N1).</summary>
public enum DetailView
{
    /// <summary>The active event: message, exception, properties and raw text in one scroll.</summary>
    Event,

    /// <summary>Statistics of the listed events.</summary>
    Statistics,

    /// <summary>The bookmarks of this log.</summary>
    Bookmarks,
}
