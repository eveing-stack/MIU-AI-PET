#Requires -Version 7
param([string]$Path);. (Join-Path $PSScriptRoot 'Common.ps1');if(!$Path){$Path=Read-Host '备份 ZIP 路径'};Run-Pet @('--import',(Resolve-Path -LiteralPath $Path).Path)
