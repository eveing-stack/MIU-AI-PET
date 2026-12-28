#Requires -Version 7
[CmdletBinding()]
param([string]$Destination=(Join-Path (Split-Path $PSScriptRoot) 'assets/ffmpeg326'),
      [switch]$VerifyOnly,[string]$SourceArchive,[string]$Signature,[string]$Bash='bash')
$ErrorActionPreference='Stop'
$version='8.1.3'; $sourceName="ffmpeg-$version.tar.xz"; $expected='7138D28C96D9D3E3AF4EE3D8CAD72741F8FFB40DA90C1112235DEA3ECD3178A3'
$origin="https://ffmpeg.org/releases/$sourceName"; $sigSha='5F2880C7FEA01F8694D30CB9D06362F77241EE67CE5926B157A226B18F08A538'; $fingerprint='FCF986EA15E6E293A5644F10B4322F04D67658D8'
$recipe=Join-Path $PSScriptRoot 'Build-FFmpeg326.sh'; $dest=[IO.Path]::GetFullPath($Destination)
function Hash($path){(Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash}
function Verify($dir){if((Hash (Join-Path $dir "source/$sourceName.asc")) -ne $sigSha){throw 'Detached signature fingerprint mismatch'};$manifest=Get-Content -LiteralPath (Join-Path $dir 'manifest.json') -Raw|ConvertFrom-Json; if($manifest.version -ne $version -or (Hash (Join-Path $dir "source/$sourceName")) -ne $expected){throw 'Wrong source release'}; $actual=@(Get-ChildItem -LiteralPath $dir -File -Recurse|ForEach-Object{[IO.Path]::GetRelativePath($dir,$_.FullName).Replace('\','/')}|Where-Object {$_ -ne 'manifest.json'}|Sort-Object); $listed=@($manifest.files|ForEach-Object path|Sort-Object); if(Compare-Object $actual $listed){throw 'Incomplete or unexpected media payload'};foreach($item in $manifest.files){if((Hash (Join-Path $dir $item.path)) -ne $item.sha256){throw "Payload hash mismatch: $($item.path)"}}; foreach($tool in 'ffmpeg','ffprobe'){$info=& (Join-Path $dir "bin/$tool.exe") -version 2>&1;if($LASTEXITCODE -ne 0 -or $info[0] -notlike "*version $version*"){throw "$tool cannot run"};$cfg=$info -join ' ';if($cfg -notmatch '--disable-network' -or $cfg -match '--enable-(nonfree|gpl|version3)' -or $cfg -notmatch '--enable-shared'){throw 'Unexpected media build configuration'}};Write-Host "Verified FFmpeg/FFprobe $version, sources, licenses and $($listed.Count) hashes."}
if($VerifyOnly){Verify $dest;return}
if(Test-Path -LiteralPath $dest){throw 'Choose a fresh destination, or use -VerifyOnly for an existing bundle.'}
$work=Join-Path ([IO.Path]::GetTempPath()) ('miu-ff326-'+[guid]::NewGuid().ToString('N')); $null=New-Item -ItemType Directory -Path $work
if(!$SourceArchive){$SourceArchive=Join-Path $work $sourceName;Invoke-WebRequest $origin -OutFile $SourceArchive};if((Hash $SourceArchive) -ne $expected){throw 'Pinned FFmpeg source SHA-256 mismatch'}
if(!$Signature){$Signature=Join-Path $work "$sourceName.asc";Invoke-WebRequest "$origin.asc" -OutFile $Signature}
if((Hash $Signature) -ne $sigSha){throw 'Pinned FFmpeg signature mismatch'}; & (Join-Path ([Environment]::SystemDirectory) 'tar.exe') -xf $SourceArchive -C $work;if($LASTEXITCODE){throw 'Source unpack failed'}
$src=Join-Path $work "ffmpeg-$version";$prefix=Join-Path $work 'prefix';$build=Join-Path $work 'build';$null=New-Item -ItemType Directory -Path $build
# Prerequisites: MSYS-compatible bash, GNU make, llvm-mingw UCRT x64 on PATH. No global install or PATH change.
Push-Location $build;try{& $Bash ($recipe.Replace('\','/')) ($src.Replace('\','/')) ($prefix.Replace('\','/'));if($LASTEXITCODE){throw 'FFmpeg source build failed'}}finally{Pop-Location}
$stage=Join-Path $work 'bundle';$bin=Join-Path $stage 'bin';$source=Join-Path $stage 'source';$null=New-Item -ItemType Directory -Path $bin,$source
foreach($name in 'ffmpeg.exe','ffprobe.exe'){Copy-Item -LiteralPath (Join-Path $prefix "bin/$name") -Destination $bin};Get-ChildItem -LiteralPath (Join-Path $prefix 'bin') -Filter '*.dll' -File|Copy-Item -Destination $bin
Copy-Item -LiteralPath $SourceArchive -Destination (Join-Path $source $sourceName);Copy-Item -LiteralPath $Signature -Destination (Join-Path $source "$sourceName.asc");Copy-Item -LiteralPath (Join-Path $src 'COPYING.LGPLv2.1') -Destination (Join-Path $source 'COPYING.LGPLv2.1.txt');Copy-Item -LiteralPath (Join-Path $src 'LICENSE.md'),$recipe -Destination $source
$compiler=(Get-Command x86_64-w64-mingw32-clang.exe -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$toolroot=Split-Path (Split-Path $compiler);Copy-Item -LiteralPath (Join-Path $toolroot 'LICENSE.TXT') -Destination (Join-Path $source 'LLVM-LICENSE.txt');Get-ChildItem -LiteralPath (Join-Path $toolroot 'x86_64-w64-mingw32/share/mingw32') -Filter 'COPYING*.txt' -File | Copy-Item -Destination $source
@"
FFmpeg and FFprobe $version; Copyright the FFmpeg developers. The executables run separately from MIU. The FFmpeg libraries are replaceable DLLs. These components are licensed under LGPL-2.1-or-later with individual notices as included in the complete, unmodified source archive. You may modify, debug, rebuild and replace these components under their respective licenses. No additional restriction is imposed on exercising those rights.

Corresponding source: $origin (included here with its upstream detached signature).
Release signing key: $fingerprint; https://ffmpeg.org/ffmpeg-devel.asc
SHA-256: $expected
Build: Build-FFmpeg326.sh, included; see ffmpeg -buildconf. Windows x86_64 UCRT, no optional third-party codec libraries, GPL or nonfree components. No network protocols. Toolchain used for the reference build: llvm-mingw UCRT 20261117 (https://github.com/mstorsjo/llvm-mingw/releases/tag/20261117), GNU make 4.4.1 and Git for Windows bash. These build tools are not bundled. Windows system DLLs are not redistributed. See the COPYING, license inventory and individual copyright headers in the source archive for full details. The application and its artwork are separately licensed. No claim to a patent license is made. Distribute this complete directory with binary packages and retain these notices.
"@ | Set-Content -LiteralPath (Join-Path $stage 'NOTICE.txt') -Encoding utf8
$files=@(Get-ChildItem -LiteralPath $stage -Recurse -File|Sort-Object FullName|ForEach-Object{[ordered]@{path=[IO.Path]::GetRelativePath($stage,$_.FullName).Replace('\','/');sha256=Hash $_.FullName}});[ordered]@{version=$version;upstream=$origin;sourceSha256=$expected;files=$files}|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $stage 'manifest.json') -Encoding utf8
Verify $stage;$null=[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest));$pending=$dest+".staging-"+[guid]::NewGuid().ToString('N');Copy-Item -LiteralPath $stage -Destination $pending -Recurse;Verify $pending;[IO.Directory]::Move($pending,$dest);Write-Host "Prepared $dest. Build workspace: $work"
