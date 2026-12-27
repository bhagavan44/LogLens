using System.Security;

namespace LogLens.Infrastructure.Shell;

/// <summary>What the settings show about <i>Open with</i>.</summary>
/// <param name="Chosen">The file types to tick.</param>
/// <param name="CanRemove">Whether there is something to remove.</param>
/// <param name="Text">The state in words, or why something didn't work.</param>
public sealed record OpenWithState(IReadOnlyList<string> Chosen, bool CanRemove, string Text);

/// <summary>
/// <i>Open with</i> as the settings offer it (FR-P5): registers this copy of LogLens for the ticked file types, and says how things are. A
/// failure is part of the answer, never an exception.
/// </summary>
public sealed class OpenWithRegistration(IFileAssociations associations, string exePath)
{
    private readonly IFileAssociations _associations = associations ?? throw new ArgumentNullException(nameof(associations));
    private readonly string _exePath = !string.IsNullOrWhiteSpace(exePath) ? exePath : throw new ArgumentException("The path of the app is missing.", nameof(exePath));

    /// <summary>How this system registers apps for file types; null where LogLens can't do it, and the settings then don't offer it.</summary>
    public static IFileAssociations? ForThisSystem() => OperatingSystem.IsWindows() ? new FileAssociations() : null;

    public OpenWithState Read()
    {
        try
        {
            var registered = _associations.RegisteredExtensions();
            var types = string.Join(", ", registered);
            return _associations.StatusFor(_exePath) switch
            {
                AssociationStatus.Registered => new(registered, true, $"Registered for {types}."),
                AssociationStatus.RegisteredElsewhere => new(
                    registered,
                    true,
                    $"Registered for {types}, but for a copy of LogLens in another place ({_associations.RegisteredExePath()}). Press Register to use this one ({_exePath})."),
                _ => new(LogFileTypes.Default, false, "Not registered."),
            };
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            return new(LogFileTypes.Default, true, "Couldn't read the registration: " + ex.Message);
        }
    }

    /// <summary>Registers for exactly <paramref name="extensions"/>.</summary>
    public OpenWithState Register(IReadOnlyList<string> extensions)
    {
        ArgumentNullException.ThrowIfNull(extensions);
        return extensions.Count == 0
            ? Read() with { Chosen = extensions, Text = "Tick at least one file type, or use Remove." }
            : Change(() => _associations.Register(_exePath, extensions), extensions);
    }

    public OpenWithState Unregister(IReadOnlyList<string> chosen) => Change(() => _associations.Unregister(_exePath), chosen);

    private OpenWithState Change(Action change, IReadOnlyList<string> chosen)
    {
        try
        {
            change();
            return Read();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            return Read() with { Chosen = chosen, Text = "Couldn't change the registration: " + ex.Message };
        }
    }

    private static bool IsExpected(Exception ex) => ex is UnauthorizedAccessException or IOException or SecurityException;
}
