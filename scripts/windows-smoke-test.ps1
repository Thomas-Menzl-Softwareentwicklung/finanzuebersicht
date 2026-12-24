<#
.SYNOPSIS
  Starts the Windows app and takes a screenshot per main screen (CI: windows-smoke-test.yml).
.DESCRIPTION
  1. Release build without arguments: does the app from the GitHub ZIP start and stay open?
  2. Debug build with --screenshot-demo: opens each demo scene and waits for the marker file
     that ScreenshotDemoBootstrap writes once the screen is loaded. Some scenes are then used
     like a person would (save, delete, undo).
  Exits with 1 if a start, a scene or a screenshot fails. All checks run before that.
#>
param(
    [Parameter(Mandatory)] [string] $ReleaseExe,
    [Parameter(Mandatory)] [string] $DebugExe,
    [Parameter(Mandatory)] [string] $OutputDir,
    [string[]] $Scenes = @('dashboard', 'transactions', 'recurring', 'fixed-costs', 'management', 'accounts',
        'savings', 'settings', 'month-review', 'quick-expense', 'import', 'create-transaction'),
    [int] $TimeoutSeconds = 60
)

$ErrorActionPreference = 'Stop'
$width = 1280
$height = 800
# A list can stay empty although its data is loaded (dotnet/maui flattens lists of lists on Windows),
# so these scenes must also show a known demo entry.
$expectedText = @{ 'transactions' = 'REWE'; 'recurring' = 'Netflix'; 'management' = 'Lebensmittel'; 'accounts' = 'Sparkonto'; 'savings' = 'Notgroschen'; 'settings' = 'Rückmeldung senden' }
# Apple-only features must not show up on Windows.
$unexpectedText = @{ 'settings' = 'iCloud', 'Käufe', 'Mitteilungen', 'App-Sperre', 'Widgets'; 'fixed-costs' = 'Erinnerung am' }
$demoDir = Join-Path $env:LOCALAPPDATA 'Finanzuebersicht/screenshot-demo'
$crashLog = Join-Path $env:USERPROFILE 'Library/Logs/Finanzuebersicht/crash.log'

Add-Type -AssemblyName System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type -Namespace Smoke -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
public struct Rect { public int Left, Top, Right, Bottom; }
'@

function Wait-Until([scriptblock] $Condition, $Process) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $Process.Refresh()
        if ($Process.HasExited) { throw "App exited with code $($Process.ExitCode)" }
        if (& $Condition) { return }
        Start-Sleep -Milliseconds 250
    }
    throw "Timeout after $TimeoutSeconds s waiting for: $($Condition.ToString().Trim())"
}

function Save-Screenshot($Process, [string] $Path) {
    # The runner's display is smaller than the requested window, so Windows may have shrunk it.
    $rect = [Smoke.Native+Rect]::new()
    if (-not [Smoke.Native]::GetWindowRect($Process.MainWindowHandle, [ref] $rect)) { throw 'GetWindowRect failed' }
    $shotWidth = $rect.Right - $rect.Left
    $shotHeight = $rect.Bottom - $rect.Top
    $bitmap = [System.Drawing.Bitmap]::new($shotWidth, $shotHeight)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $hdc = $graphics.GetHdc()
        # 2 = PW_RENDERFULLCONTENT, needed for WinUI content.
        try { $printed = [Smoke.Native]::PrintWindow($Process.MainWindowHandle, $hdc, 2) }
        finally { $graphics.ReleaseHdc($hdc) }
        if (-not $printed) { throw 'PrintWindow failed' }
        $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)

        # Below the title bar: a window that never rendered has only one or two colors.
        $colors = [System.Collections.Generic.HashSet[int]]::new()
        for ($y = 60; $y -lt $shotHeight - 10; $y += 6) {
            for ($x = 10; $x -lt $shotWidth - 10; $x += 6) { [void] $colors.Add($bitmap.GetPixel($x, $y).ToArgb()) }
        }
        if ($colors.Count -lt 5) { throw "Screenshot looks empty ($($colors.Count) colors)" }
    }
    finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

function Get-Elements($Process) {
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($Process.MainWindowHandle)
    $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) |
        ForEach-Object { $_.Current }
}

function Assert-Text($Process, [string] $Text) {
    $names = Get-Elements $Process | Where-Object { -not $_.IsOffscreen } | ForEach-Object Name
    if (-not ($names -like "*$Text*")) { throw "'$Text' is not visible" }
}

function Assert-NoText($Process, [string[]] $Texts) {
    # Also counts elements that are scrolled out of view.
    $names = @(Get-Elements $Process | ForEach-Object Name)
    if (-not ($names -ne '')) { throw 'No text found' }
    foreach ($text in $Texts) {
        if ($names -like "*$text*") { throw "'$text' must not appear on Windows" }
    }
}

function Find-Visible($Process, [string] $Name, $ControlType) {
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($Process.MainWindowHandle)
    $byName = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $Name)
    $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $byName) |
        Where-Object { -not $_.Current.IsOffscreen -and (-not $ControlType -or $_.Current.ControlType -eq $ControlType) } |
        Select-Object -First 1
}

function Wait-Visible($Process, [string] $Name, $ControlType) {
    for ($attempt = 0; $attempt -lt 40; $attempt++) {
        $element = Find-Visible $Process $Name $ControlType
        if ($element) { return $element }
        if (Find-Visible $Process 'Fehler') {
            $texts = Get-Elements $Process | Where-Object { $_.Name -like 'Fehler*' } | ForEach-Object Name
            throw "Error dialog instead of '$Name': $($texts -join ' | ')"
        }
        Start-Sleep -Milliseconds 250
    }
    throw "'$Name' did not appear"
}

function Invoke-Button($Process, [string] $Name) {
    $button = Wait-Visible $Process $Name ([System.Windows.Automation.ControlType]::Button)
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Invoke-Click($Process, [string] $Name) {
    # Tap gestures have no UI Automation pattern, so this needs a real click.
    $rect = (Wait-Visible $Process $Name).Current.BoundingRectangle
    [void] [Smoke.Native]::SetForegroundWindow($Process.MainWindowHandle)
    [void] [Smoke.Native]::SetCursorPos([int] ($rect.X + $rect.Width / 2), [int] ($rect.Y + $rect.Height / 2))
    Start-Sleep -Milliseconds 200
    [Smoke.Native]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero) # left down
    [Smoke.Native]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero) # left up
}

# Steps after the first screenshot. Every confirmation must appear, and no error dialog.
$actions = @{
    'quick-expense' = {
        param($Process)
        Invoke-Button $Process 'Speichern'
        [void] (Wait-Visible $Process 'Ausgabe gespeichert (unkategorisiert)')
    }
    'transactions' = {
        param($Process)
        Invoke-Click $Process 'REWE'
        Invoke-Button $Process 'Löschen'
        Invoke-Button $Process 'Ja'
        [void] (Wait-Visible $Process 'Gelöscht')
        Save-Screenshot $Process (Join-Path $OutputDir 'transactions-deleted.png')
        Invoke-Button $Process 'Rückgängig'
        Start-Sleep -Seconds 1
        if (Find-Visible $Process 'Gelöscht') { throw 'The confirmation stays open after undo' }
        [void] (Wait-Visible $Process 'REWE')
    }
}

function Test-Start([string] $Name, [string] $Exe, [string[]] $Arguments, [string] $Marker) {
    $result = [ordered]@{ Name = $Name; Ok = $false; Seconds = 0; Detail = '' }
    $process = $null
    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        if ($Marker) { Remove-Item $Marker -ErrorAction SilentlyContinue }
        $start = @{ FilePath = $Exe; WorkingDirectory = (Split-Path $Exe); PassThru = $true }
        if ($Arguments) { $start.ArgumentList = $Arguments }
        $process = Start-Process @start
        [void] $process.Handle # keeps ExitCode readable after the process has ended
        Wait-Until { $process.MainWindowHandle -ne 0 } $process
        [void] [Smoke.Native]::SetWindowPos($process.MainWindowHandle, 0, 0, 0, $width, $height, 0x0040)
        if ($Marker) { Wait-Until { Test-Path $Marker } $process }
        $result.Seconds = [math]::Round($timer.Elapsed.TotalSeconds, 1)
        Start-Sleep -Seconds $(if ($Marker) { 3 } else { 15 })
        $process.Refresh()
        if ($process.HasExited) { throw "App exited with code $($process.ExitCode)" }
        Save-Screenshot $process (Join-Path $OutputDir "$Name.png")
        if ($expectedText[$Name]) { Assert-Text $process $expectedText[$Name] }
        if ($unexpectedText[$Name]) { Assert-NoText $process $unexpectedText[$Name] }
        if ($actions[$Name]) {
            & $actions[$Name] $process
            Save-Screenshot $process (Join-Path $OutputDir "$Name-after.png")
        }
        $result.Ok = $true
    }
    catch {
        $result.Detail = $_.Exception.Message
        if ($process -and -not $process.HasExited -and $process.MainWindowHandle -ne 0) {
            try { Save-Screenshot $process (Join-Path $OutputDir "$Name-failed.png") } catch { }
        }
    }
    finally {
        if ($process -and -not $process.HasExited) {
            $process.Kill($true)
            $process.WaitForExit()
        }
    }
    Write-Host "$(if ($result.Ok) { 'OK    ' } else { 'FAILED' }) $Name $($result.Seconds)s $($result.Detail)"
    [pscustomobject] $result
}

New-Item -ItemType Directory -Force $OutputDir | Out-Null
$OutputDir = (Resolve-Path $OutputDir).Path
$started = Get-Date
# The runner starts with 1024x768, too small for the desktop layout.
if (Get-Command Set-DisplayResolution -ErrorAction SilentlyContinue) {
    try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { Write-Warning "Display resolution unchanged: $_" }
}

$results = @(Test-Start 'release-first-start' (Resolve-Path $ReleaseExe).Path)
$debugPath = (Resolve-Path $DebugExe).Path
foreach ($scene in $Scenes) {
    $results += Test-Start $scene $debugPath `
        @('--screenshot-demo', '--screenshot-scene', $scene, '-AppleLanguages', '(de)') `
        (Join-Path $demoDir "capture-ready-de-DE-$scene")
}

if (Test-Path $crashLog) { Copy-Item $crashLog $OutputDir }
Get-WinEvent -FilterHashtable @{ LogName = 'Application'; StartTime = $started; ProviderName = '.NET Runtime', 'Application Error' } -ErrorAction SilentlyContinue |
    Where-Object Message -Match 'Finanzuebersicht' |
    Format-List TimeCreated, ProviderName, Message |
    Out-File (Join-Path $OutputDir 'windows-events.txt')

$table = @('| Ansicht | Ergebnis | Sekunden | Details |', '|---|---|---|---|') +
    ($results | ForEach-Object { "| $($_.Name) | $(if ($_.Ok) { '✅' } else { '❌' }) | $($_.Seconds) | $($_.Detail) |" })
$table | Out-File (Join-Path $OutputDir 'summary.md')
if ($env:GITHUB_STEP_SUMMARY) { $table | Out-File $env:GITHUB_STEP_SUMMARY -Append }

if ($results.Ok -contains $false) { exit 1 }
