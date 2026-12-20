@echo off
rem Installs Node.js and npm. Runs install-node.ps1 with the arguments given, e.g.:
rem   scripts\install-node.cmd
rem   scripts\install-node.cmd -Major 22
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0install-node.ps1" %*
set EXITCODE=%ERRORLEVEL%
rem Keep the window open when started by double-clicking in Explorer.
echo %CMDCMDLINE% | find /i "%~0" >nul && pause
exit /b %EXITCODE%
