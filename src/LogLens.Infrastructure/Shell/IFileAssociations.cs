namespace LogLens.Infrastructure.Shell;

/// <summary>Whether LogLens is in the system's Open with list, and whether that entry still runs this copy of the app.</summary>
public enum AssociationStatus
{
    NotRegistered,

    /// <summary>Registered, and the command runs this exe.</summary>
    Registered,

    /// <summary>Registered for another copy of the app: the exe was moved, renamed by an update, or a second copy was registered.</summary>
    RegisteredElsewhere,
}

/// <summary>Per-user <i>Open with</i> registration (FR-P5), which every platform does its own way. It never changes an extension's default program.</summary>
public interface IFileAssociations
{
    /// <summary>Registers <paramref name="exePath"/> for exactly <paramref name="extensions"/> (those not in <see cref="LogFileTypes.Known"/> are ignored).</summary>
    void Register(string exePath, IEnumerable<string> extensions);

    /// <summary>Removes everything <see cref="Register"/> wrote. Safe to call when nothing is registered.</summary>
    void Unregister(string exePath);

    /// <summary>The extensions whose Open with list includes LogLens.</summary>
    IReadOnlyList<string> RegisteredExtensions();

    AssociationStatus StatusFor(string exePath);

    /// <summary>The exe the registered command runs, or null when LogLens is not registered.</summary>
    string? RegisteredExePath();
}

/// <summary>The file types LogLens offers to be registered for, on every platform.</summary>
public static class LogFileTypes
{
    /// <summary>The types offered in the settings (FR-P5). Only these can be registered.</summary>
    public static IReadOnlyList<string> Known { get; } = [".log", ".clef", ".txt", ".json"];

    /// <summary>
    /// Ticked until the user chooses (FR-P5): <c>.log</c> and <c>.clef</c>. <c>.txt</c> and <c>.json</c> are too general to claim.
    /// </summary>
    public static IReadOnlyList<string> Default { get; } = [".log", ".clef"];

    /// <summary>The known extension that <paramref name="extension"/> means (<c>LOG</c> is <c>.log</c>), or null.</summary>
    internal static string? Normalise(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return null;
        }

        var e = extension.Trim().ToLowerInvariant();
        if (!e.StartsWith('.'))
        {
            e = "." + e;
        }

        return Known.Contains(e) ? e : null;
    }
}
