@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0../../../../../../tools/Build-Module.ps1" map sluice-run
pause
