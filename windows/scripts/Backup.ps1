#Requires -Version 7
param([string]$Path=(Join-Path (Get-Location) ('MIU-AI-PET-Backup-'+(Get-Date -Format yyyyMMdd-HHmmss)+'.zip')));. (Join-Path $PSScriptRoot 'Common.ps1');Run-Pet @('--backup','--out',[IO.Path]::GetFullPath($Path));Get-Item -LiteralPath $Path
