using LogLens.Core.Models;

namespace LogLens.Core.Filtering;

/// <summary>One line of the query bar's suggestion list.</summary>
/// <param name="Text">What is written into the query.</param>
/// <param name="Description">What it means, shown beside it and read by a screen reader; empty for values.</param>
public sealed record QuerySuggestion(string Text, string Description = "");

/// <summary>
/// What can follow at the caret of a half-written query (FR-S4): fields, then the operators that suit the field, then values, then
/// <c>and</c> / <c>or</c>.
/// </summary>
public sealed class QueryCompletion
{
    /// <summary>The most values offered for one field.</summary>
    public const int MaxValues = 10;

    private static readonly QueryCompletion Nothing = new(0, 0, [], spaceAfter: false);

    private readonly bool _spaceAfter;

    private QueryCompletion(int start, int length, IReadOnlyList<QuerySuggestion> items, bool spaceAfter)
    {
        Start = start;
        Length = length;
        Items = items;
        _spaceAfter = spaceAfter;
    }

    /// <summary>Where the word a suggestion replaces starts.</summary>
    public int Start { get; }

    public int Length { get; }

    public IReadOnlyList<QuerySuggestion> Items { get; }

    private enum State
    {
        Term, Operator, NegatedOperator, Value, ListOpen, ListValue, ListNext, AfterTerm,
        ExistsOpen, ExistsField, ExistsClose, NameOpen, Name, NameClose,
    }

    private enum Field { Level, Time, Text, Property }

    /// <summary>Puts <paramref name="item"/> into <paramref name="query"/> in place of the word at the caret.</summary>
    /// <returns>The new query and where the caret goes.</returns>
    public (string Text, int Caret) Apply(string query, QuerySuggestion item)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(item);
        var before = query[..Math.Min(Start, query.Length)];
        var after = query[Math.Min(Start + Length, query.Length)..];
        if (after.Length > 0 && item.Text.Length > 1 && after[0] is ')' or ']' && item.Text[^1] == after[0])
        {
            after = after[1..]; // the suggestion brings its own closing bracket
        }

        var insert = before.Length > 0 && before[^1] is '=' or '<' or '>' ? " " + item.Text : item.Text;
        var caret = before.Length + insert.Length;

        if (_spaceAfter && !item.Text.EndsWith('(') && !item.Text.EndsWith('['))
        {
            if (after.Length == 0 || !(char.IsWhiteSpace(after[0]) || after[0] is ')' or ']' or ','))
            {
                insert += " ";
                caret++;
            }
            else if (char.IsWhiteSpace(after[0]))
            {
                caret++;
            }
        }

        return (before + insert + after, caret);
    }

    /// <summary>The suggestions for <paramref name="text"/> with the caret at <paramref name="caret"/>.</summary>
    /// <param name="vocabulary">The properties seen in the log; null before they have been read.</param>
    /// <param name="structured">The log's format has message templates, so <c>@mt</c> is offered.</param>
    /// <param name="requested">The list was asked for, so an empty query box gets one too.</param>
    public static QueryCompletion At(string text, int caret, QueryVocabulary? vocabulary = null, bool structured = false, bool requested = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        caret = Math.Clamp(caret, 0, text.Length);
        if (!requested && string.IsNullOrWhiteSpace(text))
        {
            return Nothing;
        }

        var (start, end) = WordAt(text, caret);
        var partial = text[start..caret];
        if (partial is "=" or "!=" or "<" or "<=" or ">" or ">=" or "==" or "<>")
        {
            (start, end, partial) = (caret, caret, string.Empty); // the operator is written: its value comes next
        }
        else if (partial.Length == 0 && caret > 0 && !(char.IsWhiteSpace(text[caret - 1]) || text[caret - 1] is '(' or '[' or ',' or '=' or '<' or '>'))
        {
            return Nothing; // straight after a finished word or value: wait for the space
        }

        if (QueryParser.TryTokenize(text[..start]) is not { } tokens || Walk(tokens) is not { } position)
        {
            return Nothing;
        }

        // An ordinary word is the start of a text search, not a field waiting for an operator.
        if (position is { Bare: true, State: State.Operator or State.NegatedOperator } && vocabulary is not null
            && !vocabulary.Names().Contains(position.Name, StringComparer.OrdinalIgnoreCase))
        {
            return Nothing;
        }

        var quoted = partial.Length > 0 && partial[0] is '\'' or '"';
        var items = Candidates(position, vocabulary, structured)
            .Where(c => Matches(c.Text, partial))
            .ToList();

        if (position.State is State.Value or State.ListValue or State.Name)
        {
            items = items.Take(position.State == State.Name ? QueryVocabulary.MaxNames : MaxValues).ToList();
        }
        else if (quoted)
        {
            return Nothing;
        }

        // A word typed in full needs no list.
        if (items.Count == 0 || items is [var only] && string.Equals(only.Text, partial, StringComparison.OrdinalIgnoreCase))
        {
            return Nothing;
        }

        return new QueryCompletion(start, end - start, items, spaceAfter: position.State != State.ListValue);
    }

    /// <summary>The word, operator or quoted text that the caret is in or at the end of.</summary>
    private static (int Start, int End) WordAt(string text, int caret)
    {
        var quote = '\0';
        var opened = 0;
        for (var i = 0; i < caret; i++)
        {
            if (quote == '\0')
            {
                if (text[i] is '\'' or '"')
                {
                    (quote, opened) = (text[i], i);
                }
            }
            else if (text[i] == quote)
            {
                if (i + 1 < caret && text[i + 1] == quote)
                {
                    i++; // a doubled quote is a quote in the text
                }
                else
                {
                    quote = '\0';
                }
            }
        }

        if (quote != '\0')
        {
            // The closing quote is replaced too, when it is this string's: one followed by the start of something else is not.
            var close = text.IndexOf(quote, caret);
            var closes = close >= 0 && (close + 1 == text.Length || char.IsWhiteSpace(text[close + 1]) || text[close + 1] is ')' or ']' or ',');
            return (opened, closes ? close + 1 : caret);
        }

        var start = caret;
        if (start > 0 && IsOperator(text[start - 1]))
        {
            while (start > 0 && IsOperator(text[start - 1]))
            {
                start--;
            }

            return (start, caret);
        }

        while (start > 0 && IsWord(text[start - 1]))
        {
            start--;
        }

        var end = caret;
        while (end < text.Length && IsWord(text[end]))
        {
            end++;
        }

        return (start, end);

        static bool IsWord(char c) => char.IsLetterOrDigit(c) || c is '_' or '.' or '@' or '-';
        static bool IsOperator(char c) => c is '=' or '!' or '<' or '>';
    }

    /// <param name="Bare">The name was written as a plain word, not as <c>@p['name']</c>.</param>
    private readonly record struct Position(State State, Field Field = Field.Property, string Name = "", bool InParentheses = false, bool Bare = false);

    /// <summary>Follows the finished tokens before the caret; null when they can't start a query.</summary>
    private static Position? Walk(IReadOnlyList<QueryParser.Token> tokens)
    {
        var state = State.Term;
        var field = Field.Property;
        var name = string.Empty;
        var depth = 0;
        var exists = false;
        var bare = false;

        foreach (var t in tokens)
        {
            var word = t.Kind == QueryParser.T.Word ? t.Text.ToLowerInvariant() : null;
            switch (state)
            {
                case State.Term when t.Kind == QueryParser.T.LParen:
                    depth++;
                    break;
                case State.Term when word == "not":
                    break;
                case State.Term when t.Kind == QueryParser.T.String:
                    state = State.AfterTerm;
                    break;
                case State.Term when word == "exists":
                    (state, exists) = (State.ExistsOpen, true);
                    break;
                case State.Term or State.ExistsField when t.Text.ToLowerInvariant() is "@p" or "@properties":
                    state = State.NameOpen;
                    break;
                case State.Term when FieldOf(t) is { } found:
                    (state, field, name, exists, bare) = (State.Operator, found, t.Text, false, found == Field.Property);
                    break;
                case State.ExistsOpen when t.Kind == QueryParser.T.LParen:
                    state = State.ExistsField;
                    break;
                case State.ExistsField when FieldOf(t) is not null:
                    state = State.ExistsClose;
                    break;
                case State.ExistsClose when t.Kind == QueryParser.T.RParen:
                    (state, exists) = (State.AfterTerm, false);
                    break;
                case State.NameOpen when t.Kind == QueryParser.T.LBracket:
                    state = State.Name;
                    break;
                case State.Name when t.Kind == QueryParser.T.String:
                    (state, name) = (State.NameClose, t.Str!);
                    break;
                case State.NameClose when t.Kind == QueryParser.T.RBracket:
                    (state, field, bare) = (exists ? State.ExistsClose : State.Operator, Field.Property, false);
                    break;
                case State.Operator when t.Kind == QueryParser.T.Op:
                    state = State.Value;
                    break;
                case State.Operator when word == "not":
                    state = State.NegatedOperator;
                    break;
                case State.Operator or State.NegatedOperator when word == "in":
                    state = State.ListOpen;
                    break;
                case State.Operator or State.NegatedOperator when word is "like" or "contains" or "startswith" or "endswith" or "matches":
                    state = State.Value;
                    break;
                case State.Value when IsValue(t):
                    state = State.AfterTerm;
                    break;
                case State.ListOpen when t.Kind == QueryParser.T.LBracket:
                    state = State.ListValue;
                    break;
                case State.ListValue when IsValue(t):
                    state = State.ListNext;
                    break;
                case State.ListNext when t.Kind == QueryParser.T.Comma:
                    state = State.ListValue;
                    break;
                case State.ListNext when t.Kind == QueryParser.T.RBracket:
                    state = State.AfterTerm;
                    break;
                case State.AfterTerm when word is "and" or "or":
                    state = State.Term;
                    break;
                case State.AfterTerm when t.Kind == QueryParser.T.RParen && depth > 0:
                    depth--;
                    break;
                case var _ when t.Kind == QueryParser.T.End:
                    break;
                default:
                    return null;
            }
        }

        return new Position(state, field, name, depth > 0, bare);
    }

    private static Field? FieldOf(QueryParser.Token t) => t.Kind switch
    {
        QueryParser.T.Word when !QueryParser.Keywords.Contains(t.Text) => Field.Property,
        QueryParser.T.Field => t.Text.ToLowerInvariant() switch
        {
            "@l" or "@level" => Field.Level,
            "@t" or "@timestamp" => Field.Time,
            "@m" or "@message" or "@x" or "@exception" or "@mt" or "@messagetemplate" => Field.Text,
            _ => null,
        },
        _ => null,
    };

    private static bool IsValue(QueryParser.Token t)
        => t.Kind is QueryParser.T.String or QueryParser.T.Number
           || t.Kind == QueryParser.T.Word && t.Text.ToLowerInvariant() is "true" or "false" or "null";

    // A value typed without its quote still finds the quoted value, and a name finds the @p['…'] it has to be written as.
    private static bool Matches(string candidate, string partial)
    {
        if (candidate.StartsWith(partial, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (candidate.StartsWith("@p['", StringComparison.Ordinal))
        {
            return candidate.AsSpan(4).StartsWith(partial, StringComparison.OrdinalIgnoreCase);
        }

        return candidate.StartsWith('\'') && candidate.AsSpan(1).StartsWith(partial.TrimStart('\'', '"'), StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<QuerySuggestion> Candidates(Position position, QueryVocabulary? vocabulary, bool structured)
    {
        var names = () => vocabulary?.Names() ?? [];
        switch (position.State)
        {
            case State.Term:
                return
                [
                    new("@l", "level"),
                    new("@m", "message"),
                    new("@x", "exception"),
                    new("@t", "timestamp"),
                    .. structured ? [new QuerySuggestion("@mt", "message template")] : Array.Empty<QuerySuggestion>(),
                    .. names().Select(n => new QuerySuggestion(Written(n), "property")),
                    new("not", "leave out what follows"),
                    new("exists(", "has a value"),
                ];

            case State.ExistsField:
                return
                [
                    new("@x)", "exception"),
                    .. structured ? [new QuerySuggestion("@mt)", "message template")] : Array.Empty<QuerySuggestion>(),
                    .. names().Select(n => new QuerySuggestion(Written(n) + ")", "property")),
                ];

            case State.Name:
                return names().Select(n => new QuerySuggestion(QueryWriter.Quote(n) + "]", "property"));

            case State.ExistsOpen:
                return [new("(")];
            case State.NameOpen:
                return [];
            case State.ExistsClose:
                return [new(")")];
            case State.NameClose:
                return [new("]")];
            case State.Operator:
                return Operators(position.Field);
            case State.NegatedOperator:
                return position.Field is Field.Level ? [new("in [", "one of")]
                    : position.Field is Field.Time ? []
                    : [new("in [", "one of"), new("like", "pattern with % and _"), new("contains", "has the text"), new("startswith", "starts with"), new("endswith", "ends with"), new("matches", "regular expression")];
            case State.ListOpen:
                return [new("[", "list")];
            case State.ListNext:
                return [new(",", "another value"), new("]", "end of the list")];
            case State.AfterTerm:
                return
                [
                    new("and", "both"),
                    new("or", "either"),
                    .. position.InParentheses ? [new QuerySuggestion(")", "close the parenthesis")] : Array.Empty<QuerySuggestion>(),
                ];
            default: // a value
                return position.Field switch
                {
                    Field.Level => Enum.GetValues<LogLevel>()
                        .Where(LevelMask.HasSeverity)
                        .Select(l => new QuerySuggestion(QueryWriter.Quote(LogText.LevelName(l)))),
                    Field.Property => vocabulary?.ValuesOf(position.Name, QueryVocabulary.MaxValuesPerName).Select(v => new QuerySuggestion(v)) ?? [],
                    _ => [], // messages and exceptions are free text, and a time is typed
                };
        }
    }

    private static IEnumerable<QuerySuggestion> Operators(Field field)
    {
        QuerySuggestion[] equality = [new("=", "equals"), new("!=", "does not equal")];
        QuerySuggestion[] order = [new(">=", "at least"), new("<=", "at most"), new(">", "more than"), new("<", "less than")];
        QuerySuggestion[] text = [new("contains", "has the text"), new("like", "pattern with % and _"), new("startswith", "starts with"), new("endswith", "ends with"), new("matches", "regular expression")];
        QuerySuggestion[] list = [new("in [", "one of"), new("not in [", "none of")];

        return field switch
        {
            Field.Level => [.. equality, .. order, .. list],
            Field.Time => [.. order, .. equality],
            Field.Text => [.. text, .. equality, .. list],
            _ => [.. equality, .. order, .. text, .. list],
        };
    }

    // A dotted path is written bare when each part is a plain word, as the query language reads it.
    private static string Written(string name)
        => name.Split('.').All(part => QueryWriter.PropertyName(part) == part) ? name : QueryWriter.PropertyName(name);
}
