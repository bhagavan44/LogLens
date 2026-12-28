#Requires -Version 7.0
# Build the unsigned Partner Center upload. Leave portable release assets alone.
[CmdletBinding()]
param([string]$MakeAppx)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content "$root/Directory.Build.props" -Raw)).Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Expected a three-part release version, got $version" }
$output = "$root/artifacts"
$work = "$output/store-$([guid]::NewGuid())"
$packages = New-Item -ItemType Directory "$work/packages" -Force
$target = "$output/LogLens-$version.msixbundle"

Add-Type -AssemblyName System.Drawing
$logo = [System.Drawing.Image]::FromFile("$PSScriptRoot/logo.png")
try {
    foreach ($size in 44,50,150,300) {
        $bitmap = [System.Drawing.Bitmap]::new($size,$size)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.InterpolationMode = 'HighQualityBicubic'
            $graphics.PixelOffsetMode = 'HighQuality'
            $graphics.DrawImage($logo,0,0,$size,$size)
            $bitmap.Save("$work/Store$size.png",[System.Drawing.Imaging.ImageFormat]::Png)
        } finally {
            $graphics.Dispose()
            $bitmap.Dispose()
        }
    }
} finally { $logo.Dispose() }
Copy-Item "$work/Store300.png" "$output/LogLens-StoreLogo.png" -Force

foreach ($arch in 'x64','arm64') {
    $stage = "$work/$arch"
    # Keep the native libraries beside the packaged executable: a package is installed unpacked.
    dotnet publish "$root/src/LogLens.Desktop/LogLens.Desktop.csproj" -c Release -r "win-$arch" -o $stage -m:1 `
        -p:PublishSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=false
    if ($LASTEXITCODE) { throw "Publish failed for $arch" }
    foreach ($file in 'LogLens.exe','libSkiaSharp.dll','libHarfBuzzSharp.dll','av_libglesv2.dll') {
        if (!(Test-Path "$stage/$file")) { throw "Missing $file for $arch" }
    }
    Get-ChildItem $stage -File -Filter *.pdb | Remove-Item
    New-Item -ItemType Directory "$stage/Assets" -Force | Out-Null
    foreach ($size in 44,50,150) { Copy-Item "$work/Store$size.png" "$stage/Assets/" }
    Copy-Item "$root/LICENSE" "$stage/LICENSE.txt"
    [xml]$manifest = Get-Content "$PSScriptRoot/AppxManifest.xml" -Raw
    $manifest.Package.Identity.Version = "$version.0"
    $manifest.Package.Identity.ProcessorArchitecture = $arch
    $manifest.Save("$stage/AppxManifest.xml")

    if (!$MakeAppx) {
        # From an installed Windows SDK (the CI runners have one), or else from the SDK build tools in the NuGet cache.
        $cache = $env:NUGET_PACKAGES ?? "$HOME/.nuget/packages"
        foreach ($tools in "${env:ProgramFiles(x86)}/Windows Kits/10/bin/*/x64/makeappx.exe",
                           "$cache/microsoft.windows.sdk.buildtools/*/bin/*/x64/makeappx.exe") {
            $MakeAppx = Get-ChildItem $tools -ErrorAction Ignore |
                Sort-Object { [version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1 -ExpandProperty FullName
            if ($MakeAppx) { break }
        }
        if (!$MakeAppx) { throw 'Pass -MakeAppx with the path to the Windows SDK MakeAppx.exe.' }
    }
    & $MakeAppx pack /d $stage /p "$packages/LogLens-$arch.msix" /o
    if ($LASTEXITCODE) { throw "MakeAppx pack failed for $arch" }
}
& $MakeAppx bundle /d $packages.FullName /p $target /bv "$version.0" /o
if ($LASTEXITCODE) { throw 'MakeAppx bundle failed' }
if ((Split-Path $work -Parent) -eq $output -and !(Get-Item $work).LinkType) {
    Remove-Item -LiteralPath $work -Recurse -Force
}
Write-Host "Partner Center upload: $target"
