using System.Text.RegularExpressions;

namespace LogLens.Core.Streaming;

/// <summary>A file in the log folder that might be the successor of the one being followed.</summary>
public readonly record struct RollCandidate(string Name, DateTime CreatedUtc);

/// <summary>
/// Recognises the files of a rolling log (<c>log20261113.txt</c> → <c>log20261114.txt</c>, <c>app-001.log</c> → <c>app-002.log</c>) so a
/// tail can follow the log to its next file (FR-T3).
/// </summary>
public static class RollPattern
{
    // What may follow a date: the number of a size roll or a time of day (log20261113_001, log-2026-11-13T09).
    private const string Sequence = "(?:[-_.T][0-9]+)*";

    // A run of six digits or more is a date stamp (yyyyMMdd, yyyyMMddHH …) rather than part of a name like "api2".
    private static readonly Regex DateStamp = new("[0-9]{6,}", RegexOptions.CultureInvariant);

    // 2026-11-13, 2026-11 or 13-11-2026, also with '.' or '_'.
    private static readonly Regex SeparatedDate = new(
        @"(?<![0-9])(?:[0-9]{4}([-_.])[0-9]{1,2}(?:\1[0-9]{1,2})?|[0-9]{1,2}([-_.])[0-9]{1,2}\2[0-9]{4})(?![0-9])", RegexOptions.CultureInvariant);

    // A counter stands apart from the name or has at least three digits. A short number joined to a word is part of the name: server1.log and
    // server2.log are the logs of two servers, not one log that rolled.
    private static readonly Regex Counter = new("(?:(?<=^|[-_.])[0-9]+|[0-9]{3,})(?![0-9])", RegexOptions.CultureInvariant);

    private static readonly Regex LeadingSequence = new("^" + Sequence, RegexOptions.CultureInvariant);

    /// <summary>
    /// Matches the names of the files that belong to the same rolling log as <paramref name="fileName"/>: only the date, the number of a size
    /// roll or the counter may differ, all other text is the same. So <c>log-20261113.txt</c> goes with <c>log-20261114.txt</c> and
    /// <c>log-20261113_001.txt</c>, but not with <c>log-errors-20261113.txt</c>, which is another log in the same folder.
    /// Null when the name has no date or counter (a log such as <c>app.log</c> that is rotated by renaming is handled by truncation detection
    /// instead).
    /// </summary>
    public static Regex? FromFileName(string fileName, bool caseSensitive = false)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        var extension = Path.GetExtension(fileName);
        var stem = fileName[..^extension.Length];

        string varying;
        var isDate = true;
        var stamp = SeparatedDate.Match(stem); // first: the time in log-2026-11-13-090000.txt has six digits too
        if (stamp.Success)
        {
            varying = string.Concat(stamp.Value.Split('-', '_', '.').Select((part, i) =>
                (i == 0 ? string.Empty : "[-_.]") + (part.Length == 4 ? "[0-9]{4}" : "[0-9]{1,2}")));
        }
        else if ((stamp = DateStamp.Match(stem)).Success)
        {
            varying = $"[0-9]{{{stamp.Length}}}";
        }
        else if (Counter.Matches(stem).LastOrDefault() is { } counter)
        {
            stamp = counter;
            isDate = false;
            varying = "[0-9]+"; // app-9.log is followed by app-10.log
        }
        else
        {
            return null;
        }

        var rest = stem[(stamp.Index + stamp.Length)..];
        if (isDate)
        {
            varying += Sequence;
            rest = rest[LeadingSequence.Match(rest).Length..];
        }

        return new Regex(
            $@"\A{Regex.Escape(stem[..stamp.Index])}{varying}{Regex.Escape(rest + extension)}\z",
            RegexOptions.CultureInvariant | (caseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase));
    }

    /// <summary>Case-insensitive match supporting <c>*</c> (any run of characters) and <c>?</c> (one character).</summary>
    public static bool Matches(string pattern, string fileName) => Match(pattern, 0, fileName, 0);

    /// <summary>
    /// The file to switch to, or null to stay. A candidate must match the pattern (<see cref="FromFileName"/>) and sort after the current name
    /// (date-stamped rolls sort ascending). If none does, a file created after the current one is taken: a counter started again.
    /// </summary>
    /// <param name="known">
    /// Null the first time a tail looks: of the files that are there already the latest is taken, so that following an old log doesn't read
    /// everything written since. After that, the files that were there then and those read so far, with their creation times: every other file
    /// is new and is taken in its turn, so none is skipped, and a known one only when it was created again.
    /// </param>
    public static string? PickSuccessor(Regex pattern, string currentName, DateTime currentCreatedUtc, IEnumerable<RollCandidate> candidates,
        IReadOnlyDictionary<string, DateTime>? known = null, bool caseSensitive = false)
    {
        var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var wanted = known is null ? 1 : -1; // the greatest or the smallest of the later ones
        string? byName = null;
        RollCandidate? byAge = null;
        foreach (var c in candidates)
        {
            if (string.Equals(c.Name, currentName, comparison) || !pattern.IsMatch(c.Name))
            {
                continue;
            }

            var isNewer = c.CreatedUtc > currentCreatedUtc;
            if (known is not null && known.TryGetValue(c.Name, out var knownCreatedUtc) && (!isNewer || c.CreatedUtc <= knownCreatedUtc))
            {
                continue;
            }

            if (string.Compare(c.Name, currentName, comparison) > 0)
            {
                if (byName is null || Math.Sign(string.Compare(c.Name, byName, comparison)) == wanted)
                {
                    byName = c.Name;
                }
            }
            else if (isNewer && (byAge is null || c.CreatedUtc.CompareTo(byAge.Value.CreatedUtc) == wanted))
            {
                byAge = c;
            }
        }

        return byName ?? byAge?.Name;
    }

    private static bool Match(string pattern, int p, string text, int t)
    {
        while (p < pattern.Length)
        {
            var c = pattern[p];
            if (c == '*')
            {
                while (p < pattern.Length && pattern[p] == '*')
                {
                    p++;
                }

                if (p == pattern.Length)
                {
                    return true;
                }

                for (var i = t; i <= text.Length; i++)
                {
                    if (Match(pattern, p, text, i))
                    {
                        return true;
                    }
                }

                return false;
            }

            if (t >= text.Length || (c != '?' && !SameCharacter(c, text[t])))
            {
                return false;
            }

            p++;
            t++;
        }

        return t == text.Length;
    }

    private static bool SameCharacter(char left, char right)
        => left == right || char.ToUpperInvariant(left) == char.ToUpperInvariant(right);
}
