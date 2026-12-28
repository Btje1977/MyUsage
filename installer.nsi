; MyUsage setup. Build with NSIS 3:  makensis installer.nsi
Unicode true
!include "MUI2.nsh"
!include "nsDialogs.nsh"
!include "x64.nsh"

!define NAME "MyUsage"
!define VERSION "1.0.0"
!define UNKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MyUsage"
!define RUNKEY "Software\Microsoft\Windows\CurrentVersion\Run"

Name "${NAME}"
OutFile "MyUsageSetup.exe"
InstallDir "$PROGRAMFILES64\MyUsage"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
BrandingText "${NAME} ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "${NAME}"
VIAddVersionKey "FileDescription" "${NAME} setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" ""

!define MUI_ICON "app.ico"
!define MUI_UNICON "app.ico"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "header.bmp"
!define MUI_HEADERIMAGE_UNBITMAP "header.bmp"
!define MUI_WELCOMEFINISHPAGE_BITMAP "wizard.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "wizard.bmp"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_TEXT "Start ${NAME} now"
!define MUI_FINISHPAGE_RUN_FUNCTION StartApp

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
Page custom OptionsPage OptionsLeave
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

Var Check
Var AutoStart

Function .onInit
  ${IfNot} ${RunningX64}
    SetShellVarContext all
  ${EndIf}
  SetRegView 64
  StrCpy $AutoStart ${BST_UNCHECKED}
  ; keep an earlier choice
  ReadRegStr $0 HKLM "${RUNKEY}" "MyUsage"
  ReadRegStr $1 HKCU "${RUNKEY}" "MyUsage"
  StrCmp "$0$1" "" +2
    StrCpy $AutoStart ${BST_CHECKED}
FunctionEnd

Function OptionsPage
  !insertmacro MUI_HEADER_TEXT "Start with Windows" "Choose whether ${NAME} starts by itself."
  nsDialogs::Create 1018
  Pop $0
  ${NSD_CreateLabel} 0 0 100% 24u "Do you want ${NAME} to start automatically when Windows starts?"
  Pop $0
  ${NSD_CreateCheckbox} 0 32u 100% 12u "Yes, start ${NAME} when Windows starts"
  Pop $Check
  ${NSD_SetState} $Check $AutoStart
  nsDialogs::Show
FunctionEnd

Function OptionsLeave
  ${NSD_GetState} $Check $AutoStart
FunctionEnd

; through Explorer, so the app does not run with administrator rights
Function StartApp
  Exec '"$WINDIR\explorer.exe" "$INSTDIR\MyUsage.exe"'
FunctionEnd

Section
  SetShellVarContext all
  nsExec::Exec 'taskkill /im MyUsage.exe /f'
  Pop $0
  Sleep 1000
  SetOutPath "$INSTDIR"
  File "MyUsage.exe"
  File "MyUsageStatus.exe"
  File "README.txt"
  Delete "$INSTDIR\uninstall.cmd"   ; left by the earlier script install
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\${NAME}.lnk" "$INSTDIR\MyUsage.exe"

  DeleteRegValue HKCU "${RUNKEY}" "MyUsage"
  ${If} $AutoStart == ${BST_CHECKED}
    WriteRegStr HKLM "${RUNKEY}" "MyUsage" '"$INSTDIR\MyUsage.exe"'
  ${Else}
    DeleteRegValue HKLM "${RUNKEY}" "MyUsage"
  ${EndIf}

  WriteRegStr HKLM "${UNKEY}" "DisplayName" "${NAME}"
  WriteRegStr HKLM "${UNKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "${UNKEY}" "DisplayIcon" "$INSTDIR\MyUsage.exe"
  WriteRegStr HKLM "${UNKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKLM "${UNKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKLM "${UNKEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNKEY}" "NoRepair" 1
  WriteRegDWORD HKLM "${UNKEY}" "EstimatedSize" 200
SectionEnd

Function un.onInit
  SetRegView 64
FunctionEnd

Section "Uninstall"
  SetShellVarContext all
  nsExec::Exec 'taskkill /im MyUsage.exe /f'
  Pop $0
  Sleep 1000
  nsExec::Exec '"$INSTDIR\MyUsage.exe" --disconnect'
  Pop $0
  Delete "$INSTDIR\MyUsage.exe"
  Delete "$INSTDIR\MyUsageStatus.exe"
  Delete "$INSTDIR\README.txt"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\${NAME}.lnk"
  DeleteRegValue HKLM "${RUNKEY}" "MyUsage"
  DeleteRegValue HKCU "${RUNKEY}" "MyUsage"
  DeleteRegKey HKLM "${UNKEY}"
SectionEnd
