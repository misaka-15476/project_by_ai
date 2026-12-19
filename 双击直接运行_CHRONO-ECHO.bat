@echo off
setlocal
cd /d "%~dp0"
for /d %%D in ("%~dp0CHRONO-ECHO_Unity*") do (
  if exist "%%D\v0.2\CHRONO-ECHO.exe" (
    start "" "%%D\v0.2\CHRONO-ECHO.exe" -screen-width 1280 -screen-height 720 -screen-fullscreen 0
    exit /b 0
  )
  if exist "%%D\CHRONO-ECHO.exe" (
    start "" "%%D\CHRONO-ECHO.exe" -screen-width 1280 -screen-height 720 -screen-fullscreen 0
    exit /b 0
  )
)
echo [ERROR] CHRONO-ECHO.exe not found under CHRONO-ECHO_Unity*
echo Please open the Unity project via the Unity launcher and build Windows Standalone.
pause
exit /b 1
