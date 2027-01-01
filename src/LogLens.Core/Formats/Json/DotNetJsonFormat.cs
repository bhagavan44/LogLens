using System.Text.Json;
using LogLens.Core.Formats.DotNet;
using LogLens.Core.Models;

namespace LogLens.Core.Formats.Json;

/// <summary>
/// Microsoft.Extensions.Logging's JSON console formatter (SPEC §2 F8): one object per line with <c>LogLevel</c>, <c>Category</c>,
/// <c>Message</c>, <c>EventId</c>, optionally <c>Timestamp</c> and <c>Exception</c>, the event's values in <c>State</c> (the message template
/// as <c>{OriginalFormat}</c>) and its <c>Scopes</c>.
/// </summary>
/// <remarks>
/// The category is the <c>SourceContext</c> property. The values of <c>State</c> and of the scopes become properties; of two with the same name,
/// the event's own wins over a scope's, and an inner scope's over an outer one's. What the scopes say is the <c>Scope</c> property, as the simple
/// formatter writes it.
/// </remarks>
public sealed class DotNetJsonFormat : ILogFormat, IJsonEventReader
{
    public const string FormatId = "dotnet-json";

    private const string OriginalFormat = "{OriginalFormat}";
    private const string MessageName = "Message";

    public string Id => FormatId;

    public string DisplayName => ".NET JSON console";

    public LogFields Fields => LogFields.Exception | LogFields.MessageTemplate | LogFields.Properties | LogFields.SourceContext;

    public ILogParser CreateParser(string? sourceFile, long startOffset = 0, int firstId = 0)
        => new JsonLinesParser(this, sourceFile, startOffset, firstId);

    /// <summary>A JSON object with <c>LogLevel</c> and <c>Category</c>.</summary>
    public bool Recognises(string line)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        return JsonFormatHelpers.TryReadTopLevelNames(line, names) && names.Contains("LogLevel") && names.Contains("Category");
    }

    public bool TryRead(JsonElement root, out JsonEventFields fields)
    {
        fields = default;
        if (!root.TryGetProperty("LogLevel", out var l) || l.ValueKind != JsonValueKind.String
            || !root.TryGetProperty("Category", out var c) || c.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        // The timestamp is only written when the app sets a TimestampFormat, so an event without one is still an event.
        var timestamp = DateTimeOffset.MinValue;
        if (root.TryGetProperty("Timestamp", out var t) && t.ValueKind == JsonValueKind.String
            && Text.TimestampFormat.TryParseAny(t.GetString(), out var read))
        {
            timestamp = read;
        }

        var message = root.TryGetProperty(MessageName, out var m) ? JsonFormatHelpers.StringOrNull(m) : null;
        var exception = root.TryGetProperty("Exception", out var x) ? JsonFormatHelpers.StringOrNull(x) : null;

        var properties = new Dictionary<string, LogValue>(StringComparer.Ordinal) { [LogEvent.SourceContextProperty] = new(c.GetString()) };
        if (root.TryGetProperty("EventId", out var id))
        {
            properties["EventId"] = LogValue.FromJson(id);
        }

        string? template = null;
        if (root.TryGetProperty("State", out var state) && state.ValueKind == JsonValueKind.Object)
        {
            if (state.TryGetProperty(OriginalFormat, out var format))
            {
                template = JsonFormatHelpers.StringOrNull(format);
            }

            message ??= state.TryGetProperty(MessageName, out var sm) ? JsonFormatHelpers.StringOrNull(sm) : null;
            foreach (var value in state.EnumerateObject())
            {
                // State repeats the message; a value called "Message" that says something else is the event's own.
                if (value.Name != OriginalFormat
                    && !(value.Name == MessageName && JsonFormatHelpers.StringOrNull(value.Value) == message))
                {
                    properties.TryAdd(value.Name, LogValue.FromJson(value.Value));
                }
            }
        }

        AddScopes(root, properties);
        fields = new JsonEventFields(
            timestamp,
            LogLevelParser.Parse(l.GetString()),
            message ?? string.Empty,
            string.IsNullOrEmpty(exception) ? null : exception.TrimEnd(),
            template,
            properties);
        return true;
    }

    private static void AddScopes(JsonElement root, Dictionary<string, LogValue> properties)
    {
        if (!root.TryGetProperty("Scopes", out var scopes) || scopes.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        var texts = new List<string>();
        var values = new Dictionary<string, LogValue>(StringComparer.Ordinal);
        foreach (var scope in scopes.EnumerateArray())
        {
            if (scope.ValueKind != JsonValueKind.Object)
            {
                if (JsonFormatHelpers.StringOrNull(scope) is { Length: > 0 } text)
                {
                    texts.Add(text);
                }

                continue;
            }

            foreach (var value in scope.EnumerateObject())
            {
                if (value.Name == MessageName)
                {
                    // A dictionary used as a scope says only its type name; its values are read below.
                    if (JsonFormatHelpers.StringOrNull(value.Value) is { Length: > 0 } text
                        && !text.StartsWith("System.Collections.", StringComparison.Ordinal))
                    {
                        texts.Add(text);
                    }
                }
                else if (value.Name != OriginalFormat)
                {
                    values[value.Name] = LogValue.FromJson(value.Value); // the inner scope comes later, so it wins
                }
            }
        }

        foreach (var (name, value) in values)
        {
            properties.TryAdd(name, value);
        }

        if (texts.Count > 0)
        {
            properties.TryAdd(DotNetConsoleLayout.ScopeProperty, new LogValue(string.Join(" => ", texts)));
        }
    }
}
