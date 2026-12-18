param([switch]$Record)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:bin\SmokeTest.exe SmokeTest.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    if ($Record) { & .\bin\SmokeTest.exe record } else { & .\bin\SmokeTest.exe }
    if ($LASTEXITCODE) { throw 'Test failed' }
} finally { Pop-Location }
