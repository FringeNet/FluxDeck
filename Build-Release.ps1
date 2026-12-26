#requires -Version 5.1
# Build a portable Windows x64 package locally. No installation or publishing.
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Desktop') {
    $hostPath = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
    & $hostPath -NoProfile -NonInteractive -File $PSCommandPath
    if ($LASTEXITCODE -ne 0) { throw 'Windows PowerShell release checks failed.' }
    return
}

$version = '3.0.1'
$archiveName = "FluxDeck-$version-Windows-x64.zip"
$outputDir = Join-Path $PSScriptRoot 'out'

function Test-FluxDeckAssembly([string]$Path) {
    # Read only assembly metadata. The test binary verifies the shared manifest.
    $name = [Reflection.AssemblyName]::GetAssemblyName($Path)
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($Path)
    if ($name.Name -cne 'FluxDeck' -or $name.ProcessorArchitecture -ne 'Amd64' -or
        $name.Version -ne [version]"$version.0" -or $info.ProductVersion -cne "$version.0") {
        throw "Expected FluxDeck x64 $version.0. Found $name, product $($info.ProductVersion)."
    }

    # Cross-check the compiler's input list, including exact casing.
    . (Join-Path $PSScriptRoot 'src\flags.ps1')
    $declared = @($resources | ForEach-Object { ($_ -replace '^/resource:', '') -split ',' | Select-Object -Last 1 })
    $expected = @('LICENSE', 'NOTICE.txt', 'Editor.xaml', 'NeonIcons.Halo.gif', 'Knock.wav', 'Duck.wav', 'Warp.wav')
    foreach ($pad in 1..10) {
        $number = $pad.ToString('00')
        $expected += @("v$number.wav", "f$number.wav", "Cast.V$number.wav", "Cast.E$number.wav")
        foreach ($bank in 2..11) {
            $expected += 'b{0:00}_{1}.wav' -f $bank, $number
        }
    }
    $changes = Compare-Object $expected $declared -CaseSensitive
    if ($changes) {
        throw "Missing or unexpected embedded resources: $($changes.InputObject -join ', ')"
    }
    Write-Host "Verified FluxDeck x64 $version.0 and $($expected.Count) embedded resources."
}

function New-FluxDeckZip([string]$Path, [System.Collections.IDictionary]$Files) {
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::Open($Path, 'Create')
    try {
        foreach ($name in $Files.Keys) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $Files[$name], $name)
        }
    } finally { $zip.Dispose() }

    $zip = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        if (Compare-Object @($Files.Keys) @($zip.Entries.FullName) -CaseSensitive) {
            throw 'The ZIP file list does not match the release manifest.'
        }
        foreach ($entry in $zip.Entries) {
            $stream = $entry.Open()
            try { $actual = Get-FileHash -InputStream $stream -Algorithm SHA256 }
            finally { $stream.Dispose() }
            $source = Get-FileHash -LiteralPath $Files[$entry.FullName] -Algorithm SHA256
            if ($entry.Length -eq 0 -or $actual.Hash -ne $source.Hash) {
                throw "Empty or corrupted archive entry: $($entry.FullName)"
            }
        }
    } finally { $zip.Dispose() }
}

# The suite compiles with FLUXDECK_TEST and creates its own temporary profile.
& (Join-Path $PSScriptRoot 'src\test.ps1')
[void][IO.Directory]::CreateDirectory($outputDir)
$stage = Join-Path $outputDir ('.stage-' + [Guid]::NewGuid().ToString('N'))
$exe = Join-Path $stage 'FluxDeck.exe'
$zipPath = Join-Path $stage $archiveName
$checksum = "$zipPath.sha256"
[void][IO.Directory]::CreateDirectory($stage)
try {
    & (Join-Path $PSScriptRoot 'src\build.ps1') -Destination $exe | Out-Host
    Test-FluxDeckAssembly -Path $exe
    New-FluxDeckZip -Path $zipPath -Files ([ordered]@{
        'FluxDeck.exe' = $exe
        'LICENSE.txt' = Join-Path $PSScriptRoot 'LICENSE'
        'NOTICE.txt' = Join-Path $PSScriptRoot 'NOTICE.txt'
        'Menu.txt' = Join-Path $PSScriptRoot 'Menu.txt'
        'START HERE.txt' = Join-Path $PSScriptRoot 'START HERE.txt'
        'User guide.md' = Join-Path $PSScriptRoot 'User guide.md'
    })
    $digest = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText($checksum, "$digest  $archiveName" + [Environment]::NewLine, [Text.Encoding]::ASCII)
    foreach ($file in $zipPath, $checksum) {
        $destination = Join-Path $outputDir ([IO.Path]::GetFileName($file))
        [IO.File]::Copy($file, $destination, $true)
        Write-Host $destination
    }
    Write-Host "SHA256  $digest"
} finally {
    # Delete only the three staging files from this run. Leave any other files alone.
    foreach ($file in $exe, $zipPath, $checksum) { [IO.File]::Delete($file) }
    [IO.Directory]::Delete($stage, $false)
}
