#Requires -Version 7.0
# Read-only checks against the bundle that will be sent to Partner Center.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Bundle,
    [Parameter(Mandatory)][string]$ReleaseTag,
    [switch]$Submit,
    [string]$LiveVersion
)

$ErrorActionPreference = 'Stop'
$props = [xml](Get-Content "$PSScriptRoot/../Directory.Build.props" -Raw)
$release = $props.Project.PropertyGroup.Version
if ($release -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$' -or $ReleaseTag -cne "v$release") {
    throw "Release tag must match Directory.Build.props (v$release)."
}
$version = "$release.0"
if ($Submit) {
    if ($LiveVersion -notmatch '^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$') {
        throw 'Confirm the app is live by entering its current four-part Store version.'
    }
    if ([version]$version -le [version]$LiveVersion) {
        throw "Update $version must be newer than $LiveVersion."
    }
}

function Read-Manifest([IO.Compression.ZipArchive]$Archive, [string]$Path) {
    $stream = $Archive.GetEntry($Path).Open()
    try {
        $doc = [xml]::new()
        $doc.Load($stream)
        return $doc
    } finally { $stream.Dispose() }
}

function Assert-StoreIdentity($Identity) {
    if ($Identity.Name -cne 'BhagavanReddy.LogLens' -or
        $Identity.Publisher -cne 'CN=E70CCDCF-25EF-482B-84EC-9F9080102E87' -or
        $Identity.Version -cne $version) {
        throw "Unexpected Log Lens identity or version. Expected $version."
    }
}

$archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Bundle).Path)
try {
    $outer = (Read-Manifest $archive 'AppxMetadata/AppxBundleManifest.xml').Bundle
    Assert-StoreIdentity $outer.Identity
    $packages = @($outer.Packages.Package)
    if ($packages.Count -ne 2) { throw 'Expected exactly two application packages.' }
    foreach ($arch in 'x64','arm64') {
        $entry = $packages | Where-Object Architecture -CEQ $arch
        if (!$entry -or $entry.Type -cne 'application' -or $entry.Version -cne $version) {
            throw "Missing or incorrect $arch package."
        }
        $stream = $archive.GetEntry($entry.FileName).Open()
        try {
            $inner = [IO.Compression.ZipArchive]::new($stream)
            try {
                $package = (Read-Manifest $inner 'AppxManifest.xml').Package
                Assert-StoreIdentity $package.Identity
                $app = $package.Applications.Application
                if ($package.Identity.ProcessorArchitecture -cne $arch -or
                    $package.Properties.PublisherDisplayName -cne 'Bhagavan Reddy' -or
                    $package.Properties.DisplayName -cne 'Log Lens' -or
                    $app.VisualElements.DisplayName -cne 'Log Lens' -or
                    $app.Id -cne 'LogLens' -or $app.Executable -cne 'LogLens.exe' -or
                    !$inner.GetEntry('LogLens.exe')) {
                    throw "Unexpected $arch manifest, reserved name or executable."
                }
                Write-Host "Verified Log Lens $version ($arch)"
            } finally { $inner.Dispose() }
        } finally { $stream.Dispose() }
    }
} finally { $archive.Dispose() }
