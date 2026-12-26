param([string]$Destination="..\FluxDeck.exe")
$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
    . "$PSScriptRoot\flags.ps1"
    if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) { throw 'The Windows x64 .NET Framework compiler is missing.' }
    & $compiler @flags /codepage:65001 /target:winexe "/out:$Destination" /win32icon:FluxDeck.ico @resources @units
    if($LASTEXITCODE -ne 0){throw "FluxDeck build failed."}
    Get-Item -LiteralPath $Destination | Select-Object Name,Length
} finally {
    Pop-Location
}
