param(
    [string]$Dest=(Join-Path $PSScriptRoot '..\Release\ToneDeck'),
    [switch]$WindowTest,
    [switch]$Players
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$destination=[IO.Path]::GetFullPath($Dest)
[void][IO.Directory]::CreateDirectory($destination)
$buildFolder=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\Build\ToneDeck'))
& (Join-Path $PSScriptRoot '..\src\Build.ps1') -Dest $buildFolder -Test -WindowTest:$WindowTest
$tag=(Get-Item -LiteralPath (Join-Path $buildFolder 'ToneDeck.exe')).VersionInfo.ProductVersion
if($tag -notmatch '^\d+\.\d+\.\d+-beta\.\d+$'){throw 'Invalid version'}
function New-ToneDeckArchive {
    param([string]$From,[string]$Name,[string]$Prefix,[string[]]$Files)
    $file=Join-Path $destination $Name
    $stream=[IO.File]::Open($file,[IO.FileMode]::Create,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    try{
        $package=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create,$true)
        try{
            foreach($entry in $Files){
                $source=Join-Path $From $entry
                if(-not (Test-Path -LiteralPath $source -PathType Leaf)){throw "Missing $entry"}
                $entryName=$Prefix+'/'+$entry.Replace('\','/')
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($package,$source,$entryName,[IO.Compression.CompressionLevel]::Optimal)
            }
        }finally{$package.Dispose()}
    }finally{$stream.Dispose()}
    $check=[IO.Compression.ZipFile]::OpenRead($file)
    try{
        if($check.Entries.Count -ne $Files.Count){throw 'Unexpected archive membership'}
        foreach($entry in $Files){
            $item=$check.GetEntry($Prefix+'/'+$entry.Replace('\','/'))
            $data=$item.Open()
            try{$actual=(Get-FileHash -InputStream $data -Algorithm SHA256).Hash}
            finally{$data.Dispose()}
            if($actual -ne (Get-FileHash -LiteralPath (Join-Path $From $entry) -Algorithm SHA256).Hash){throw "Archive mismatch for $entry"}
        }
    }finally{$check.Dispose()}
    Write-Output "Verified $Name ($($Files.Count) files)"
}
$files=@('ToneDeck.exe','ToneDeck.exe.config','Guide.txt','Guide.en.txt','Notices.txt','OFL.txt','LICENSE','Skins\Iris.skin','zxing.dll','ZXing.LICENSE.txt')
foreach($style in 'Regular','Medium','Bold','ExtraBold'){$files+="Fonts\DMSans-$style.ttf"}

$filename="ToneDeck-v$tag-windows.zip"
New-ToneDeckArchive -From $buildFolder -Name $filename -Prefix 'ToneDeck' -Files $files
$artifacts=@($filename)
if($Players){
    $tests=Join-Path (Split-Path $buildFolder) 'Tests'
    foreach($lang in 'zh','en'){
        $file=if($lang -eq 'zh'){'listen-samples.html'}else{'listen-samples-en.html'}
        $source=Join-Path $tests $file
        $text=[IO.File]::ReadAllText($source)
        if($text.Contains('<meta name="tonedeck-presets"')){throw 'A document preview is not a public player'}
        $name="ToneDeck-v$tag-player-$lang.html"
        Copy-Item -LiteralPath $source -Destination (Join-Path $destination $name)
        $artifacts+=$name
    }
}
$lines=foreach($item in $artifacts){
    $hash=(Get-FileHash -LiteralPath (Join-Path $destination $item) -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $item"
}
[IO.File]::WriteAllText((Join-Path $destination 'SHA256SUMS.txt'),($lines -join "`n")+"`n",[Text.Encoding]::ASCII)
& (Join-Path $PSScriptRoot 'Verify-Package.ps1') -Directory $destination -Players:$Players
