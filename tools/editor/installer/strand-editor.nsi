; Strand Editor installer for Windows (NSIS 3, Unicode). Installs for the current user, no admin rights:
; the program, its players and the Basics demo in %LOCALAPPDATA%\Programs\Strand Editor, a Start menu
; entry, an optional desktop shortcut, and an uninstaller listed in Apps.
;
;   makensis -DVERSION=0.2.0-preview.1 -DSRC=<absolute folder with strand-editor.exe, players/, demo/> -DOUT=<absolute setup.exe> strand-editor.nsi
; (makensis runs from this folder, so paths are absolute or relative to it.)

!ifndef VERSION
  !error "Pass -DVERSION=..."
!endif
!ifndef SRC
  !error "Pass -DSRC=<folder>"
!endif
!ifndef OUT
  !define OUT "strand-editor-${VERSION}-win-x64-setup.exe"
!endif

; Source paths: makensis on Windows wants backslashes, on Linux forward slashes.
!ifdef NSIS_WIN32_MAKENSIS
  !define S "\"
!else
  !define S "/"
!endif

Unicode true
ManifestDPIAware true
SetCompressor /SOLID lzma
RequestExecutionLevel user

!define NAME "Strand Editor"
!define PUBLISHER "Helix Studios"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\StrandEditor"

Name "${NAME}"
OutFile "${OUT}"
InstallDir "$LOCALAPPDATA\Programs\${NAME}"
InstallDirRegKey HKCU "Software\Helix Studios\Strand Editor" "InstallDir"
BrandingText "${NAME} ${VERSION}"

!include "MUI2.nsh"
!define MUI_ICON "..${S}assets${S}app${S}icon.ico"
!define MUI_UNICON "..${S}assets${S}app${S}icon.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_TEXT "Open the Basics demo"
!define MUI_FINISHPAGE_RUN_FUNCTION OpenDemo

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Spanish"

VIProductVersion "0.0.0.0"
VIAddVersionKey /LANG=${LANG_ENGLISH} "ProductName" "${NAME}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "CompanyName" "${PUBLISHER}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "FileDescription" "${NAME} setup"
VIAddVersionKey /LANG=${LANG_ENGLISH} "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "LegalCopyright" "MIT or Apache-2.0"

Function OpenDemo
  ExecShell "" "$INSTDIR\strand-editor.exe" '"$INSTDIR\demo\basics.scene.json"'
FunctionEnd

Section "${NAME}" SecMain
  SectionIn RO
  SetOutPath "$INSTDIR"
  File "${SRC}${S}strand-editor.exe"
  ; The icon on its own too, for shortcuts and Apps (an exe cross-built without resources has none).
  File "/oname=strand-editor.ico" "..${S}assets${S}app${S}icon.ico"
  SetOutPath "$INSTDIR\players"
  File /nonfatal /r "${SRC}${S}players${S}*.*"
  SetOutPath "$INSTDIR\demo"
  File /r "${SRC}${S}demo${S}*.*"
  SetOutPath "$INSTDIR"

  CreateDirectory "$SMPROGRAMS\${NAME}"
  CreateShortcut "$SMPROGRAMS\${NAME}\${NAME}.lnk" "$INSTDIR\strand-editor.exe" "" "$INSTDIR\strand-editor.ico"
  CreateShortcut "$SMPROGRAMS\${NAME}\Basics demo.lnk" "$INSTDIR\strand-editor.exe" '"$INSTDIR\demo\basics.scene.json"' "$INSTDIR\strand-editor.ico"

  WriteUninstaller "$INSTDIR\uninstall.exe"
  WriteRegStr HKCU "Software\Helix Studios\Strand Editor" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "${NAME}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "Publisher" "${PUBLISHER}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\strand-editor.ico"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "URLInfoAbout" "https://github.com/helix-studios-oss/helix-strand"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegStr HKCU "${UNINSTALL_KEY}" "QuietUninstallString" '"$INSTDIR\uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
SectionEnd

Section "Desktop shortcut" SecDesktop
  CreateShortcut "$DESKTOP\${NAME}.lnk" "$INSTDIR\strand-editor.exe" "" "$INSTDIR\strand-editor.ico"
SectionEnd

Section "Uninstall"
  ; Only what the installer put there: the folder may hold the user's own scenes.
  Delete "$INSTDIR\strand-editor.exe"
  Delete "$INSTDIR\strand-editor.ico"
  Delete "$INSTDIR\uninstall.exe"
  RMDir /r "$INSTDIR\players"
  RMDir /r "$INSTDIR\demo"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\${NAME}\${NAME}.lnk"
  Delete "$SMPROGRAMS\${NAME}\Basics demo.lnk"
  RMDir "$SMPROGRAMS\${NAME}"
  Delete "$DESKTOP\${NAME}.lnk"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  DeleteRegKey HKCU "Software\Helix Studios\Strand Editor"
  DeleteRegKey /ifempty HKCU "Software\Helix Studios"
SectionEnd
