@echo off
setlocal enabledelayedexpansion
rem ===================================================================
rem  LumaPresence - build without installing anything
rem  Uses the C# compiler that already ships inside Windows.
rem  Developed by kitazilla.
rem ===================================================================

cd /d "%~dp0"

set "NETFX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%NETFX%\csc.exe" set "NETFX=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"

if not exist "%NETFX%\csc.exe" (
    echo.
    echo   Could not find the built-in C# compiler at:
    echo   %NETFX%\csc.exe
    echo.
    echo   This normally exists on every Windows 10 and Windows 11 machine.
    echo   Turn on .NET Framework 3.5/4.8 in "Windows Features" and try again.
    echo.
    pause
    exit /b 1
)

echo.
echo   Compiler: %NETFX%\csc.exe
echo   Building LumaPresence...
echo.

if exist "build" rmdir /s /q "build"
mkdir "build"

"%NETFX%\csc.exe" /nologo /noconfig /target:winexe /platform:anycpu /optimize+ /warn:2 ^
 /out:"build\LumaPresence.exe" ^
 /win32icon:"LumaPresence\Resources\favicon.ico" ^
 /reference:"LumaPresence\DiscordRPC.dll" ^
 /reference:"%NETFX%\mscorlib.dll" ^
 /reference:"%NETFX%\System.dll" ^
 /reference:"%NETFX%\System.Core.dll" ^
 /reference:"%NETFX%\System.Drawing.dll" ^
 /reference:"%NETFX%\System.Windows.Forms.dll" ^
 /reference:"%NETFX%\System.Xml.dll" ^
 "LumaPresence\*.cs" "LumaPresence\Properties\AssemblyInfo.cs"

if errorlevel 1 (
    echo.
    echo   BUILD FAILED - see the errors listed above.
    echo.
    pause
    exit /b 1
)

copy /y "LumaPresence\DiscordRPC.dll" "build\DiscordRPC.dll" >nul
copy /y "LumaPresence\Resources\favicon.ico" "build\favicon.ico" >nul
copy /y "update-config.json" "build\update-config.json" >nul
copy /y "LumaPresence\App.config" "build\LumaPresence.exe.config" >nul

echo.
echo   ============================================
echo    BUILD SUCCEEDED
echo.
echo    Your app:  %CD%\build\LumaPresence.exe
echo.
echo    Keep LumaPresence.exe, DiscordRPC.dll and
echo    favicon.ico together in the same folder.
echo   ============================================
echo.

choice /c YN /n /m "   Run LumaPresence now? [Y/N] "
if errorlevel 2 goto :end
start "" "build\LumaPresence.exe"

:end
endlocal
