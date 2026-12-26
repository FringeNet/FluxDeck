# Windows PowerShell 5.1 or later. No administrative privileges are required.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'flags.ps1')
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'Install or enable the 64-bit .NET Framework 4.8 Windows component first.'
}

$root = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
if ($root -notmatch '^[A-Za-z]:\\' -or
    [System.IO.DriveInfo]::new([System.IO.Path]::GetPathRoot($root)).DriveType -eq 'Network') {
    throw 'Run the tests with TEMP and TMP set to a local folder.'
}
$name = 'FluxDeck-tests-' + [Guid]::NewGuid().ToString('N')
$folder = Join-Path $root $name
$previous = $env:FLUXDECK_TEST_DIR
$created = $false
try {
    $scratch = New-Item -ItemType Directory -Path $folder -ErrorAction Stop
    $created = $true
    $env:FLUXDECK_TEST_DIR = $scratch.FullName
    [void][System.IO.Directory]::CreateDirectory((Join-Path $folder 'arcade-test'))
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'logo.png') -Destination $folder

    Push-Location -LiteralPath $PSScriptRoot
    try {
        $suites = @('WireTest.cs','CheckActions.cs','Verify.cs','VoiceLayoutTests.cs','CheckAudio.cs','CircuitTests.cs','arcade-test\Test.cs',
            'chaos-test\Test.cs','assist-test\Check.cs','assist-test\offline.cs','TestRunner.cs')
        $mock = Join-Path $folder 'OfflineMock.exe'
        $runner = Join-Path $folder 'Tests.exe'
        & $compiler @flags /codepage:65001 /target:exe "/out:$mock" assist-test\mock.cs
        if ($LASTEXITCODE -ne 0) { throw 'Mock compilation failed.' }
        & $compiler @flags /codepage:65001 /define:FLUXDECK_TEST /target:exe /main:TestRunner "/out:$runner" @resources @units @suites
        if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    } finally { Pop-Location }

    Push-Location -LiteralPath $folder
    try {
        foreach ($suite in 'WireTest','CheckActions','Verify','CheckAudio','ArcadeTest','Test','Check','OfflineTest') {
            Write-Host "Running $suite"
            & $runner $suite
            if ($LASTEXITCODE -ne 0) { throw "$suite failed." }
        }
        Write-Host 'All eight offline suites passed.'
    } finally { Pop-Location }
} finally {
    $env:FLUXDECK_TEST_DIR = $previous
    if ($created -and (Test-Path -LiteralPath $folder -PathType Container)) {
        $actual = Get-Item -LiteralPath $folder -Force
        if ($actual.FullName -ne $scratch.FullName -or $actual.Name -ne $name -or
            ($actual.Attributes -band [System.IO.FileAttributes]::ReparsePoint)) {
            throw 'Unexpected test folder. Cleanup skipped.'
        }
        Remove-Item -LiteralPath $actual.FullName -Recurse -Force
    }
}
