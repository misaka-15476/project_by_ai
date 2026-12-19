@echo off
setlocal
set "project=%~dp0ChronoEchoUnity"
set "editor1=D:\2022.3.62f3c1\Editor\Unity.exe"
set "editor2=C:\Program Files\Unity\Hub\Editor\2022.3.53f1c1\Editor\Unity.exe"
set "hub=%ProgramFiles%\Unity Hub\Unity Hub.exe"
if not exist "%project%\Assets" goto missing
if exist "%editor1%" (
  start "" "%editor1%" -projectPath "%project%"
  exit /b 0
)
if exist "%editor2%" (
  start "" "%editor2%" -projectPath "%project%"
  exit /b 0
)
if exist "%hub%" (
  start "" "%hub%" -- --projectPath "%project%"
  exit /b 0
)
:missing
echo [ERROR] ChronoEchoUnity or Unity 2022.3 Editor not found.
pause
exit /b 1
