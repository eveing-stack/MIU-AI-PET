#Requires -Version 7
[CmdletBinding()]
param([string]$Payload,[string]$Evidence,[string]$Makensis,[string]$Output,[string]$Desktop,
      [string]$Workspace=(Get-Location).Path,[switch]$Inspect,[switch]$NoDesktop)
$ErrorActionPreference='Stop'
$argv=@((Join-Path $PSScriptRoot 'release_renaissance.py'),'--workspace',$Workspace)
foreach($key in 'Payload','Evidence','Makensis','Output','Desktop'){if($PSBoundParameters.ContainsKey($key)){$argv+=@("--$($key.ToLowerInvariant())",$PSBoundParameters[$key])}}
if($Inspect){$argv+='--inspect'};if($NoDesktop){$argv+='--no-desktop'}
& python -I -B @argv
if($LASTEXITCODE){throw "发布检查/组装失败（$LASTEXITCODE）。"}
