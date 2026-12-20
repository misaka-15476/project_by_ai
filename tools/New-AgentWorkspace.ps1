param(
 [Parameter(Mandatory=$true,Position=0)][ValidateSet('map','enemy')]$Type,
 [Parameter(Mandatory=$true,Position=1)][ValidatePattern('^[a-zA-Z0-9-]+$')]$Id,
 [string]$Base='codex/parallel-kit'
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$Type=$Type.ToLowerInvariant()
$folder=if($Type -eq 'map'){'Maps'}else{'Enemies'}
$relative="ChronoEchoUnity/Assets/Scripts/Core/$folder/$Id/TASK.md"
$target=Join-Path (Split-Path $root -Parent) "agent-$Type-$Id"
if(Test-Path -LiteralPath $target){throw "Already exists: $target"}
git -C $root cat-file -e "$Base`:$relative"
if($LASTEXITCODE -ne 0){throw 'Check module name, case and base commit'}
git -C $root worktree add -b "codex/$Type-$Id" "$target" "$Base"
if($LASTEXITCODE -ne 0){throw "Worktree creation failed"}
Write-Output "Open $target"
Write-Output "Read $target/docs/AGENT_KIT.md and $target/$relative"
