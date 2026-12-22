param([string]$Dest=(Join-Path $PSScriptRoot '..\Release'))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$destination=[IO.Path]::GetFullPath($Dest)
[void][IO.Directory]::CreateDirectory($destination)
$buildFolder=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\Build\PocketEQ'))
& (Join-Path $PSScriptRoot '..\src\Build.ps1') -Dest $buildFolder -Test
$tag=(Get-Item -LiteralPath (Join-Path $buildFolder 'PocketEQ.exe')).VersionInfo.ProductVersion
if($tag -notmatch '^\d+\.\d+\.\d+-beta\.\d+$'){throw 'Invalid version'}
function New-PocketEqArchive {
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
$files=@('PocketEQ.exe','PocketEQ.exe.config','Guide.txt','Notices.txt','LICENSE','Skins\Iris.skin','zxing.dll','ZXing.LICENSE.txt')

$filename="pocket-eq-v$tag-windows.zip"
New-PocketEqArchive -From $buildFolder -Name $filename -Prefix 'PocketEQ' -Files $files
$hash=(Get-FileHash -LiteralPath (Join-Path $destination $filename) -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText((Join-Path $destination 'SHA256SUMS.txt'),"$hash  $filename`n",[Text.Encoding]::ASCII)
