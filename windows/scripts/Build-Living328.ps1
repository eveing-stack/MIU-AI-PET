#Requires -Version 7
[CmdletBinding()]param([Parameter(Mandatory)][string]$Workspace,[Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'; $PSNativeCommandUseErrorActionPreference=$true
$root=Split-Path $PSScriptRoot; $Workspace=(Resolve-Path -LiteralPath $Workspace).Path
$Output=[IO.Path]::GetFullPath($Output); if(Test-Path -LiteralPath $Output){throw 'Use a new output directory.'}
$tools=Join-Path $Workspace 'work/glass-tools'; $base=Join-Path $Workspace 'work/petbuild/app'
$manifest=Join-Path $Workspace 'outputs/MIU-AI-PET-3.2.5-Design-Renaissance-Release/payload-files.sha256.json'
$before=& python -I -X utf8 -B "$PSScriptRoot/freeze328.py" $root
& python -I -X utf8 -B "$PSScriptRoot/stage_runtime326.py" --base $base --manifest $manifest --out $Output
& "$PSScriptRoot/Compile-Living328.ps1" -Project $root -Tools $tools -App $Output
$oldDigest='f7296af884012fdb68246a9b881f5c0447a9e3ef706268f57f4a1bf014bc1eb5' # verified x64 framework host only; business code lives in the rebuilt DLL
if((Get-FileHash -LiteralPath "$base/MIU-AI-PET.exe").Hash -ine $oldDigest){throw 'Unexpected native runtime host'}
& python -I -X utf8 -B "$PSScriptRoot/brand_apphost.py" "$base/MIU-AI-PET.exe" --output "$Output/MIU-AI-PET.exe" --backup "$Output.host-input/MIU-AI-PET.exe"
& python -I -X utf8 -B "$PSScriptRoot/freeze328.py" $root $Output $before
