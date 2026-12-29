Unicode true
!include LogicLib.nsh
!include FileFunc.nsh
!include WordFunc.nsh
!include x64.nsh
!define VERSION "0.9.0"
Name "MIU AI PET V${VERSION}"
OutFile "${OUTPUT}"
!ifdef MIU_LAB
 !define PRODUCT "${MIU_KEY}\Product"
 !define RUNKEY "${MIU_KEY}\Login"
 InstallDir "${MIU_LAB}\Apps\MIU AI PET"
 !define INSTALL_LOCK "Local\EVEING.MIU.Sandbox.Setup.090"
!else
 !define PRODUCT "Software\Microsoft\Windows\CurrentVersion\Uninstall\EVEING.MIU.AIPet"
 !define RUNKEY "Software\Microsoft\Windows\CurrentVersion\Run"
 InstallDir "$LOCALAPPDATA\Programs\MIU\AI PET"
 !define INSTALL_LOCK "Local\EVEING.MIU.Setup"
!endif
InstallDirRegKey HKCU "${PRODUCT}" "InstallLocation"
RequestExecutionLevel user
Icon "${ICONFILE}"
UninstallIcon "${ICONFILE}"
SetCompressor zlib
!ifdef MIU_LAB
 SetCompress off
!endif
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
Var Previous
Var InstalledVersion
Var Target
Var MutexHandle
Var Status
Var WindowProcess
Var WebViewPresent
Var IsUpgrade
Var Login
Var Native

; Keep the initial path separate from the target, including silent /D installs.
!macro StartWindow mode
 System::Call 'kernel32::CreateMutexW(p 0,i 0,w "${INSTALL_LOCK}")p.r0 ?e'
 Pop $1
 StrCpy $MutexHandle $0
 ${If} $0 == 0
 ${OrIf} $1 == 183
  SetErrorLevel 1
  Quit
 ${EndIf}
 InitPluginsDir
 File "/oname=$PLUGINSDIR\MIU.Setup.exe" "${FRONTEND}"
 ${GetParameters} $0
 ClearErrors
 ${GetOptionsS} $0 "/S" $1
 ${IfNot} ${Errors}
  Return
 ${EndIf}
 ClearErrors
 File "/oname=$PLUGINSDIR\MIU.Renderer.dll" "${RENDERER}"
 System::Call 'kernel32::GetCurrentProcessId() i.r0'
 FileOpen $1 "$PLUGINSDIR\boot.txt" w
 FileWriteUTF16LE /BOM $1 "${mode}$\r$\n$INSTDIR$\r$\n$Login$\r$\n$WebViewPresent$\r$\n$IsUpgrade$\r$\n$0$\r$\n$Previous$\r$\n$InstalledVersion$\r$\n"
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
  !ifndef MIU_LAB
  !if "${code}" == "100"
   ${If} $1 == 42
    SetOutPath "$INSTDIR\app"
    Exec '"$INSTDIR\app\MIU-AI-PET.exe"'
   ${EndIf}
  !endif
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
 ReadRegStr $Previous HKCU "${PRODUCT}" "InstallLocation"
 ReadRegStr $InstalledVersion HKCU "${PRODUCT}" "DisplayVersion"
 ${If} $Previous != ""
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
 ReadRegStr $Previous HKCU "${PRODUCT}" "InstallLocation"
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

!macro Plan
 SetOutPath "$PLUGINSDIR"
 FileOpen $1 "$PLUGINSDIR\plan.txt" w
 FileWriteUTF16LE /BOM $1 "$INSTDIR$\r$\n$Previous$\r$\n$Login$\r$\n"
 FileClose $1
!macroend

!macro Transaction mode
 ClearErrors
 ExecWait '"$PLUGINSDIR\MIU.Setup.exe" ${mode}' $Status
 ${If} ${Errors}
 ${OrIf} $Status != 0
  ${If} $Status < 101
  ${OrIf} $Status > 110
   StrCpy $Status 109
  ${EndIf}
  !insertmacro Failed $Status "MIU installation could not be completed."
 ${EndIf}
!macroend

Section "MIU 桌面伙伴（必选）" SecMain
 SectionIn RO
 !insertmacro Plan
 !insertmacro Transaction prepare
 StrCpy $Target $INSTDIR
 ClearErrors
 FileOpen $1 "$PLUGINSDIR\stage.txt" r
 FileReadUTF16LE $1 $INSTDIR
 FileClose $1
 IfErrors fail
 StrCmp $INSTDIR "" fail
 !insertmacro Signal 2
 ClearErrors
 !include "${ADDFILES}"
 IfErrors fail
 WriteUninstaller "$INSTDIR\uninstall.exe"
 IfErrors fail
 SetOutPath "$PLUGINSDIR"
 StrCpy $INSTDIR $Target
 !insertmacro Signal 5
 !insertmacro Transaction commit
 Goto done
 fail:
 SetOutPath "$PLUGINSDIR"
 StrCpy $INSTDIR $Target
 ExecWait '"$PLUGINSDIR\MIU.Setup.exe" abort'
 !insertmacro Failed 104 "Could not extract MIU."
 done:
SectionEnd
!ifndef MIU_LAB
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
!endif
Section "Uninstall"
 !insertmacro Plan
 !insertmacro Signal 1
 !insertmacro Transaction remove
SectionEnd
