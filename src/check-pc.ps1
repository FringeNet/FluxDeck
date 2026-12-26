# Local inventory only. Does not open a USB handle or change any settings.
$ErrorActionPreference = 'Stop'
$arch = if ($env:PROCESSOR_ARCHITEW6432) { $env:PROCESSOR_ARCHITEW6432 } else { $env:PROCESSOR_ARCHITECTURE }
$runtime = 'Could not verify .NET Framework 4.8'
try {
    $release = (Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -Name Release).Release
    if ($release -ge 528040) { $runtime = '4.8 or later' }
} catch {}
$status = 'No matching HID found. Offline editing is available.'
try {
    $matchesFound = @(Get-CimInstance -ClassName Win32_PnPEntity -Filter "PNPClass='HIDClass'" |
        Where-Object { $_.PNPDeviceID -like 'HID\VID_1500&PID_3003&MI_00\*' -and $_.Present -ne $false })
    if ($matchesFound.Count -gt 1) { $status = 'More than one controller. Connect one for setup.' }
    elseif ($matchesFound.Count -eq 1) {
        if ($matchesFound[0].ConfigManagerErrorCode -eq 0) { $status = 'Matching HID detected. Check Connected and Test keys in FluxDeck.' }
        else { $status = 'Matching HID reported a problem. Check Windows Device Manager.' }
    }
} catch { $status = 'USB inventory unavailable. Check Connected in FluxDeck.' }
[pscustomobject]@{
    Architecture = $arch
    Framework = $runtime
    Compiler = Test-Path -LiteralPath "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -PathType Leaf
    ClassicLayout = Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'FluxDeck\layout.json') -PathType Leaf
    NeonLayout = (Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'FluxDeck\Neon\layout.audio.json') -PathType Leaf) -or
                 (Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'FluxDeck\Neon\layout.json') -PathType Leaf)
    UnifiedLayout = Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'FluxDeck\Unified\layout.json') -PathType Leaf
    FluxDeckRunning = [bool](Get-Process -Name FluxDeck -ErrorAction SilentlyContinue)
    Controller = $status
}
