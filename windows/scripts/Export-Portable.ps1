#Requires -Version 7
# Export an already verified release portable; never scrape a running installation.
[CmdletBinding()]param([Parameter(Mandatory)][string]$ReleaseDirectory,[Parameter(Mandatory)][string]$Path)
$ErrorActionPreference='Stop';$prefix='MIU-AI-PET-V0.9.0';$name="$prefix-Portable-x64.zip"
$src=Join-Path $ReleaseDirectory $name;$hash=(Get-FileHash -LiteralPath $src).Hash
if(!(Get-Content -LiteralPath (Join-Path $ReleaseDirectory 'checksums.sha256') | Where-Object {$_ -ieq "$hash  $name"})){throw '便携包与 SHA256 清单不符。'}
[IO.File]::Copy($src,[IO.Path]::GetFullPath($Path),$false)
