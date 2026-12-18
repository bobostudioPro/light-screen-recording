$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $null = New-Item -ItemType Directory -Force -Path bin
    $package = 'bin\naudio-1.10.0.zip'
    if (!(Test-Path $package)) {
        Invoke-WebRequest -UseBasicParsing 'https://api.nuget.org/v3-flatcontainer/naudio/1.10.0/naudio.1.10.0.nupkg' -OutFile $package
    }
    if ((Get-FileHash $package).Hash -ne 'E4A80EED41DAD794695F9C114432DE4667D20BDFA80825AA94D159708CF29217') {
        throw 'NAudio checksum mismatch. Check the package in bin.'
    }
    Expand-Archive $package bin\naudio -Force
    $dll = 'bin\naudio\lib\net35\NAudio.dll'
    $compiler = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $compiler /nologo /optimize+ /target:winexe /out:bin\轻录屏.exe /reference:$dll "/resource:$dll,NAudio.dll" /resource:Recorder.png,Recorder.png /win32icon:Recorder.ico /reference:System.IO.Compression.dll "/resource:CHANGELOG.md,CHANGELOG.md" /reference:System.Web.Extensions.dll Updates.cs Recorder.cs EncoderSetup.cs
    if ($LASTEXITCODE) { throw 'Build failed' }
    Copy-Item NAudio-LICENSE.txt bin -Force
    $lite = 'LightScreenRecorder-Lite-win-x64.exe'
    Copy-Item bin\轻录屏.exe "bin\$lite" -Force
    $hash = (Get-FileHash "bin\$lite").Hash
    "$hash  $lite" | Set-Content bin\SHA256SUMS-Lite.txt -Encoding ascii
} finally {
    Pop-Location
}
