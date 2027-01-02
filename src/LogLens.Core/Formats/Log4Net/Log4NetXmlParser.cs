using System.Globalization;
using System.Text;
using System.Xml;
using LogLens.Core.Formats.Text;
using LogLens.Core.Models;

namespace LogLens.Core.Formats.Log4Net;

/// <summary>
/// The incremental parser of <see cref="Log4NetXmlFormat"/>. An event runs from its start tag to its end tag, over as many lines as it needs, and
/// is final as soon as the end tag has arrived. Text between events, an event that another one interrupts (a write that was cut off) and an
/// element that isn't well-formed become <em>unparsed</em> events (FR-F5).
/// </summary>
/// <remarks>
/// Each event is read on its own, without DTDs or external resources, and one longer than <see cref="MaxEventLength"/> is given up on, so hostile
/// input can't exhaust memory or stall the load (NFR-10).
/// </remarks>
public sealed class Log4NetXmlParser : ILogParser
{
    /// <summary>An event still without its end tag after this many characters is kept as unparsed text.</summary>
    public const int MaxEventLength = 4 * 1024 * 1024;

    private const string Log4NetStart = "<log4net:event";
    private const string Log4JStart = "<log4j:event";

    private readonly NameTable _names = new();
    private readonly TextPool _pool = new();
    private readonly StringBuilder _content = new();
    private readonly string? _sourceFile;
    private string _carry = string.Empty;
    private long _carryOffset;

    public Log4NetXmlParser(string? sourceFile = null, long startOffset = 0, int firstId = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(startOffset);
        ArgumentOutOfRangeException.ThrowIfNegative(firstId);
        _sourceFile = sourceFile;
        _carryOffset = startOffset;
        CommittedId = firstId;
    }

    public int CommittedId { get; private set; }

    public long EndOffset => _carryOffset + _carry.Length;

    public bool HasPartialLine => !string.IsNullOrWhiteSpace(_carry);

    public ParseDelta Append(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        var work = _carry.Length == 0 ? text : string.Concat(_carry, text);
        var first = CommittedId;
        var events = new List<LogEvent>(Math.Max(4, work.Length / 500));
        var consumed = Scan(work, first, final: false, events, cancellationToken);
        _carryOffset += consumed;
        _carry = consumed >= work.Length ? string.Empty : work[consumed..];
        CommittedId = first + events.Count;
        return new ParseDelta(first, events);
    }

    public ParseDelta Preview()
    {
        var events = new List<LogEvent>();
        Scan(_carry, CommittedId, final: true, events, CancellationToken.None);
        return new ParseDelta(CommittedId, events);
    }

    public ParseDelta Complete()
    {
        var delta = Preview();
        _carryOffset += _carry.Length;
        _carry = string.Empty;
        CommittedId += delta.Events.Count;
        return delta;
    }

    /// <summary>True when an event element starts at <paramref name="index"/>.</summary>
    internal static bool StartsEvent(string text, int index)
    {
        var rest = text.AsSpan(index);
        var name = rest.StartsWith(Log4NetStart, StringComparison.Ordinal) ? Log4NetStart.Length
            : rest.StartsWith(Log4JStart, StringComparison.Ordinal) ? Log4JStart.Length
            : 0;
        return name > 0 && rest.Length > name && (char.IsWhiteSpace(rest[name]) || rest[name] == '>');
    }

    private static int FindStart(string text, int from)
    {
        for (var i = text.IndexOf("<log4", from, StringComparison.Ordinal); i >= 0; i = text.IndexOf("<log4", i + 1, StringComparison.Ordinal))
        {
            if (StartsEvent(text, i))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Finds where the event starting at <paramref name="start"/> ends. Returns the index after its end tag; or, when another event starts first,
    /// that index with <paramref name="interrupted"/> set; or -1 when neither has arrived. What CDATA sections and comments hold is skipped, as a
    /// message may well contain an end tag.
    /// </summary>
    private static int FindEnd(string text, int start, out bool interrupted)
    {
        interrupted = false;
        var endTag = text.AsSpan(start).StartsWith(Log4NetStart, StringComparison.Ordinal) ? "</log4net:event>" : "</log4j:event>";
        var i = start + 1;
        while ((i = text.IndexOf('<', i)) >= 0)
        {
            var rest = text.AsSpan(i);
            if (rest.StartsWith(endTag, StringComparison.Ordinal))
            {
                return i + endTag.Length;
            }

            string? closing = rest.StartsWith("<![CDATA[", StringComparison.Ordinal) ? "]]>"
                : rest.StartsWith("<!--", StringComparison.Ordinal) ? "-->"
                : null;
            if (closing is not null)
            {
                var close = text.IndexOf(closing, i + 4, StringComparison.Ordinal);
                if (close < 0)
                {
                    return -1;
                }

                i = close + closing.Length;
                continue;
            }

            if (StartsEvent(text, i))
            {
                interrupted = true;
                return i;
            }

            i++;
        }

        return -1;
    }

    /// <summary>Reads the events of <paramref name="text"/> and returns how much of it is done with; the rest is read again with what follows.</summary>
    private int Scan(string text, int firstId, bool final, List<LogEvent> events, CancellationToken cancellationToken)
    {
        var pos = 0;
        while (pos < text.Length)
        {
            if ((events.Count & 0x3FF) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var start = FindStart(text, pos);
            if (start < 0)
            {
                // An unfinished last line may turn out to be the start of an event.
                var limit = final ? text.Length : Math.Max(pos, text.LastIndexOf('\n') + 1);
                if (text.Length - limit > MaxEventLength)
                {
                    limit = text.Length;
                }

                AddUnparsed(text, pos, limit, firstId, events);
                return limit;
            }

            AddUnparsed(text, pos, start, firstId, events);
            var end = FindEnd(text, start, out var interrupted);
            if (end >= 0 && !interrupted)
            {
                var id = firstId + events.Count;
                events.Add(Read(text[start..end], id, _carryOffset + start) ?? Unparsed(text[start..end], id, _carryOffset + start));
                pos = end;
                continue;
            }

            if (end < 0)
            {
                if (!final && text.Length - start <= MaxEventLength)
                {
                    return start;
                }

                // It will never end. A later event may still be there: a CDATA section that was cut off hides it from FindEnd.
                end = FindStart(text, start + 1);
                if (end < 0)
                {
                    end = text.Length;
                }
            }

            AddUnparsed(text, start, end, firstId, events);
            pos = end;
        }

        return pos;
    }

    /// <summary>One unparsed event for each line of <c>text[from..to]</c> that isn't blank.</summary>
    private void AddUnparsed(string text, int from, int to, int firstId, List<LogEvent> events)
    {
        while (from < to)
        {
            var newline = text.IndexOf('\n', from, to - from);
            var next = newline < 0 ? to : newline + 1;
            var end = newline < 0 ? to : newline;
            if (end > from && text[end - 1] == '\r')
            {
                end--;
            }

            if (!text.AsSpan(from, end - from).IsWhiteSpace())
            {
                events.Add(Unparsed(text[from..end], firstId + events.Count, _carryOffset + from));
            }

            from = next;
        }
    }

    private LogEvent Unparsed(string raw, int id, long offset)
        => new(id, _sourceFile, offset, raw.Length, DateTimeOffset.MinValue, LogLevel.Unparsed, raw, null);

    /// <summary>The event written as <paramref name="xml"/>; null when it isn't well-formed or has no time.</summary>
    private LogEvent? Read(string xml, int id, long offset)
    {
        // The layouts write the prefixes without always declaring them (older log4net, NLog's own "nlog").
        var namespaces = new XmlNamespaceManager(_names);
        namespaces.AddNamespace("log4net", "log4net");
        namespaces.AddNamespace("log4j", "log4j");
        namespaces.AddNamespace("nlog", "nlog");

        // XmlTextReader, not XmlReader.Create: it takes the string as it is, where the other allocates a buffer and more for every event.
        using var reader = new XmlTextReader(xml, XmlNodeType.Element, new XmlParserContext(_names, namespaces, null, XmlSpace.None))
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            EntityHandling = EntityHandling.ExpandEntities,
        };
        try
        {
            if (reader.MoveToContent() != XmlNodeType.Element
                || !TryReadTimestamp(reader.GetAttribute("timestamp"), out var timestamp))
            {
                return null;
            }

            var level = LogLevelParser.Parse(reader.GetAttribute("level"));
            var properties = new Dictionary<string, LogValue>(StringComparer.Ordinal);
            AddAttribute(properties, LogEvent.SourceContextProperty, reader, "logger");
            AddAttribute(properties, "Thread", reader, "thread");
            AddAttribute(properties, "AppDomain", reader, "domain");
            AddAttribute(properties, "Identity", reader, "identity");
            AddAttribute(properties, "UserName", reader, "username");
            var (message, exception) = ReadChildren(reader, properties);
            return new LogEvent(id, _sourceFile, offset, xml.Length, timestamp, level, message, exception, Properties: properties);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>Reads the rest of the event element: its message and exception, and into <paramref name="properties"/> what else it says.</summary>
    private (string Message, string? Exception) ReadChildren(XmlTextReader reader, Dictionary<string, LogValue> properties)
    {
        var ns = reader.NamespaceURI;
        var message = string.Empty;
        string? exception = null;
        string? child = null; // the child of the event being read; null between them and in NLog's own additions
        _content.Clear();
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element when reader.Depth == 1 && reader.NamespaceURI == ns:
                    if (reader.LocalName == "locationInfo")
                    {
                        AddAttribute(properties, "Class", reader, "class");
                        AddAttribute(properties, "Method", reader, "method");
                        AddAttribute(properties, "File", reader, "file");
                        AddAttribute(properties, "Line", reader, "line");
                    }

                    child = reader.IsEmptyElement ? null : reader.LocalName;
                    break;

                case XmlNodeType.Element when reader.Depth == 2 && child == "properties":
                    if (reader.GetAttribute("name") is { Length: > 0 } name)
                    {
                        properties.TryAdd(_pool.Get(name), Value(reader.GetAttribute("value") ?? string.Empty));
                    }

                    break;

                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace
                    when child is "message" or "exception" or "throwable" or "NDC":
                    _content.Append(reader.Value);
                    break;

                case XmlNodeType.EndElement when reader.Depth == 1 && child is not null:
                    // On Windows the layouts keep the carriage returns, written as character references.
                    var text = _content.ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
                    if (child == "message")
                    {
                        message = text;
                    }
                    else if (child is "exception" or "throwable" && exception is null && !string.IsNullOrWhiteSpace(text))
                    {
                        exception = _pool.Get(text.AsSpan().TrimEnd()); // NLog writes the throwable twice
                    }
                    else if (child == "NDC" && text.Length > 0)
                    {
                        properties.TryAdd("NDC", Value(text));
                    }

                    _content.Clear();
                    child = null;
                    break;
            }
        }

        return (message, exception);
    }

    /// <summary>ISO 8601 (<c>XmlLayout</c>), or milliseconds since 1970 (the log4j schema), shown in local time.</summary>
    private static bool TryReadTimestamp(string? text, out DateTimeOffset timestamp)
    {
        timestamp = default;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds))
        {
            return TimestampFormat.TryParseAny(text, out timestamp);
        }

        if (milliseconds > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds())
        {
            return false;
        }

        timestamp = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).ToLocalTime();
        return true;
    }

    // An attribute that is empty, or the "?" log4net writes for a location it doesn't know, says nothing.
    private void AddAttribute(Dictionary<string, LogValue> properties, string name, XmlTextReader reader, string attribute)
    {
        if (reader.GetAttribute(attribute) is { Length: > 0 } value && value != "?")
        {
            properties.TryAdd(name, Value(value));
        }
    }

    // A whole number is a number, as for the text formats, so that queries can compare it. Text that repeats is held once (NFR-5).
    private LogValue Value(string text)
        => text.Length is > 0 and < 19 && long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? new LogValue(number)
            : new LogValue(_pool.Get(text));
}
