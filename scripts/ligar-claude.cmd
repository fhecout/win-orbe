@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0ligar-claude.ps1" %*
pause
