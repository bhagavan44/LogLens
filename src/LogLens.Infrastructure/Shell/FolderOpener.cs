using System.ComponentModel;
using System.Diagnostics;

namespace LogLens.Infrastructure.Shell;

/// <summary>Shows a folder in the file manager of the system: Explorer, Finder, or what the Linux desktop uses.</summary>
public static class FolderOpener
{
    // xdg-open ends at once when it handed the folder over or found nothing to open it with. On a desktop it doesn't know it runs the file
    // manager itself and ends with it: that is not waited for.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>Opens <paramref name="folder"/>, which is created when LogLens had nothing to put in it yet.</summary>
    /// <exception cref="IOException">The folder can't be created, or there is no file manager.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder can't be created.</exception>
    public static Task OpenAsync(string folder)
        => OperatingSystem.IsWindows() ? OpenAsync(folder, "explorer.exe", checkExitCode: false) // Explorer's exit code is 1 when all is well
            : OpenAsync(folder, OperatingSystem.IsMacOS() ? "open" : "xdg-open", checkExitCode: true);

    internal static async Task OpenAsync(string folder, string command, bool checkExitCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        await Task.Run(async () =>
        {
            PrivateFiles.CreateFolder(folder);
            using var process = Start(folder, command);
            if (!checkExitCode)
            {
                return;
            }

            using var patience = new CancellationTokenSource(Patience);
            try
            {
                await process.WaitForExitAsync(patience.Token);
            }
            catch (OperationCanceledException)
            {
                return; // the file manager is open
            }

            if (process.ExitCode != 0)
            {
                throw new IOException("This system has no file manager that LogLens can use.");
            }
        });
    }

    private static Process Start(string folder, string command)
    {
        try
        {
            return Process.Start(new ProcessStartInfo(command) { ArgumentList = { folder }, UseShellExecute = false })
                ?? throw new IOException($"{command} could not be started.");
        }
        catch (Win32Exception ex)
        {
            throw new IOException($"This system has no file manager that LogLens can use ({command} could not be started).", ex);
        }
    }
}
