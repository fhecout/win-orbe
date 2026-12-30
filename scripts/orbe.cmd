@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0orbe.ps1" %*
exit /b %errorlevel%
