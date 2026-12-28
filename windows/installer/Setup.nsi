Unicode true
!include LogicLib.nsh
!include FileFunc.nsh
!include WordFunc.nsh
!include x64.nsh
!define VERSION "0.8.2"
Name "MIU AI PET V${VERSION}"
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\MIU\AI PET"
InstallDirRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\EVEING.MIU.AIPet" "InstallLocation"
RequestExecutionLevel user
Icon "${ICONFILE}"
UninstallIcon "${ICONFILE}"
SetCompressor zlib
VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=1033 "ProductName" "MIU AI PET"
VIAddVersionKey /LANG=1033 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=1033 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1033 "FileDescription" "MIU AI PET Setup"
VIAddVersionKey /LANG=1033 "CompanyName" "EVEING"
VIAddVersionKey /LANG=1033 "LegalCopyright" "© 2026 EVEING"
ManifestDPIAware true
SilentInstall silent
SilentUnInstall silent
LoadLanguageFile "${NSISDIR}\Contrib\Language files\SimpChinese.nlf"
!define WVKEY "Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"
!define PRODUCT "Software\Microsoft\Windows\CurrentVersion\Uninstall\EVEING.MIU.AIPet"
!define MIUFILE "EVEING.MIU.AIPet.Transfer"
!define RUNKEY "Software\Microsoft\Windows\CurrentVersion\Run"
Var WindowProcess
Var WebViewPresent
Var IsUpgrade
Var Login
Var Native

; NSIS is the sole owner of file and registry operations. The UI only submits
; a plan after the user clicks the primary action. /S skips the UI entirely.
!macro StartWindow mode
 ${GetParameters} $0
 ClearErrors
 ${GetOptionsS} $0 "/S" $1
 ${IfNot} ${Errors}
  Return
 ${EndIf}
 ClearErrors
 InitPluginsDir
 File "/oname=$PLUGINSDIR\MIU.Setup.exe" "${FRONTEND}"
 File "/oname=$PLUGINSDIR\MIU.Renderer.dll" "${RENDERER}"
 System::Call 'kernel32::GetCurrentProcessId() i.r0'
 FileOpen $1 "$PLUGINSDIR\boot.txt" w
 FileWriteUTF16LE /BOM $1 "${mode}$\r$\n$INSTDIR$\r$\n$Login$\r$\n$WebViewPresent$\r$\n$IsUpgrade$\r$\n$0$\r$\n"
 FileClose $1
 ; The pinned Unicode NSIS host is 32-bit. Retain the child handle so closing
 ; the window before confirming never starts an unattended installation.
 System::Call '*(i 68,p 0,p 0,p 0,i 0,i 0,i 0,i 0,i 0,i 0,i 0,i 0,i 0,p 0,p 0,p 0,p 0)p.r1'
 System::Alloc 16
 Pop $2
 System::Call 'kernel32::CreateProcessW(w "$PLUGINSDIR\MIU.Setup.exe",p 0,p 0,p 0,i 0,i 0,p 0,w "$PLUGINSDIR",p r1,p r2)i.r3'
 System::Free $1
 ${If} $3 = 0
  System::Free $2
  Goto window_error
 ${EndIf}
 System::Call '*$2(p .r4,p .r5)'
 System::Free $2
 System::Call 'kernel32::CloseHandle(p r5)'
 StrCpy $WindowProcess $4
 wait_plan:
 System::Call 'kernel32::WaitForSingleObject(p $WindowProcess,i 80)i.r0'
 ${If} $0 != 258
  System::Call 'kernel32::GetExitCodeProcess(p $WindowProcess,*i .r1)'
  System::Call 'kernel32::CloseHandle(p $WindowProcess)'
  ${If} $1 != 0
   Goto window_error
  ${EndIf}
  SetErrorLevel 2
  Quit
 ${EndIf}
 IfFileExists "$PLUGINSDIR\request.ini" plan_ready wait_plan
 window_error:
  MessageBox MB_ICONSTOP|MB_OK "无法打开 MIU 安装界面，请检查 Windows .NET Framework 4.8。$\r$\nMIU Setup needs .NET Framework 4.8."
  SetErrorLevel 1
  Quit
 plan_ready:
 !if "${mode}" == "install"
  ReadINIStr $0 "$PLUGINSDIR\request.ini" "Setup" "Folder"
  ReadINIStr $Login "$PLUGINSDIR\request.ini" "Setup" "Login"
  ReadINIStr $Native "$PLUGINSDIR\request.ini" "Setup" "Native"
  ${If} $0 == ""
   SetErrorLevel 1
   Quit
  ${EndIf}
  StrCpy $INSTDIR $0
 !endif
 ClearErrors
!macroend

!macro Signal stage
 ${If} $WindowProcess != ""
  WriteINIStr "$PLUGINSDIR\progress.ini" "Work" "Stage" "${stage}"
 ${EndIf}
!macroend

!macro FinishWindow code
 ${If} $WindowProcess != ""
  !insertmacro Signal ${code}
  System::Call 'kernel32::WaitForSingleObject(p $WindowProcess,i -1)'
  System::Call 'kernel32::GetExitCodeProcess(p $WindowProcess,*i .r1)'
  System::Call 'kernel32::CloseHandle(p $WindowProcess)'
  StrCpy $WindowProcess ""
  !if ${code} == 100
   ${If} $1 == 42
    SetOutPath "$INSTDIR\app"
    Exec '"$INSTDIR\app\MIU-AI-PET.exe"'
   ${EndIf}
  !endif
 ${EndIf}
!macroend

!macro Failed code message
 !insertmacro FinishWindow ${code}
 SetErrorLevel 1
 Abort "${message}"
!macroend

Function .onInit
 ${IfNot} ${RunningX64}
  SetErrorLevel 1
  Abort "需要 Windows x64。"
 ${EndIf}
 StrCpy $WebViewPresent 0
 SetRegView 32
 ReadRegStr $0 HKLM "${WVKEY}" "pv"
 ${VersionCompare} "$0" "0.0.0.0" $1
 ${If} $1 != 1
  ReadRegStr $0 HKCU "${WVKEY}" "pv"
  ${VersionCompare} "$0" "0.0.0.0" $1
 ${EndIf}
 ${If} $1 == 1
  StrCpy $WebViewPresent 1
 ${EndIf}
 SetRegView 64
 StrCpy $Login 1
 StrCpy $IsUpgrade 0
 StrCpy $Native 0
 ReadRegStr $7 HKCU "${PRODUCT}" "InstallLocation"
 ${If} $7 == $INSTDIR
 ${AndIf} ${FileExists} "$INSTDIR\app\MIU-AI-PET.exe"
  StrCpy $IsUpgrade 1
  ReadRegStr $0 HKCU "${RUNKEY}" "EVEING.MIU.AIPet"
  ${If} $0 == ""
   StrCpy $Login 0
  ${EndIf}
 ${EndIf}
 !insertmacro StartWindow install
FunctionEnd

Function un.onInit
 SetRegView 64
 StrCpy $Login 0
 StrCpy $IsUpgrade 0
 StrCpy $WebViewPresent 1
 !insertmacro StartWindow remove
FunctionEnd

Function .onInstSuccess
 !insertmacro FinishWindow 100
FunctionEnd
Function un.onUninstSuccess
 !insertmacro FinishWindow 100
FunctionEnd
Function .onInstFailed
 !insertmacro FinishWindow 109
FunctionEnd
Function un.onUninstFailed
 !insertmacro FinishWindow 109
FunctionEnd

Section "MIU 桌面伙伴（必选）" SecMain
 SectionIn RO
 SetShellVarContext current
 SetRegView 64
 StrCpy $9 0
 ReadRegStr $7 HKCU "${PRODUCT}" "InstallLocation"
 ${If} $INSTDIR != $7
  ${If} ${FileExists} "$INSTDIR\app\MIU-AI-PET.exe"
  ${OrIf} ${FileExists} "$INSTDIR\MIU-AI-PET.exe"
  ${OrIf} ${FileExists} "$INSTDIR\uninstall.exe"
   !insertmacro Failed 101 "此目录已有其他程序，请为 MIU AI PET 选择独立目录。"
  ${EndIf}
 ${EndIf}
 ${If} ${FileExists} "$INSTDIR\app\MIU-AI-PET.exe"
  !insertmacro Signal 1
  ExecWait '"$INSTDIR\app\MIU-AI-PET.exe" --quit' $0
  Sleep 1200
  CreateDirectory "$LOCALAPPDATA\MIU\AI PET\backups"
  ${GetTime} "" "L" $0 $1 $2 $3 $4 $5 $6
  ClearErrors
  ExecWait '"$INSTDIR\app\MIU-AI-PET.exe" --backup --out "$LOCALAPPDATA\MIU\AI PET\backups\before-upgrade-$2$1$0-$4$5$6.zip"' $0
  ${If} ${Errors}
  ${OrIf} $0 != 0
   !insertmacro Failed 102 "升级前备份失败，已保留原程序。"
  ${EndIf}
  ; Never clean an unrelated directory. If the prior release has extra files,
  ; keep its directory under a unique backup name so subsequent upgrades work.
  ${If} ${FileExists} "$INSTDIR\previous\MIU-AI-PET.exe"
   StrCpy $8 "$INSTDIR\previous"
   !include "${REMOVEFILES}"
   IfFileExists "$INSTDIR\previous\*.*" 0 previous_ready
   ${GetTime} "" "L" $0 $1 $2 $3 $4 $5 $6
   ClearErrors
   Rename "$INSTDIR\previous" "$INSTDIR\previous-$2$1$0-$4$5$6"
   IfErrors 0 previous_ready
   !insertmacro Failed 103 "无法保留更早版本，请检查安装目录。"
   previous_ready:
  ${EndIf}
  ClearErrors
  Rename "$INSTDIR\app" "$INSTDIR\previous"
  ${If} ${Errors}
   !insertmacro Failed 103 "旧版仍在使用，已停止升级。"
  ${EndIf}
  StrCpy $9 1
 ${EndIf}
 !insertmacro Signal 2
 ClearErrors
 SetOutPath "$INSTDIR\app"
 !include "${ADDFILES}"
 IfErrors fail
 IfFileExists "$INSTDIR\app\MIU-AI-PET.dll" +2
  Goto fail
 !insertmacro Signal 3
 WriteUninstaller "$INSTDIR\uninstall.exe"
 IfErrors fail
 CreateShortcut "$DESKTOP\MIU AI PET.lnk" "$INSTDIR\app\MIU-AI-PET.exe" "" "$INSTDIR\app\assets\icons\miu.ico"
 CreateShortcut "$SMPROGRAMS\MIU AI PET.lnk" "$INSTDIR\app\MIU-AI-PET.exe" "" "$INSTDIR\app\assets\icons\miu.ico"
 WriteRegStr HKCU "${PRODUCT}" "DisplayName" "MIU AI PET"
 WriteRegStr HKCU "${PRODUCT}" "DisplayVersion" "${VERSION}"
 WriteRegStr HKCU "${PRODUCT}" "Publisher" "EVEING"
 WriteRegStr HKCU "${PRODUCT}" "InstallLocation" "$INSTDIR"
 WriteRegStr HKCU "${PRODUCT}" "DisplayIcon" "$INSTDIR\app\assets\icons\miu.ico"
 WriteRegStr HKCU "${PRODUCT}" "UninstallString" '$\"$INSTDIR\uninstall.exe$\"'
 ; A fresh installation defaults to login launch. The front end starts
 ; upgrades with the prior choice and leaves Windows' own approval state alone.
 ClearErrors
 ${If} $Login == 1
  WriteRegStr HKCU "${RUNKEY}" "EVEING.MIU.AIPet" '$\"$INSTDIR\app\MIU-AI-PET.exe$\" --login'
  IfErrors fail
 ${Else}
  ReadRegStr $0 HKCU "${RUNKEY}" "EVEING.MIU.AIPet"
  ${If} $0 == '$\"$INSTDIR\app\MIU-AI-PET.exe$\" --login'
  ${OrIf} $0 == '$\"$INSTDIR\app\MIU-AI-PET.exe$\"'
   DeleteRegValue HKCU "${RUNKEY}" "EVEING.MIU.AIPet"
  ${EndIf}
 ${EndIf}
 ${If} $9 == 0
  WriteRegDWORD HKCU "${PRODUCT}" "WelcomePending" 1
 ${Else}
  DeleteRegValue HKCU "${PRODUCT}" "WelcomePending"
 ${EndIf}
 ; Claim only an unassigned extension. Always make MIU available via Open with.
 WriteRegStr HKCU "Software\Classes\${MIUFILE}" "" "MIU AI PET Transfer"
 WriteRegStr HKCU "Software\Classes\${MIUFILE}\DefaultIcon" "" '$\"$INSTDIR\app\MIU-AI-PET.exe$\",0'
 WriteRegStr HKCU "Software\Classes\${MIUFILE}\shell\open\command" "" '$\"$INSTDIR\app\MIU-AI-PET.exe$\" --open-package $\"%1$\"'
 WriteRegStr HKCU "Software\Classes\.miu\OpenWithProgids" "${MIUFILE}" ""
 ReadRegStr $0 HKCR ".miu" ""
 ${If} $0 == ""
  WriteRegStr HKCU "Software\Classes\.miu" "" "${MIUFILE}"
 ${EndIf}
 System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
 Goto done
 fail:
 StrCpy $8 "$INSTDIR\app"
 !include "${REMOVEFILES}"
 ${If} $9 == 1
  Rename "$INSTDIR\previous" "$INSTDIR\app"
 ${EndIf}
 !insertmacro Failed 104 "文件未成功安装，已尝试恢复原版本。"
 done:
SectionEnd
Section "Codex"
 ${If} $Native != 1
  Return
 ${EndIf}
 !insertmacro Signal 4
 ClearErrors
 ExecWait '"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NonInteractive -NoProfile -WindowStyle Hidden -ExecutionPolicy RemoteSigned -File "$INSTDIR\app\scripts\Install-Native-Pet.ps1" -ConfirmReplace' $0
 ${If} ${Errors}
 ${OrIf} $0 != 0
  !insertmacro Failed 105 "主程序已安装；未能完成可选原生宠物安装。"
 ${EndIf}
SectionEnd
Section "Uninstall"
 SetShellVarContext current
 SetRegView 64
 !insertmacro Signal 1
 ${If} ${FileExists} "$INSTDIR\app\MIU-AI-PET.exe"
  ExecWait '"$INSTDIR\app\MIU-AI-PET.exe" --quit' $0
  Sleep 1000
 ${EndIf}
 !insertmacro Signal 2
 StrCpy $8 "$INSTDIR\app"
 !include "${REMOVEFILES}"
 ${If} ${FileExists} "$INSTDIR\previous\MIU-AI-PET.exe"
  StrCpy $8 "$INSTDIR\previous"
  !include "${REMOVEFILES}"
 ${EndIf}
 Delete "$DESKTOP\MIU AI PET.lnk"
 Delete "$SMPROGRAMS\MIU AI PET.lnk"
 ReadRegStr $0 HKCU "${RUNKEY}" "EVEING.MIU.AIPet"
 ${If} $0 == '$\"$INSTDIR\app\MIU-AI-PET.exe$\" --login'
 ${OrIf} $0 == '$\"$INSTDIR\app\MIU-AI-PET.exe$\"'
  DeleteRegValue HKCU "${RUNKEY}" "EVEING.MIU.AIPet"
 ${EndIf}
 ReadRegStr $0 HKCU "Software\Classes\${MIUFILE}\shell\open\command" ""
 ${If} $0 == '$\"$INSTDIR\app\MIU-AI-PET.exe$\" --open-package $\"%1$\"'
  DeleteRegKey HKCU "Software\Classes\${MIUFILE}"
  DeleteRegValue HKCU "Software\Classes\.miu\OpenWithProgids" "${MIUFILE}"
  DeleteRegKey /ifempty HKCU "Software\Classes\.miu\OpenWithProgids"
  ReadRegStr $0 HKCU "Software\Classes\.miu" ""
  ${If} $0 == "${MIUFILE}"
   DeleteRegValue HKCU "Software\Classes\.miu" ""
  ${EndIf}
  DeleteRegKey /ifempty HKCU "Software\Classes\.miu"
  System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
 ${EndIf}
 DeleteRegKey HKCU "${PRODUCT}"
 Delete "$INSTDIR\uninstall.exe"
 RMDir "$INSTDIR"
SectionEnd
