param([string]$Dest=(Join-Path $PSScriptRoot '..\Build\PocketEQ'),[switch]$Test)
$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot '..\tools\Restore.ps1')
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if(-not (Test-Path -LiteralPath "$fx\csc.exe")){$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'}
$wpf=Join-Path $fx 'WPF'
$target=[IO.Path]::GetFullPath($Dest)
function Initialize-OutputFolder([string]$folder){
    [void][IO.Directory]::CreateDirectory($folder)
    [void][IO.Directory]::CreateDirectory((Join-Path $folder 'Skins'))
    Copy-Item -LiteralPath 'Iris.skin' -Destination (Join-Path $folder 'Skins\Iris.skin')
    Copy-Item -LiteralPath 'Library\zxing.dll' -Destination $folder
    Copy-Item -LiteralPath 'Library\ZXing.LICENSE.txt' -Destination $folder
}
Push-Location -LiteralPath $PSScriptRoot
try {
    $hash=(Get-FileHash -LiteralPath 'Library\zxing.dll' -Algorithm SHA256).Hash
    if($hash -ne '52F00A43F9574A411009899A6236F3EFB5B597FBAE0F3163DFEC9CBB0C1F4D38'){throw 'Unexpected ZXing.Net library'}
    $options=@('/nologo','/codepage:65001','/optimize+','/platform:anycpu','/win32manifest:app.manifest','/win32icon:PocketEQ.ico',
        "/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll",
        '/r:System.Xaml.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:Library\zxing.dll',
        '/resource:Widget.xaml,Widget.xaml','/resource:Controls.xaml,Controls.xaml','/resource:Light.skin,Light.skin','/resource:Dark.skin,Dark.skin')
    $files=@('ProductInfo.cs','Presenter.cs','Components.cs','Actions.cs','Devices.cs','EqProtocol.cs','Local.cs',
        'Startup.cs','TrayPanel.cs','Desktop.cs','Sharing.cs','ShareImage.cs','Poster.cs','ShareFlow.cs')
    Initialize-OutputFolder $target
    & "$fx\csc.exe" @options /target:winexe "/out:$target\PocketEQ.exe" @files 'App.cs' 'WindowsDesktop.cs' 'DxPort.cs'
    if($LASTEXITCODE){throw 'Compilation failed'}
    Copy-Item -LiteralPath 'PocketEQ.exe.config' -Destination $target
    Copy-Item -LiteralPath 'Notices.txt' -Destination $target
    Copy-Item -LiteralPath '..\LICENSE' -Destination $target
    $guide=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Guide.txt')).Replace("`r`n","`n").Replace("`n","`r`n")
    [IO.File]::WriteAllText((Join-Path $target 'Guide.txt'),$guide,[Text.UTF8Encoding]::new($true))
    if($Test){
        $qa=Join-Path (Split-Path $target) 'Tests'
        Initialize-OutputFolder $qa
        & "$fx\csc.exe" @options /define:TESTS /target:exe /main:PocketEQ.Tests "/out:$qa\Check.exe" @files '..\tests\Tests.cs' '..\tests\ShareTests.cs' '..\tests\WorkflowTests.cs'
        if($LASTEXITCODE){throw 'Tests did not compile'}
        Copy-Item -LiteralPath 'PocketEQ.exe.config' -Destination "$qa\Check.exe.config"
        & "$qa\Check.exe"
        if($LASTEXITCODE){throw 'Tests failed'}
    }
}finally{Pop-Location}
