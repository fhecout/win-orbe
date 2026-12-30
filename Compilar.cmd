@echo off
rem Precisa do .NET SDK 8 ou mais novo: https://dotnet.microsoft.com/download
where dotnet >nul 2>nul || (echo Instale o .NET SDK: https://dotnet.microsoft.com/download & pause & exit /b 1)
dotnet build "%~dp0src\WinOrbe.csproj" -c Release || (pause & exit /b 1)
copy /y "%~dp0src\bin\Release\net48\WinOrbe.exe" "%~dp0app\" >nul
copy /y "%~dp0src\bin\Release\net48\WinOrbe.exe.config" "%~dp0app\" >nul
echo Pronto. Agora abra o Instalar.cmd.
pause
