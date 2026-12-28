using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using LogLens.Core.Diagnostics;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;
using LogLens.Desktop.Views;
using LogLens.Infrastructure.Diagnostics;
using LogLens.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace LogLens.Desktop;

/// <summary>The application: start-up, the crash policy (NFR-12) and handing later launches to the window.</summary>
public partial class App : Application
{
    private static int _closingReported;
    private readonly CrashPolicy _crashPolicy = new();
    private MainWindow? _window;

    /// <summary>LogLens's own diagnostics log (NFR-12); writes nothing until the paths are known.</summary>
    /// <summary>Events from which the memory used to read a log is worth collecting at once.</summary>
    private const int LargeLog = 50_000;

    internal static Serilog.ILogger Log { get; private set; } = Serilog.Core.Logger.None;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        // Without a desktop lifetime this is a design tool or a UI test: those create the windows they need themselves.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            if (Program.StartupProblem is { } problem)
            {
                desktop.MainWindow = new StartupProblemWindow(problem);
            }
            else
            {
                Start(desktop);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void Start(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var paths = Program.Paths ?? throw new InvalidOperationException("The app was started without Program.Main.");
        Dispatcher.UIThread.UnhandledException += (_, e) => e.Handled = TryContinueAfter(e.Exception, "UI callback");

        // NFR-12: an exception that ends the process (a worker thread) still leaves a report.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
            {
                ReportCrash(ex, "unhandled exception", survived: false);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Warning(e.Exception, "A background task failed and nobody waited for it");
            e.SetObserved();
        };

        Log = DiagnosticsLog.Create(paths);
        Log.Information("LogLens {Version} started; settings in {Folder}", AppInfo.Version, paths.RoamingRoot);
        var services = AppServices.Create(paths, Log);

        // Compile the template regexes and JIT the parser on a pool thread while the window starts, so the first file opens sooner (NFR-2).
        _ = Task.Run(WarmUpParser);

        var window = services.GetRequiredService<MainWindow>();
        _window = window;
        if (window.NativeMenus is { } menus)
        {
            NativeMenu.SetMenu(this, menus.Application); // now: Avalonia puts an About of its own there when it finds none
        }

        if (PlatformSettings is { } system)
        {
            var settings = services.GetRequiredService<SettingsService>();
            system.ColorValuesChanged += (_, _) => ThemeService.Apply(settings.Current.Theme); // the contrast (UX-6)
        }

        // macOS: a file opened in the Finder, also the one LogLens was started with. It arrives when the main loop runs, after the window is made.
        if (this.TryGetFeature<IActivatableLifetime>() is { } activation)
        {
            activation.Activated += (_, e) => window.HandleActivation(e);
        }

        desktop.MainWindow = window;
        desktop.Exit += (_, _) =>
        {
            // Says goodbye to the SSH hosts (FR-O7), but doesn't wait for one that stopped answering.
            Task.Run(services.GetRequiredService<RemoteHosts>().Close).Wait(TimeSpan.FromSeconds(2));
            Log.Information("LogLens closed");
            (Log as IDisposable)?.Dispose(); // flushes the file
        };

        // Only the LogLens that owns the profile remembers the open logs; a --new-window one leaves the session alone.
        var primary = Program.Instance is { IsPrimary: true };
        var viewModel = window.ViewModel;
        viewModel.RemembersSession = primary;

        // NFR-12: reading a log that failed with a bug (not a missing or locked file) is shown as a notice and written here.
        viewModel.BackgroundError += (_, ex) => Log.Error(ex, "Reading a log failed unexpectedly");

        // NFR-2: how long reading took, without the names of the logs; build/measure-perf-desktop.py reads it.
        viewModel.Tabs.CollectionChanged += (_, e) =>
        {
            if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add)
            {
                LogWhenRead((LogViewModel)e.NewItems![0]!);
            }
        };

        // "Open with" / command line: LogLens [--data-dir <folder>] [--merge] [<log file> ...]; otherwise what was open last time (FR-P3).
        if (Program.CommandLine.Files.Count > 0)
        {
            window.Open(Program.CommandLine.Files, Program.CommandLine.Merge);
        }
        else if (primary && services.GetRequiredService<SettingsService>().Current.RestoreSession)
        {
            _ = viewModel.RestoreSessionAsync();
        }

        // Later starts ("Open with", a second LogLens) hand their command line to this window.
        if (Program.Instance is { IsPrimary: true } instance)
        {
            instance.Listen(request => Dispatcher.UIThread.Post(() => window.HandleLaunch(request)));
        }
    }

    private static async Task ReleaseReadingMemoryAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(false); // the first rows are drawn by then
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }

    private void LogWhenRead(LogViewModel log)
    {
        void Report()
        {
            var events = log.Document.Events.Count;
            Log?.Information("Read a log of {Events} events in {Milliseconds:0} ms", events, log.Document.LoadTime.TotalMilliseconds);
            if (events >= LargeLog)
            {
                // NFR-5: what reading left behind stays committed otherwise, more than a third of the memory of a large log.
                _ = ReleaseReadingMemoryAsync();
            }
        }

        if (!log.IsLoading)
        {
            Report();
            return;
        }

        void OnChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(LogViewModel.IsLoading) && !log.IsLoading)
            {
                log.PropertyChanged -= OnChanged;
                Report();
            }
        }

        log.PropertyChanged += OnChanged;
    }

    private static void WarmUpParser()
    {
        try
        {
            new Core.Formats.Text.PlainTextLogParser().Parse("2026-11-13 00:00:00.000 +00:00 [INF] warm up\nSystem.Exception: x\n   at A.B()\n");
        }
        catch (Exception)
        {
            // purely an optimisation; never let it affect start-up
        }
    }

    /// <summary>
    /// Judges an exception that escaped UI code. The viewer never writes the logs it shows, so a failure in one command is reported in the
    /// notice bar and survived; a corrupted runtime or a failure that keeps repeating still ends the process (<see cref="CrashPolicy"/>).
    /// </summary>
    private bool TryContinueAfter(Exception exception, string source)
    {
        if (_window is not { IsVisible: true } window || _crashPolicy.Decide(exception) != CrashDecision.Continue)
        {
            ReportCrash(exception, source, survived: false);
            return false;
        }

        ReportCrash(exception, source, survived: true);
        window.ReportUnexpectedError(exception);
        return true;
    }

    /// <summary>Logs the exception and writes a crash report next to the diagnostics log (NFR-12). Never throws.</summary>
    internal static void ReportCrash(Exception exception, string source, bool survived)
    {
        if (!survived && Interlocked.Exchange(ref _closingReported, 1) == 1)
        {
            return; // already reported: the process is on its way out
        }

        try
        {
            Log.Error(exception, "Unhandled exception in {Source}; {Outcome}", source, survived ? "carried on" : "closing");
            if (Program.Paths is { } paths)
            {
                CrashReports.Write(paths, exception, source, AppInfo.Version, survived);
            }

            if (!survived)
            {
                (Log as IDisposable)?.Dispose();
            }
        }
        catch (Exception)
        {
            // reporting must never cause a second failure
        }
    }
}
