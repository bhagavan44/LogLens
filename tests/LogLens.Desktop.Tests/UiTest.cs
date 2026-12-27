using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;
using LogLens.Desktop.Tests;
using LogLens.Desktop.Views;
using LogLens.Infrastructure;
using LogLens.ViewModels;
using Microsoft.Extensions.DependencyInjection;

[assembly: AvaloniaTestApplication(typeof(TestApp))]
[assembly: CollectionBehavior(DisableTestParallelization = true)] // the tests share one application, and with it its theme

namespace LogLens.Desktop.Tests;

/// <summary>The real application on a headless platform that draws with Skia, so that frames can be looked at.</summary>
internal static class TestApp
{
    public static AppBuilder BuildAvaloniaApp()
    {
        Shortcuts.Current = new Shortcuts(DesktopKind.Linux);
        return AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithAppFonts();
    }
}

/// <summary>
/// Base of the UI tests: a profile in a temporary folder and the app's own services on it. The main window is created with
/// <see cref="ShowMainWindow"/>, after the test has put into the settings and the state what it needs.
/// </summary>
public abstract class UiTest : IDisposable
{
    /// <summary>Set this environment variable to a folder to keep the frames the tests render, as PNG files.</summary>
    private const string FramesVariable = "LOGLENS_FRAMES";

    private readonly ServiceProvider _services;
    private MainWindow? _window;

    protected UiTest()
    {
        Folder = Directory.CreateTempSubdirectory("loglens-ui-").FullName;
        _services = AppServices.Create(new AppPaths(Folder, Folder), Serilog.Core.Logger.None, Folder);
    }

    /// <summary>A folder of this test, deleted after it.</summary>
    protected string Folder { get; }

    private protected SettingsService Settings => Service<SettingsService>();

    private protected MainViewModel ViewModel => Service<MainViewModel>();

    private protected T Service<T>()
        where T : notnull
        => _services.GetRequiredService<T>();

    /// <param name="hintsSeen">Whether the first-run hints were shown before: they would be in the way of the other tests.</param>
    private protected MainWindow ShowMainWindow(ThemePreference theme = ThemePreference.Light, bool hintsSeen = true)
    {
        Settings.Update(s => s with { Theme = theme, HintsSeen = hintsSeen });
        _window = Service<MainWindow>();
        _window.FileAssociations = null; // the ones of the user who runs the tests
        _window.Show();
        Dispatcher.UIThread.RunJobs();
        return _window;
    }

    /// <summary>Writes a log of <paramref name="events"/> events and returns its path.</summary>
    protected string WriteLog(string name, int events = 3)
    {
        var path = Path.Combine(Folder, name);
        File.WriteAllLines(path, Enumerable.Range(1, events).Select(i => $"2026-11-13 10:15:{i % 60:00}.000 +00:00 [INF] Order {i} shipped"));
        return path;
    }

    /// <summary>Renders the window. With <c>LOGLENS_FRAMES</c> set, the frame is also saved there under <paramref name="name"/>.</summary>
    internal static WriteableBitmap Render(TopLevel window, [CallerMemberName] string name = "")
    {
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Nothing was rendered.");
        if (Environment.GetEnvironmentVariable(FramesVariable) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            frame.Save(Path.Combine(folder, name + ".png"), new PngBitmapEncoderOptions());
        }

        return frame;
    }

    /// <summary>The colour of one pixel of a frame.</summary>
    internal static Color PixelAt(WriteableBitmap frame, int x, int y)
    {
        using var buffer = frame.Lock();
        var bytes = new byte[4];
        System.Runtime.InteropServices.Marshal.Copy(buffer.Address + (y * buffer.RowBytes) + (x * 4), bytes, 0, 4);
        return buffer.Format == Avalonia.Platform.PixelFormats.Bgra8888
            ? Color.FromRgb(bytes[2], bytes[1], bytes[0])
            : Color.FromRgb(bytes[0], bytes[1], bytes[2]);
    }

    /// <summary>Lets the UI run until <paramref name="condition"/> holds; reading files happens on other threads.</summary>
    protected static async Task WaitFor(Func<bool> condition, [CallerArgumentExpression(nameof(condition))] string what = "")
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, $"Waited too long for {what}");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    public void Dispose()
    {
        _window?.Close();
        foreach (var log in ViewModel.Tabs.ToList())
        {
            ViewModel.CloseTab(log);
        }

        _services.Dispose();
        Application.Current!.RequestedThemeVariant = ThemeVariant.Default;
        Directory.Delete(Folder, recursive: true);
        GC.SuppressFinalize(this);
    }
}
