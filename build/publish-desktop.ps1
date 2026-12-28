<#
.SYNOPSIS
  Builds the package of LogLens for Linux (.tar.gz) or macOS (.zip with LogLens.app): self-contained, no .NET to install.

.DESCRIPTION
  Runs on Linux and macOS, for each other too, but only macOS can sign: a macOS package made on Linux is for looking at, not for use.
  build/test-package.ps1 checks the result.

  On macOS the app gets an ad-hoc signature, which Macs with Apple silicon need to run it at all. With these environment variables it is
  signed and notarised, so that macOS opens a downloaded LogLens without a warning:
    MACOS_SIGN_IDENTITY   name of a "Developer ID Application" certificate in the keychain
    APPLE_API_KEY_FILE    App Store Connect API key (.p8 file), APPLE_API_KEY_ID and APPLE_API_ISSUER its two ids

.EXAMPLE
  pwsh build/publish-desktop.ps1 -Runtime linux-x64   # artifacts/LogLens-<version>-linux-x64.tar.gz
  pwsh build/publish-desktop.ps1 -Runtime osx-arm64   # artifacts/LogLens-<version>-osx-arm64.zip
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('linux-x64', 'linux-arm64', 'osx-x64', 'osx-arm64')]
    [string]$Runtime,
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
if ($IsWindows) { throw 'Run this on Linux or macOS: Windows cannot store the file modes the packages need.' }

$root = Split-Path -Parent $PSScriptRoot
$desktop = Join-Path $root 'src/LogLens.Desktop'
$artifacts = Join-Path $root 'artifacts'
$publishDir = Join-Path $artifacts "publish-desktop-$Runtime"
$stage = Join-Path $artifacts "package-$Runtime"
$isMac = $Runtime.StartsWith('osx-')

# Runs a program and stops when it fails; PowerShell itself carries on.
function Invoke-Tool([string]$Program, [string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Program failed ($LASTEXITCODE)" }
}

# Version comes from Directory.Build.props so the file name always matches the assembly.
[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
$version = $props.Project.PropertyGroup.Version
if (-not $version) { throw 'Version not found in Directory.Build.props' }

foreach ($folder in $publishDir, $stage) {
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
    New-Item -ItemType Directory -Force $folder | Out-Null
}

# Single-file and the rest is switched on by the project file while publishing (LogLens.Desktop.csproj).
Invoke-Tool dotnet @('publish', $desktop, '-c', $Configuration, '-r', $Runtime, '-o', $publishDir)

# The executable and the native libraries it loads from its own folder. Anything else means the setup broke.
$libraries = $isMac ? @('libAvaloniaNative.dylib', 'libHarfBuzzSharp.dylib', 'libSkiaSharp.dylib') : @('libHarfBuzzSharp.so', 'libSkiaSharp.so')
$program = @('LogLens') + $libraries
$found = @(Get-ChildItem $publishDir -Recurse -File | Where-Object Extension -ne '.pdb' | ForEach-Object { [IO.Path]::GetRelativePath($publishDir, $_.FullName) })
$difference = Compare-Object $program $found
if ($difference) { throw "Unexpected publish output: $(($difference | ForEach-Object { "$($_.SideIndicator) $($_.InputObject)" }) -join ', ')" }

# Where NuGet put the packages of this build, for their notices and to see that none is missing in ours.
$assets = Get-Content (Join-Path $desktop 'obj/project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
$target = $assets.targets["net10.0/$Runtime"]
if (-not $target) { throw "The restored packages are not those for $Runtime" }
$notices = Get-Content (Join-Path $root 'THIRD-PARTY-NOTICES.md') -Raw

function Test-Shipped($package) {
    foreach ($kind in 'runtime', 'native') {
        if ($package[$kind] -and ($package[$kind].Keys | Where-Object { -not $_.EndsWith('_._') })) { return $true }
    }
    $false
}

$unnamed = foreach ($entry in $target.GetEnumerator()) {
    $id = $entry.Key.Split('/')[0]
    if ($entry.Value.type -eq 'package' -and (Test-Shipped $entry.Value)) {
        $prefixes = [regex]::Matches($notices, '`([\w.]+)\.\*`') | ForEach-Object { $_.Groups[1].Value + '.' }
        if (-not $notices.Contains("``$id``") -and -not ($prefixes | Where-Object { $id.StartsWith($_) })) { $id }
    }
}
if ($unnamed) { throw "Add to THIRD-PARTY-NOTICES.md: $($unnamed -join ', ')" }

function Find-Package([string]$Folder, [string]$File) {
    $path = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ $Folder $File } | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $path) { throw "$File of the package $Folder not found" }
    $path
}

function Copy-Licences([string]$To) {
    $folder = Join-Path $To 'licenses'
    New-Item -ItemType Directory -Force $folder | Out-Null
    Copy-Item (Join-Path $root 'LICENSE'), (Join-Path $root 'THIRD-PARTY-NOTICES.md') $To
    Copy-Item (Join-Path $PSScriptRoot 'licenses/*') $folder
    Copy-Item (Join-Path $root 'src/LogLens.Desktop/Assets/Fonts/Inter-OFL.txt') $folder

    $skia = $target.Keys | Where-Object { $_ -like 'SkiaSharp.NativeAssets.Linux/*' }
    Copy-Item (Find-Package $skia.ToLowerInvariant() 'THIRD-PARTY-NOTICES.txt') (Join-Path $folder 'SkiaSharp-THIRD-PARTY-NOTICES.txt')

    $runtimePack = $assets.project.frameworks['net10.0'].downloadDependencies | Where-Object name -eq "Microsoft.NETCore.App.Runtime.$Runtime"
    $runtimeVersion = $runtimePack.version.Trim('[', ']').Split(',')[0]
    $runtimeFolder = "$($runtimePack.name.ToLowerInvariant())/$runtimeVersion"
    Copy-Item (Find-Package $runtimeFolder 'LICENSE.TXT') (Join-Path $folder 'dotnet-LICENSE.txt')
    Copy-Item (Find-Package $runtimeFolder 'THIRD-PARTY-NOTICES.TXT') (Join-Path $folder 'dotnet-THIRD-PARTY-NOTICES.txt')
}

# The same modes whatever the umask and the packages say: readable by everyone, and only the app is a program.
function Set-Modes([string]$Folder, [string]$Executable) {
    Invoke-Tool chmod @('-R', 'u=rwX,go=rX', $Folder)
    Invoke-Tool find @($Folder, '-type', 'f', '-exec', 'chmod', '644', '{}', '+')
    Invoke-Tool chmod @('755', $Executable)
}

$name = "LogLens-$version-$Runtime"
if ($isMac) {
    $app = Join-Path $stage 'LogLens.app'
    $contents = Join-Path $app 'Contents'
    $binaries = Join-Path $contents 'MacOS'
    $resources = Join-Path $contents 'Resources'
    New-Item -ItemType Directory -Force $binaries, $resources | Out-Null
    $program | ForEach-Object { Copy-Item (Join-Path $publishDir $_) $binaries }
    Copy-Item (Join-Path $PSScriptRoot 'macos/LogLens.icns') $resources
    Copy-Licences $resources
    (Get-Content (Join-Path $PSScriptRoot 'macos/Info.plist') -Raw).Replace('@VERSION@', $version) | Set-Content (Join-Path $contents 'Info.plist') -NoNewline
    Set-Modes $app (Join-Path $binaries 'LogLens')

    if ($IsMacOS) {
        # Ad hoc without the hardened runtime: that only loads libraries of the same team, which an ad-hoc signature doesn't have.
        $sign = @('--force', '--sign', '-')
        if ($env:MACOS_SIGN_IDENTITY) { $sign = @('--force', '--timestamp', '--options', 'runtime', '--sign', $env:MACOS_SIGN_IDENTITY) }

        # From the inside out: the signature of the app covers those of the libraries.
        foreach ($library in $libraries) { Invoke-Tool codesign ($sign + (Join-Path $binaries $library)) }
        Invoke-Tool codesign ($sign + @('--entitlements', (Join-Path $PSScriptRoot 'macos/entitlements.plist'), $app))
        Invoke-Tool codesign @('--verify', '--deep', '--strict', $app)

        if ($env:MACOS_SIGN_IDENTITY -and $env:APPLE_API_KEY_FILE) {
            $upload = Join-Path $stage 'notarise.zip'
            Invoke-Tool ditto @('-c', '-k', '--keepParent', $app, $upload)
            Invoke-Tool xcrun @('notarytool', 'submit', $upload, '--wait', '--key', $env:APPLE_API_KEY_FILE, '--key-id', $env:APPLE_API_KEY_ID, '--issuer', $env:APPLE_API_ISSUER)
            Invoke-Tool xcrun @('stapler', 'staple', $app) # fails when Apple refused the app
        }
        else {
            Write-Host 'Not notarised: macOS warns when LogLens is started for the first time.'
        }
    }
    else {
        Write-Warning 'Not signed, as this is not a Mac: use this package to check its structure only.'
    }

    $package = Join-Path $artifacts "$name.zip"
    Remove-Item $package -Force -ErrorAction Ignore
    Push-Location $stage
    try { Invoke-Tool zip @('-q', '-r', '-X', '-y', $package, 'LogLens.app') }
    finally { Pop-Location }
}
else {
    $folder = Join-Path $stage $name
    New-Item -ItemType Directory -Force $folder | Out-Null
    $program | ForEach-Object { Copy-Item (Join-Path $publishDir $_) $folder }
    Copy-Licences $folder

    # As in /usr/share, for those who install LogLens for everyone. Users get their own entry, with the right path, from the settings.
    $shell = Join-Path $root 'src/LogLens.Infrastructure/Shell/Linux'
    $files = @{
        'applications/loglens.desktop'         = Join-Path $shell 'loglens.desktop'
        'mime/packages/loglens.xml'            = Join-Path $shell 'loglens.xml'
        'icons/hicolor/256x256/apps/loglens.png' = Join-Path $root 'src/LogLens.Desktop/Assets/AppIcon.png'
    }
    foreach ($file in $files.GetEnumerator()) {
        $to = Join-Path $folder 'share' $file.Key
        New-Item -ItemType Directory -Force (Split-Path -Parent $to) | Out-Null
        Copy-Item $file.Value $to
    }
    Set-Modes $folder (Join-Path $folder 'LogLens')

    $package = Join-Path $artifacts "$name.tar.gz"
    $owner = $IsMacOS ? @('--uid', '0', '--gid', '0') : @('--owner=0', '--group=0', '--numeric-owner')
    Invoke-Tool tar (@('-czf', $package, '-C', $stage) + $owner + $name)
}

$sizeMb = [math]::Round((Get-Item $package).Length / 1MB, 1)
Write-Host "Created $package ($sizeMb MB)"
