@echo off
rem Runs playup.ps1 even when the execution policy blocks scripts.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0playup.ps1" %*
exit /b %ERRORLEVEL%
