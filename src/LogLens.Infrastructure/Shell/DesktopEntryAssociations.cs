using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace LogLens.Infrastructure.Shell;

/// <summary>
/// Per-user <i>Open with</i> registration on Linux (FR-P5), as the freedesktop.org specifications describe it: a desktop entry with the MIME
/// types of the chosen files, an icon, and for <c>.clef</c>, which no system knows, a MIME type of its own. Everything is in
/// <c>$XDG_DATA_HOME</c>. The list of default programs (<c>mimeapps.list</c>) is never touched. <see cref="Unregister"/> removes every file
/// <see cref="Register"/> wrote.
/// </summary>
public sealed class DesktopEntryAssociations : IFileAssociations
{
    /// <summary>The class of LogLens's windows on X11. The desktop entry names it, so that the desktop gives the window the entry's name and icon.</summary>
    public const string WindowClass = "LogLens";

    /// <summary>The media type that Serilog's own tools use for CLEF.</summary>
    internal const string ClefType = "application/vnd.serilog.clef";

    private const string MimePackage =
        $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <mime-info xmlns="http://www.freedesktop.org/standards/shared-mime-info">
          <mime-type type="{ClefType}">
            <comment>CLEF log</comment>
            <sub-class-of type="text/plain"/>
            <generic-icon name="text-x-generic"/>
            <glob pattern="*.clef"/>
          </mime-type>
        </mime-info>

        """;

    private static readonly TimeSpan ToolPatience = TimeSpan.FromSeconds(30);

    private static readonly Dictionary<string, string> MimeTypes = new()
    {
        [".log"] = "text/x-log",
        [".clef"] = ClefType,
        [".txt"] = "text/plain",
        [".json"] = "application/json",
    };

    private readonly string _applications;
    private readonly string _mime;
    private readonly string _iconTheme;
    private readonly Func<Stream> _openIcon;
    private readonly Action<string, string> _runTool;

    /// <param name="dataHome">The user's data folder, see <see cref="FindDataHome"/>.</param>
    /// <param name="openIcon">The icon of the app: a PNG file of 256 by 256 pixels.</param>
    public DesktopEntryAssociations(string dataHome, Func<Stream> openIcon)
        : this(dataHome, openIcon, RunTool)
    {
    }

    /// <summary>Test seam: <paramref name="runTool"/> gets the program that brings a database of the desktop up to date, and its folder.</summary>
    internal DesktopEntryAssociations(string dataHome, Func<Stream> openIcon, Action<string, string> runTool)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataHome);
        _openIcon = openIcon ?? throw new ArgumentNullException(nameof(openIcon));
        _runTool = runTool;
        _applications = Path.Combine(dataHome, "applications");
        _mime = Path.Combine(dataHome, "mime");
        _iconTheme = Path.Combine(dataHome, "icons", "hicolor");
    }

    internal string EntryFile => Path.Combine(_applications, "loglens.desktop");

    internal string MimeFile => Path.Combine(_mime, "packages", "loglens.xml");

    internal string IconFile => Path.Combine(_iconTheme, "256x256", "apps", "loglens.png");

    /// <summary><c>$XDG_DATA_HOME</c>, or <c>~/.local/share</c> when that is not set or not a full path; null without a home folder.</summary>
    internal static string? FindDataHome(Func<string, string?> environmentVariable, string home)
        => environmentVariable("XDG_DATA_HOME") is { } value && Path.IsPathFullyQualified(value) ? value
            : Path.IsPathFullyQualified(home) ? Path.Combine(home, ".local", "share")
            : null;

    public void Register(string exePath, IEnumerable<string> extensions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exePath);
        ArgumentNullException.ThrowIfNull(extensions);
        var wanted = LogFileTypes.Known.Intersect(extensions.Select(LogFileTypes.Normalise).OfType<string>()).ToList();
        if (wanted.Count == 0)
        {
            Unregister(exePath);
            return;
        }

        using (var icon = _openIcon())
        {
            Write(IconFile, icon);
        }

        Directory.SetLastWriteTimeUtc(_iconTheme, DateTime.UtcNow); // what tells a desktop that its icon cache is out of date
        if (wanted.Contains(".clef"))
        {
            Write(MimeFile, MimePackage);
            UpdateMimeTypes();
        }
        else if (Delete(MimeFile))
        {
            UpdateMimeTypes();
        }

        Write(EntryFile, EntryFor(exePath, wanted)); // last: this is what makes the desktop offer LogLens
        UpdateApplications();
    }

    public void Unregister(string exePath)
    {
        if (Delete(EntryFile))
        {
            UpdateApplications();
        }

        if (Delete(MimeFile))
        {
            UpdateMimeTypes();
        }

        if (Delete(IconFile))
        {
            Directory.SetLastWriteTimeUtc(_iconTheme, DateTime.UtcNow);
        }
    }

    public IReadOnlyList<string> RegisteredExtensions()
    {
        var types = ReadEntry("MimeType")?.Split(';') ?? [];
        return [.. LogFileTypes.Known.Where(extension => types.Contains(MimeTypes[extension]))];
    }

    public AssociationStatus StatusFor(string exePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exePath);
        return RegisteredExePath() is not { } registered || RegisteredExtensions().Count == 0 ? AssociationStatus.NotRegistered
            : registered == exePath ? AssociationStatus.Registered
            : AssociationStatus.RegisteredElsewhere;
    }

    public string? RegisteredExePath() => ReadEntry("TryExec") is { Length: > 0 } path ? UnescapeValue(path) : null;

    /// <summary>
    /// The desktop entry. <c>TryExec</c> hides it when the app is gone. <c>StartupNotify</c> is off because a second launch opens no window of
    /// its own, and the desktop would wait for one.
    /// </summary>
    internal static string EntryFor(string exePath, IEnumerable<string> extensions)
        => $"""
            [Desktop Entry]
            Type=Application
            Name=LogLens
            GenericName=Log Viewer
            Comment=Read, filter and follow log files
            Exec={EscapeValue(CommandFor(exePath))} %F
            TryExec={EscapeValue(exePath)}
            Icon=loglens
            Terminal=false
            Categories=Utility;TextTools;
            Keywords=log;logs;tail;serilog;clef;nlog;log4net;
            MimeType={string.Concat(extensions.Select(e => MimeTypes[e] + ";"))}
            StartupNotify=false
            StartupWMClass={WindowClass}

            """;

    /// <summary>
    /// The quoted path. GNOME's library looks for the program before it undoes the doubling of a percent sign, and drops the entry when there is
    /// none of that name. So <c>env</c> starts an app whose path has one.
    /// </summary>
    private static string CommandFor(string exePath) => (exePath.Contains('%') ? "env " : string.Empty) + QuoteArgument(exePath);

    /// <summary>One argument of <c>Exec</c>: in double quotes, in which <c>" ` $ \</c> need a backslash. A percent sign is doubled, as it starts a field code.</summary>
    private static string QuoteArgument(string argument)
    {
        var quoted = new StringBuilder("\"");
        foreach (var c in argument)
        {
            quoted.Append(c switch
            {
                '"' or '`' or '$' or '\\' => $"\\{c}",
                '%' => "%%",
                _ => c.ToString(),
            });
        }

        return quoted.Append('"').ToString();
    }

    /// <summary>The escapes of every text value in a desktop entry. For <c>Exec</c> they come on top of its quoting.</summary>
    private static string EscapeValue(string value)
        => value.Replace(@"\", @"\\").Replace("\n", @"\n").Replace("\t", @"\t").Replace("\r", @"\r");

    private static string UnescapeValue(string value)
    {
        var text = new StringBuilder();
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] != '\\' || i + 1 == value.Length)
            {
                text.Append(value[i]);
                continue;
            }

            i++;
            text.Append(value[i] switch { 'n' => '\n', 't' => '\t', 'r' => '\r', 's' => ' ', var c => c });
        }

        return text.ToString();
    }

    /// <summary>A value of the registered entry as it is written there; null when there is none.</summary>
    private string? ReadEntry(string key)
    {
        try
        {
            return File.ReadLines(EntryFile)
                .TakeWhile((line, i) => i == 0 || !line.StartsWith('[')) // the first group; others are actions
                .FirstOrDefault(line => line.StartsWith(key + "=", StringComparison.Ordinal))?[(key.Length + 1)..];
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static void Write(string path, string text) => Write(path, new MemoryStream(Encoding.UTF8.GetBytes(text)));

    /// <summary>Swapped in, so that a desktop that watches the folder never reads half a file.</summary>
    private static void Write(string path, Stream content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        try
        {
            using (var file = File.Create(temp))
            {
                content.CopyTo(file);
            }

            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }

    private static bool Delete(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        File.Delete(path);
        return true;
    }

    private void UpdateApplications() => _runTool("update-desktop-database", _applications);

    private void UpdateMimeTypes() => _runTool("update-mime-database", _mime);

    /// <summary>Runs a tool of the desktop. A desktop without it doesn't need it, or notices the change by itself.</summary>
    private static void RunTool(string program, string folder)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(program)
            {
                ArgumentList = { folder },
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            });
            process?.BeginOutputReadLine(); // read and dropped: it warns about files of other apps
            process?.BeginErrorReadLine();
            process?.WaitForExit(ToolPatience);
        }
        catch (Win32Exception)
        {
            // not installed
        }
    }
}
