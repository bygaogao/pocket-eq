# Retrieve only the pinned .NET Framework build of ZXing.Net.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dir=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\src\Library'))
$target=Join-Path $dir 'zxing.dll'
$expected='52F00A43F9574A411009899A6236F3EFB5B597FBAE0F3163DFEC9CBB0C1F4D38'
if(Test-Path -LiteralPath $target){
    if((Get-FileHash -LiteralPath $target).Hash -ne $expected){throw 'Unexpected local ZXing.Net assembly'}
    return
}
$build=[IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot '..\Build'))
$package=Join-Path $build.FullName 'zxing.net.0.16.11.nupkg'
$packageHash='7D39234D668E558B3D374D18116ED57021D7C0DF482801F1E1DB4F1DB9314EC3'
if(!(Test-Path -LiteralPath $package) -or (Get-FileHash -LiteralPath $package).Hash -ne $packageHash){
    Invoke-WebRequest -Uri 'https://api.nuget.org/v3-flatcontainer/zxing.net/0.16.11/zxing.net.0.16.11.nupkg' -UseBasicParsing -OutFile $package -TimeoutSec 90
}
if((Get-FileHash -LiteralPath $package).Hash -ne $packageHash){throw 'Unexpected ZXing.Net package digest'}
$z=[IO.Compression.ZipFile]::OpenRead($package)
try{
    $entry=$z.GetEntry('lib/net48/zxing.dll')
    $stream=$entry.Open()
    try{
        if((Get-FileHash -Algorithm SHA256 -InputStream $stream).Hash -ne $expected){throw 'Unexpected library digest'}
    }finally{$stream.Dispose()}
    [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$target,$false)
}finally{$z.Dispose()}
