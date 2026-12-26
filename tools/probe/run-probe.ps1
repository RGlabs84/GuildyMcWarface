# run-probe.ps1 : boots the private dedicated-server copy with ONLY the GmwProbe plugin and saves what it writes
# (vanilla donor pieces, their hierarchies, weapon damage) to tools\probe\gmw-probe.txt. Never ships.
#
# ALWAYS through the machine's gate (build the probe first, as its own 4G job):
#   powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 6G gmw-probe <this file>
#
# Same isolation as tools\server-smoke.ps1: the server is mirrored from Steam into
# %USERPROFILE%\valheim-testbed\autotest-guildymcwarface\server-game, saves go under the run's own folder, and
# HKCU\Software\IronGate is exported before and put back after. Exit 0 the probe finished, 1 it did not, 2/3 could not run.
param([int]$Wait = 300)
. "$PSScriptRoot\..\stop-game.ps1"      # Stop-RigGame
$ErrorActionPreference = 'Stop'
$Here = $PSScriptRoot
$LT = (Resolve-Path "$Here\..\..\..\libs-Tools").Path
$Steam = 'C:\Program Files (x86)\Steam\steamapps\common\Valheim dedicated server'
$Base = "$env:USERPROFILE\valheim-testbed\autotest-guildymcwarface"
$Game = "$Base\server-game"
$Pack = "$Base\pack\BepInExPack_Valheim"
$Dll = "$Here\bin\Release\net48\GmwProbe.dll"
$Out = "$Base\probe-" + (Get-Date -Format 'yyyyMMdd-HHmmss')

foreach ($f in @($Dll, "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip", "$Steam\valheim_server.exe")) { if (-not (Test-Path $f)) { Write-Output "probe: missing $f"; exit 2 } }
if (@(Get-Process valheim_server -ErrorAction SilentlyContinue).Count -gt 0) { Write-Output 'probe: a valheim_server is already running: not starting'; exit 3 }

New-Item -ItemType Directory -Force $Out, "$Out\saves" | Out-Null
# 2026-12-14: hard links to one shared read-only game copy (Autotester Standard 2.3, rule 2.2), not a full private copy
. (Join-Path $env:USERPROFILE "WubarrkCODING\ValheimMods\libs-Tools\rig\Sync-LinkedGame.ps1")
$sync = Sync-LinkedGame -Steam $Steam -Game $Game
if (-not $sync.Ok) { Write-Output "probe: copying the server failed ($($sync.Error))"; exit 2 }
if (-not (Test-Path $Pack)) { Expand-Archive "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip" (Split-Path $Pack) -Force }
Copy-Item "$Pack\winhttp.dll", "$Pack\doorstop_config.ini" $Game -Force

$Prof = "$Out\profile"
foreach ($d in 'BepInEx\plugins\GmwProbe', 'BepInEx\patchers', 'BepInEx\config') { New-Item -ItemType Directory -Force "$Prof\$d" | Out-Null }
Copy-Item "$Pack\BepInEx\core" "$Prof\BepInEx\" -Recurse
Copy-Item "$Pack\BepInEx\config\BepInEx.cfg" "$Prof\BepInEx\config\"
Copy-Item $Dll "$Prof\BepInEx\plugins\GmwProbe\"

$RegKey = 'HKCU\Software\IronGate'
cmd /c "reg export `"$RegKey`" `"$Out\registry-before.reg`" /y >nul 2>&1"
$used = @(Get-NetUDPEndpoint -ErrorAction SilentlyContinue | ForEach-Object LocalPort)
$Port = @(2584, 2586, 2588, 2590) | Where-Object { $used -notcontains $_ -and $used -notcontains ($_ + 1) } | Select-Object -First 1
if (-not $Port) { Write-Output 'probe: ports 2584-2591 are all in use'; exit 3 }

$env:SteamAppId = '892970'
$p = Start-Process -FilePath "$Game\valheim_server.exe" -WorkingDirectory $Game -PassThru -WindowStyle Hidden -ArgumentList @(
  '--doorstop-enabled', 'true', '--doorstop-target-assembly', "`"$Prof\BepInEx\core\BepInEx.Preloader.dll`"",
  '-nographics', '-batchmode', '-name', 'GmwProbe', '-port', "$Port", '-world', 'GmwProbe', '-password', 'gmwprobe1234',
  '-public', '0', '-savedir', "`"$Out\saves`"", '-logFile', "`"$Out\console.log`"")
Write-Output "probe: server pid $($p.Id), port $Port, waiting up to ${Wait}s"
$done = $false; $t0 = Get-Date
$leftRig = -1
try {
while (-not $p.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt $Wait) {
  Start-Sleep -Seconds 4
  # Test-Path first: with ErrorActionPreference Stop, Select-String on a file that is not there yet ends the script
  # (and with it the gate's job, which kills the server before the registry is put back).
  if ((Test-Path "$Prof\BepInEx\gmw-probe.txt") -and (Select-String -Path "$Prof\BepInEx\gmw-probe.txt" -Pattern '^PROBE DONE' -Quiet)) { $done = $true; break }
}
}
finally { $leftRig = Stop-RigGame $p $Game }
Remove-Item Env:\SteamAppId -ErrorAction SilentlyContinue
cmd /c "reg export `"$RegKey`" `"$Out\registry-after.reg`" /y >nul 2>&1"
$regDiff = @(Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-after.reg"))
if ($regDiff.Count -gt 0) { cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"; cmd /c "reg import `"$Out\registry-before.reg`" >nul 2>&1" }

if (Test-Path "$Prof\BepInEx\gmw-probe.txt") { Copy-Item "$Prof\BepInEx\gmw-probe.txt" "$Here\gmw-probe.txt" -Force }
Write-Output ("{0}  no Valheim process from this rig's own game folder is left running when the run ends ($leftRig left)" -f $(if ($leftRig -eq 0) { "PASS" } else { "FAIL" }))
if ($leftRig -ne 0) { $done = $false }
Write-Output "probe: done=$done after ~$([int]((Get-Date) - $t0).TotalSeconds) s; copy at $Here\gmw-probe.txt; all output: $Out"
exit $(if ($done) { 0 } else { 1 })
