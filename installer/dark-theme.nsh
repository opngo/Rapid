; Native NSIS colors without a binary UI/plugin dependency. Uses documented system APIs.
!define MUI_BGCOLOR "0B100D"
!define MUI_TEXTCOLOR "E8EEE8"
!define MUI_INSTFILESPAGE_COLORS "B0F795 111713"
!define MUI_WELCOMEFINISHPAGE_BITMAP "assets\sidebar.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "assets\sidebar.bmp"
!define MUI_WELCOMEFINISHPAGE_BITMAP_STRETCH FitControl
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_BITMAP "assets\header.bmp"
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADER_TRANSPARENT_TEXT

; Recurse through native children. Register preservation matters across recursive calls.
!macro RapidDarkFunctions PREFIX
Function ${PREFIX}DarkWindow
  Exch $0
  Push $1
  SetCtlColors $0 E8EEE8 0B100D
  ; Empty theme class names disable light themed painting for standard controls.
  System::Call 'uxtheme::SetWindowTheme(p r0, w " ", w " ")'
  ; GetWindow(GW_CHILD), then walk sibling windows.
  System::Call 'user32::GetWindow(p r0, i 5) p.r1'
  loop_${PREFIX}dark:
    ${If} $1 == 0
      Goto done_${PREFIX}dark
    ${EndIf}
    Push $1
    Call ${PREFIX}DarkWindow
    System::Call 'user32::GetWindow(p r1, i 2) p.r1'
    Goto loop_${PREFIX}dark
  done_${PREFIX}dark:
  Pop $1
  Pop $0
FunctionEnd

Function ${PREFIX}DarkPage
  Push $HWNDPARENT
  Call ${PREFIX}DarkWindow
  ; Windows 10/11 dark titlebar; unsupported builds safely ignore the HRESULT.
  System::Call 'dwmapi::DwmSetWindowAttribute(p $HWNDPARENT, i 20, *i 1, i 4)'
FunctionEnd
!macroend

!insertmacro RapidDarkFunctions ""
!insertmacro RapidDarkFunctions "un."
