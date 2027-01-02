using System.Globalization;
using System.Text.Json;
using LogLens.Core.Models;

namespace LogLens.Core.Formats.Json;

/// <summary>
/// JSON logs of other loggers (SPEC §2 F9): one object per line, whose time, level, message, exception and logger are the fields a
/// <see cref="JsonFieldMap"/> names. Every other field is a property of the event, and the logger is the <c>SourceContext</c>.
/// </summary>
/// <remarks>
/// A time is ISO 8601 text, or Unix seconds or milliseconds, shown in local time. A level is a name, or a number as pino and bunyan write it
/// (10 trace, 20 debug, 30 info, 40 warn, 50 error, 60 fatal). A time or level that can't be read stays a property, so nothing is lost and
/// nothing is made up.
/// </remarks>
public sealed class JsonFieldsFormat : ILogFormat, IJsonEventReader
{
    public const string FormatId = "json";

    // Unix time: from 1e8 it is seconds (1973 onwards), from 1e11 milliseconds (the same instant); from 1e14 it is neither.
    private const decimal FirstSeconds = 100_000_000m;
    private const decimal FirstMilliseconds = 100_000_000_000m;
    private const decimal TooLarge = 100_000_000_000_000m;

    private readonly JsonFieldMap _map;

    public JsonFieldsFormat(string id, string displayName, JsonFieldMap map)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentNullException.ThrowIfNull(map);
        Id = id;
        DisplayName = displayName;
        _map = map;
    }

    public string Id { get; }

    public string DisplayName { get; }

    public LogFields Fields => LogFields.Exception | LogFields.Properties | LogFields.SourceContext;

    public ILogParser CreateParser(string? sourceFile, long startOffset = 0, int firstId = 0)
        => new JsonLinesParser(this, sourceFile, startOffset, firstId);

    /// <summary>A JSON object with two of a time, a level and a message: one alone is found in too much JSON that is no log.</summary>
    public bool Recognises(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var trimmed = line.AsSpan().Trim();
        if (trimmed.Length < 2 || trimmed[0] != '{' || trimmed[^1] != '}' || line.Length > JsonLinesParser.MaxLineLength)
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(line, JsonLinesParser.DocumentOptions);
            var root = Members(document.RootElement);
            var found = 0;
            found += Find(root, _map.Time) is not null ? 1 : 0;
            found += Find(root, _map.Level) is not null ? 1 : 0;
            found += Find(root, _map.Message) is not null ? 1 : 0;
            return found >= 2;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public bool TryRead(JsonElement element, out JsonEventFields fields)
    {
        fields = default;
        var root = Members(element);
        var used = new List<string[]>(5); // the paths that are not repeated as properties
        var isEvent = false;

        var timestamp = DateTimeOffset.MinValue;
        if (Find(root, _map.Time) is { } time && TryReadTime(time.Value, out var read))
        {
            timestamp = read;
            used.Add(time.Path);
            isEvent = true;
        }

        var level = LogLevel.Unknown;
        if (Find(root, _map.Level) is { } written)
        {
            level = ReadLevel(written.Value);
            if (level != LogLevel.Unknown)
            {
                used.Add(written.Path);
            }

            isEvent = true;
        }

        var message = string.Empty;
        if (Find(root, _map.Message) is { } text)
        {
            message = JsonFormatHelpers.StringOrNull(text.Value) ?? string.Empty;
            used.Add(text.Path);
            isEvent = true;
        }

        if (!isEvent)
        {
            return false;
        }

        string? exception = null;
        if (Find(root, _map.Exception) is { } thrown)
        {
            exception = ReadException(thrown.Value, out var complete);
            if (complete)
            {
                used.Add(thrown.Path);
            }
        }

        string? context = null;
        if (Find(root, _map.Context) is { } logger && logger.Value.ValueKind == JsonValueKind.String)
        {
            context = logger.Value.GetString();
            used.Add(logger.Path);
        }

        var properties = Rest(root, used, depth: 0);
        if (!string.IsNullOrEmpty(context))
        {
            properties[LogEvent.SourceContextProperty] = new LogValue(context);
        }

        fields = new JsonEventFields(
            timestamp,
            level,
            message,
            string.IsNullOrWhiteSpace(exception) ? null : exception.TrimEnd(),
            null,
            properties.Count == 0 ? null : properties);
        return true;
    }

    /// <summary>The members of an object, read once: looking a name up in the document again makes a string of every name it passes.</summary>
    private static (string Name, JsonElement Value)[] Members(JsonElement element)
    {
        var members = new List<(string, JsonElement)>(16);
        foreach (var property in element.EnumerateObject())
        {
            members.Add((property.Name, property.Value));
        }

        return [.. members];
    }

    private static (JsonElement Value, string[] Path)? Find((string Name, JsonElement Value)[] members, IReadOnlyList<string> names)
    {
        for (var i = 0; i < names.Count; i++)
        {
            if (Find(members, names[i], depth: 0) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The member called <paramref name="name"/>, or the one a dotted name leads to, with the names it was found under.</summary>
    private static (JsonElement Value, string[] Path)? Find((string Name, JsonElement Value)[] members, string name, int depth)
    {
        if (Member(members, name) is var whole and >= 0)
        {
            return (members[whole].Value, [members[whole].Name]);
        }

        for (var dot = name.IndexOf('.', StringComparison.Ordinal); dot > 0 && depth < 8; dot = name.IndexOf('.', dot + 1))
        {
            if (Member(members, name.AsSpan(0, dot)) is var head and >= 0
                && members[head].Value.ValueKind == JsonValueKind.Object
                && Find(Members(members[head].Value), name[(dot + 1)..], depth + 1) is { } tail)
            {
                return (tail.Value, [members[head].Name, .. tail.Path]);
            }
        }

        return null;
    }

    /// <summary>Where the member called <paramref name="name"/> is, one written exactly so before one in other letter case; -1 for none.</summary>
    private static int Member((string Name, JsonElement Value)[] members, ReadOnlySpan<char> name)
    {
        var other = -1;
        for (var i = 0; i < members.Length; i++)
        {
            if (name.SequenceEqual(members[i].Name))
            {
                return i;
            }

            if (other < 0 && name.Equals(members[i].Name, StringComparison.OrdinalIgnoreCase))
            {
                other = i;
            }
        }

        return other;
    }

    /// <summary>The members that no event field took, as properties; an object that gave one up keeps its others.</summary>
    private static Dictionary<string, LogValue> Rest((string Name, JsonElement Value)[] members, List<string[]> used, int depth)
    {
        var properties = new Dictionary<string, LogValue>(StringComparer.Ordinal);
        foreach (var (name, value) in members)
        {
            var taken = false;
            List<string[]>? inside = null;
            foreach (var path in used)
            {
                if (path.Length > depth && path[depth] == name)
                {
                    if (path.Length == depth + 1)
                    {
                        taken = true;
                    }
                    else
                    {
                        (inside ??= []).Add(path);
                    }
                }
            }

            if (taken)
            {
                continue;
            }

            if (inside is null || value.ValueKind != JsonValueKind.Object)
            {
                properties[name] = LogValue.FromJson(value);
            }
            else if (Rest(Members(value), inside, depth + 1) is { Count: > 0 } others)
            {
                properties[name] = new LogValue(others);
            }
        }

        return properties;
    }

    private static bool TryReadTime(JsonElement value, out DateTimeOffset timestamp)
    {
        timestamp = default;
        if (value.ValueKind == JsonValueKind.Number)
        {
            return value.TryGetDecimal(out var number) && TryReadUnixTime(number, out timestamp);
        }

        if (value.ValueKind != JsonValueKind.String || value.GetString() is not { Length: > 0 } text)
        {
            return false;
        }

        if (text.All(char.IsAsciiDigit))
        {
            return decimal.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && TryReadUnixTime(number, out timestamp);
        }

        // Only a whole date: "08:00" or "13 Nov" would be given a day or a year the log doesn't say.
        return text.Length >= 10 && text.AsSpan(0, 4).IndexOfAnyExceptInRange('0', '9') < 0 && text[4] is '-' or '/'
               && Text.TimestampFormat.TryParseAny(text, out timestamp);
    }

    private static bool TryReadUnixTime(decimal number, out DateTimeOffset timestamp)
    {
        timestamp = default;
        if (number < FirstSeconds || number >= TooLarge)
        {
            return false;
        }

        var milliseconds = number < FirstMilliseconds ? number * 1000m : number;
        timestamp = DateTimeOffset.UnixEpoch.AddTicks((long)(milliseconds * TimeSpan.TicksPerMillisecond)).ToLocalTime();
        return true;
    }

    private static LogLevel ReadLevel(JsonElement value)
    {
        int number;
        if (value.ValueKind == JsonValueKind.Number)
        {
            if (!value.TryGetInt32(out number))
            {
                return LogLevel.Unknown;
            }
        }
        else if (value.ValueKind != JsonValueKind.String)
        {
            return LogLevel.Unknown;
        }
        else if (!int.TryParse(value.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out number))
        {
            return LogLevelParser.Parse(value.GetString());
        }

        // Custom levels between two of pino's count as the lower one. Below 10 other scales begin (syslog counts down), so no guess.
        return number switch
        {
            < 10 => LogLevel.Unknown,
            < 20 => LogLevel.Verbose,
            < 30 => LogLevel.Debug,
            < 40 => LogLevel.Information,
            < 50 => LogLevel.Warning,
            < 60 => LogLevel.Error,
            _ => LogLevel.Fatal,
        };
    }

    /// <summary>
    /// The exception as text: a string as it is, an error object as its stack trace (or type and message). <paramref name="complete"/> is
    /// false when the field holds more than the text says, so it stays a property too.
    /// </summary>
    private static string? ReadException(JsonElement value, out bool complete)
    {
        complete = true;
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                return value.GetString();
            case JsonValueKind.Null:
                return null;
            case JsonValueKind.Array:
                return value.GetRawText();
            case JsonValueKind.Object:
                break;
            default:
                complete = false; // exc_info: true says nothing about the exception
                return null;
        }

        string? stack = null, type = null, message = null;
        foreach (var property in value.EnumerateObject())
        {
            var text = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
            switch (property.Name)
            {
                case "stack" or "stack_trace" when text is not null:
                    stack ??= text;
                    break;
                case "type" or "name" when text is not null:
                    type ??= text;
                    break;
                case "message" when text is not null:
                    message = text;
                    break;
                default:
                    complete = false;
                    break;
            }
        }

        if (stack is not null)
        {
            return stack;
        }

        if (type is null && message is null)
        {
            complete = true;
            return value.GetRawText();
        }

        return type is null ? message : message is null ? type : $"{type}: {message}";
    }
}
