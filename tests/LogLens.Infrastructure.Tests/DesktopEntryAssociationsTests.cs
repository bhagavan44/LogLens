using System.Xml.Linq;
using LogLens.Infrastructure.Shell;

namespace LogLens.Infrastructure.Tests;

/// <summary>Open with on Linux (FR-P5): the desktop entry, the MIME type of CLEF and the icon, in a folder of the test.</summary>
public sealed class DesktopEntryAssociationsTests : IDisposable
{
    private const string App = "/opt/LogLens/LogLens-1.2.0-linux-x64";

    private readonly string _dir = Directory.CreateTempSubdirectory("loglens-desktop-").FullName;
    private readonly List<string> _tools = [];
    private readonly DesktopEntryAssociations _associations;

    public DesktopEntryAssociationsTests()
        => _associations = new DesktopEntryAssociations(_dir, () => new MemoryStream([1, 2, 3]), (tool, folder) => _tools.Add($"{tool} {Path.GetFileName(folder)}"));

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Registering_writes_the_entry_the_mime_type_and_the_icon()
    {
        _associations.Register(App, ["LOG", ".clef", ".exe"]);

        var entry = File.ReadAllLines(_associations.EntryFile);
        Assert.Equal("[Desktop Entry]", entry[0]);
        Assert.Contains($"Exec=\"{App}\" %F", entry);
        Assert.Contains($"TryExec={App}", entry);
        Assert.Contains("MimeType=text/x-log;application/vnd.serilog.clef;", entry);
        Assert.Contains("StartupWMClass=LogLens", entry);
        Assert.Contains("Icon=" + Path.GetFileNameWithoutExtension(_associations.IconFile), entry);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(_associations.IconFile));

        XNamespace ns = "http://www.freedesktop.org/standards/shared-mime-info";
        var type = Assert.Single(XDocument.Load(_associations.MimeFile).Root!.Elements(ns + "mime-type"));
        Assert.Equal("application/vnd.serilog.clef", type.Attribute("type")!.Value);
        Assert.Equal("*.clef", type.Element(ns + "glob")!.Attribute("pattern")!.Value);

        Assert.Equal(["update-mime-database mime", "update-desktop-database applications"], _tools);
        Assert.Equal([".log", ".clef"], _associations.RegisteredExtensions());
        Assert.Equal(AssociationStatus.Registered, _associations.StatusFor(App));
    }

    [Theory]
    [InlineData("/home/me/My Apps/LogLens", "\"/home/me/My Apps/LogLens\"", "/home/me/My Apps/LogLens")]
    [InlineData("/a/100%/f%F", "env \"/a/100%%/f%%F\"", "/a/100%/f%F")]
    [InlineData("/a/\"b\"/`c`/$d", """
        "/a/\\"b\\"/\\`c\\`/\\$d"
        """, "/a/\"b\"/`c`/$d")]
    [InlineData(@"/a/b\c", """
        "/a/b\\\\c"
        """, @"/a/b\\c")]
    [InlineData("/a/b\nc", "\"/a/b\\nc\"", "/a/b\\nc")]
    public void Any_path_is_written_so_that_it_is_read_back(string path, string exec, string tryExec)
    {
        _associations.Register(path, [".log"]);

        var entry = File.ReadAllLines(_associations.EntryFile);
        Assert.Contains($"Exec={exec} %F", entry);
        Assert.Contains($"TryExec={tryExec}", entry);
        Assert.Equal(path, _associations.RegisteredExePath());
        Assert.Equal(AssociationStatus.Registered, _associations.StatusFor(path));
    }

    /// <summary>The package has the entry as it is: with LogLens on the PATH, and for the types that are registered by default.</summary>
    [Fact]
    public void Only_the_program_and_the_types_differ_from_the_entry_of_the_package()
        => Assert.Equal(
            """
            [Desktop Entry]
            Type=Application
            Name=LogLens
            GenericName=Log Viewer
            Comment=Read, filter and follow log files
            Exec="/opt/LogLens" %F
            TryExec=/opt/LogLens
            Icon=loglens
            Terminal=false
            Categories=Utility;TextTools;
            Keywords=log;logs;tail;serilog;clef;nlog;log4net;
            MimeType=text/plain;
            StartupNotify=false
            StartupWMClass=LogLens

            """.ReplaceLineEndings("\n"),
            DesktopEntryAssociations.EntryFor("/opt/LogLens", [".txt"]));

    [Fact]
    public void Registering_again_replaces_what_was_there()
    {
        _associations.Register("/old/LogLens", [".log", ".clef", ".txt"]);
        Assert.Equal(AssociationStatus.RegisteredElsewhere, _associations.StatusFor(App));
        Assert.Equal("/old/LogLens", _associations.RegisteredExePath());

        _associations.Register(App, [".json"]);
        Assert.Equal([".json"], _associations.RegisteredExtensions());
        Assert.Equal(AssociationStatus.Registered, _associations.StatusFor(App));
        Assert.False(File.Exists(_associations.MimeFile)); // it was only for .clef
    }

    [Fact]
    public void Removing_leaves_the_files_of_other_apps()
    {
        _associations.Unregister(App); // nothing there yet
        Assert.Empty(_tools);
        Assert.Equal(AssociationStatus.NotRegistered, _associations.StatusFor(App));
        Assert.Empty(_associations.RegisteredExtensions());

        _associations.Register(App, LogFileTypes.Known);
        var others = new[] { _associations.EntryFile, _associations.MimeFile, _associations.IconFile }.Select(f => Path.Combine(Path.GetDirectoryName(f)!, "other")).ToList();
        others.Add(Path.Combine(_dir, "applications", "mimeapps.list"));
        others.ForEach(f => File.WriteAllText(f, "x"));

        _associations.Unregister(App);
        Assert.Equal(others.Order(), Directory.EnumerateFiles(_dir, "*", SearchOption.AllDirectories).Order());
        Assert.All(others, f => Assert.Equal("x", File.ReadAllText(f)));
        Assert.Null(_associations.RegisteredExePath());
    }

    [UnixFact]
    public void The_data_folder_follows_the_XDG_specification()
    {
        Assert.Equal("/data", Find("/data", "/home/me"));
        Assert.Equal("/home/me/.local/share", Find(null, "/home/me"));
        Assert.Equal("/home/me/.local/share", Find("relative", "/home/me"));
        Assert.Null(Find(string.Empty, string.Empty));

        static string? Find(string? value, string home) => DesktopEntryAssociations.FindDataHome(name => name == "XDG_DATA_HOME" ? value : null, home);
    }

    [UnixFact]
    public void An_AppImage_is_registered_and_not_the_folder_it_runs_from()
    {
        var environment = new Dictionary<string, string> { ["APPIMAGE"] = "/apps/LogLens.AppImage", ["APPDIR"] = "/tmp/.mount_LogLen1" };
        Assert.Equal("/apps/LogLens.AppImage", Find("/tmp/.mount_LogLen1/usr/bin/LogLens"));
        Assert.Equal("/opt/LogLens", Find("/opt/LogLens")); // started from the terminal of some other AppImage

        environment.Clear();
        Assert.Equal("/opt/LogLens", Find("/opt/LogLens"));

        string? Find(string app) => OpenWithRegistration.FindApp(app, environment.GetValueOrDefault);
    }
}
