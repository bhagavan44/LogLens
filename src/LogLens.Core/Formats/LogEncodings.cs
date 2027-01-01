using System.Text;

namespace LogLens.Core.Formats;

/// <summary>A text encoding the user can choose for a log (View ▸ Encoding, FR-F6).</summary>
/// <param name="Id">What the choice is remembered by: the encoding's registered name, e.g. <c>windows-1252</c>.</param>
/// <param name="DisplayName">What the menu and the status bar call it.</param>
/// <param name="Encoding">Decodes the log; bytes it can't read become U+FFFD.</param>
/// <param name="IsSystemCodePage">It is the code page this computer's older Windows programs write.</param>
public sealed record LogEncoding(string Id, string DisplayName, Encoding Encoding, bool IsSystemCodePage = false);

/// <summary>The encodings a log can be read with.</summary>
public static class LogEncodings
{
    public static LogEncoding Utf8 { get; } = new("utf-8", "UTF-8", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    public static LogEncoding Utf16LittleEndian { get; } = new("utf-16", "UTF-16 LE", new UnicodeEncoding(bigEndian: false, byteOrderMark: false));

    public static LogEncoding Utf16BigEndian { get; } = new("utf-16be", "UTF-16 BE", new UnicodeEncoding(bigEndian: true, byteOrderMark: false));

    /// <summary>Every encoding offered, in menu order. The code page of the system is there on Windows, unless that is UTF-8.</summary>
    public static IReadOnlyList<LogEncoding> All { get; } = Create(CodePagesEncodingProvider.Instance.GetEncoding(0));

    /// <summary>The encoding with <paramref name="id"/>, or null.</summary>
    public static LogEncoding? Find(string? id) => id is null ? null : All.FirstOrDefault(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    internal static IReadOnlyList<LogEncoding> Create(Encoding? systemCodePage)
    {
        var western = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;
        var all = new List<LogEncoding>
        {
            Utf8,
            Utf16LittleEndian,
            Utf16BigEndian,
            new("windows-1252", "Windows-1252", western, IsSystemCodePage: systemCodePage?.CodePage == western.CodePage),
        };

        if (systemCodePage is not null && all.TrueForAll(e => e.Encoding.CodePage != systemCodePage.CodePage))
        {
            var id = systemCodePage.WebName.ToLowerInvariant();
            all.Add(new(id, id.Replace("windows-", "Windows-", StringComparison.Ordinal), systemCodePage, IsSystemCodePage: true));
        }

        return all;
    }
}
