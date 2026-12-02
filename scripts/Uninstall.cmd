@echo off
rem Installed copy used by Settings > Apps > IDEA Unstuck > Uninstall.
rem It runs setup from a temporary copy, because the uninstall deletes this folder.
rem The copy goes in a new folder under Windows\Temp, not the user's TEMP, so no
rem program running as that user can swap the script before it runs as administrator.
setlocal
fltmc >nul 2>&1
if errorlevel 1 (
  set "SELF=%~f0"
  "%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -Command "try { Start-Process -FilePath $env:SELF -Verb RunAs -ErrorAction Stop } catch { exit 5 }"
  exit /b 0
)
set "TMPDIR=%SystemRoot%\Temp\IdeaUnstuckSetup-%RANDOM%%RANDOM%%RANDOM%"
mkdir "%TMPDIR%" || (echo FAIL: could not make a private temporary folder. & pause & exit /b 1)
set "TMPSETUP=%TMPDIR%\Setup.ps1"
copy /y "%~dp0Setup.ps1" "%TMPSETUP%" >nul || (echo FAIL: could not copy the uninstaller. & rd /s /q "%TMPDIR%" & pause & exit /b 1)
cd /d "%TMPDIR%"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%TMPSETUP%" -Mode Uninstall
set "RESULT=%errorlevel%"
cd /d "%SystemRoot%\Temp"
rd /s /q "%TMPDIR%" >nul 2>&1
pause
exit /b %RESULT%
