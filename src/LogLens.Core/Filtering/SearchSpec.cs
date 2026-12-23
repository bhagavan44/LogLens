using System.Text.RegularExpressions;
using LogLens.Core.Models;

namespace LogLens.Core.Filtering;

/// <summary>What the user typed into the find bar and its option toggles (FR-S3).</summary>
public sealed record SearchSpec(string Text, bool MatchCase = false, bool WholeWord = false, bool UseRegex = false, bool IncludeException = true)
{
    public bool IsEmpty => string.IsNullOrEmpty(Text);

    /// <summary>Compiles the spec. Returns null when the text is empty, or with <paramref name="error"/> set when the regular expression is invalid.</summary>
    public SearchMatcher? TryCompile(out string? error)
    {
        error = null;
        if (IsEmpty)
        {
            return null;
        }

        try
        {
            return new SearchMatcher(this);
        }
        catch (ArgumentException ex)
        {
            error = ex.Message.Split('\n')[0].Trim();
            return null;
        }
    }
}

/// <summary>Matches events and finds the matching ranges inside a piece of text (for highlighting). Thread-safe.</summary>
public sealed class SearchMatcher
{
    private const int MaxHighlights = 64;

    private readonly SearchSpec _spec;
    private readonly UserRegex? _regex;
    private readonly string _text;
    private readonly StringComparison _comparison;
    private readonly bool _includeException;

    internal SearchMatcher(SearchSpec spec)
    {
        _spec = spec;
        _text = spec.Text;
        _includeException = spec.IncludeException;
        _comparison = spec.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

        if (spec.UseRegex || spec.WholeWord)
        {
            var pattern = spec.UseRegex ? spec.Text : Regex.Escape(spec.Text);
            if (spec.WholeWord)
            {
                pattern = $@"(?<!\w)(?:{pattern})(?!\w)";
            }

            var options = RegexOptions.CultureInvariant | RegexOptions.Compiled;
            if (!spec.MatchCase)
            {
                options |= RegexOptions.IgnoreCase;
            }

            _regex = UserRegex.Create(pattern, options);
        }
    }

    /// <summary>A matcher for the same text that shares nothing with this one, its regular expression's timeout count included.</summary>
    internal SearchMatcher Copy() => new(_spec);

    /// <summary>The regular expression timed out too often on this log and no longer matches anything (NFR-10).</summary>
    public bool TooSlow => _regex?.TooSlow == true;

    public bool IsMatch(LogEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return Matches(e.Message) || (_includeException && e.Exception is { } exception && Matches(exception));
    }

    public bool Matches(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _regex is null ? text.Contains(_text, _comparison) : _regex.IsMatch(text);
    }

    /// <summary>Non-empty ranges of <paramref name="text"/> that match (at most 64), for highlighting.</summary>
    public IReadOnlyList<(int Start, int Length)> FindRanges(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var ranges = new List<(int, int)>();
        try
        {
            if (_regex is null)
            {
                var from = 0;
                while (ranges.Count < MaxHighlights && from <= text.Length - _text.Length)
                {
                    var at = text.IndexOf(_text, from, _comparison);
                    if (at < 0)
                    {
                        break;
                    }

                    ranges.Add((at, _text.Length));
                    from = at + Math.Max(1, _text.Length);
                }
            }
            else if (!_regex.TooSlow)
            {
                foreach (Match m in _regex.Regex.Matches(text))
                {
                    if (m.Length > 0)
                    {
                        ranges.Add((m.Index, m.Length));
                        if (ranges.Count >= MaxHighlights)
                        {
                            break;
                        }
                    }
                }
            }
        }
        catch (RegexMatchTimeoutException)
        {
            _regex?.NoteTimeout(); // highlight nothing rather than hang
            ranges.Clear();
        }

        return ranges;
    }
}
