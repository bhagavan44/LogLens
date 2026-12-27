using System.IO.Enumeration;

namespace LogLens.Infrastructure.Loading;

/// <summary>A file offered by Open folder.</summary>
public sealed record LogFileInfo(string Path, string Name, long Length, DateTime LastWriteTime);

/// <summary>Lists the log files in a folder that match a pattern (Open folder, FR-O3).</summary>
public static class FolderScanner
{
    public const string DefaultPatterns = Core.Remote.FilePatterns.Default;

    /// <summary>More files than this are not listed: a folder with tens of thousands of files is not a log folder.</summary>
    public const int MaxFiles = 5000;

    private static readonly char[] InvalidPatternChars = [.. Path.GetInvalidFileNameChars().Where(c => c is not '*' and not '?')];

    /// <summary>
    /// The files in <paramref name="folder"/> matching any of <paramref name="patterns"/> (wildcards separated by <c>;</c> or <c>,</c>; the
    /// default ones when empty), sorted by path, which is also time order for date-stamped rolling logs such as <c>log20261113.txt</c>.
    /// </summary>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder can't be read.</exception>
    /// <exception cref="IOException">The folder can't be read.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled; a large tree takes long to walk.</exception>
    public static IReadOnlyList<LogFileInfo> Enumerate(
        string folder,
        string? patterns = null,
        bool includeSubfolders = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        var list = ParsePatterns(patterns);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = includeSubfolders,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.System,
        };

        var directory = new DirectoryInfo(folder);
        if (!directory.Exists)
        {
            throw new DirectoryNotFoundException($"{folder} does not exist.");
        }

        // One walk for all patterns. The filter runs for every entry, so a cancelled scan stops also where nothing matches.
        var files = new FileSystemEnumerable<FileInfo>(directory.FullName, (ref FileSystemEntry entry) => (FileInfo)entry.ToFileSystemInfo(), options)
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return !entry.IsDirectory && Matches(list, entry.FileName);
            },
        };

        var found = new List<LogFileInfo>();
        foreach (var info in files)
        {
            if (Target(info) is not { Exists: true } target)
            {
                continue; // a link to a file that is gone, or one deleted meanwhile
            }

            found.Add(new LogFileInfo(info.FullName, info.Name, target.Length, target.LastWriteTime));
            if (found.Count >= MaxFiles)
            {
                break;
            }
        }

        return [.. found.OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ThenBy(f => f.Path, StringComparer.Ordinal)];
    }

    /// <summary>
    /// The file <paramref name="file"/> stands for. On Linux and macOS a log is often a link (the "current" file of a rolling log, container
    /// logs), whose own size and time say nothing about the log. Null when the link leads nowhere.
    /// </summary>
    private static FileInfo? Target(FileInfo file)
    {
        if (OperatingSystem.IsWindows() || !file.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return file;
        }

        try
        {
            return file.ResolveLinkTarget(returnFinalTarget: true) as FileInfo;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null; // links in a circle, or no right to look
        }
    }

    private static bool Matches(IReadOnlyList<string> patterns, ReadOnlySpan<char> name)
    {
        foreach (var pattern in patterns)
        {
            if (FileSystemName.MatchesSimpleExpression(pattern, name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The wildcards in <paramref name="patterns"/>; the default ones when it holds none that can be used.</summary>
    public static IReadOnlyList<string> ParsePatterns(string? patterns)
    {
        var list = (patterns ?? string.Empty)
            .Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => p.Length > 0 && p.IndexOfAny(InvalidPatternChars) < 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return list.Count > 0 ? list : DefaultPatterns.Split(';');
    }
}
