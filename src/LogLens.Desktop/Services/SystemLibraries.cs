using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace LogLens.Desktop.Services;

/// <summary>What LogLens needs from the system on Linux, where a minimal installation can lack it.</summary>
internal static partial class SystemLibraries
{
    // The versions of ICU .NET 10 looks for. Its libraries carry the version in their name.
    private const int NewestIcu = 90;
    private const int OldestIcu = 50;

    /// <summary>
    /// Has .NET use its neutral formats when there is no ICU, the library it takes the formats and sort orders of the languages from. Otherwise
    /// it ends the process on the first use of a culture, so this must come before.
    /// </summary>
    /// <returns>Whether ICU is missing.</returns>
    public static bool StartWithoutIcu()
    {
        if (!OperatingSystem.IsLinux() || HasIcu(name => NativeLibrary.TryLoad(name, out _)))
        {
            return false;
        }

        AppContext.SetSwitch("System.Globalization.Invariant", true);
        AppContext.SetSwitch("System.Globalization.PredefinedCulturesOnly", false); // a language asked for by name is then neutral too, not an error
        return true;
    }

    /// <param name="load">Whether the library of this name can be loaded.</param>
    internal static bool HasIcu(Func<string, bool> load)
    {
        for (var version = NewestIcu; version >= OldestIcu; version--)
        {
            var suffix = version.ToString(); // no culture here, not even the invariant one: that already loads ICU
            if (load("libicuuc.so." + suffix) && load("libicui18n.so." + suffix))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Why LogLens can't start, in words the user can act on: .NET buries the name of a missing library in a list of the places it looked in.</summary>
    public static string Explain(Exception failure)
    {
        for (var ex = failure; ex is not null; ex = ex.InnerException)
        {
            if (ex is DllNotFoundException && MissingLibrary().Match(ex.Message) is { Success: true } missing)
            {
                var name = missing.Groups[1].Value;
                return name is "libSkiaSharp.so" or "libHarfBuzzSharp.so"
                    ? $"{name} is missing. It comes with LogLens and has to stay in the same folder."
                    : $"The library {name} is missing. Install it with the package manager of your system.";
            }
        }

        return failure.Message;
    }

    /// <summary>The first library the loader of Linux complains about is the one that is missing; the rest are other spellings of the one that needs it.</summary>
    [GeneratedRegex(@"(lib[^\s/]+\.so[.\d]*): cannot open shared object file")]
    private static partial Regex MissingLibrary();
}
