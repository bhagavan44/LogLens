namespace LogLens.Core.Formats.Log4Net;

/// <summary>
/// log4net's XML layouts (SPEC §2 F6): <c>XmlLayout</c>, and <c>XmlLayoutSchemaLog4J</c>, whose log4j schema NLog's
/// <c>${log4jxmlevent}</c> writes too. A log is a run of <c>event</c> elements with no document around them:
/// <code>
/// &lt;log4net:event logger="Shop.Payments" timestamp="2026-11-13T08:00:04.888+05:30" level="WARN" thread="12"&gt;
///   &lt;log4net:message&gt;Retry 2/3&lt;/log4net:message&gt;
/// &lt;/log4net:event&gt;
/// </code>
/// The logger is the <c>SourceContext</c> property; the thread and the other attributes, the event's own properties and the location are
/// properties, named as for log4net text.
/// </summary>
/// <remarks>Text written with <c>Base64EncodeMessage</c> is shown as it is, and a layout with another <c>Prefix</c> is not recognised.</remarks>
public sealed class Log4NetXmlFormat : ILogFormat
{
    public const string FormatId = "log4net-xml";

    public string Id => FormatId;

    public string DisplayName => "log4net XML";

    public LogFields Fields => LogFields.Exception | LogFields.Properties | LogFields.SourceContext;

    public ILogParser CreateParser(string? sourceFile, long startOffset = 0, int firstId = 0)
        => new Log4NetXmlParser(sourceFile, startOffset, firstId);

    /// <summary>The line starts an event element.</summary>
    public bool Recognises(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var start = 0;
        while (start < line.Length && char.IsWhiteSpace(line[start]))
        {
            start++;
        }

        return Log4NetXmlParser.StartsEvent(line, start);
    }
}
