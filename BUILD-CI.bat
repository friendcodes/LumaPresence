@echo off
setlocal
cd /d "%~dp0"
set "NETFX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%NETFX%\csc.exe" set "NETFX=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%NETFX%\csc.exe" exit /b 1
if exist build rmdir /s /q build
mkdir build
"%NETFX%\csc.exe" /nologo /noconfig /target:winexe /platform:anycpu /optimize+ /warn:4 /out:"build\LumaPresence.exe" /win32icon:"LumaPresence\Resources\favicon.ico" /reference:"LumaPresence\DiscordRPC.dll" /reference:"%NETFX%\mscorlib.dll" /reference:"%NETFX%\System.dll" /reference:"%NETFX%\System.Core.dll" /reference:"%NETFX%\System.Drawing.dll" /reference:"%NETFX%\System.Windows.Forms.dll" /reference:"%NETFX%\System.Xml.dll" "LumaPresence\*.cs" "LumaPresence\Properties\AssemblyInfo.cs"
if errorlevel 1 exit /b 1
copy /y "LumaPresence\DiscordRPC.dll" "build\DiscordRPC.dll" >nul
copy /y "LumaPresence\Resources\favicon.ico" "build\favicon.ico" >nul
copy /y "app-catalog.json" "build\app-catalog.json" >nul
copy /y "LumaPresence\App.config" "build\LumaPresence.exe.config" >nul
