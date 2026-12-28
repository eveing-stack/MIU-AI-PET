#Requires -Version 7
$ErrorActionPreference='Stop';$reg=Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\EVEING.MIU.AIPet';$exe=Join-Path $reg.InstallLocation 'uninstall.exe';Start-Process -FilePath $exe -Wait
