param([ValidateSet(1,2)][int]$Humans=1,[string]$Executable='')
$ErrorActionPreference='Stop'
$root=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$exe=if($Executable){$Executable}else{Join-Path $root 'Builds/MeatYourMaker/MeatYourMaker.exe'}
$hostLog=Join-Path $root "Logs/Ai$Humans.log"
$children=@()
$hostMode=if($Humans -eq 1){'-pvpSolo'}else{'-pvpHost'}
try {
 $hostProcess=Start-Process $exe -ArgumentList "-batchmode -nographics $hostMode -pvpAiTest -pvpHumans $Humans -logFile $hostLog" -WindowStyle Hidden -PassThru
 $children+=$hostProcess
 Start-Sleep -Milliseconds 800
 for($i=1;$i -lt $Humans;$i++){$children+=Start-Process $exe -ArgumentList "-batchmode -nographics -pvpClient -pvpReady -logFile $root/Logs/AiClient$i.log" -WindowStyle Hidden -PassThru}
 if(!$hostProcess.WaitForExit(110000)){throw 'AI test timeout'}
 $log=Get-Content $hostLog -Raw
 if($log -notmatch 'AI TEST PASS' -or $log -match 'Exception:|AI TEST FAIL'){throw "AI gameplay failed: $hostLog"}
 Write-Output "PASS: $Humans human clients plus AI, autonomous pickup, cooking and one completed burger"
} finally {foreach($p in $children){if(!$p.HasExited){Stop-Process -Id $p.Id}}}
