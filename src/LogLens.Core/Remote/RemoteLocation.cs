using System.Globalization;

namespace LogLens.Core.Remote;

/// <summary>
/// A file on an SSH host, written as <c>sftp://user@host[:port]/absolute/path</c>. That string is the file's identity everywhere a local
/// path would be used (tabs, recent files, the session, bookmarks, an event's source file), so it must stay stable: the path is kept as
/// it is (not percent-encoded) and the port is left out when it is 22.
/// </summary>
public readonly record struct RemoteLocation(string UserName, string Host, int Port, string Path)
{
    public const string Scheme = "sftp://";

    /// <summary>Compares local file paths as the platform does (<see cref="LocalPath"/>), and SFTP file paths by login, host, port and the case-sensitive server path.</summary>
    public static IEqualityComparer<string?> FilePathComparer { get; } = new LogFilePathComparer(LocalPath.IgnoresCase);

    /// <summary>Test seam: <see cref="FilePathComparer"/> for a platform whose local paths ignore case, or don't.</summary>
    internal static IEqualityComparer<string?> ComparerFor(bool localIgnoresCase) => new LogFilePathComparer(localIgnoresCase);

    /// <summary>True for an <c>sftp://</c> location (which is never a local path).</summary>
    public static bool IsRemote(string? path) => path is not null && path.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase);

    /// <summary>A local path made absolute, or a remote location unchanged.</summary>
    /// <exception cref="ArgumentException">A local path that isn't valid.</exception>
    public static string Normalise(string path)
        => IsRemote(path) ? path : System.IO.Path.GetFullPath(path);

    /// <summary>Reads <c>sftp://user@host[:port]/path</c>. The user name and an absolute path are required.</summary>
    public static bool TryParse(string? text, out RemoteLocation location)
    {
        location = default;
        if (!TryParseParts(text, out var user, out var host, out var port, out var path))
        {
            return false;
        }

        location = new RemoteLocation(user.ToString(), host.ToString(), port, path.ToString());
        return true;
    }

    private static bool TryParseParts(string? text, out ReadOnlySpan<char> user, out ReadOnlySpan<char> host, out int port, out ReadOnlySpan<char> path)
    {
        user = host = path = default;
        port = RemoteHost.DefaultSshPort;
        if (!IsRemote(text))
        {
            return false;
        }

        var rest = text!.AsSpan(Scheme.Length);
        var slash = rest.IndexOf('/');
        if (slash <= 0)
        {
            return false;
        }

        var authority = rest[..slash];
        path = rest[slash..];
        var at = authority.LastIndexOf('@');
        if (at <= 0)
        {
            return false;
        }

        user = authority[..at];
        var hostPort = authority[(at + 1)..];

        if (hostPort.StartsWith("["))
        {
            // [IPv6 address] or [address]:port
            var close = hostPort.IndexOf(']');
            if (close < 2)
            {
                return false;
            }

            host = hostPort[1..close];
            var after = hostPort[(close + 1)..];
            if (after.Length > 0 && (after[0] != ':' || !TryPort(after[1..], out port)))
            {
                return false;
            }
        }
        else
        {
            var colon = hostPort.LastIndexOf(':');
            if (colon >= 0)
            {
                if (!TryPort(hostPort[(colon + 1)..], out port))
                {
                    return false;
                }

                hostPort = hostPort[..colon];
            }

            host = hostPort;
        }

        return !host.IsEmpty;
    }

    private sealed class LogFilePathComparer(bool localIgnoresCase) : IEqualityComparer<string?>
    {
        private readonly StringComparer _local = localIgnoresCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

        public bool Equals(string? x, string? y)
        {
            if (string.Equals(x, y, StringComparison.Ordinal))
            {
                return true;
            }

            if (!IsRemote(x) && !IsRemote(y))
            {
                return _local.Equals(x, y);
            }

            return TryParseParts(x, out var xUser, out var xHost, out var xPort, out var xPath)
                && TryParseParts(y, out var yUser, out var yHost, out var yPort, out var yPath)
                && xPort == yPort
                && xUser.SequenceEqual(yUser)
                && xHost.Equals(yHost, StringComparison.OrdinalIgnoreCase)
                && xPath.SequenceEqual(yPath);
        }

        public int GetHashCode(string? path)
        {
            if (TryParseParts(path, out var user, out var host, out var port, out var serverPath))
            {
                return HashCode.Combine(string.GetHashCode(user), string.GetHashCode(host, StringComparison.OrdinalIgnoreCase),
                    port, string.GetHashCode(serverPath));
            }

            return path is null ? 0 : (IsRemote(path) ? StringComparer.Ordinal : _local).GetHashCode(path);
        }
    }

    private static bool TryPort(ReadOnlySpan<char> text, out int port)
        => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out port) && port is >= 1 and <= 65535;

    /// <summary><c>user@host</c>, with <c>:port</c> when it isn't 22 (an IPv6 address is bracketed).</summary>
    public static string Authority(string userName, string host, int port)
    {
        var h = host.Contains(':') ? $"[{host}]" : host;
        var p = port == RemoteHost.DefaultSshPort ? string.Empty : ":" + port.ToString(CultureInfo.InvariantCulture);
        return userName.Length > 0 ? $"{userName}@{h}{p}" : h + p;
    }

    /// <summary>Identifies one SSH login: connections are shared by every file with the same key.</summary>
    public string ConnectionKey => ConnectionKeyOf(UserName, Host, Port);

    public static string ConnectionKeyOf(string userName, string host, int port)
        => Authority(userName, host.ToLowerInvariant(), port);

    /// <summary>The same host and login, another path.</summary>
    public RemoteLocation WithPath(string path) => this with { Path = path };

    public override string ToString() => Scheme + Authority(UserName, Host, Port) + Path;

    // ------------------------------------------------------------------ POSIX paths (remote paths never use backslashes)

    /// <summary>The last part of a POSIX path: <c>/var/log/app.txt</c> → <c>app.txt</c>.</summary>
    public static string FileName(string posixPath)
    {
        var trimmed = posixPath.TrimEnd('/');
        var slash = trimmed.LastIndexOf('/');
        return slash < 0 ? trimmed : trimmed[(slash + 1)..];
    }

    /// <summary>The folder above <paramref name="posixPath"/>: <c>/var/log</c> → <c>/var</c>; <c>/</c> stays <c>/</c>.</summary>
    public static string Parent(string posixPath)
    {
        var trimmed = posixPath.TrimEnd('/');
        var slash = trimmed.LastIndexOf('/');
        return slash <= 0 ? "/" : trimmed[..slash];
    }

    /// <summary>Joins a folder and a name: <c>/var/log</c> + <c>app.txt</c> → <c>/var/log/app.txt</c>.</summary>
    public static string Combine(string folder, string name)
        => folder.EndsWith('/') ? folder + name : folder + "/" + name;
}
