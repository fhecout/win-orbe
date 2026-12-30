@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0notch-event.ps1" %*
exit /b %errorlevel%
