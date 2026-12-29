# Install LogLens

[User guide](../README.md#using-loglens) · [Linux and macOS shortcuts and paths](platforms.md)

Download a package from [GitHub Releases](https://github.com/bhagavan44/LogLens/releases).
All packages include the .NET runtime. Choose **x64** for Intel or AMD processors and **arm64**
for Arm processors, including Apple silicon. Replace `<version>` with the release number.

## Check a download

Compare the file's SHA-256 hash with the value in the matching `.sha256` file before opening it.
Use `Get-FileHash` in PowerShell, `sha256sum` on Linux or `shasum -a 256` on macOS,
followed by the downloaded filename. If the values differ, discard the download.

To verify that this repository's release workflow built the package, install the
[GitHub CLI](https://cli.github.com) and run `gh attestation verify <file> --repo bhagavan44/LogLens`
with the package filename in place of `<file>`. Releases through 1.5.1 have neither checksums nor attestations.

## Windows

Requires Windows 10 version 1809 or later, or Windows 11.

1. Save `LogLens-<version>-win-x64.exe` or `LogLens-<version>-win-arm64.exe` in any folder.
2. Double-click the file to start LogLens. The portable executable needs no installer or administrator rights.
3. If SmartScreen warns about the unsigned executable, choose *More info ▸ Run anyway* only if
   you have verified the download and trust its source.

## Linux

### Debian 12 and Ubuntu 22.04 or later

Download the `.deb` package. In the download folder, run the following commands with the actual
filename, replacing `x64` with `arm64` on Arm systems.

```sh
sudo apt install "./LogLens-<version>-linux-x64.deb"
loglens
```

You can also start LogLens from the applications menu. To uninstall it, run `sudo apt remove loglens`.

### Other Linux distributions

Extract `LogLens-<version>-linux-x64.tar.gz` or `LogLens-<version>-linux-arm64.tar.gz`.
Open a terminal in the extracted folder containing the executable and run `./LogLens`.
Keep the files together. Use *Settings ▸ Open with* to add LogLens to the desktop menu and *Open with*.
For a system-wide installation, put a link to `LogLens` on the `PATH` and copy the contents of
`share` into `/usr/local/share`.

### Linux dependencies

LogLens needs glibc 2.27 or later (Ubuntu 18.04, Debian 10, RHEL 8), X11 or Wayland with XWayland,
and the libraries `libX11`, `libICE`, `libSM`, `libfontconfig` and `libstdc++`.
Most desktops include these. On a minimal system, install the desktop libraries for your distribution.

- Debian or Ubuntu — `sudo apt install libx11-6 libice6 libsm6 libfontconfig1 libxi6 libxrandr2 libxcursor1`
- Fedora or RHEL — `sudo dnf install libX11 libICE libSM fontconfig libXi libXrandr libXcursor`

Without ICU (`libicu`), numbers and sort orders don't follow your language. SSH connections require OpenSSL.

## macOS

Requires macOS 14 or later.

1. Open `LogLens-<version>-osx-arm64.dmg` (Apple silicon) or `LogLens-<version>-osx-x64.dmg` (Intel).
2. Drag LogLens to *Applications* and open it from there.
3. If macOS blocks the first launch because the app is not notarised, use
   *System Settings ▸ Privacy & Security ▸ Open Anyway* only if you have verified the download and trust its source.

Once LogLens starts, [open your first log](opening-logs.md).
