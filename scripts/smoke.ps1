[CmdletBinding()]
param()

# Opens the built launcher without a phone, prepares the components and checks the result.
# Downloads the official scrcpy release into the current user's profile, like a real first use.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type -Namespace AppBridgeSmoke -Name Native -MemberDefinition '[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);'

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

Test-AppList
$launcher = Start-Process -FilePath (Join-Path $projectRoot 'build\app\AppBridge.exe') -PassThru
try {
    $limit = (Get-Date).AddSeconds(30)
    do { Start-Sleep -Milliseconds 500; $launcher.Refresh() } while ($launcher.MainWindowHandle -eq 0 -and -not $launcher.HasExited -and (Get-Date) -lt $limit)
    if ($launcher.HasExited -or $launcher.MainWindowHandle -eq 0) { throw 'The launcher window did not open.' }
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
    if (-not $launcher.HasExited) {
        [void]$launcher.CloseMainWindow()
        if (-not $launcher.WaitForExit(5000)) { $launcher.Kill() }
    }
    # ADB keeps a background server; stop the one this check started.
    $adb = Join-Path $runtimeDirectory 'adb.exe'
    if (Test-Path -LiteralPath $adb) { Start-Process -FilePath $adb -ArgumentList 'kill-server' -NoNewWindow -Wait }
}
