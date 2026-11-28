param([string]$UnityEditor = 'D:/Program Files/Unity 6000.3.10f1/Editor')
$ErrorActionPreference='Stop'
$root=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Push-Location $root
try {
 New-Item -ItemType Directory -Force Temp/PvpTests | Out-Null
 $mono=Join-Path $UnityEditor 'Data/MonoBleedingEdge/bin/mono.exe'
 $compiler=Join-Path $UnityEditor 'Data/MonoBleedingEdge/lib/mono/4.5/csc.exe'
 & $mono $compiler /nologo /out:Temp/PvpTests/Rules.exe Assets/KitchenRumble/Pvp/MatchRules.cs Tests/PvpRules/Program.cs
 if($LASTEXITCODE -ne 0){throw 'Rules compilation failed'}
 & $mono Temp/PvpTests/Rules.exe
 if($LASTEXITCODE -ne 0){throw 'Rules checks failed'}
} finally {Pop-Location}
