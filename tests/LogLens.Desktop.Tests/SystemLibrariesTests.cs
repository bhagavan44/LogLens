using LogLens.Desktop.Services;

namespace LogLens.Desktop.Tests;

/// <summary>Starting on a Linux that lacks libraries: what .NET says about it is of no use to somebody who starts LogLens.</summary>
public sealed class SystemLibrariesTests
{
    [Fact]
    public void ICU_is_there_only_with_both_libraries_of_one_version()
    {
        Assert.True(SystemLibraries.HasIcu(name => name is "libicuuc.so.74" or "libicui18n.so.74"));
        Assert.False(SystemLibraries.HasIcu(name => name is "libicuuc.so.74" or "libicui18n.so.72"));
        Assert.False(SystemLibraries.HasIcu(_ => false));
    }

    [Fact]
    public void A_missing_library_is_named()
    {
        // As .NET words it, for the library itself and for one that another needs.
        var x11 = new DllNotFoundException("""
            Unable to load shared library 'libX11.so.6' or one of its dependencies. In order to help diagnose loading problems, consider using a tool like strace.
            /opt/LogLens/libX11.so.6: cannot open shared object file: No such file or directory
            /opt/LogLens/liblibX11.so.6: cannot open shared object file: No such file or directory
            """);
        Assert.Equal("The library libX11.so.6 is missing. Install it with the package manager of your system.", SystemLibraries.Explain(x11));

        var fontconfig = new TypeInitializationException("SkiaSharp.SKImageInfo", new DllNotFoundException("""
            Unable to load shared library 'libSkiaSharp' or one of its dependencies.
            libfontconfig.so.1: cannot open shared object file: No such file or directory
            libSkiaSharp.so: cannot open shared object file: No such file or directory
            """));
        Assert.StartsWith("The library libfontconfig.so.1 is missing.", SystemLibraries.Explain(fontconfig), StringComparison.Ordinal);

        var moved = new DllNotFoundException("/home/me/libSkiaSharp.so: cannot open shared object file: No such file or directory");
        Assert.Equal("libSkiaSharp.so is missing. It comes with LogLens and has to stay in the same folder.", SystemLibraries.Explain(moved));

        Assert.Equal("XOpenDisplay failed", SystemLibraries.Explain(new InvalidOperationException("XOpenDisplay failed")));
    }
}
