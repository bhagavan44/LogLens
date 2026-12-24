using System.Collections.ObjectModel;
using System.Globalization;
using LogLens.Core.Filtering;

namespace LogLens.ViewModels;

/// <summary>The empty list: when the filters leave nothing, which ones are on, what each hides, and removing them one at a time.</summary>
public sealed partial class LogViewModel
{
    private CancellationTokenSource? _countCancellation;
    private bool _countPending;
    private Task _lastCount = Task.CompletedTask;
    private FilterSpec? _listedSpec;

    /// <summary>The filters in force while <see cref="ShowNoMatches"/>; empty otherwise.</summary>
    public ObservableCollection<ActiveFilter> NoMatchFilters { get; } = [];

    /// <summary>The longest the hidden-event counts may take, the filter target of NFR-4; past it they are left out.</summary>
    internal TimeSpan CountBudget { get; set; } = TimeSpan.FromMilliseconds(300);

    /// <summary>The list or the filters changed: keep the empty list's lines and counts in step.</summary>
    private void RefreshNoMatches()
    {
        OnPropertyChanged(nameof(ShowNoMatches));
        if (!ShowNoMatches || _appliedSpec is not { } spec)
        {
            _countCancellation?.Cancel();
            _countPending = false;
            _listedSpec = null;
            NoMatchFilters.Clear();
            return;
        }

        if (ReferenceEquals(spec, _listedSpec))
        {
            ScheduleCount(spec, AnalysisThrottle); // events arrived; the filters are the same
            return;
        }

        _listedSpec = spec;
        NoMatchFilters.Clear();
        foreach (var condition in spec.Conditions().OrderBy(c => c.Kind))
        {
            NoMatchFilters.Add(Describe(spec, condition));
        }

        ScheduleCount(spec, TimeSpan.Zero);
    }

    private ActiveFilter Describe(FilterSpec spec, FilterCondition condition)
    {
        var (label, remove) = condition.Kind switch
        {
            FilterKind.Levels => (
                "Hidden levels: " + string.Join(", ", LevelToggles.Where(t => !LevelMask.Allows(spec.Levels, t.Level)).Select(t => t.Label)),
                (Action)ShowAllLevels),
            FilterKind.Query => ($"Query: {spec.Query!.Text}", RemoveQuery),
            FilterKind.Time => ($"Time: {Short(spec.Time.From)} – {Short(spec.Time.To)}", ClearTime),
            FilterKind.Pin => ($"Only: {condition.Group!.Label}", ClearPin),
            FilterKind.HiddenGroup => ($"Hidden: {condition.Group!.Label}", () => RemoveHiddenGroup(condition.Group!)),
            FilterKind.HideRules => (
                "Hide rules: " + string.Join(", ", UsableHideRules.Where(r => spec.Hide.Any(h => h.Text == r.Query)).Select(r => r.Label)),
                () => { HideRulesOn = false; }),
            _ => (string.Create(CultureInfo.InvariantCulture, $"Only matches: \"{SearchText}\""), () => { OnlyMatches = false; }),
        };

        return new ActiveFilter(condition.Kind, label, remove);
    }

    /// <summary>Switches every level back on.</summary>
    private void ShowAllLevels()
    {
        foreach (var t in LevelToggles)
        {
            t.SetSilently(true);
        }

        SyncPresetFromToggles();
        QueueApply();
    }

    private void RemoveQuery()
    {
        QueryText = string.Empty;
        ApplyQueryNow(); // a click, not typing: no pause
    }

    private void RemoveHiddenGroup(EventPin group)
    {
        if (_hiddenGroups.Remove(group))
        {
            OnHiddenGroupsChanged();
        }
    }

    private void ScheduleCount(FilterSpec spec, TimeSpan delay)
    {
        if (delay > TimeSpan.Zero && _countPending)
        {
            return;
        }

        _countCancellation?.Cancel();
        var cancellation = _countCancellation = new CancellationTokenSource();
        _countPending = true;
        _lastCount = CountHiddenAsync(spec, delay, cancellation.Token);
    }

    private async Task CountHiddenAsync(FilterSpec spec, TimeSpan delay, CancellationToken token)
    {
        try
        {
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, token);
            }

            _countPending = false;
            token.ThrowIfCancellationRequested();

            var events = Document.Events;
            var conditions = spec.WithOwnExpressions().Conditions().OrderBy(c => c.Kind).ToArray();
            var budget = CountBudget;
            int[]? hidden;
            BeginPass(); // the document must not change under the worker
            try
            {
                hidden = await Task.Run(() => FilterBreakdown.CountHidden(events, conditions, budget, token), token);

                // Still inside the pass: batches held back run when it ends, and they may replace the lines.
                if (!token.IsCancellationRequested && ReferenceEquals(spec, _listedSpec) && NoMatchFilters.Count == conditions.Length)
                {
                    for (var i = 0; i < conditions.Length; i++)
                    {
                        NoMatchFilters[i].SetHidden(hidden?[i]);
                    }
                }
            }
            finally
            {
                EndPass();
            }
        }
        catch (OperationCanceledException)
        {
            // superseded by a newer count
        }
    }
}
