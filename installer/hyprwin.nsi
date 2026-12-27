; Setup program, for the current user only, so it needs no administrator rights.
; Build: dotnet publish src/HyprWin -c Release -r win-x64 --self-contained -o artifacts/hyprwin
;        makensis installer/hyprwin.nsi
Unicode true
SetCompressor /SOLID lzma
!include MUI2.nsh
!include x64.nsh
!include WinVer.nsh
!include FileFunc.nsh

!define FILES "..\artifacts\hyprwin"
!define UNINSTALL "Software\Microsoft\Windows\CurrentVersion\Uninstall\HyprWin"
!define RUN "Software\Microsoft\Windows\CurrentVersion\Run"
!getdllversion "${FILES}\hyprwin.exe" V_
!define VERSION "${V_1}.${V_2}.${V_3}"

Name "HyprWin"
OutFile "../artifacts/HyprWin-Setup-${VERSION}.exe"
RequestExecutionLevel user
ManifestDPIAware true
VIProductVersion "${V_1}.${V_2}.${V_3}.${V_4}"
VIAddVersionKey ProductName "HyprWin"
VIAddVersionKey FileDescription "HyprWin Setup"
VIAddVersionKey FileVersion "${VERSION}"
VIAddVersionKey LegalCopyright ""

!define MUI_ICON "../src/HyprWin/hyprwin.ico"
!define MUI_UNICON "../src/HyprWin/hyprwin.ico"
!define MUI_COMPONENTSPAGE_NODESC
!define MUI_FINISHPAGE_RUN "$INSTDIR\hyprwin.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Start HyprWin now (it rearranges your windows)"
!define MUI_FINISHPAGE_TEXT "Ctrl+Alt+Shift+P pauses HyprWin and Ctrl+Alt+Shift+Q quits it. Both put your windows back."
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

; Asks a running HyprWin to quit, which puts all windows back, and waits until its files are free.
!macro QUIT_RUNNING un
Function ${un}QuitRunning
  IfFileExists "$INSTDIR\hyprwin.exe" 0 done
  retry:
  nsExec::Exec '"$INSTDIR\hyprwin.exe" msg quit'
  Pop $0
  StrCpy $1 0
  wait:
  ClearErrors
  Delete "$INSTDIR\hyprwin.exe"
  IfErrors 0 done
  Sleep 200
  IntOp $1 $1 + 1
  IntCmp $1 50 0 wait
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "HyprWin is still running. Quit it with Ctrl+Alt+Shift+Q and try again." /SD IDCANCEL IDRETRY retry
  SetErrorLevel 1
  Quit
  done:
FunctionEnd
!macroend
!insertmacro QUIT_RUNNING ""
!insertmacro QUIT_RUNNING "un."

Section "HyprWin" Main
  SectionIn RO
  Call QuitRunning
  RMDir /r "$INSTDIR" ; always our own folder, see .onInit
  SetOutPath "$INSTDIR\licenses"
  File "licenses\*" ; of the parts we ship: they require it
  SetOutPath "$INSTDIR"
  File /r "${FILES}\*"
  File path.ps1
  WriteUninstaller "$INSTDIR\uninstall.exe"
  CreateShortcut "$SMPROGRAMS\HyprWin.lnk" "$INSTDIR\hyprwin.exe"

  WriteRegStr HKCU "${UNINSTALL}" "DisplayName" "HyprWin"
  WriteRegStr HKCU "${UNINSTALL}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTALL}" "DisplayIcon" "$INSTDIR\hyprwin.exe"
  WriteRegStr HKCU "${UNINSTALL}" "Publisher" "HyprWin"
  WriteRegStr HKCU "${UNINSTALL}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegStr HKCU "${UNINSTALL}" "QuietUninstallString" '"$INSTDIR\uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINSTALL}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${UNINSTALL}" "EstimatedSize" $0
SectionEnd

Section "Start with Windows" Autostart
  WriteRegStr HKCU "${RUN}" "HyprWin" '"$INSTDIR\hyprwin.exe"'
SectionEnd

Section "-No autostart"
  ${IfNot} ${SectionIsSelected} ${Autostart}
    DeleteRegValue HKCU "${RUN}" "HyprWin"
  ${EndIf}
SectionEnd

Section "-Path"
  ; Not with NSIS itself: it cuts off a long PATH.
  nsExec::ExecToLog 'powershell -NoProfile -ExecutionPolicy Bypass -File "$INSTDIR\path.ps1" add "$INSTDIR"'
  Pop $0
SectionEnd

Function .onInit
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\HyprWin" ; not configurable, because the folder is emptied on updates
  ${IfNot} ${RunningX64}
  ${OrIfNot} ${AtLeastBuild} 17763
    MessageBox MB_ICONSTOP "HyprWin needs 64-bit Windows 10 version 1809 or later." /SD IDOK
    SetErrorLevel 1
    Quit
  ${EndIf}
  ; An update keeps the choice about starting with Windows.
  ReadRegStr $0 HKCU "${UNINSTALL}" "DisplayVersion"
  ReadRegStr $1 HKCU "${RUN}" "HyprWin"
  ${If} $0 != ""
  ${AndIf} $1 == ""
    !insertmacro UnselectSection ${Autostart}
  ${EndIf}
FunctionEnd

Function un.onInit
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\HyprWin"
FunctionEnd

Section "Uninstall"
  Call un.QuitRunning
  nsExec::ExecToLog 'powershell -NoProfile -ExecutionPolicy Bypass -File "$INSTDIR\path.ps1" remove "$INSTDIR"'
  Pop $0
  Delete "$SMPROGRAMS\HyprWin.lnk"
  RMDir /r "$INSTDIR"
  RMDir /r "$LOCALAPPDATA\HyprWin" ; log and session
  DeleteRegValue HKCU "${RUN}" "HyprWin"
  DeleteRegKey HKCU "${UNINSTALL}"
  DetailPrint "Your settings were kept in $PROFILE\.config\hyprwin"
SectionEnd
