; Setup program for Shimsho Shell (NSIS 3, built by build.ps1).
; For the signed-in user only, without admin rights: the app replaces its own files when it updates itself.
; /DPACKAGE=<published files> /DVERSION=x.y.z /DIMAGE=<picture> /DOUTFILE=<setup.exe>
; /DPROBE builds a copy with its own name and folder that leaves the running shell alone, to test the setup.

Unicode true
ManifestDPIAware true
ManifestSupportedOS Win10
RequestExecutionLevel user
SetCompressor /SOLID lzma

!include MUI2.nsh
!include LogicLib.nsh
!include FileFunc.nsh
!include WinVer.nsh
!include x64.nsh

!ifdef PROBE
  !define NAME "Shimsho Shell Probe"
!else
  !define NAME "Shimsho Shell"
!endif
!define EXE "IDX-Menu.exe"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${NAME}"
!define RUNKEY "Software\Microsoft\Windows\CurrentVersion\Run"
!define FOLDER "$LOCALAPPDATA\Programs\${NAME}"

Name "${NAME}"
OutFile "${OUTFILE}"
InstallDir "${FOLDER}"
BrandingText "${NAME} ${VERSION}"
SetFont "Segoe UI" 9
ShowInstDetails nevershow
ShowUninstDetails nevershow

VIProductVersion "${VERSION}.0"
VIAddVersionKey ProductName "${NAME}"
VIAddVersionKey ProductVersion "${VERSION}"
VIAddVersionKey FileVersion "${VERSION}"
VIAddVersionKey FileDescription "${NAME} Setup"
VIAddVersionKey LegalCopyright "Shimsho Shell contributors"

!define MUI_ICON "..\..\src\IdxMenu.App\Assets\idx.ico"
!define MUI_UNICON "..\..\src\IdxMenu.App\Assets\idx.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "${IMAGE}"
!define MUI_WELCOMEPAGE_TITLE "${NAME} ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "$(Welcome)"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "$(Done)"
!define MUI_FINISHPAGE_TEXT "$(DoneText)"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "$(Start)"
!define MUI_FINISHPAGE_SHOWREADME ""
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED
!define MUI_FINISHPAGE_SHOWREADME_TEXT "$(Desktop)"
!define MUI_FINISHPAGE_SHOWREADME_FUNCTION DesktopShortcut
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "German"

LangString Welcome ${LANG_ENGLISH} "Taskbar, Start menu and quick settings for Windows 11.$\r$\n$\r$\nShimsho Shell is installed for you only, no administrator rights are needed. If it is running, it is closed for a moment. Your settings are kept."
LangString Welcome ${LANG_GERMAN} "Taskleiste, Startmenü und Schnelleinstellungen für Windows 11.$\r$\n$\r$\nShimsho Shell wird nur für dich installiert, Administratorrechte sind nicht nötig. Läuft es gerade, wird es kurz beendet. Deine Einstellungen bleiben erhalten."
LangString Done ${LANG_ENGLISH} "Shimsho Shell is installed"
LangString Done ${LANG_GERMAN} "Shimsho Shell ist installiert"
LangString DoneText ${LANG_ENGLISH} "You find it in the Start menu. To remove it, open Settings > Apps > Installed apps."
LangString DoneText ${LANG_GERMAN} "Du findest es im Startmenü. Entfernen kannst du es unter Einstellungen > Apps > Installierte Apps."
LangString Start ${LANG_ENGLISH} "Start Shimsho Shell"
LangString Start ${LANG_GERMAN} "Shimsho Shell starten"
LangString Desktop ${LANG_ENGLISH} "Put a shortcut on the desktop"
LangString Desktop ${LANG_GERMAN} "Verknüpfung auf dem Desktop anlegen"
LangString NeedsWindows11 ${LANG_ENGLISH} "Shimsho Shell needs Windows 11."
LangString NeedsWindows11 ${LANG_GERMAN} "Shimsho Shell braucht Windows 11."
LangString NeedsRuntime ${LANG_ENGLISH} "Shimsho Shell needs the .NET 10 Desktop Runtime (x64), which is not installed yet.$\r$\n$\r$\nOpen the download page? Start this setup again afterwards."
LangString NeedsRuntime ${LANG_GERMAN} "Shimsho Shell braucht die .NET 10 Desktop Runtime (x64), sie ist noch nicht installiert.$\r$\n$\r$\nDownloadseite öffnen? Starte diese Installation danach noch einmal."
LangString StillRunning ${LANG_ENGLISH} "Shimsho Shell could not be closed. Please end it with a right click on its tray icon and try again."
LangString StillRunning ${LANG_GERMAN} "Shimsho Shell ließ sich nicht beenden. Bitte beende es per Rechtsklick auf sein Symbol im Infobereich und versuche es noch einmal."
LangString CopyFailed ${LANG_ENGLISH} "The files could not be copied to $INSTDIR."
LangString CopyFailed ${LANG_GERMAN} "Die Dateien ließen sich nicht nach $INSTDIR kopieren."
LangString AlsoSettings ${LANG_ENGLISH} "Delete your settings, presets and linked calendars as well?$\r$\n$\r$\nChoose No to keep them for a later installation."
LangString AlsoSettings ${LANG_GERMAN} "Auch deine Einstellungen, Vorlagen und verknüpften Kalender löschen?$\r$\n$\r$\nMit Nein bleiben sie für eine spätere Installation erhalten."

Function .onInit
  StrCpy $INSTDIR "${FOLDER}" ; the folder is removed as a whole later: never one the user keeps other things in
  ${IfNot} ${AtLeastBuild} 22000
    MessageBox MB_ICONSTOP "$(NeedsWindows11)" /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
  ClearErrors
  FindFirst $0 $1 "$PROGRAMFILES64\dotnet\shared\Microsoft.WindowsDesktop.App\10.*"
  ${If} ${Errors}
  ${OrIf} ${IsNativeARM64}
    ; On ARM64 the folder above holds the ARM64 runtime, the x64 one is below.
    FindClose $0
    ClearErrors
    FindFirst $0 $1 "$PROGRAMFILES64\dotnet\x64\shared\Microsoft.WindowsDesktop.App\10.*"
  ${EndIf}
  ${If} ${Errors}
    MessageBox MB_ICONINFORMATION|MB_YESNO "$(NeedsRuntime)" /SD IDNO IDNO +2
    ExecShell open "https://dotnet.microsoft.com/download/dotnet/10.0"
    SetErrorLevel 4
    Abort
  ${EndIf}
  FindClose $0
FunctionEnd

Function DesktopShortcut
  CreateShortcut "$DESKTOP\${NAME}.lnk" "$INSTDIR\${EXE}"
FunctionEnd

Section
  ; Unpacked beside first: the new program closes the old one, whichever version that is.
  InitPluginsDir
  SetOutPath "$PLUGINSDIR\new"
  ; Without the debug files: they name folders of the build PC.
  File /r /x *.pdb "${PACKAGE}\*.*"
!ifndef PROBE
  ClearErrors
  ExecWait '"$PLUGINSDIR\new\${EXE}" --quit' $0
  ${If} ${Errors}
  ${OrIf} $0 != 0
    MessageBox MB_ICONSTOP "$(StillRunning)" /SD IDOK
    SetErrorLevel 5
    Abort "$(StillRunning)"
  ${EndIf}
!endif
  SetOutPath "$INSTDIR"
  ClearErrors
  CopyFiles /SILENT "$PLUGINSDIR\new\*.*" "$INSTDIR"
  ${If} ${Errors}
    MessageBox MB_ICONSTOP "$(CopyFailed)" /SD IDOK
    SetErrorLevel 6
    Abort "$(CopyFailed)"
  ${EndIf}

  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\${NAME}.lnk" "$INSTDIR\${EXE}"
  WriteRegStr HKCU "${KEY}" DisplayName "${NAME}"
  WriteRegStr HKCU "${KEY}" DisplayVersion "${VERSION}"
  WriteRegStr HKCU "${KEY}" DisplayIcon "$INSTDIR\${EXE}"
  WriteRegStr HKCU "${KEY}" Publisher "Shimsho Shell contributors"
  WriteRegStr HKCU "${KEY}" InstallLocation "$INSTDIR"
  WriteRegStr HKCU "${KEY}" URLInfoAbout "https://github.com/irondrax/IDX-Menu"
  WriteRegStr HKCU "${KEY}" UninstallString '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${KEY}" QuietUninstallString '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${KEY}" NoModify 1
  WriteRegDWORD HKCU "${KEY}" NoRepair 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${KEY}" EstimatedSize $0
SectionEnd

Section Uninstall
  ${If} $INSTDIR != "${FOLDER}"
    SetErrorLevel 7
    Abort
  ${EndIf}
!ifndef PROBE
  ${If} ${FileExists} "$INSTDIR\${EXE}"
    ExecWait '"$INSTDIR\${EXE}" --quit' $0
    ${If} $0 != 0
      MessageBox MB_ICONSTOP "$(StillRunning)" /SD IDOK
      SetErrorLevel 5
      Abort "$(StillRunning)"
    ${EndIf}
  ${EndIf}
!endif
  ReadRegStr $0 HKCU "${RUNKEY}" "IDX-Menu"
  ${If} $0 == '"$INSTDIR\${EXE}" --autostart'
    DeleteRegValue HKCU "${RUNKEY}" "IDX-Menu"
  ${EndIf}
  Delete "$SMPROGRAMS\${NAME}.lnk"
  Delete "$DESKTOP\${NAME}.lnk"
  SetOutPath "$TEMP"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKCU "${KEY}"
!ifndef PROBE
  MessageBox MB_ICONQUESTION|MB_YESNO|MB_DEFBUTTON2 "$(AlsoSettings)" /SD IDNO IDNO keep
  RMDir /r "$APPDATA\IDX-Menu"
  RMDir /r "$LOCALAPPDATA\IDX-Menu"
  keep:
!endif
SectionEnd
