#Requires -Version 7
param([Parameter(Mandatory)][string]$Runtime,[Parameter(Mandatory)][string]$Compiler,[Parameter(Mandatory)][string]$Tools,[Parameter(Mandatory)][string]$SafeProjectRoot)
# Compiler contract: existing local Roslyn builder taking -Project, -Tools and -App,
# compiling $App/Harness.cs as Miu.ChatSliceRunner alongside the project sources.
# Use the builder/runtime with all current project dependencies (including PdfPig).
$ErrorActionPreference='Stop'
$projectRoot=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$runtimeRoot=(Resolve-Path -LiteralPath $Runtime).Path
$env:MIU_TEST_SAFE_ROOT=(Resolve-Path -LiteralPath $SafeProjectRoot).Path
$id=[Guid]::NewGuid().ToString('N');$bin=Join-Path $env:TEMP "miu-security326-bin-$id";$run=Join-Path $env:TEMP "miu-security326-test-$id"
New-Item -ItemType Directory $bin | Out-Null
Get-ChildItem -LiteralPath $runtimeRoot -File | Where-Object { $_.Extension -in '.dll','.exe' -or $_.Name -in 'MIU-AI-PET.deps.json','MIU-AI-PET.runtimeconfig.json','version.json' } | Copy-Item -Destination $bin
New-Item -ItemType Junction -Path (Join-Path $bin 'assets') -Target (Join-Path $projectRoot 'assets') | Out-Null
$fixture=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Security326Fixture.cs'))
$entry='static class ChatSliceRunner { [STAThread] public static int Main(string[] args)=>Security326Fixture.Main(args); }'
[IO.File]::WriteAllText((Join-Path $bin 'Harness.cs'),$fixture+[Environment]::NewLine+$entry)
& $Compiler -Project $projectRoot -Tools $Tools -App $bin
if($LASTEXITCODE){throw 'Fixture build failed.'}
$p=Start-Process -FilePath (Join-Path $bin 'MIU-AI-PET.exe') -ArgumentList ('"'+$run+'"') -WindowStyle Hidden -PassThru -Wait
$result=Join-Path $run 'result.txt';if(Test-Path -LiteralPath $result){Get-Content -LiteralPath $result -Encoding utf8};if($p.ExitCode){throw "Fixture failed: $run"};Write-Output $run
