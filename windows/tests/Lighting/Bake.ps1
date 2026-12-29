#Requires -Version 7.6
param([string]$InputHDR="$PSScriptRoot\Studio.hdr",
      [string]$OutputIBL="$PSScriptRoot\Studio.ibl",[switch]$Generate)
$ErrorActionPreference='Stop'
[Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal'
Add-Type -Path "$PSScriptRoot\Studio.cs" -CompilerOptions '/optimize+'
if($Generate){[Studio]::Generate($InputHDR)}
[Studio]::Bake($InputHDR,$OutputIBL)
Get-FileHash -LiteralPath $InputHDR,$OutputIBL
