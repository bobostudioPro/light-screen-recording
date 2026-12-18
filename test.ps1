param([switch]$Record, [switch]$Standalone)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:bin\SmokeTest.exe SmokeTest.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    $options = @()
    if ($Standalone) { $options += "standalone" }
    if ($Record) { $options += "record" }
    & .\bin\SmokeTest.exe @options
    if ($LASTEXITCODE) { throw 'Test failed' }
} finally { Pop-Location }
