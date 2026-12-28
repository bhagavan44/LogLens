<#
.SYNOPSIS
  Checks a package made by build/publish-desktop.ps1: what is in it, and that LogLens starts from an empty folder and opens a log.

.DESCRIPTION
  Uses its own scratch folder and a profile in it. LogLens is started only where the package can run; it needs a display:
  on a Linux without one, run this with xvfb-run.

.EXAMPLE
  xvfb-run -a pwsh build/test-package.ps1 -Package artifacts/LogLens-1.5.0-linux-x64.tar.gz
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Package
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$package = (Resolve-Path $Package).Path
if ((Split-Path -Leaf $package) -notmatch '^LogLens-(?<version>.+)-(?<runtime>(linux|osx)-(x64|arm64))\.(tar\.gz|zip)$') { throw "$package is not a package of LogLens" }
$version, $runtime = $Matches.version, $Matches.runtime

function Assert([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "$(Split-Path -Leaf $package): $Message" }
}

function Wait-Until([scriptblock]$Condition, [string]$Message, $Process) {
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while (-not (& $Condition)) {
        Assert (-not $Process.HasExited) "LogLens ended early ($($Process.ExitCode))"
        Assert ([DateTime]::UtcNow -lt $deadline) $Message
        Start-Sleep -Milliseconds 100
    }
}

$scratch = (New-Item -ItemType Directory (Join-Path ([IO.Path]::GetTempPath()) "loglens-package-$([Guid]::NewGuid().ToString('N'))")).FullName
$first = $null
try {
    $unpacked = (New-Item -ItemType Directory (Join-Path $scratch 'a folder')).FullName
    if ($runtime.StartsWith('osx-')) {
        unzip -q $package -d $unpacked
        Assert ($LASTEXITCODE -eq 0) 'cannot be unpacked'
        $app = Join-Path $unpacked 'LogLens.app'
        $contents = Join-Path $app 'Contents'
        $program = Join-Path $contents 'MacOS/LogLens'
        $documents = Join-Path $contents 'Resources'
        $expected = 'Info.plist', 'Resources/LogLens.icns', 'MacOS/libAvaloniaNative.dylib', 'MacOS/libSkiaSharp.dylib', 'MacOS/libHarfBuzzSharp.dylib' | ForEach-Object { Join-Path $contents $_ }

        # The pairs of the outer dictionary. Plutil, which only a Mac has, checks the rest of the syntax.
        $entries = ([xml](Get-Content (Join-Path $contents 'Info.plist') -Raw)).plist.dict.ChildNodes | Where-Object NodeType -eq 'Element'
        $info = @{}
        for ($i = 0; $i -lt $entries.Count; $i += 2) { $info[$entries[$i].InnerText] = $entries[$i + 1] }
        Assert ($info.CFBundleShortVersionString.InnerText -eq $version -and $info.CFBundleVersion.InnerText -eq $version) 'the version in Info.plist is not that of the package'
        Assert ($info.CFBundleExecutable.InnerText -eq 'LogLens' -and $info.CFBundleIconFile.InnerText -eq 'LogLens') 'Info.plist names other files'
        Assert ($info.CFBundleDocumentTypes.dict.Count -eq 3) 'Info.plist lacks the document types'
        if ($IsMacOS) {
            plutil -lint -s (Join-Path $contents 'Info.plist')
            Assert ($LASTEXITCODE -eq 0) 'Info.plist is not valid'
            codesign --verify --deep --strict $app
            Assert ($LASTEXITCODE -eq 0) 'the signature is not valid'
        }
    }
    else {
        tar -xzf $package -C $unpacked
        Assert ($LASTEXITCODE -eq 0) 'cannot be unpacked'
        $documents = Join-Path $unpacked "LogLens-$version-$runtime"
        $program = Join-Path $documents 'LogLens'
        $expected = 'libSkiaSharp.so', 'libHarfBuzzSharp.so', 'share/applications/loglens.desktop', 'share/mime/packages/loglens.xml', 'share/icons/hicolor/256x256/apps/loglens.png' | ForEach-Object { Join-Path $documents $_ }
    }

    $expected += 'LICENSE', 'THIRD-PARTY-NOTICES.md', 'licenses/Inter-OFL.txt', 'licenses/SkiaSharp-THIRD-PARTY-NOTICES.txt', 'licenses/dotnet-LICENSE.txt' | ForEach-Object { Join-Path $documents $_ }
    foreach ($file in @($program) + $expected) { Assert (Test-Path $file -PathType Leaf) "$file is missing" }
    Assert ((Get-ChildItem $unpacked).Count -eq 1) 'more than one folder is unpacked'
    $programs = @(Get-ChildItem $unpacked -Recurse -File | Where-Object { $_.UnixFileMode.HasFlag([IO.UnixFileMode]::UserExecute) })
    Assert ($programs.Count -eq 1 -and $programs[0].FullName -eq $program) "only LogLens should be executable, not $($programs.Name -join ', ')"
    Write-Host 'The contents are complete.'

    $here = "$($IsMacOS ? 'osx' : 'linux')-$([Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant())"
    if ($runtime -ne $here) {
        Write-Host "Not started: this is $here."
        return
    }

    $profileFolder = Join-Path $scratch 'profile'
    $log = Join-Path $scratch 'opened by the test.log'
    Copy-Item (Get-ChildItem (Join-Path $root 'samples/serilog-text') -File | Select-Object -First 1) $log
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $first = Start-Process $program "--data-dir `"$profileFolder`"" -WorkingDirectory $scratch -PassThru

    # A second launch hands its file over and ends. Its name among the recent files shows that the first has a window and read the file.
    Wait-Until { Get-ChildItem $profileFolder -Recurse -Filter 'instance*.socket' -ErrorAction Ignore } 'LogLens does not listen for a second launch' $first
    $second = Start-Process $program "--data-dir `"$profileFolder`" `"$log`"" -WorkingDirectory $scratch -PassThru
    $state = Join-Path $profileFolder 'LogLens/state.json'
    Wait-Until { (Get-Content $state -Raw -ErrorAction Ignore) -like '*opened by the test.log*' } 'the log was not opened' $first
    Write-Host "Started and opened a log after $($timer.ElapsedMilliseconds) ms."
    Assert ($second.WaitForExit(10000) -and $second.ExitCode -eq 0) 'the second launch did not end'
    Assert (-not $first.HasExited) 'LogLens ended after opening the log'
    Assert (-not (Get-ChildItem $profileFolder -Recurse -Filter 'crash-*')) "LogLens wrote a crash report: $(Get-ChildItem $profileFolder -Recurse -Filter 'crash-*' | Get-Content -Raw)"
}
finally {
    if ($first -and -not $first.HasExited) {
        $first.Kill()
        $first.WaitForExit()
        Get-ChildItem $profileFolder -Recurse -Filter 'instance*.socket' -ErrorAction Ignore | Get-Content | Remove-Item -ErrorAction Ignore # what it had no time to delete
    }

    Remove-Item $scratch -Recurse -Force
}
