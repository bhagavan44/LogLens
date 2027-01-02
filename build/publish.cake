// Builds the packages of LogLens into artifacts/. build/test-package.ps1 checks them.
//
//   dotnet tool restore
//   dotnet cake build/publish.cake                        # win-x64 (the default) or win-arm64: one exe
//   dotnet cake build/publish.cake --runtime=linux-x64    # or linux-arm64, on Linux: .tar.gz and .deb
//   dotnet cake build/publish.cake --runtime=osx-arm64    # or osx-x64, on a Mac: .dmg with LogLens.app
//
// To sign and notarise on macOS, set MACOS_SIGN_IDENTITY, APPLE_API_KEY_FILE, APPLE_API_KEY_ID and APPLE_API_ISSUER.

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
// File and Directory are also Cake aliases.
using IOFile = System.IO.File;
using IODirectory = System.IO.Directory;
using Path = System.IO.Path;

var runtime = Argument("runtime", "win-x64");
var target = Argument("target", "Default");
// Cake runs a script from the folder it is in.
var root = Path.GetFullPath("..");
var desktop = Combine(root, "src/LogLens.Desktop");
var artifacts = Combine(root, "artifacts");
var publishDir = Combine(artifacts, runtime.StartsWith("win-") ? $"publish-{runtime}" : $"publish-desktop-{runtime}");
var stage = Combine(artifacts, $"package-{runtime}");
var version = XmlPeek(Combine(root, "Directory.Build.props"), "/Project/PropertyGroup/Version");
var name = $"LogLens-{version}-{runtime}";

// The executable and the native libraries it loads from its own folder (Linux and macOS).
var libraries = runtime.StartsWith("osx-")
    ? new[] { "libAvaloniaNative.dylib", "libHarfBuzzSharp.dylib", "libSkiaSharp.dylib" }
    : new[] { "libHarfBuzzSharp.so", "libSkiaSharp.so" };
var program = libraries.Prepend("LogLens").ToArray();

//////////////////////////////////////////////////////////////////////
// HELPERS
//////////////////////////////////////////////////////////////////////

string Combine(params string[] parts) => Path.Combine(parts);

// Runs a program and stops when it fails.
void Run(string tool, params string[] arguments)
{
    var quoted = string.Join(" ", arguments.Select(argument => $"\"{argument}\""));
    var exitCode = StartProcess(tool, new ProcessSettings { Arguments = quoted });
    if (exitCode != 0)
    {
        throw new CakeException($"{tool} failed ({exitCode})");
    }
}

// Not Cake's DeleteDirectory: this one does not follow the link to /Applications in a left-over disk image.
void Delete(string folder)
{
    if (IODirectory.Exists(folder))
    {
        IODirectory.Delete(folder, true);
    }
}

void CopyInto(string folder, params string[] files)
{
    IODirectory.CreateDirectory(folder);
    foreach (var file in files)
    {
        IOFile.Copy(file, Combine(folder, Path.GetFileName(file)), true);
    }
}

// The licences of what is shipped. Every NuGet package with a file in the app needs a line in THIRD-PARTY-NOTICES.md.
void CopyLicences(string to)
{
    var assets = JsonNode.Parse(IOFile.ReadAllText(Combine(desktop, "obj/project.assets.json")));
    var restored = assets["targets"][$"net10.0/{runtime}"].AsObject();
    var notices = IOFile.ReadAllText(Combine(root, "THIRD-PARTY-NOTICES.md"));
    var prefixes = Regex.Matches(notices, @"`([\w.]+)\.\*`").Select(match => match.Groups[1].Value + ".").ToArray();

    bool Ships(JsonNode files) => files is JsonObject list && list.Any(file => !file.Key.EndsWith("_._"));
    var unnamed = restored
        .Where(entry => (string)entry.Value["type"] == "package" && (Ships(entry.Value["runtime"]) || Ships(entry.Value["native"])))
        .Select(entry => entry.Key.Split('/')[0])
        .Where(id => !notices.Contains($"`{id}`") && !prefixes.Any(prefix => id.StartsWith(prefix)))
        .ToArray();
    if (unnamed.Length > 0)
    {
        throw new CakeException($"Add to THIRD-PARTY-NOTICES.md: {string.Join(", ", unnamed)}");
    }

    // A file of a package, wherever NuGet put it.
    string PackageFile(string package, string file) => assets["packageFolders"].AsObject()
        .Select(folder => Combine(folder.Key, package.ToLowerInvariant(), file))
        .First(IOFile.Exists);

    var skia = restored.Select(entry => entry.Key).First(key => key.StartsWith("SkiaSharp.NativeAssets.Linux/"));
    var pack = assets["project"]["frameworks"]["net10.0"]["downloadDependencies"].AsArray()
        .First(dependency => (string)dependency["name"] == $"Microsoft.NETCore.App.Runtime.{runtime}");
    var dotnet = $"{(string)pack["name"]}/{((string)pack["version"]).Trim('[', ']').Split(',')[0]}";

    var licences = Combine(to, "licenses");
    CopyInto(to, Combine(root, "LICENSE"), Combine(root, "THIRD-PARTY-NOTICES.md"));
    CopyInto(licences, IODirectory.GetFiles(Combine(root, "build/licenses")));
    CopyInto(licences, Combine(desktop, "Assets/Fonts/Inter-OFL.txt"));
    IOFile.Copy(PackageFile(skia, "THIRD-PARTY-NOTICES.txt"), Combine(licences, "SkiaSharp-THIRD-PARTY-NOTICES.txt"), true);
    IOFile.Copy(PackageFile(dotnet, "LICENSE.TXT"), Combine(licences, "dotnet-LICENSE.txt"), true);
    IOFile.Copy(PackageFile(dotnet, "THIRD-PARTY-NOTICES.TXT"), Combine(licences, "dotnet-THIRD-PARTY-NOTICES.txt"), true);
}

// The same modes whatever the umask and the packages say: readable by everyone, and only the app is a program.
void SetModes(string folder, string executable)
{
    Run("chmod", "-R", "u=rwX,go=rX", folder);
    Run("find", folder, "-type", "f", "-exec", "chmod", "644", "{}", "+");
    Run("chmod", "755", executable);
}

//////////////////////////////////////////////////////////////////////
// TASKS
//////////////////////////////////////////////////////////////////////

// Single-file, self-contained and compression are switched on by the project file while publishing (LogLens.Desktop.csproj).
Task("Publish")
    .Does(() =>
{
    Delete(publishDir);
    Delete(stage);
    DotNetPublish(Combine(desktop, "LogLens.Desktop.csproj"), new DotNetPublishSettings
    {
        Configuration = "Release",
        Runtime = runtime,
        OutputDirectory = publishDir,
    });
});

Task("Windows")
    .IsDependentOn("Publish")
    .WithCriteria(() => runtime.StartsWith("win-"))
    .Does(() =>
{
    IOFile.Copy(Combine(publishDir, "LogLens.exe"), Combine(artifacts, $"{name}.exe"), true);
});

Task("Linux")
    .IsDependentOn("Publish")
    .WithCriteria(() => runtime.StartsWith("linux-"))
    .Does(() =>
{
    var folder = Combine(stage, name);
    CopyInto(folder, program.Select(file => Combine(publishDir, file)).ToArray());
    CopyLicences(folder);

    // As in /usr/share, for those who install LogLens for everyone.
    var shell = Combine(root, "src/LogLens.Infrastructure/Shell/Linux");
    CopyInto(Combine(folder, "share/applications"), Combine(shell, "loglens.desktop"));
    CopyInto(Combine(folder, "share/mime/packages"), Combine(shell, "loglens.xml"));
    var icons = Combine(folder, "share/icons/hicolor/256x256/apps");
    IODirectory.CreateDirectory(icons);
    IOFile.Copy(Combine(desktop, "Assets/AppIcon.png"), Combine(icons, "loglens.png"));

    SetModes(folder, Combine(folder, "LogLens"));
    Run("tar", "-czf", Combine(artifacts, $"{name}.tar.gz"), "-C", stage, "--owner=0", "--group=0", "--numeric-owner", name);

    // The same files, where Debian keeps them.
    var deb = Combine(stage, "deb");
    var library = Combine(deb, "usr/lib/loglens");
    var documents = Combine(deb, "usr/share/doc/loglens");
    CopyInto(documents, Combine(root, "build/linux/copyright"));
    IODirectory.CreateDirectory(Combine(deb, "usr/lib"));
    IODirectory.CreateDirectory(Combine(deb, "usr/bin"));
    Run("cp", "-R", folder, library);
    foreach (var directory in IODirectory.GetDirectories(Combine(library, "share")))
    {
        IODirectory.Move(directory, Combine(deb, "usr/share", Path.GetFileName(directory)));
    }

    IODirectory.Delete(Combine(library, "share"));
    Run("ln", "-s", "../lib/loglens/LogLens", Combine(deb, "usr/bin/loglens"));
    var entry = Combine(deb, "usr/share/applications/loglens.desktop");
    IOFile.WriteAllText(entry, Regex.Replace(IOFile.ReadAllText(entry), "^((Try)?Exec)=LogLens", "$1=loglens", RegexOptions.Multiline));

    // In KiB. The link in usr/bin is not counted.
    var size = new System.IO.DirectoryInfo(Combine(deb, "usr"))
        .EnumerateFiles("*", SearchOption.AllDirectories)
        .Where(file => file.LinkTarget == null)
        .Sum(file => file.Length) / 1024;
    var control = IOFile.ReadAllText(Combine(root, "build/linux/control")).Replace("\r", "")
        .Replace("@VERSION@", version)
        .Replace("@ARCHITECTURE@", runtime == "linux-arm64" ? "arm64" : "amd64")
        .Replace("@SIZE@", size.ToString());
    IODirectory.CreateDirectory(Combine(deb, "DEBIAN"));
    IOFile.WriteAllText(Combine(deb, "DEBIAN/control"), control);

    SetModes(deb, Combine(library, "LogLens"));
    Run("dpkg-deb", "--root-owner-group", "--build", deb, Combine(artifacts, $"{name}.deb"));
});

Task("Mac")
    .IsDependentOn("Publish")
    .WithCriteria(() => runtime.StartsWith("osx-"))
    .Does(() =>
{
    // The app and a link to the folder it belongs in.
    var image = Combine(stage, "image");
    var app = Combine(image, "LogLens.app");
    var binaries = Combine(app, "Contents/MacOS");
    var resources = Combine(app, "Contents/Resources");
    CopyInto(binaries, program.Select(file => Combine(publishDir, file)).ToArray());
    CopyInto(resources, Combine(root, "build/macos/LogLens.icns"));
    CopyLicences(resources);
    var info = IOFile.ReadAllText(Combine(root, "build/macos/Info.plist")).Replace("@VERSION@", version);
    IOFile.WriteAllText(Combine(app, "Contents/Info.plist"), info);
    SetModes(app, Combine(binaries, "LogLens"));

    // Ad hoc without the hardened runtime: that only loads libraries of the same team, which an ad-hoc signature doesn't have.
    var identity = EnvironmentVariable("MACOS_SIGN_IDENTITY");
    var signed = !string.IsNullOrEmpty(identity);
    var sign = signed
        ? new[] { "--force", "--timestamp", "--options", "runtime", "--sign", identity }
        : new[] { "--force", "--sign", "-" };

    // From the inside out: the signature of the app covers those of the libraries.
    foreach (var library in libraries)
    {
        Run("codesign", sign.Append(Combine(binaries, library)).ToArray());
    }

    Run("codesign", sign.Concat(new[] { "--entitlements", Combine(root, "build/macos/entitlements.plist"), app }).ToArray());

    var key = EnvironmentVariable("APPLE_API_KEY_FILE");
    if (signed && !string.IsNullOrEmpty(key))
    {
        var upload = Combine(stage, "notarise.zip");
        Run("ditto", "-c", "-k", "--keepParent", app, upload);
        Run("xcrun", "notarytool", "submit", upload, "--wait", "--key", key,
            "--key-id", EnvironmentVariable("APPLE_API_KEY_ID"), "--issuer", EnvironmentVariable("APPLE_API_ISSUER"));
        Run("xcrun", "stapler", "staple", app); // fails when Apple refused the app
    }

    Run("ln", "-s", "/Applications", Combine(image, "Applications"));
    Run("hdiutil", "create", "-volname", "LogLens", "-srcfolder", image, "-ov", "-format", "UDZO", Combine(artifacts, $"{name}.dmg"));
});

Task("Default")
    .IsDependentOn("Windows")
    .IsDependentOn("Linux")
    .IsDependentOn("Mac");

RunTarget(target);