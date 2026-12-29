#Requires -Version 7
[CmdletBinding()]param([Parameter(Mandatory)][string]$Assembly,[Parameter(Mandatory)][string]$Scratch,[string]$LegacyAssembly,[switch]$LegacyProducer)
$ErrorActionPreference='Stop';$PSNativeCommandUseErrorActionPreference=$true
$Scratch=[IO.Path]::GetFullPath($Scratch);if(Test-Path -LiteralPath $Scratch){throw 'Use a NEW scratch directory.'};[void][IO.Directory]::CreateDirectory($Scratch)
$Assembly=(Resolve-Path -LiteralPath $Assembly).Path
if($LegacyAssembly -and !$LegacyProducer){& pwsh -NoProfile -NonInteractive -File $PSCommandPath -Assembly $LegacyAssembly -Scratch (Join-Path $Scratch 'legacy') -LegacyProducer}
$asm=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($Assembly));$expected=if($LegacyProducer){'3.2.7.0','3.2.8.0','3.3.0.0','0.8.0.0','0.8.1.0','0.8.2.0'}else{'0.9.0.0'};if($asm.GetName().Version.ToString() -notin $expected){throw "Expected $expected in $Assembly"}
Add-Type -Path (Join-Path (Split-Path $PSScriptRoot) 'tests/Migration328Fixture.cs')
if($LegacyProducer){[Migration328Fixture]::Old($asm,$Scratch);return}
$checks=[Migration328Fixture]::Run($asm,$Scratch)
@{ok=$true;assemblySha256=(Get-FileHash -LiteralPath $Assembly).Hash.ToLowerInvariant();checks=@($checks);legacyProducer=[bool]$LegacyAssembly} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $Scratch 'result.json') -Encoding utf8NoBOM
Get-Content -Encoding UTF8 -LiteralPath (Join-Path $Scratch 'result.json')
