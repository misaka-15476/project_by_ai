param(
 [Parameter(Mandatory=$true,Position=0)][ValidateSet('map','enemy')]$Type,
 [Parameter(Mandatory=$true,Position=1)][ValidatePattern('^[a-zA-Z0-9-]+$')]$Id,
 [string]$Unity='D:/2022.3.62f3c1/Editor/Unity.exe',
 [switch]$ReuseBuild
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$project="$root/ChronoEchoUnity"
$folder=if($Type -eq 'map'){'Maps'}else{'Enemies'}
$Type=$Type.ToLowerInvariant()
$names=Get-ChildItem "$project/Assets/Scripts/Core/$folder" -Directory
if($names.Name -cnotcontains $Id){throw "Unknown module $Id (case sensitive)"}
$out="$root/Playtests"
$runtime="$out/Runtime"
$target="$out/$Type/$Id"
New-Item -ItemType Directory -Force -Path $runtime,$target | Out-Null
if(!$ReuseBuild){
 $env:CHRONO_BUILD_PATH="$runtime/CHRONO-ECHO.exe"
 $env:CHRONO_USE_CURRENT_SCENE='1'
 $log="$out/$Type-$Id.log"
 $run=Start-Process -FilePath $Unity -WindowStyle Hidden -Wait -PassThru -ArgumentList "-batchmode -quit -nographics -projectPath ""$project"" -executeMethod ChronoEcho.Editor.ChronoEchoSceneBuilder.BuildWindowsStandalone -logFile ""$log"""
 if($run.ExitCode -ne 0){throw "Unity build failed. Close the editor and check $log"}
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip="$out/$Type-$Id.zip"
$files=@('CHRONO-ECHO.exe','CHRONO-ECHO_Data','UnityPlayer.dll','MonoBleedingEdge','UnityCrashHandler64.exe')
$stage="$target/"+[Guid]::NewGuid().ToString('N')
New-Item -ItemType Directory -Path $stage | Out-Null
foreach($item in $files){
 Copy-Item -LiteralPath "$runtime/$item" -Destination $stage -Recurse
}
Set-Content -LiteralPath "$stage/CHRONO-ECHO_Data/module.txt" -Value "$Type$([char]58)$Id" -Encoding ascii
# All selectors use this exact build. Only the preview marker changes.
foreach($kind in @('map','enemy')){
 $lib=if($kind -eq 'map'){'Maps'}else{'Enemies'}
 foreach($dir in Get-ChildItem "$project/Assets/Scripts/Core/$lib" -Directory){
  $name=$dir.Name
  $lines=@('@echo off','cd /d "%~dp0"',('> "CHRONO-ECHO_Data\module.txt" echo '+$kind+':'+$name),'start "" "CHRONO-ECHO.exe"')
  Set-Content -LiteralPath "$stage/$kind-$name.cmd" -Value $lines -Encoding ascii
 }
}
$temp="$stage.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$temp,[IO.Compression.CompressionLevel]::Fastest,$false)
Move-Item -LiteralPath $temp -Destination $zip -Force
Write-Output "Run $stage/CHRONO-ECHO.exe"
Write-Output "Send $zip"
