param(
    [string]$Dest=(Join-Path $PSScriptRoot '..\Build\ToneDeck'),
    [switch]$Test,
    [switch]$WindowTest,
    [ValidateSet('All','Switch','Recovery','Layout','Share','Tuning','Cards','Language','Startup','Plot','Library','Contrast','Site','Listening','Paste','Viewport','Lifetime')][string]$Suite='All'
)
$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot '..\tools\Restore.ps1')
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if(-not (Test-Path -LiteralPath "$fx\csc.exe")){$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'}
$wpf=Join-Path $fx 'WPF'
$target=[IO.Path]::GetFullPath($Dest)
function Initialize-OutputFolder([string]$folder){
    [void][IO.Directory]::CreateDirectory($folder)
    [void][IO.Directory]::CreateDirectory((Join-Path $folder 'Skins'))
    $fonts=[IO.Directory]::CreateDirectory((Join-Path $folder 'Fonts'))
    foreach($style in 'Regular','Medium','Bold','ExtraBold'){
        Copy-Item -LiteralPath "Fonts\DMSans-$style.ttf" -Destination $fonts.FullName
    }
    Copy-Item -LiteralPath 'Iris.skin' -Destination (Join-Path $folder 'Skins\Iris.skin')
    Copy-Item -LiteralPath 'Library\zxing.dll' -Destination $folder
    Copy-Item -LiteralPath 'Library\ZXing.LICENSE.txt' -Destination $folder
}
Push-Location -LiteralPath $PSScriptRoot
try {
    $hash=(Get-FileHash -LiteralPath 'Library\zxing.dll' -Algorithm SHA256).Hash
    if($hash -ne '52F00A43F9574A411009899A6236F3EFB5B597FBAE0F3163DFEC9CBB0C1F4D38'){throw 'Unexpected ZXing.Net library'}
    $options=@('/nologo','/utf8output','/codepage:65001','/optimize+','/platform:anycpu','/win32manifest:app.manifest','/win32icon:Icons\ToneDeck.ico',
        "/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll",
        "/r:$wpf\UIAutomationProvider.dll","/r:$wpf\UIAutomationTypes.dll",
        '/r:System.Xaml.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:Library\zxing.dll',
        '/resource:Widget.xaml,Widget.xaml','/resource:Controls.xaml,Controls.xaml','/resource:Light.skin,Light.skin','/resource:Dark.skin,Dark.skin')
    foreach($example in 'Vocal','Live','Warm'){
        $options+="/resource:..\docs\examples\$example.txt,Example.$example.txt"
    }
    foreach($part in 'index.html','zh.html','experience.css','loop.mp3','dm-sans.woff2',
        'waveform.js','tunings.js','peq.js','bank.js','chart.js','segment.js','compare.js','fine.js','listen.js'){
        $options+="/resource:..\docs\$part,Player.$part"
    }
    foreach($part in 'mark.svg','plinth.svg','arm.svg'){
        $options+="/resource:..\docs\assets\images\$part,Player.$part"
    }
    $options+='/resource:..\LICENSE,Player.LICENSE'
    $options+='/resource:..\docs\OFL.txt,Player.OFL'
    Initialize-OutputFolder $target
    foreach($asset in Get-ChildItem -LiteralPath 'Themes','Icons' -File | Where-Object { $_.Extension -in '.ico','.xaml' }){
        $options+='/resource:'+$asset.FullName+','+$asset.Name
    }
    $files=@('ProductInfo.cs','Language.cs','English.cs','Presenter.cs','Components.cs','RecordArt.cs','Actions.cs','Devices.cs','DeviceSession.cs','EqProtocol.cs','Local.cs',
        'Startup.cs','Shortcuts.cs','TrayPanel.cs','Desktop.cs','Sharing.cs','PeqValues.cs','Response.cs','TuningDraft.cs','ShareImage.cs','Poster.cs','ShareFlow.cs',
        'TuningCenter.cs','TuningView.cs','TuningBands.cs','ResponsePlot.cs','PlotEditing.cs','ParameterField.cs',
        'PresetLibrary.cs','TuningLibrary.cs','TuningSet.cs','ListeningPage.cs','PasteSource.cs',
        'Theme.cs','ContrastColors.cs','PanelView.cs','DeviceList.cs','SettingsView.cs','KeyboardView.cs','MiniBar.cs','Dialogs.cs','StateText.cs','ShareView.cs','Placement.cs','WindowsShell.cs','NotificationIcon.cs')
    & "$fx\csc.exe" @options /target:winexe "/out:$target\ToneDeck.exe" @files 'App.cs' 'WindowsDesktop.cs' 'DxPort.cs'
    if($LASTEXITCODE){throw 'Compilation failed'}
    Copy-Item -LiteralPath 'ToneDeck.exe.config' -Destination $target
    Copy-Item -LiteralPath 'Fonts\OFL.txt' -Destination $target
    Copy-Item -LiteralPath 'Notices.txt' -Destination $target
    Copy-Item -LiteralPath '..\LICENSE' -Destination $target
    foreach($file in 'Guide.txt','Guide.en.txt'){
        $guide=[IO.File]::ReadAllText((Join-Path $PSScriptRoot $file)).Replace("`r`n","`n").Replace("`n","`r`n")
        [IO.File]::WriteAllText((Join-Path $target $file),$guide,[Text.UTF8Encoding]::new($true))
    }
    if($Test -or $WindowTest){
        $qa=Join-Path (Split-Path $target) 'Tests'
        Initialize-OutputFolder $qa
        foreach($fixture in Get-ChildItem -LiteralPath '..\tests\fixtures\cards' -File | Where-Object { $_.Extension -in '.png','.txt' }){
            $options+='/resource:'+$fixture.FullName+',Fixture.'+$fixture.Name
        }
        $sources=Get-ChildItem -LiteralPath '..\tests' -File -Filter '*Tests.cs' | Sort-Object Name | ForEach-Object { $_.FullName }
        & "$fx\csc.exe" @options /define:TESTS /target:exe /main:PocketEQ.Tests "/out:$qa\Check.exe" @files @sources
        if($LASTEXITCODE){throw 'Tests did not compile'}
        Copy-Item -LiteralPath 'ToneDeck.exe.config' -Destination "$qa\Check.exe.config"
        if($Test){
            & "$qa\Check.exe" --suite $Suite
            if($LASTEXITCODE){throw 'Tests failed'}
        }
        if($WindowTest){ & (Join-Path $PSScriptRoot '..\tools\Test-Windows.ps1') -Check "$qa\Check.exe" }
    }
} finally {
    Pop-Location
}
