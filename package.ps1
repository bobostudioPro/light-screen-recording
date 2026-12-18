$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    & .\build.ps1
    $zip = 'bin\encoder.zip'
    if (!(Test-Path $zip)) {
        $url = 'https://files.pythonhosted.org/packages/2c/c6/fa760e12a2483469e2bf5058c5faff664acf66cadb4df2ad6205b016a73d/imageio_ffmpeg-0.6.0-py3-none-win_amd64.whl'
        Invoke-WebRequest -UseBasicParsing $url -OutFile $zip
    }
    if ((Get-FileHash $zip).Hash -ne '02FA47C83703C37DF6BFE4896AAB339013F62BF02C5EBF2DCE6DA56AF04FFC0A') {
        throw 'Unexpected FFmpeg archive checksum'
    }
    Expand-Archive $zip bin\encoder -Force
    $encoder = 'bin\encoder\imageio_ffmpeg\binaries\ffmpeg-win-x86_64-v7.1.exe'
    if ((Get-FileHash $encoder).Hash -ne '2CE797A0F88D7F067180338FB227F7B1928EA727BD9A4D7A1D022F7C52AF71A3') {
        throw 'Unexpected FFmpeg executable checksum'
    }
    $file = [IO.File]::Create((Join-Path $PSScriptRoot 'bin\encoder.gz'))
    $gzip = [IO.Compression.GZipStream]::new($file,[IO.Compression.CompressionMode]::Compress)
    $stream = [IO.File]::OpenRead((Resolve-Path $encoder).Path)
    try { $stream.CopyTo($gzip) } finally { $stream.Dispose(); $gzip.Dispose() }
    $dll = 'bin\naudio\lib\net35\NAudio.dll'
    $flags = @('/nologo','/optimize+','/target:winexe','/platform:x64','/define:STANDALONE',
        '/out:bin\LightScreenRecorder-win-x64.exe',"/reference:$dll","/resource:$dll,NAudio.dll",
        '/resource:Recorder.png,Recorder.png','/win32icon:Recorder.ico','/resource:bin\encoder.gz,encoder.gz',
        '/resource:NAudio-LICENSE.txt,NAudio-LICENSE.txt','/resource:FFmpeg-GPLv3.txt,FFmpeg-GPLv3.txt',
        '/resource:NOTICE.txt,NOTICE.txt')
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" @flags "/resource:CHANGELOG.md,CHANGELOG.md" /reference:System.Web.Extensions.dll Updates.cs Recorder.cs BundledEncoder.cs
    if ($LASTEXITCODE) { throw 'Standalone build failed' }
    $hash = (Get-FileHash bin\LightScreenRecorder-win-x64.exe).Hash
    "$hash  LightScreenRecorder-win-x64.exe" | Set-Content bin\SHA256SUMS.txt -Encoding ascii
} finally { Pop-Location }
