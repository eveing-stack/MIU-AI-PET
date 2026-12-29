#Requires -Version 7
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Icon,[Parameter(Mandatory)][string]$Directory,[switch]$Sandbox)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$ui=Join-Path $project 'installer'
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler=Join-Path $framework 'csc.exe'
$refs=@('System.dll','System.Core.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','System.Xaml.dll','System.Web.Extensions.dll','Microsoft.CSharp.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll')
$arguments=@('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',
    "/out:$Directory\MIU.Setup.exe","/win32icon:$Icon","/win32manifest:$ui\Setup.manifest",
    "/resource:$ui\Setup.xaml,Setup.xaml","/resource:$Directory\Payload.txt,Payload.txt",
    "/resource:$ui\Pearl.bin,Pearl.bin",
    "/resource:$project\assets\appearance\Studio.ibl,Studio.ibl",
    "/resource:$project\assets\appearance\rest\idle.png,Miu.png")
if($Sandbox){$arguments+=@('/define:MIU_LAB',"$Directory\Lab.cs")}
foreach($ref in $refs){$arguments+="/reference:$framework\$ref"}
& $compiler @arguments "$ui\Setup.cs" "$ui\Companion.cs" "$ui\Installation.cs"
if($LASTEXITCODE){throw 'Cannot compile MIU setup window.'}
