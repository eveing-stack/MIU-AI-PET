#Requires -Version 7
param([string]$Output,[switch]$NoRestore)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
if(!$Output){$Output=Join-Path $root 'build/publish'}
if(Test-Path -LiteralPath $Output){if(@(Get-ChildItem -LiteralPath $Output -Force).Count){throw '请指定空的 publish 目录；不要覆盖旧包。'}}
$opts=@('publish',(Join-Path $root 'MIU-AI-PET.csproj'),'-c','Release','-r','win-x64','--self-contained','true','-p:Version=0.8.2','-p:DebugType=None','-p:DebugSymbols=false','-o',$Output)
if($NoRestore){$opts+='--no-restore'}
$PSNativeCommandUseErrorActionPreference=$true
$before=& python -I -X utf8 -B "$PSScriptRoot/freeze328.py" $root
& dotnet @opts
if($LASTEXITCODE){throw '构建失败'}
& python -I -X utf8 -B "$PSScriptRoot/freeze328.py" $root ([IO.Path]::GetFullPath($Output)) $before
