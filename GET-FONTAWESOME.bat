@echo off
setlocal
cd /d "%~dp0"

echo ==============================================
echo  LumaPresence - optional Font Awesome icons
echo ==============================================
echo.
echo The app already uses the icon font built into Windows.
echo This script downloads Font Awesome 6 Free (Solid) instead,
echo which is roughly 400 KB and completely optional.
echo.

set "TARGET=build\Fonts"
if not exist "build" set "TARGET=Fonts"

if not exist "%TARGET%" mkdir "%TARGET%"

set "URL=https://raw.githubusercontent.com/FortAwesome/Font-Awesome/6.x/webfonts/fa-solid-900.ttf"

echo Downloading to %TARGET%\fa-solid-900.ttf ...
powershell -NoProfile -Command "[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12; try { Invoke-WebRequest -Uri '%URL%' -OutFile '%TARGET%\fa-solid-900.ttf' -UseBasicParsing; exit 0 } catch { exit 1 }"

if errorlevel 1 (
  echo.
  echo Download failed. You can grab the file by hand from:
  echo   https://fontawesome.com/download
  echo and place fa-solid-900.ttf in a folder called Fonts next to LumaPresence.exe.
  echo.
  pause
  exit /b 1
)

echo.
echo Done. Restart LumaPresence and it will pick the font up automatically.
echo Help, Something is wrong, Run a quick check will confirm which font is in use.
echo.
pause
