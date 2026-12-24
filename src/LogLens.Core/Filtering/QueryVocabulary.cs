using LogLens.Core.Models;

namespace LogLens.Core.Filtering;

/// <summary>
/// The property names seen in a log and the values each had, for the query bar's suggestions (FR-S4).
/// </summary>
/// <remarks>
/// Capped so that a large log stays within the memory target (NFR-5): <see cref="MaxNames"/> names, and for each the first
/// <see cref="MaxValuesPerName"/> different values, counted and offered most frequent first. Values are the ones the events already hold, not
/// copies. Thread-safe: a background pass adds while the UI thread asks.
/// </remarks>
public sealed class QueryVocabulary
{
    public const int MaxNames = 200;
    public const int MaxValuesPerName = 50;

    /// <summary>Longer text is not worth offering in a one-line box.</summary>
    public const int MaxValueLength = 100;

    private const int MaxDepth = 3; // Http.Request.Method

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Entry> _properties = new(StringComparer.Ordinal);
    private int _names;

    public void Add(LogEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Properties is not { Count: > 0 } properties)
        {
            return;
        }

        lock (_gate)
        {
            AddAll(_properties, properties, 1);
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _properties.Clear();
            _names = 0;
        }
    }

    /// <summary>The names, the ones most events have first. A field of a structure is a dotted path, e.g. <c>Http.Status</c>.</summary>
    public IReadOnlyList<string> Names()
    {
        lock (_gate)
        {
            var names = new List<(string Name, int Count)>(_names);
            Collect(_properties, string.Empty, names);
            return [.. names.OrderByDescending(n => n.Count).ThenBy(n => n.Name, StringComparer.OrdinalIgnoreCase).Select(n => n.Name)];
        }
    }

    /// <summary>The values of <paramref name="name"/> as query literals, the most frequent first.</summary>
    public IReadOnlyList<string> ValuesOf(string name, int limit)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (_gate)
        {
            if (Find(name)?.Values is not { } values)
            {
                return [];
            }

            return [.. values
                .Select(v => (Literal: QueryWriter.Literal(v.Key), Count: v.Value))
                .OrderByDescending(v => v.Count)
                .ThenBy(v => v.Literal, StringComparer.OrdinalIgnoreCase)
                .Take(limit)
                .Select(v => v.Literal)];
        }
    }

    // As the query language reads a name: the property of that full name first, then the path into a structure. It ignores no case.
    private Entry? Find(string name)
    {
        if (_properties.TryGetValue(name, out var entry))
        {
            return entry;
        }

        var parts = name.Split('.');
        var level = _properties;
        entry = null;
        foreach (var part in parts)
        {
            if (level is null || !level.TryGetValue(part, out entry))
            {
                return null;
            }

            level = entry.Fields;
        }

        return entry;
    }

    // Every event of a large log passes through here: nothing is allocated for one that brings nothing new (NFR-5). The parsers keep
    // properties in a Dictionary, whose own enumerator is not boxed as the interface's is.
    private void AddAll(Dictionary<string, Entry> level, IReadOnlyDictionary<string, LogValue> properties, int depth)
    {
        if (properties is Dictionary<string, LogValue> map)
        {
            foreach (var (name, value) in map)
            {
                Add(level, name, value, depth);
            }
        }
        else
        {
            foreach (var (name, value) in properties)
            {
                Add(level, name, value, depth);
            }
        }
    }

    private static bool HasControlCharacter(string text)
    {
        foreach (var c in text)
        {
            if (char.IsControl(c))
            {
                return true;
            }
        }

        return false;
    }

    private void Add(Dictionary<string, Entry> level, string name, LogValue value, int depth)
    {
        if (!level.TryGetValue(name, out var entry))
        {
            if (_names >= MaxNames || name.Length is 0 or > MaxValueLength || HasControlCharacter(name))
            {
                return;
            }

            level[name] = entry = new Entry();
            _names++;
        }

        entry.Count++;

        if (value.AsStructure is { } structure)
        {
            if (depth >= MaxDepth)
            {
                return;
            }

            entry.Fields ??= new Dictionary<string, Entry>(StringComparer.Ordinal);
            AddAll(entry.Fields, structure, depth + 1);

            return;
        }

        // Lists and null are not offered; neither is text that a one-line box can't hold.
        if (value.IsNull || !value.IsScalar || value.Value is string text && (text.Length > MaxValueLength || HasControlCharacter(text)))
        {
            return;
        }

        entry.Values ??= [];
        if (entry.Values.TryGetValue(value, out var count))
        {
            entry.Values[value] = count + 1;
        }
        else if (entry.Values.Count < MaxValuesPerName)
        {
            entry.Values[value] = 1;
        }
    }

    private static void Collect(Dictionary<string, Entry> level, string prefix, List<(string Name, int Count)> names)
    {
        foreach (var (name, entry) in level)
        {
            names.Add((prefix + name, entry.Count));
            if (entry.Fields is { } fields)
            {
                Collect(fields, prefix + name + ".", names);
            }
        }
    }

    private sealed class Entry
    {
        public int Count;
        public Dictionary<LogValue, int>? Values;
        public Dictionary<string, Entry>? Fields;
    }
}
