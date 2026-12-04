param([string]$Executable = '', [switch]$Capture)
$ErrorActionPreference='Stop'
$root=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if(!$Executable){$Executable=Join-Path $root 'Builds/MeatYourMaker/MeatYourMaker.exe'}
$logs=Join-Path $root 'Logs'
New-Item $logs -ItemType Directory -Force | Out-Null
$children=@()
$renderFlags=if($Capture){'-screen-fullscreen 0 -screen-width 1280 -screen-height 720 -pvpCapture'}else{'-nographics'}
try {
 $children+=Start-Process $Executable -ArgumentList "-batchmode $renderFlags -pvpHost -pvpMatchSmoke -logFile $logs/MatchHost.log" -WindowStyle Hidden -PassThru
 Start-Sleep -Milliseconds 800
 1..3 | ForEach-Object {$children+=Start-Process $Executable -ArgumentList "-batchmode -nographics -pvpClient -pvpMatchSmoke -logFile $logs/MatchClient$_.log" -WindowStyle Hidden -PassThru}
 foreach($child in $children){if(!$child.WaitForExit(170000)){throw 'Match smoke test timed out'}}
 $files=@('MatchHost.log','MatchClient1.log','MatchClient2.log','MatchClient3.log')
 foreach($file in $files){$text=Get-Content (Join-Path $logs $file) -Raw;if($text -notmatch 'MATCH SMOKE PASS' -or $text -match 'Exception:|MATCH SMOKE FAIL|Concave Mesh Colliders are not supported'){throw "Match failed: $file"}}
 Write-Output 'PASS: four independent processes completed the match and agreed on the winner.'
} finally {foreach($child in $children){if(!$child.HasExited){Stop-Process -Id $child.Id}}}
