$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $options = @('/nologo','/warn:4','/optimize+','/platform:x64','/codepage:65001','/r:System.Web.Extensions.dll','/r:System.Management.dll','/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll",'/res:start.js,start.js','/res:skin.js,skin.js','/res:LICENSE,LICENSE','Wallpaper.cs','Desktop.cs','Log.cs','Templates.cs')
    if (Test-Path 'Window.xaml') {
        if (!(Test-Path 'mist.ico')) { & ./icon.ps1 }
        $options += @('/res:Window.xaml,Window.xaml','/res:LUCIDE-LICENSE,LUCIDE-LICENSE','Studio.cs','Editor.cs','EditorFeatures.cs','WindowMirror.cs','Setup.cs','/win32icon:mist.ico')
        & "$fx\csc.exe" /target:winexe /out:Mist.exe /main:Mist.Studio @options
        if ($LASTEXITCODE) {throw 'Studio build failed'}
    }
    & "$fx\csc.exe" /target:exe /out:Tests.exe /main:Mist.Tests @options Tests.cs
    if ($LASTEXITCODE) {throw 'Test build failed'}
} finally { Pop-Location }
