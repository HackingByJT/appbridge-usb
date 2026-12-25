[CmdletBinding()]
param([switch]$SimulatePhone)

# Opens the built launcher without a phone, prepares the components and checks the result.
# Downloads the official scrcpy release into the current user's profile, like a real first use.
# -SimulatePhone also runs a session with stand-ins for adb.exe and scrcpy.exe, then restores the originals.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type -Namespace AppBridgeSmoke -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(IntPtr type, string title);
'@

$projectRoot = Split-Path -Parent $PSScriptRoot
$shotDirectory = Join-Path $projectRoot 'build\smoke'
$runtimeDirectory = Join-Path $env:LOCALAPPDATA 'AppBridgeUSB\runtime\scrcpy-win64-v5.0.1'
New-Item -ItemType Directory -Path $shotDirectory -Force | Out-Null

function Save-Screen([string]$name) {
    $area = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $image = New-Object Drawing.Bitmap $area.Width, $area.Height
    $graphics = [Drawing.Graphics]::FromImage($image)
    $graphics.CopyFromScreen($area.Location, [Drawing.Point]::Empty, $area.Size)
    $image.Save((Join-Path $shotDirectory ($name + '.png')), [Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $image.Dispose()
}

function Get-Names($window) {
    $all = $window.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition)
    foreach ($element in $all) { try { $element.Current.Name } catch { } }
}

function Select-Button($window, [string]$name) {
    $byName = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), $name
    $button = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $byName)
    if ($null -eq $button) { throw ('Button not found: ' + $name) }
    # Windows PowerShell's automation client offers no Invoke pattern for these buttons; send BM_CLICK instead.
    $clicked = [AppBridgeSmoke.Native]::PostMessage([IntPtr]$button.Current.NativeWindowHandle, 0x00F5, [IntPtr]::Zero, [IntPtr]::Zero)
    if (-not $clicked) { throw ('Button could not be selected: ' + $name) }
}

function Wait-Name($window, [string]$pattern, [int]$seconds) {
    $limit = (Get-Date).AddSeconds($seconds)
    do {
        if (@(Get-Names $window) -like $pattern) { return }
        Start-Sleep -Milliseconds 500
    } while ((Get-Date) -lt $limit)
    Save-Screen 'failure'
    throw ('Not shown in time: ' + $pattern + [Environment]::NewLine + ((Get-Names $window) -join [Environment]::NewLine))
}

# The app list depends on the text scrcpy prints, so check it with a sample in that exact format.
function Test-AppList {
    $catalog = [Reflection.Assembly]::LoadFrom((Join-Path $projectRoot 'build\app\AppBridge.exe')).GetType('AppBridgeUsb.AppCatalog', $true)
    $hidden = [Reflection.BindingFlags]'Static,NonPublic'
    $sample = @('INFO: ignored', '[server] INFO: List of apps:',
        (' * ' + 'Settings'.PadRight(30) + ' com.android.settings'),
        (' - ' + 'WhatsApp'.PadRight(30) + ' com.whatsapp'),
        (' - ' + 'MUSE'.PadRight(30) + ' io.example.headband'),
        ' - A long name that ends in booking.com', ((' ' * 34) + 'com.booking')) -join "`n"
    $apps = $catalog.GetMethod('Parse', $hidden).Invoke($null, [object[]]@($sample))
    $all = @($apps | ForEach-Object { $_.ToString() }) -join '; '
    $expected = 'A long name that ends in booking.com (com.booking); MUSE (io.example.headband); WhatsApp (com.whatsapp); Settings (com.android.settings)'
    if ($all -cne $expected) { throw ('Unexpected app list: ' + $all) }
    $match = @($catalog.GetMethod('Find', $hidden).Invoke($null, [object[]]@($apps, 'muse')) | ForEach-Object { $_.ToString() }) -join '; '
    if ($match -cne 'MUSE (io.example.headband)') { throw ('Unexpected search result: ' + $match) }
}

function Open-Launcher {
    $process = Start-Process -FilePath (Join-Path $projectRoot 'build\app\AppBridge.exe') -PassThru
    $limit = (Get-Date).AddSeconds(30)
    do { Start-Sleep -Milliseconds 500; $process.Refresh() } while ($process.MainWindowHandle -eq 0 -and -not $process.HasExited -and (Get-Date) -lt $limit)
    if ($process.HasExited -or $process.MainWindowHandle -eq 0) { throw 'The launcher window did not open.' }
    $process
}

function Close-Launcher($process) {
    if ($null -eq $process -or $process.HasExited) { return }
    [void]$process.CloseMainWindow()
    if (-not $process.WaitForExit(5000)) { $process.Kill(); $process.WaitForExit() }
}

function Stop-Adb {
    # ADB keeps a background server; stop the one this check started.
    $adb = Join-Path $runtimeDirectory 'adb.exe'
    if (Test-Path -LiteralPath $adb) { Start-Process -FilePath $adb -ArgumentList 'kill-server' -NoNewWindow -Wait }
}

function Wait-Until([string]$what, [scriptblock]$condition) {
    $limit = (Get-Date).AddSeconds(15)
    while (-not (& $condition)) {
        if ((Get-Date) -ge $limit) { Save-Screen 'failure'; throw ('Did not happen in time: ' + $what) }
        Start-Sleep -Milliseconds 200
    }
}

# The launcher must leave when the session window appears and return when it closes.
function Test-Session {
    $standIn = Join-Path $shotDirectory 'stand-in.exe'
    Remove-Item -LiteralPath $standIn -ErrorAction SilentlyContinue
    Add-Type -OutputAssembly $standIn -OutputType ConsoleApplication -ReferencedAssemblies System.Windows.Forms, System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Windows.Forms;
static class StandIn
{
    [STAThread]
    static void Main(string[] args)
    {
        string all = String.Join(" ", args);
        const string Title = "--window-title=";
        string title = Array.Find(args, item => item.StartsWith(Title));
        if (title != null)
            Application.Run(new Form { Text = title.Substring(Title.Length), BackColor = Color.SeaGreen, ClientSize = new Size(300, 600), StartPosition = FormStartPosition.CenterScreen });
        else if (all.Contains("--list-apps"))
            Console.WriteLine("[server] INFO: List of apps:\n * " + "Calculator".PadRight(30) + " com.example.calculator\n - " + "Notes".PadRight(30) + " com.example.notes");
        else if (all.StartsWith("devices")) Console.WriteLine("List of devices attached\nTEST1 device usb:1-1 model:Test_phone transport_id:1");
        else if (all.Contains("getprop")) Console.WriteLine("31");
    }
}
'@
    $swapped = @('adb.exe', 'scrcpy.exe')
    $phone = $null
    $session = [IntPtr]::Zero
    try {
        foreach ($name in $swapped) {
            Move-Item -LiteralPath (Join-Path $runtimeDirectory $name) -Destination (Join-Path $runtimeDirectory ($name + '.original'))
            Copy-Item -LiteralPath $standIn -Destination (Join-Path $runtimeDirectory $name)
        }
        $phone = Open-Launcher
        $handle = $phone.MainWindowHandle
        $window = [Windows.Automation.AutomationElement]::FromHandle($handle)
        Wait-Name $window 'Choose an app' 20
        Start-Sleep -Milliseconds 1000
        Save-Screen '4-phone-ready'
        Select-Button $window 'Whole phone'
        Wait-Name $window 'Ready to start' 5
        Start-Sleep -Milliseconds 1000
        Save-Screen '5-ready-to-start'
        Select-Button $window 'Start USB session'
        Wait-Until 'the session window opens' { [AppBridgeSmoke.Native]::FindWindow([IntPtr]::Zero, 'Whole phone - Asoma') -ne [IntPtr]::Zero }
        $session = [AppBridgeSmoke.Native]::FindWindow([IntPtr]::Zero, 'Whole phone - Asoma')
        Wait-Until 'the launcher leaves' { -not [AppBridgeSmoke.Native]::IsWindowVisible($handle) }
        Start-Sleep -Milliseconds 500
        Save-Screen '6-session'
        [void][AppBridgeSmoke.Native]::PostMessage($session, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)
        Wait-Until 'the launcher returns' { [AppBridgeSmoke.Native]::IsWindowVisible($handle) }
        Wait-Name $window 'Session closed' 5
        Start-Sleep -Milliseconds 500
        Save-Screen '7-back'
    }
    finally {
        if ($session -ne [IntPtr]::Zero) { [void][AppBridgeSmoke.Native]::PostMessage($session, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) }
        if ($null -ne $phone -and -not $phone.HasExited) { $phone.Kill(); $phone.WaitForExit() }
        Start-Sleep -Milliseconds 1000
        foreach ($name in $swapped) {
            $original = Join-Path $runtimeDirectory ($name + '.original')
            if (Test-Path -LiteralPath $original) { Move-Item -LiteralPath $original -Destination (Join-Path $runtimeDirectory $name) -Force }
        }
    }
}

Test-AppList
$launcher = $null
try {
    $launcher = Open-Launcher
    $window = [Windows.Automation.AutomationElement]::FromHandle($launcher.MainWindowHandle)

    if (-not (Test-Path -LiteralPath (Join-Path $runtimeDirectory '.appbridge-runtime.txt'))) {
        Wait-Name $window 'Prepare the components to begin' 10
        Save-Screen '1-first-use'
        Select-Button $window 'Prepare components'
    }
    Wait-Name $window 'Waiting for your phone' 150
    # This exact hint needs both an empty ADB list and a successful query of Windows' USB devices.
    Wait-Name $window 'Windows does not see a phone*' 20
    Save-Screen '2-no-phone'
    Select-Button $window 'Whole phone'
    Wait-Name $window 'Everything on your phone, live' 5
    Start-Sleep -Milliseconds 700
    Save-Screen '3-whole-phone'
    Write-Host 'App list read, launcher opened, components prepared, ADB and the USB diagnosis answered.'
}
finally {
    Close-Launcher $launcher
    Stop-Adb
}
if ($SimulatePhone) {
    Test-Session
    Write-Host 'The launcher left when the session opened and returned when it closed.'
}
