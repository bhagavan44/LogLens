<#
.SYNOPSIS
  Measures a published LogLens exe against the performance budgets in SPEC.md section 4 that need the real window:
  in-app load time (NFR-2/3), scrolling (NFR-6) and live-tail latency (NFR-7), plus working set (NFR-5).

.DESCRIPTION
  The exe is copied to an empty scratch folder and started with --data-dir there, on a synthetic Serilog log the script writes itself,
  so neither your profile nor any of your log files is touched. The window is driven and read through UI Automation (the grid's
  ScrollPattern, the Tail toggle): no cursor movement and no keystrokes, so other windows are never affected. A UI Automation call
  returns once the UI thread has handled it, so the time of a scroll call includes the grid re-binding its rows.
  Each scroll result is the call time minus the time of a read-only call (the UI Automation round trip itself). That time covers
  the grid re-binding its rows, not WinUI's later layout and paint, so the CPU column (whole-process CPU time per call, which does
  include them) is shown next to it. Load time is the app's own "loaded in N ms" status text. Tail latency is polled through the
  grid's view size, so it has about a millisecond of resolution.

.EXAMPLE
  pwsh build/measure-perf.ps1                         # newest exe in artifacts/, 30 MB log
  pwsh build/measure-perf.ps1 -SizeMb 100             # the 1 M-row stress case
  pwsh build/measure-perf.ps1 -Exe C:\path\LogLens-1.2.4-win-x64.exe -TailTrials 20
#>
#requires -Version 7
[CmdletBinding()]
param(
    [string]$Exe,
    [int]$SizeMb = 30,
    [int]$ScrollSteps = 200,
    [int]$TailTrials = 10,
    [int]$BurstSeconds = 5,
    [int]$BurstLinesPerSecond = 2000
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Exe) {
    $Exe = Get-ChildItem (Join-Path $root 'artifacts') -Filter 'LogLens-*-win-x64.exe' |
        Sort-Object { [version]($_.Name -replace '^LogLens-(.+)-win-x64\.exe$', '$1') } | Select-Object -Last 1 -ExpandProperty FullName
}
if (-not $Exe -or -not (Test-Path $Exe)) { throw 'No exe found. Run build/publish.ps1 or pass -Exe.' }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -TypeDefinition @'
using System; using System.Globalization; using System.IO; using System.Text;
public static class PerfLogGen {
    // The same shape as the samples: mostly INF/DBG, some WRN/ERR, half of the errors with a stack trace.
    public static void Write(string path, long bytes) {
        var rnd = new Random(42);
        string[] levels = { "INF", "INF", "INF", "INF", "DBG", "DBG", "VRB", "WRN", "ERR" };
        string[] msgs = {
            "HTTP GET /api/orders/{0} responded 200 in {1} ms", "Order {0} shipped to customer {1}",
            "Retry 2/3 for payment gateway after timeout of {1} ms", "Cache hit for key product:{0}",
            "Payment failed for order {0}", "Failed to deserialize message {0} from queue", "User {1} signed in from 10.0.{1}.{0}" };
        const string trace = "System.InvalidOperationException: Sequence contains no matching element\n   at Shop.Payments.PaymentService.Charge(Order order) in C:\\src\\Shop\\Payments\\PaymentService.cs:line 87\n   at Shop.Orders.OrderHandler.Handle(OrderCreated message) in C:\\src\\Shop\\Orders\\OrderHandler.cs:line 41\n";
        var t = new DateTimeOffset(2026, 11, 13, 8, 0, 0, TimeSpan.FromHours(5.5));
        long written = 0;
        using (var w = new StreamWriter(path, false, new UTF8Encoding(false), 1 << 20)) {
            while (written < bytes) {
                t = t.AddMilliseconds(rnd.Next(1, 400));
                var lvl = levels[rnd.Next(levels.Length)];
                var line = t.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture) + " [" + lvl + "] "
                    + string.Format(CultureInfo.InvariantCulture, msgs[rnd.Next(msgs.Length)], rnd.Next(100000), rnd.Next(1000));
                w.Write(line); w.Write('\n'); written += line.Length + 1;
                if (lvl == "ERR" && rnd.Next(2) == 0) { w.Write(trace); written += trace.Length; }
            }
        }
    }
}
'@

$work = Join-Path ([IO.Path]::GetTempPath()) ("loglens-perf-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
$data = Join-Path $work 'data'
$log = Join-Path $work "perf-$SizeMb`mb.log"
New-Item -ItemType Directory -Force $data | Out-Null
$exeCopy = Join-Path $work (Split-Path $Exe -Leaf)
Copy-Item $Exe $exeCopy
[PerfLogGen]::Write($log, [long]$SizeMb * 1MB)

$A = [System.Windows.Automation.AutomationElement]
function Ticks { [Diagnostics.Stopwatch]::GetTimestamp() }
function MsSince($t) { ([Diagnostics.Stopwatch]::GetTimestamp() - $t) * 1000.0 / [Diagnostics.Stopwatch]::Frequency }

function Get-Stats($values) {
    $s = [double[]]($values | Sort-Object)
    $n = $s.Length
    [pscustomobject]@{ Median = $s[[int][Math]::Floor(($n - 1) * 0.5)]; P95 = $s[[int][Math]::Floor(($n - 1) * 0.95)]; Max = $s[$n - 1] }
}

function Find-One($scope, $condition, [int]$timeoutMs = 60000) {
    $t = Ticks
    while ((MsSince $t) -lt $timeoutMs) {
        $e = $scope.FindFirst('Descendants', $condition)
        if ($e) { return $e }
        Start-Sleep -Milliseconds 100
    }
    throw "UI element not found within $timeoutMs ms: $condition"
}

$proc = $null
try {
    $startAt = Ticks
    $proc = Start-Process $exeCopy -ArgumentList @('--data-dir', $data, $log) -PassThru -WorkingDirectory $work
    while ($proc.MainWindowHandle -eq 0) { Start-Sleep -Milliseconds 20; $proc.Refresh(); if ($proc.HasExited) { throw "The exe exited with code $($proc.ExitCode)." } }
    $windowMs = MsSince $startAt
    $window = $A::FromHandle($proc.MainWindowHandle)

    $grid = Find-One $window (New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, 'EventGrid'))
    $scroll = $grid.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern) -as [System.Windows.Automation.ScrollPattern]
    $no = [System.Windows.Automation.ScrollPattern]::NoScroll

    # --- load: the status bar says "loaded in N ms" once every event is listed; that is the app's own clock (file read + parse).
    # The status bar's accessible name is "Status"; its text comes through the TextPattern.
    $status = Find-One $window (New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, 'Status'))
    $statusText = $status.GetCurrentPattern([System.Windows.Automation.TextPattern]::Pattern) -as [System.Windows.Automation.TextPattern]
    $loadMs = $null
    while ($null -eq $loadMs) {
        if ($statusText.DocumentRange.GetText(300) -match 'loaded in ([\d,\.]+) ms') { $loadMs = [double]($Matches[1] -replace '[,\.]', '') }
        else {
            if ((MsSince $startAt) -gt 120000) { throw 'The log did not finish loading in 120 s.' }
            Start-Sleep -Milliseconds 200
        }
    }
    $settleUntil = Ticks
    while ((MsSince $settleUntil) -lt 1000) { Start-Sleep -Milliseconds 100 }   # let the first layout and any analysis settle before measuring
    $proc.Refresh()
    $wsLoaded = [int]($proc.WorkingSet64 / 1MB)

    # --- scrolling (tail is off). The baseline is a read-only call: the UI Automation round trip and the UI-thread hop, no re-bind.
    function Measure-Calls([string]$name, [int]$n, [scriptblock]$action) {
        $times = [double[]]::new($n)
        $proc.Refresh(); $cpu0 = $proc.TotalProcessorTime
        for ($i = 0; $i -lt $n; $i++) { $t = Ticks; & $action $i; $times[$i] = MsSince $t }
        $proc.Refresh()
        [pscustomobject]@{ Name = $name; Times = $times; CpuMs = ($proc.TotalProcessorTime - $cpu0).TotalMilliseconds / $n }
    }
    $null = Measure-Calls 'warm-up' 30 { $null = $scroll.Current.VerticalScrollPercent }
    $scroll.SetScrollPercent($no, 0)
    $base = Measure-Calls 'baseline (read only)' $ScrollSteps { $null = $scroll.Current.VerticalScrollPercent }
    $baseMed = (Get-Stats $base.Times).Median

    $small = [System.Windows.Automation.ScrollAmount]::SmallIncrement
    $large = [System.Windows.Automation.ScrollAmount]::LargeIncrement
    $none = [System.Windows.Automation.ScrollAmount]::NoAmount
    $rng = [Random]::new(7)
    $runs = @(
        $base,
        (Measure-Calls 'one row down' $ScrollSteps { $scroll.Scroll($none, $small) }),
        (Measure-Calls 'one page down (every row re-bound)' $ScrollSteps { $scroll.Scroll($none, $large) }),
        (Measure-Calls 'jump to a random position' $ScrollSteps { $scroll.SetScrollPercent($no, $rng.NextDouble() * 100) })
    )
    $position = $scroll.Current.VerticalScrollPercent

    "LogLens performance: $(Split-Path $Exe -Leaf), $SizeMb MB synthetic log"
    ''
    '{0,-40} {1,12} {2,12}' -f 'LOAD', 'ms', 'budget'
    '{0,-40} {1,12:N0} {2,12}' -f 'window up', $windowMs, 'NFR-1 < 2000'
    '{0,-40} {1,12:N0} {2,12}' -f 'log loaded (status bar)', $loadMs, $(if ($SizeMb -le 30) { 'NFR-2 < 1000' } else { 'NFR-3 < 5000' })
    '{0,-40} {1,12:N0} {2,12}' -f 'working set after load (MB)', $wsLoaded, 'NFR-5 < 250'
    ''
    '{0,-40} {1,9} {2,9} {3,9} {4,11}' -f 'SCROLL (ms per call, round trip removed)', 'median', 'p95', 'max', 'CPU ms/call'
    foreach ($r in $runs | Select-Object -Skip 1) {
        $s = Get-Stats $r.Times
        '{0,-40} {1,9:N1} {2,9:N1} {3,9:N1} {4,11:N1}' -f $r.Name, [Math]::Max(0, $s.Median - $baseMed), [Math]::Max(0, $s.P95 - $baseMed), [Math]::Max(0, $s.Max - $baseMed), [Math]::Max(0, $r.CpuMs - $base.CpuMs)
    }
    '{0,-40} {1,9:N1}   (the round trip that was subtracted)' -f 'baseline read, median', $baseMed
    'A scroll step that takes under 16 ms keeps 60 fps (NFR-6).'

    # --- tail (NFR-7). New lines are appended with the same share mode a log writer uses; the view size changes once the grid lists them.
    $tail = Find-One $window (New-Object System.Windows.Automation.AndCondition(
            (New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, 'Tail')),
            (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button))))
    $toggle = $tail.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern) -as [System.Windows.Automation.TogglePattern]
    if ($toggle.Current.ToggleState -ne 'On') { $toggle.Toggle() }
    Start-Sleep -Seconds 3
    $writer = [IO.StreamWriter]::new([IO.File]::Open($log, 'Append', 'Write', 'ReadWrite'))
    $writer.NewLine = "`n"
    $lat = [System.Collections.Generic.List[double]]::new()
    $missed = 0
    for ($i = 1; $i -le $TailTrials; $i++) {
        $before = $scroll.Current.VerticalViewSize
        $writer.WriteLine("2026-12-31 23:59:59.000 +05:30 [INF] tail latency probe $i"); $writer.Flush()
        $t = Ticks
        while ($scroll.Current.VerticalViewSize -eq $before -and (MsSince $t) -lt 5000) { }
        $ms = MsSince $t
        if ($ms -ge 5000) { $missed++ } else { $lat.Add($ms) }
        Start-Sleep -Milliseconds (Get-Random -Minimum 1000 -Maximum 1700)
    }
    ''
    if ($lat.Count -gt 0) {
        $s = Get-Stats $lat
        '{0,-40} {1,9} {2,9} {3,9}' -f 'TAIL (ms from flush to listed)', 'median', 'p95', 'max'
        '{0,-40} {1,9:N0} {2,9:N0} {3,9:N0}   budget: NFR-7 <= 1000   ({4} of {5} probes seen)' -f 'one new line', $s.Median, $s.P95, $s.Max, $lat.Count, $TailTrials
    }
    if ($missed -gt 0) { "$missed of $TailTrials probes were not listed within 5 s." }

    # --- a burst: how long a read-only UI call takes while the log is written fast (does the window stay responsive), and how long
    # the list needs to catch up once the writing stops.
    $probe = [System.Collections.Generic.List[double]]::new()
    $perSlice = [int][Math]::Max(1, $BurstLinesPerSecond / 20)
    $written = 0
    $burstStart = Ticks
    while ((MsSince $burstStart) -lt $BurstSeconds * 1000) {
        $slice = Ticks
        for ($k = 0; $k -lt $perSlice; $k++) { $written++; $writer.WriteLine("2026-12-31 23:59:59.500 +05:30 [WRN] burst line $written retry after timeout of $k ms") }
        $writer.Flush()
        $t = Ticks; $null = $scroll.Current.VerticalScrollPercent; $probe.Add((MsSince $t) - $baseMed)
        $rest = 50 - (MsSince $slice)
        if ($rest -gt 0) { Start-Sleep -Milliseconds ([int]$rest) }
    }
    $lastWrite = Ticks
    $writer.Dispose()
    $seen = $scroll.Current.VerticalViewSize; $lastChange = Ticks
    while ((MsSince $lastChange) -lt 1000 -and (MsSince $lastWrite) -lt 30000) {
        $v = $scroll.Current.VerticalViewSize
        if ($v -ne $seen) { $seen = $v; $lastChange = Ticks }
        Start-Sleep -Milliseconds 10
    }
    $catchUp = (MsSince $lastWrite) - (MsSince $lastChange)
    $s = Get-Stats ($probe | ForEach-Object { [Math]::Max(0, $_) })
    ''
    '{0,-40} {1,9} {2,9} {3,9}' -f "BURST ($written lines in $BurstSeconds s, ms a UI call waits)", 'median', 'p95', 'max'
    '{0,-40} {1,9:N1} {2,9:N1} {3,9:N1}' -f 'UI call while the log is written', $s.Median, $s.P95, $s.Max
    '{0,-40} {1,9:N0}   (the list reached the last line this long after the writing stopped)' -f 'catch-up (ms)', [Math]::Max(0, $catchUp)
    $proc.Refresh()
    '{0,-40} {1,9:N0}' -f 'working set after the burst (MB)', ($proc.WorkingSet64 / 1MB)
}
finally {
    if ($writer) { $writer.Dispose() }
    if ($proc -and -not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }   # only the exe this script started
    Start-Sleep -Milliseconds 300
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
