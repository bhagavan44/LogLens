using LogLens.Core.Filtering;
using LogLens.Core.Models;

namespace LogLens.Core.Tests;

public sealed class FilterConditionTests
{
    private static readonly LogEvent[] Events = TestDocuments.Synthetic(2_000);

    private static FilterSpec Everything()
    {
        Assert.True(QueryParser.TryParse("@m contains 'order 1'", out var query, out _));
        Assert.True(QueryParser.TryParse("@l = 'Verbose'", out var rule, out _));
        return new FilterSpec
        {
            Levels = LevelMask.With(LevelMask.All, LogLevel.Debug, false),
            Time = new TimeRange(new DateTime(2026, 11, 13, 8, 1, 0), null),
            Query = query,
            OnlyMatching = new SearchSpec("customer 1").TryCompile(out _),
            Pin = EventPin.Like(Events[0]),
            Exclude = [EventPin.ForMessage("nothing like this")],
            Hide = [rule!],
        };
    }

    [Fact]
    public void Every_filter_has_a_condition_and_together_they_are_the_predicate()
    {
        var spec = Everything();
        var conditions = spec.Conditions();
        var predicate = spec.BuildPredicate()!;

        Assert.Equal(Enum.GetValues<FilterKind>().Order(), conditions.Select(c => c.Kind).Order());
        Assert.All(Events, e => Assert.Equal(conditions.All(c => c.Keeps(e)), predicate(e)));
    }

    [Fact]
    public void Nothing_filtering_has_no_conditions()
    {
        Assert.Empty(new FilterSpec().Conditions());
        Assert.Null(new FilterSpec().BuildPredicate());
    }

    [Fact]
    public void Each_filter_is_counted_on_its_own()
    {
        var conditions = Everything().Conditions();

        var hidden = FilterBreakdown.CountHidden(Events, conditions, TimeSpan.FromMinutes(1));

        Assert.Equal(conditions.Select(c => Events.Count(e => !c.Keeps(e))), hidden);
    }

    [Fact]
    public void Counting_past_its_budget_gives_nothing()
        => Assert.Null(FilterBreakdown.CountHidden(Events, Everything().Conditions(), TimeSpan.FromTicks(-1)));

    [Fact]
    public void Counting_uses_its_own_regular_expressions()
    {
        Assert.True(QueryParser.TryParse("@m matches 'Order'", out var query, out _));
        var spec = new FilterSpec { Query = query, OnlyMatching = new SearchSpec("Ord.r", UseRegex: true).TryCompile(out _) };

        var copy = spec.WithOwnExpressions();

        Assert.NotSame(spec.Query, copy.Query);
        Assert.NotSame(spec.OnlyMatching, copy.OnlyMatching);
        Assert.Equal(spec.Query!.Text, copy.Query!.Text);
        Assert.All(Events.Take(50), e => Assert.Equal(spec.BuildPredicate()!(e), copy.BuildPredicate()!(e)));
    }
}
