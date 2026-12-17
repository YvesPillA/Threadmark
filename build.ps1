param([string]$OutputDir="release")
$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force -Path $OutputDir,tests | Out-Null
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$cc="$fx\csc.exe"
$common=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:System.Xml.Linq.dll','src\Sql.cs','src\Core.cs','src\Relations.cs','src\Excel.cs')
$gui=@("/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\WindowsBase.dll",'/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','src\WindowPlacement.cs','src\Outline.cs','src\Pictures.cs','src\Controls.cs','src\Updates.cs')
function Invoke-ShixuCompiler { $parts=$args.Where({$_.StartsWith("/")}) + $args.Where({!$_.StartsWith("/")}); & $cc @parts; if($LASTEXITCODE){throw "Compile failed"} }
if(Test-Path tests\Branches.cs){Invoke-ShixuCompiler @common /out:tests\Branches.exe tests\Branches.cs}
if(Test-Path tests\DisplayCheck.cs){Invoke-ShixuCompiler /nologo /codepage:65001 /target:exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /win32manifest:app.manifest /out:tests\DisplayCheck.exe tests\DisplayCheck.cs}
if(Test-Path tests\Check.cs){Invoke-ShixuCompiler @common /out:tests\Check.exe tests\Check.cs}
if(Test-Path src\Bridge.cs){Invoke-ShixuCompiler @common "/out:$OutputDir\ShixuBridge.exe" src\Bridge.cs}
if(Test-Path src\App.cs){
    Invoke-ShixuCompiler @common @gui /target:winexe /define:CHECKUI /out:tests\Ui.exe /win32icon:app.ico '/resource:app.ico,brand.ico' /win32manifest:app.manifest src\App.cs src\Design.cs src\Actions.cs src\Views.cs tests\Exercise.cs tests\Displays.cs
    Invoke-ShixuCompiler @common @gui /target:winexe "/out:$OutputDir\拾序.exe" /win32icon:app.ico '/resource:app.ico,brand.ico' /win32manifest:app.manifest src\App.cs src\Design.cs src\Actions.cs src\Views.cs
}
