@echo off
setlocal
cd /d "%~dp0"
echo [1/3] Web Vitest
call npm test
set "web=%errorlevel%"
echo [2/3] Unity ChronoEcho.Core NUnit
dotnet test "ChronoEchoUnity\DotNetTests\ChronoEcho.Core.Tests.csproj" --no-restore
set "core=%errorlevel%"
echo [3/3] Python Atlas Slicer Self-Test
python "tools\slice_atlases.py" --self-test
set "atlas=%errorlevel%"
echo Result (0=PASS): Web=%web% Core=%core% Atlas=%atlas%
pause
if "%web%:%core%:%atlas%"=="0:0:0" exit /b 0
exit /b 1
