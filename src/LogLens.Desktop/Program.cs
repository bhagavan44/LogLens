using Avalonia;
using LogLens.Desktop.Services;
using LogLens.Infrastructure;
using LogLens.Infrastructure.Instances;
using LogLens.Infrastructure.Shell;

namespace LogLens.Desktop;

/// <summary>
/// Entry point. Before any window is created it looks for a running LogLens with the same profile: if there is one, the command line is
/// handed over (the file opens there) and this process exits at once.
/// </summary>
public static class Program
{
    /// <summary>Starts a separate LogLens on purpose, without handing over to a running one.</summary>
    public const string NewWindowOption = "--new-window";

    /// <summary>The command line this process was started with.</summary>
    internal static CommandLine CommandLine { get; private set; } = new([], null);

    /// <summary>Where settings and state live for this run (FR-P6); null until they are known.</summary>
    internal static AppPaths? Paths { get; private set; }

    /// <summary>The single-instance channel; null with <see cref="NewWindowOption"/>.</summary>
    internal static SingleInstance? Instance { get; private set; }

    /// <summary>Why LogLens can't start; the app then shows only this.</summary>
    internal static string? StartupProblem { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        if (SystemLibraries.StartWithoutIcu()) // first: nothing may use a culture before
        {
            Console.Error.WriteLine($"{AppInfo.Name}: the ICU library (libicu) is not installed, so numbers and sort orders don't follow your language.");
        }

        var folder = WorkingDirectory();
        CommandLine = CommandLine.Parse(args, folder);
        try
        {
            Paths = AppPaths.Resolve(CommandLine, folder);
        }
        catch (ArgumentException ex)
        {
            // --data-dir without a usable folder: stop rather than quietly use the real profile, which the option is there to avoid.
            ShowStartupProblem(ex.Message);
            return 2;
        }

        if (!args.Contains(NewWindowOption, StringComparer.OrdinalIgnoreCase))
        {
            Instance = SingleInstance.Claim(Paths.InstanceKey, new LaunchRequest(folder, args), WindowsForeground.Allow);
            if (Instance is null)
            {
                return 0; // handed over to the running LogLens
            }
        }

        try
        {
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime([]);
        }
        catch (Exception ex)
        {
            // No display to open the window on, a library that is not installed, or an exception the crash policy refused to survive.
            App.ReportCrash(ex, "main loop", survived: false);
            Console.Error.WriteLine($"{AppInfo.Name} had to close: {SystemLibraries.Explain(ex)}");
            return 1;
        }
        finally
        {
            Instance?.Dispose();
        }
    }

    /// <summary>The app without a lifetime. The name is the one Avalonia's design-time tools look for.</summary>
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new X11PlatformOptions { WmClass = DesktopEntryAssociations.WindowClass })
            .WithAppFonts();

    /// <summary>Says why LogLens can't start on the terminal, and in a window where there is a display.</summary>
    private static void ShowStartupProblem(string message)
    {
        Console.Error.WriteLine($"{AppInfo.Name}: {message}");
        StartupProblem = message;
        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime([]);
        }
        catch (Exception)
        {
            // no display: the terminal has the message
        }
    }

    /// <summary>The folder LogLens was started in; the root folder when that one has been deleted, which .NET reports as an error on Unix.</summary>
    private static string WorkingDirectory()
    {
        try
        {
            return Environment.CurrentDirectory;
        }
        catch (IOException)
        {
            return Path.GetPathRoot(AppContext.BaseDirectory)!;
        }
    }
}
