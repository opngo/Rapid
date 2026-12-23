; Optional per-user associations. Never edit Windows UserChoice or replace another default.
Var TorrentAssociationCheck
Var MagnetFileAssociationCheck
Var MagnetProtocolAssociationCheck
Var WantTorrent
Var WantMagnetFile
Var WantMagnetProtocol

!macro RegisterRapidClass ID Description
  WriteRegStr HKCU "Software\Classes\${ID}" "" "${Description}"
  WriteRegStr HKCU "Software\Classes\${ID}\DefaultIcon" "" '$\"$INSTDIR\Assets\FileTypes\rapid-file.ico$\",0'
  WriteRegStr HKCU "Software\Classes\${ID}\shell\open\command" "" '$\"$INSTDIR\Rapid.App.exe$\" $\"%1$\"'
!macroend

!macro RegisterRapidFile Extension ID Description
  !insertmacro RegisterRapidClass "${ID}" "${Description}"
  WriteRegStr HKCU "Software\Classes\${Extension}\OpenWithProgids" "${ID}" ""
  WriteRegStr HKCU "Software\Rapid\Capabilities\FileAssociations" "${Extension}" "${ID}"
  ReadRegStr $0 HKCR "${Extension}" ""
  ${If} $0 == ""
    WriteRegStr HKCU "Software\Classes\${Extension}" "" "${ID}"
  ${EndIf}
!macroend

Function RegisterFileAssociations
  ${If} $WantTorrent == 1
    !insertmacro RegisterRapidFile ".torrent" "Rapid.Torrent" "Rapid torrent file"
  ${EndIf}
  ${If} $WantMagnetFile == 1
    !insertmacro RegisterRapidFile ".magnet" "Rapid.MagnetFile" "Rapid magnet link file"
  ${EndIf}
  ${If} $WantMagnetProtocol == 1
    !insertmacro RegisterRapidClass "Rapid.MagnetLink" "URL:Rapid magnet link"
    WriteRegStr HKCU "Software\Classes\Rapid.MagnetLink" "URL Protocol" ""
    WriteRegStr HKCU "Software\Rapid\Capabilities\URLAssociations" "magnet" "Rapid.MagnetLink"
    ReadRegStr $0 HKCR "magnet\shell\open\command" ""
    ${If} $0 == ""
      WriteRegStr HKCU "Software\Classes\magnet" "" "URL:Rapid magnet link"
      WriteRegStr HKCU "Software\Classes\magnet" "URL Protocol" ""
      WriteRegStr HKCU "Software\Classes\magnet\DefaultIcon" "" '$\"$INSTDIR\Assets\FileTypes\rapid-file.ico$\",0'
      WriteRegStr HKCU "Software\Classes\magnet\shell\open\command" "" '$\"$INSTDIR\Rapid.App.exe$\" $\"%1$\"'
    ${EndIf}
  ${EndIf}
  ${If} $WantTorrent == 1
  ${OrIf} $WantMagnetFile == 1
  ${OrIf} $WantMagnetProtocol == 1
    WriteRegStr HKCU "Software\Rapid\Capabilities" "ApplicationName" "Rapid"
    WriteRegStr HKCU "Software\Rapid\Capabilities" "ApplicationDescription" "Open torrent files and magnet links with Rapid"
    WriteRegStr HKCU "Software\RegisteredApplications" "Rapid" "Software\Rapid\Capabilities"
    System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
  ${EndIf}
FunctionEnd

!macro RemoveRapidClass ID
  ReadRegStr $0 HKCU "Software\Classes\${ID}\shell\open\command" ""
  ${If} $0 == '$\"$INSTDIR\Rapid.App.exe$\" $\"%1$\"'
    DeleteRegKey HKCU "Software\Classes\${ID}"
  ${EndIf}
!macroend

!macro RemoveRapidFile Extension ID
  DeleteRegValue HKCU "Software\Classes\${Extension}\OpenWithProgids" "${ID}"
  ReadRegStr $0 HKCU "Software\Classes\${Extension}" ""
  ${If} $0 == "${ID}"
    DeleteRegValue HKCU "Software\Classes\${Extension}" ""
  ${EndIf}
  !insertmacro RemoveRapidClass "${ID}"
!macroend

Function un.RemoveFileAssociations
  !insertmacro RemoveRapidFile ".torrent" "Rapid.Torrent"
  !insertmacro RemoveRapidFile ".magnet" "Rapid.MagnetFile"
  !insertmacro RemoveRapidClass "Rapid.MagnetLink"
  !insertmacro RemoveRapidClass "magnet"
  ReadRegStr $0 HKCU "Software\RegisteredApplications" "Rapid"
  ${If} $0 == "Software\Rapid\Capabilities"
    DeleteRegValue HKCU "Software\RegisteredApplications" "Rapid"
    DeleteRegKey HKCU "Software\Rapid\Capabilities"
  ${EndIf}
  System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
FunctionEnd
