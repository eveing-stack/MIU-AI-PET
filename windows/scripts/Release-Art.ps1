#Requires -Version 7
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Icon,[Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$ui=Join-Path $project 'installer'
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler=Join-Path $framework 'csc.exe'
$refs=@('System.dll','System.Core.dll','System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll')
$arguments=@('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',
    "/out:$Directory\MIU.Setup.exe","/win32icon:$Icon","/win32manifest:$ui\Setup.manifest",
    "/resource:$ui\Setup.xaml,Setup.xaml","/resource:$Directory\Payload.txt,Payload.txt",
    "/resource:$project\assets\character\MIU-character-master.png,Miu.png")
foreach($ref in $refs){$arguments+="/reference:$framework\$ref"}
& $compiler @arguments "$ui\Setup.cs" "$ui\Companion.cs"
if($LASTEXITCODE){throw 'Cannot compile MIU setup window.'}
