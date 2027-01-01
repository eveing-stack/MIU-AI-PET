#Requires -Version 7
[CmdletBinding()]param([switch]$Silent)
$ErrorActionPreference='Stop';$name='MIU-AI-PET-V0.9.1-Setup-x64.exe'
$dir=Split-Path $PSScriptRoot
$exe=@((Join-Path $PSScriptRoot $name),(Join-Path $dir $name))|Where-Object {Test-Path -LiteralPath $_ -PathType Leaf}|Select-Object -First 1
if(!$exe){throw "未找到 $name；请使用版本发布目录。"}
$pi=[Diagnostics.ProcessStartInfo]::new($exe);$pi.UseShellExecute=$false;if($Silent){$pi.ArgumentList.Add('/S')}
$p=[Diagnostics.Process]::Start($pi);$p.WaitForExit();if($p.ExitCode){throw "Setup 返回 $($p.ExitCode)"}
