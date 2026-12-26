param(
    [string]$Directory=(Join-Path $PSScriptRoot '..\Release\ToneDeck'),
    [switch]$Players
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root=(Resolve-Path -LiteralPath $Directory).ProviderPath
$manifest=Join-Path $root 'SHA256SUMS.txt'
$listed=@{}
$tag=''
foreach($line in [IO.File]::ReadAllLines($manifest)){
    if($line -cnotmatch '^([0-9a-f]{64})  (ToneDeck-v(\d+\.\d+\.\d+-beta\.\d+)-(windows\.zip|player-(?:zh|en)\.html))$'){
        throw 'Unexpected checksum entry'
    }
    $hash=$Matches[1]
    $name=$Matches[2]
    $version=$Matches[3]
    if($tag -and $tag -ne $version){throw 'Different versions in the checksum file'}
    if($listed.ContainsKey($name)){throw "Duplicate entry $name"}
    $tag=$version
    $path=Join-Path $root $name
    if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $hash){throw "Digest mismatch for $name"}
    $listed[$name]=$path
}
$archive="ToneDeck-v$tag-windows.zip"
if(!$listed.ContainsKey($archive)){throw 'Missing Windows archive'}
if($Players -or $listed.Count -gt 1){
    foreach($lang in 'en','zh'){
        $key="ToneDeck-v$tag-player-$lang.html"
        if(!$listed.ContainsKey($key)){throw "Missing $key"}
        $content=[IO.File]::ReadAllText($listed[$key])
        $language=if($lang -eq 'en'){'en'}else{'zh-CN'}
        if(!$content.Contains('<html lang="'+$language+'">') -or
           !$content.Contains('data:audio/mpeg;base64,') -or
           !$content.Contains('id="fine-export"') -or
           !$content.Contains('id="blind-start"') -or
           !$content.Contains("connect-src 'none'") -or
           !$content.Contains('MIT License') -or !$content.Contains('SIL Open Font License') -or
           $content.Contains('<meta name="tonedeck-presets"') -or
           $content -match '(href|src)="https?://|<script[^>]+src='){
            throw "Unexpected player contents for $key"
        }
    }
}
$files=@('ToneDeck.exe','ToneDeck.exe.config','Guide.txt','Guide.en.txt','Notices.txt','OFL.txt','LICENSE',
    'Skins/Iris.skin','zxing.dll','ZXing.LICENSE.txt')
foreach($style in 'Regular','Medium','Bold','ExtraBold'){$files+="Fonts/DMSans-$style.ttf"}
$zip=[IO.Compression.ZipFile]::OpenRead($listed[$archive])
try{
    if($zip.Entries.Count -ne $files.Count){throw 'Unexpected number of archive entries'}
    foreach($file in $files){
        $entry=$zip.GetEntry('ToneDeck/'+$file)
        if(!$entry -or $entry.Length -eq 0){throw "Missing or empty file $file"}
        if($file -eq 'zxing.dll'){
            $data=$entry.Open()
            try{
                if((Get-FileHash -InputStream $data -Algorithm SHA256).Hash -ne '52F00A43F9574A411009899A6236F3EFB5B597FBAE0F3163DFEC9CBB0C1F4D38'){
                    throw 'Unexpected ZXing.Net build'
                }
            }finally{$data.Dispose()}
        }
        if($file -in 'Guide.txt','Guide.en.txt','Notices.txt'){
            $reader=[IO.StreamReader]::new($entry.Open())
            try{
                if(!$reader.ReadToEnd().Contains($tag.Replace('-beta.',' Beta '))){throw "$file has a different version"}
            }finally{$reader.Dispose()}
        }
    }
}finally{$zip.Dispose()}
Write-Output "PASS ToneDeck $tag, $($listed.Count) release files, $($files.Count) app files"
