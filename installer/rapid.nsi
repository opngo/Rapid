Unicode true
ManifestDPIAware true
SetCompressor /SOLID lzma
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!include "FileFunc.nsh"
!include "nsDialogs.nsh"
!include "file-associations.nsh"
Var MaintenanceDialog
Var InstallRadio
Var RepairRadio
Var RemoveRadio
Var DeleteDataCheck
Var DeleteData
Var EngineMutex
!ifndef RAPID_PAYLOAD
  !error "Use build-packages.ps1"
!endif
!define ARP_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Rapid"
Name "Rapid ${RAPID_VERSION}"
OutFile "${RAPID_OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\Rapid"
RequestExecutionLevel user
BrandingText "rapid · by opngo"
VIProductVersion "${RAPID_VERSION}"
VIAddVersionKey "ProductName" "Rapid"
VIAddVersionKey "FileDescription" "Rapid installer"
VIAddVersionKey "FileVersion" "${RAPID_VERSION}"
VIAddVersionKey "LegalCopyright" "${RAPID_PUBLISHER}"
!define MUI_ICON "..\Rapid.App\Assets\rapid.ico"
!define MUI_UNICON "..\Rapid.App\Assets\rapid.ico"
!include "dark-theme.nsh"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TEXT "Install Rapid for your Windows account. The .NET and Windows App SDK runtimes are included.$\r$\n$\r$\nClose Rapid from its notification-area menu before upgrading. Startup remains an opt-in setting inside the app."
!define MUI_PAGE_CUSTOMFUNCTION_SHOW DarkPage
!insertmacro MUI_PAGE_WELCOME
Page custom MaintenancePage MaintenanceLeave
!define MUI_PAGE_CUSTOMFUNCTION_SHOW DarkPage
!insertmacro MUI_PAGE_INSTFILES
!define MUI_PAGE_CUSTOMFUNCTION_SHOW DarkPage
!insertmacro MUI_PAGE_FINISH
!define MUI_PAGE_CUSTOMFUNCTION_SHOW un.DarkPage
!insertmacro MUI_UNPAGE_CONFIRM
UninstPage custom un.OptionsPage un.OptionsLeave
!define MUI_PAGE_CUSTOMFUNCTION_SHOW un.DarkPage
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

; Serialize the backend too: external quiet uninstall must not race modern setup.
!macro RapidEngineLock
  System::Call 'kernel32::CreateMutexW(p 0, i 0, w "Local\rapid.Setup.Engine") p.r0 ?e'
  Pop $1
  StrCpy $EngineMutex $0
  ${If} $EngineMutex == 0
  ${OrIf} $1 == 183
    SetErrorLevel 1
    MessageBox MB_ICONSTOP|MB_OK "Another rapid setup operation is running." /SD IDOK
    Quit
  ${EndIf}
!macroend

Function .onInit
  !insertmacro RapidEngineLock
  ${IfNot} ${RunningX64}
    SetErrorLevel 1
    MessageBox MB_ICONSTOP|MB_OK "Rapid requires 64-bit Windows." /SD IDOK
    Abort
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    SetErrorLevel 1
    MessageBox MB_ICONSTOP|MB_OK "Rapid requires Windows 10 version 1809 or later." /SD IDOK
    Abort
  ${EndIf}
  ${IfNot} ${AtLeastBuild} 17763
    SetErrorLevel 1
    MessageBox MB_ICONSTOP|MB_OK "Rapid requires Windows 10 version 1809 or later." /SD IDOK
    Abort
  ${EndIf}
  SetShellVarContext current
  SetRegView 64
  StrCpy $WantTorrent 0
  StrCpy $WantMagnetFile 0
  StrCpy $WantMagnetProtocol 0
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/TORRENT" $1
  ${IfNot} ${Errors}
    StrCpy $WantTorrent 1
  ${EndIf}
  ClearErrors
  ${GetOptions} $0 "/MAGNETFILE" $1
  ${IfNot} ${Errors}
    StrCpy $WantMagnetFile 1
  ${EndIf}
  ClearErrors
  ${GetOptions} $0 "/MAGNETPROTOCOL" $1
  ${IfNot} ${Errors}
    StrCpy $WantMagnetProtocol 1
  ${EndIf}
FunctionEnd

Function MaintenancePage
  nsDialogs::Create 1018
  Pop $MaintenanceDialog
  ${NSD_CreateLabel} 0 0 100% 26u "Choose an action. Repair and update use this Setup's bundled files; no remote updater is contacted. Exit Rapid first."
  Pop $0
  ${NSD_CreateRadioButton} 0 36u 100% 16u "Install / update Rapid to ${RAPID_VERSION}"
  Pop $InstallRadio
  ${NSD_Check} $InstallRadio
  ${NSD_CreateRadioButton} 0 60u 100% 16u "Repair Rapid (restore program files; retain settings)"
  Pop $RepairRadio
  ${NSD_CreateRadioButton} 0 84u 100% 16u "Uninstall Rapid"
  Pop $RemoveRadio
  ${IfNot} ${FileExists} "$INSTDIR\Uninstall.exe"
    EnableWindow $RepairRadio 0
    EnableWindow $RemoveRadio 0
  ${EndIf}
  ${NSD_CreateCheckbox} 0 114u 100% 14u "Open torrent files (.torrent) with Rapid"
  Pop $TorrentAssociationCheck
  ${NSD_CreateCheckbox} 0 132u 100% 14u "Open magnet link files (.magnet) with Rapid"
  Pop $MagnetFileAssociationCheck
  ${NSD_CreateCheckbox} 0 150u 100% 14u "Register Rapid for magnet: links (existing defaults are kept)"
  Pop $MagnetProtocolAssociationCheck
  Call DarkPage
  nsDialogs::Show
FunctionEnd

Function MaintenanceLeave
  ${NSD_GetState} $TorrentAssociationCheck $WantTorrent
  ${NSD_GetState} $MagnetFileAssociationCheck $WantMagnetFile
  ${NSD_GetState} $MagnetProtocolAssociationCheck $WantMagnetProtocol
  ${NSD_GetState} $RemoveRadio $0
  ${If} $0 == ${BST_CHECKED}
    Exec '$\"$INSTDIR\Uninstall.exe$\"'
    Quit
  ${EndIf}
FunctionEnd

Function un.OptionsPage
  nsDialogs::Create 1018
  Pop $MaintenanceDialog
  ${NSD_CreateLabel} 0 0 100% 36u "Settings and torrent resume metadata are kept by default. Optional app-data deletion removes the entire Rapid app-data folder, including files you saved inside it. Other download destinations are untouched."
  Pop $0
  ${NSD_CreateCheckbox} 0 48u 100% 24u "Delete the entire Rapid app-data folder (permanent)"
  Pop $DeleteDataCheck
  ${If} $DeleteData == 1
    ${NSD_Check} $DeleteDataCheck
  ${EndIf}
  Call un.DarkPage
  nsDialogs::Show
FunctionEnd

Function un.OptionsLeave
  ${NSD_GetState} $DeleteDataCheck $DeleteData
  ${If} $DeleteData == 1
    MessageBox MB_ICONEXCLAMATION|MB_YESNO|MB_DEFBUTTON2 "Permanently delete $LOCALAPPDATA\Rapid, including any files you saved inside it? This cannot be undone." IDYES confirmed
    Abort
    confirmed:
  ${EndIf}
FunctionEnd

Function un.onInit
  !insertmacro RapidEngineLock
  StrCpy $DeleteData 0
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/DELETESETTINGS" $1
  ${IfNot} ${Errors}
    StrCpy $DeleteData 1
  ${EndIf}
FunctionEnd

!macro CheckNotRunning
  ${If} ${FileExists} "$INSTDIR\Rapid.App.exe"
    System::Call 'kernel32::CreateFileW(w "$INSTDIR\Rapid.App.exe", i 0x40000000, i 1, p 0, i 3, i 0x80, p 0) p.r0'
    ${If} $0 == -1
      SetErrorLevel 1
    MessageBox MB_ICONSTOP|MB_OK "Exit Rapid from its notification-area menu before continuing." /SD IDOK
      Abort
    ${EndIf}
    System::Call 'kernel32::CloseHandle(p r0)'
  ${EndIf}
  ${If} ${FileExists} "$INSTDIR\cli\rapid.exe"
    System::Call 'kernel32::CreateFileW(w "$INSTDIR\cli\rapid.exe", i 0x40000000, i 1, p 0, i 3, i 0x80, p 0) p.r0'
    ${If} $0 == -1
      SetErrorLevel 1
      MessageBox MB_ICONSTOP|MB_OK "Stop headless rapid CLI commands before continuing. Your transfers will not be terminated." /SD IDOK
      Abort
    ${EndIf}
    System::Call 'kernel32::CloseHandle(p r0)'
  ${EndIf}
!macroend

Section "Install"
  !insertmacro CheckNotRunning
  SetOutPath "$INSTDIR"
  ClearErrors
  File /r "${RAPID_PAYLOAD}\*"
  ${If} ${Errors}
    SetErrorLevel 1
    MessageBox MB_ICONSTOP|MB_OK "Rapid could not be installed." /SD IDOK
    Abort
  ${EndIf}
  Call RegisterFileAssociations
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  ${If} $EXEPATH != "$INSTDIR\Maintenance.exe"
    CopyFiles /SILENT "$EXEPATH" "$INSTDIR\Maintenance.exe"
  ${EndIf}
  CreateShortcut "$SMPROGRAMS\Rapid.lnk" "$INSTDIR\Rapid.App.exe" "" "$INSTDIR\Assets\rapid.ico"
  WriteRegStr HKCU "Software\Classes\rapid" "" "URL:Rapid Download Manager"
  WriteRegStr HKCU "Software\Classes\rapid" "URL Protocol" ""
  WriteRegStr HKCU "Software\Classes\rapid\shell\open\command" "" '$\"$INSTDIR\Rapid.App.exe$\" $\"%1$\"'
  WriteRegStr HKCU "${ARP_KEY}" "DisplayName" "Rapid"
  WriteRegStr HKCU "${ARP_KEY}" "DisplayVersion" "${RAPID_VERSION}"
  WriteRegStr HKCU "${ARP_KEY}" "Publisher" "${RAPID_PUBLISHER}"
  WriteRegStr HKCU "${ARP_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${ARP_KEY}" "DisplayIcon" "$INSTDIR\Assets\rapid.ico"
!ifdef RAPID_MODERN
  WriteRegStr HKCU "${ARP_KEY}" "UninstallString" '$\"$INSTDIR\Setup.exe$\" --uninstall'
!else
  WriteRegStr HKCU "${ARP_KEY}" "UninstallString" '$\"$INSTDIR\Uninstall.exe$\"'
!endif
  WriteRegStr HKCU "${ARP_KEY}" "QuietUninstallString" '$\"$INSTDIR\Uninstall.exe$\" /S'
!ifdef RAPID_MODERN
  WriteRegStr HKCU "${ARP_KEY}" "ModifyPath" '$\"$INSTDIR\Setup.exe$\"'
!else
  WriteRegStr HKCU "${ARP_KEY}" "ModifyPath" '$\"$INSTDIR\Maintenance.exe$\"'
!endif
  WriteRegDWORD HKCU "${ARP_KEY}" "NoModify" 0
  WriteRegDWORD HKCU "${ARP_KEY}" "NoRepair" 0
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${ARP_KEY}" "EstimatedSize" $0
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  SetRegView 64
  ; Only this fixed, installer-owned directory can be removed recursively.
  ${If} $INSTDIR != "$LOCALAPPDATA\Programs\Rapid"
    SetErrorLevel 1
    MessageBox MB_ICONSTOP|MB_OK "Unexpected install directory. Uninstall stopped." /SD IDOK
    Abort
  ${EndIf}
  !insertmacro CheckNotRunning
  ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "Rapid"
  ${If} $0 == '$\"$INSTDIR\Rapid.App.exe$\" --tray'
    DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "Rapid"
  ${EndIf}
  ReadRegStr $0 HKCU "Software\Classes\rapid\shell\open\command" ""
  ${If} $0 == '$\"$INSTDIR\Rapid.App.exe$\" $\"%1$\"'
    DeleteRegKey HKCU "Software\Classes\rapid"
  ${EndIf}
  Call un.RemoveFileAssociations
  Delete "$SMPROGRAMS\Rapid.lnk"
  ClearErrors
  RMDir /r "$INSTDIR"
  ${If} ${Errors}
    SetErrorLevel 1
    Abort
  ${EndIf}
  DeleteRegKey HKCU "${ARP_KEY}"
  ${If} $DeleteData == 1
    ClearErrors
    RMDir /r "$LOCALAPPDATA\Rapid"
    ${If} ${Errors}
      SetErrorLevel 1
      Abort
    ${EndIf}
  ${EndIf}
  ; Download destinations are never removed. App-data deletion is explicit only.
SectionEnd
