using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using LogLens.Core.Filtering;

namespace LogLens.ViewModels;

/// <summary>One line of the empty list: a filter in force, how much it hides, and a way to take just that one off.</summary>
public sealed partial class ActiveFilter(FilterKind kind, string label, Action remove) : ObservableObject
{
    public FilterKind Kind { get; } = kind;

    /// <summary>"Hidden levels: VRB, DBG", "Query: …".</summary>
    public string Label { get; } = label;

    /// <summary>The Remove button's screen-reader name: the buttons all read "Remove".</summary>
    public string RemoveName => $"Remove filter: {Label}";

    /// <summary>"hides 1,234 events"; empty until counted, and when counting would take too long.</summary>
    [ObservableProperty]
    public partial string CountText { get; private set; } = string.Empty;

    public void Remove() => remove();

    internal void SetHidden(int? hidden) => CountText = hidden is { } n
        ? string.Create(CultureInfo.InvariantCulture, $"hides {n:N0} {(n == 1 ? "event" : "events")}")
        : string.Empty;
}
