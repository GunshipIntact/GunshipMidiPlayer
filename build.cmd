@echo off
rem Builds the program into the "portable" folder next to this file.
rem Needs the .NET 10 SDK: https://dotnet.microsoft.com/download/dotnet/10.0
cd /d "%~dp0"
dotnet publish src\GunshipLyreMidiPlayer.WPF -c Release -o portable
if errorlevel 1 (echo. & echo Build failed. & pause & exit /b 1)
echo.
echo Done. The program is portable\GunshipLyreMidiPlayer.exe
start "" "%~dp0portable"
pause
