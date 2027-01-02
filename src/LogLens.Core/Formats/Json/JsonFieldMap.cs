namespace LogLens.Core.Formats.Json;

/// <summary>
/// Which fields of a JSON object hold an event's time, level, message, exception and logger. Each lists the names to look for, the first one
/// found wins. A name is matched ignoring case, and one with dots (<c>log.level</c>) also reaches into objects.
/// </summary>
public sealed record JsonFieldMap(
    IReadOnlyList<string> Time,
    IReadOnlyList<string> Level,
    IReadOnlyList<string> Message,
    IReadOnlyList<string> Exception,
    IReadOnlyList<string> Context)
{
    /// <summary>The text a new custom JSON format starts with.</summary>
    public const string Example = "time=time, level=level, message=msg, exception=err, context=logger";

    private static readonly string[] Keys = ["time", "level", "message", "exception", "context"];

    /// <summary>The names pino, bunyan, winston, Logstash, ECS and the like commonly use.</summary>
    public static JsonFieldMap Usual { get; } = new(
        ["time", "timestamp", "ts", "@timestamp"],
        ["level", "severity", "log.level"],
        ["msg", "message"],
        ["exception", "err", "error.stack_trace", "error.stack", "stack_trace", "exc_info", "stack"],
        ["SourceContext", "logger", "logger_name", "log.logger", "category", "context"]);

    /// <summary>
    /// Reads <c>time=ts, level=severity, message=event.text</c>: any of time, level, message, exception and context. One that isn't named
    /// keeps the <see cref="Usual"/> names.
    /// </summary>
    /// <exception cref="FormatException">The text isn't written that way; the message says what is wrong.</exception>
    public static JsonFieldMap Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var named = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var equals = part.IndexOf('=', StringComparison.Ordinal);
            var key = equals < 0 ? string.Empty : part[..equals].Trim();
            var name = equals < 0 ? string.Empty : part[(equals + 1)..].Trim();
            if (key.Length == 0 || name.Length == 0)
            {
                throw new FormatException($"Write each field as what=name, such as time=ts; '{part}' isn't.");
            }

            if (!Keys.Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                throw new FormatException($"'{key}' isn't one of time, level, message, exception and context.");
            }

            if (!named.TryAdd(key, name))
            {
                throw new FormatException($"'{key}' is named twice.");
            }
        }

        if (named.Count == 0)
        {
            throw new FormatException("Name the fields, such as time=ts, message=text.");
        }

        IReadOnlyList<string> Names(string key, IReadOnlyList<string> usual) => named.TryGetValue(key, out var name) ? [name] : usual;

        return new JsonFieldMap(
            Names("time", Usual.Time),
            Names("level", Usual.Level),
            Names("message", Usual.Message),
            Names("exception", Usual.Exception),
            Names("context", Usual.Context));
    }
}
