# run-join.ps1 [-Zip PATH] [-Only LETTERS] [-Timeout SEC] [-Wait SEC]
#
# One CLIENT joins a private DEDICATED SERVER, both with GuildyMcWarface (written 2026-12-07: the release gate's
# multiplayer step, and DESIGN.md B2 "installed on the server and every player", B13 "the server's numbers").
#
#   1. boots the private dedicated-server copy (as tools\server-smoke.ps1 does) with the mod and THREE SETTINGS THAT ARE
#      NOT THE DEFAULTS (OutpostRadius 17, the standard's Health 12345, the palisade wall's HealthMultiplier 2);
#   2. runs tools\gmw-autotest\run-autotest.ps1 -Join: the real client, windowed, joins it by address with the password,
#      builds every piece ON THE SERVER, uses them, and checks that the server's three values rule its game (phase N);
#   3. stops the server and reads its log: the client was let in, the server read its config, no error names the mod.
#
# -Zip: install the mod on BOTH from a packed release zip (its plugins\ folder), the way a mod manager would lay it out.
# What one client cannot show: a second player's screen, and a player WITHOUT the mod being refused.
#
# It is ONE HEAVY JOB holding a server and a client: through the gate, and only on the owner's go (it takes the screen):
#   $env:HEAVY_MARGIN_GB = 4; powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 8G gmw-join powershell -NoProfile -ExecutionPolicy Bypass -File <this file>
# Never touches the Steam installs, a Gale profile or a real save (see run-autotest.ps1 and server-smoke.ps1).
# Exit: 0 PASS, 1 FAIL, 4 NOT ASSESSED, 2 or 3 could not run.
param([string]$Zip = "", [string]$Only = "PGCFTJN", [int]$Timeout = 1500, [int]$Wait = 300)
$ErrorActionPreference = 'Stop'
$Here = $PSScriptRoot
$Mod = (Resolve-Path "$Here\..\..").Path
$LT = (Resolve-Path "$Mod\..\libs-Tools").Path
$Steam = 'C:\Program Files (x86)\Steam\steamapps\common\Valheim dedicated server'
$Base = "$env:USERPROFILE\valheim-testbed\autotest-guildymcwarface"
$Game = "$Base\server-game"
$Pack = "$Base\pack\BepInExPack_Valheim"
$Dll = "$Mod\bin\Release\net48\GuildyMcWarface.dll"
$Bundle = "$Mod\HexiumDist\plugins\guildymcwarface_kit"
$Out = "$Base\join-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
$Version = (Select-String "$Mod\src\Plugin.cs" -Pattern 'PluginVersion = "([^"]+)"').Matches[0].Groups[1].Value
$Password = 'gmwjoin4711'
$Radius = 17; $StandardHealth = 12345; $WallMultiplier = 2       # the server's values; none is a default

$need = @("$LT\denikson-BepInExPack_Valheim-5.4.2360.zip", "$Steam\valheim_server.exe", "$Here\run-autotest.ps1")
if ($Zip) { $need += $Zip } else { $need += $Dll; $need += $Bundle }
foreach ($f in $need) { if (-not (Test-Path $f)) { Write-Output "join: missing $f"; exit 2 } }
if (@(Get-Process valheim, valheim_server -ErrorAction SilentlyContinue).Count -gt 0) { Write-Output 'join: a Valheim client or server is already running: not starting'; exit 3 }

New-Item -ItemType Directory -Force $Out, "$Out\saves" | Out-Null
# 2026-12-14: hard links to one shared read-only game copy (Autotester Standard 2.3, rule 2.2), not a full private copy
. (Join-Path $env:USERPROFILE "WubarrkCODING\ValheimMods\libs-Tools\rig\Sync-LinkedGame.ps1")
$sync = Sync-LinkedGame -Steam $Steam -Game $Game
if (-not $sync.Ok) { Write-Output "join: copying the server failed ($($sync.Error))"; exit 2 }
if (-not (Test-Path $Pack)) { Expand-Archive "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip" (Split-Path $Pack) -Force }
Copy-Item "$Pack\winhttp.dll", "$Pack\doorstop_config.ini" $Game -Force

$Prof = "$Out\profile"
$plug = "$Prof\BepInEx\plugins\Wubarrk-GuildyMcWarface"
foreach ($d in 'BepInEx\plugins\Wubarrk-GuildyMcWarface', 'BepInEx\patchers', 'BepInEx\config') { New-Item -ItemType Directory -Force "$Prof\$d" | Out-Null }
Copy-Item "$Pack\BepInEx\core" "$Prof\BepInEx\" -Recurse
Copy-Item "$Pack\BepInEx\config\BepInEx.cfg" "$Prof\BepInEx\config\"
if ($Zip) { Expand-Archive $Zip "$Out\pkg" -Force; Copy-Item "$Out\pkg\plugins\*" $plug -Force }
else { Copy-Item $Dll, "$Mod\bin\Release\net48\GuildyMcWarface.pdb", $Bundle $plug }
$serverDll = (Get-FileHash "$plug\GuildyMcWarface.dll").Hash.ToLower()
# the server's own settings: BepInEx reads these three and writes the rest of the file with defaults
$cfg = "$Prof\BepInEx\config\wubarrk.guildymcwarface.cfg"
[IO.File]::WriteAllText($cfg, "[2 - Outpost Standard]`r`nHealth = $StandardHealth`r`nOutpostRadius = $Radius`r`n`r`n[3 - Palisade Wall]`r`nHealthMultiplier = $WallMultiplier`r`n", (New-Object System.Text.UTF8Encoding($false)))

$RegKey = 'HKCU\Software\IronGate'
cmd /c "reg export `"$RegKey`" `"$Out\registry-before.reg`" /y >nul 2>&1"
$used = @(Get-NetUDPEndpoint -ErrorAction SilentlyContinue | ForEach-Object LocalPort)
$Port = @(2604, 2606, 2608, 2610) | Where-Object { $used -notcontains $_ -and $used -notcontains ($_ + 1) } | Select-Object -First 1
if (-not $Port) { Write-Output 'join: ports 2604-2611 are all in use'; exit 3 }
"date $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss'); GuildyMcWarface $Version; server DLL sha256 $serverDll ($(if ($Zip) { "from the package $Zip" } else { 'from bin\Release' })); port $Port; server settings: OutpostRadius $Radius, standard Health $StandardHealth, wall HealthMultiplier $WallMultiplier" | Tee-Object "$Out\run-info.txt"

$log = "$Prof\BepInEx\LogOutput.log"
$server = $null; $clientExit = 2; $clientOut = @(); $ready = $false
. "$PSScriptRoot\..\stop-game.ps1"      # Stop-RigGame
$leftRig = -1
try {
    $env:SteamAppId = '892970'
    $server = Start-Process -FilePath "$Game\valheim_server.exe" -WorkingDirectory $Game -PassThru -WindowStyle Hidden -ArgumentList @(
        '--doorstop-enabled', 'true', '--doorstop-target-assembly', "`"$Prof\BepInEx\core\BepInEx.Preloader.dll`"",
        '-nographics', '-batchmode', '-name', 'GmwJoinRig', '-port', "$Port", '-world', 'GmwJoin', '-password', $Password,
        '-public', '0', '-savedir', "`"$Out\saves`"", '-logFile', "`"$Out\console.log`"")
    Remove-Item Env:\SteamAppId -ErrorAction SilentlyContinue
    Write-Output "join: server pid $($server.Id), port $Port, waiting up to ${Wait}s for it"
    $t0 = Get-Date
    while (-not $server.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt $Wait) {
        Start-Sleep -Seconds 5
        if ((Test-Path "$Out\console.log") -and (Select-String -Path "$Out\console.log" -Pattern 'Game server connected|Opened Steam server' -Quiet)) { $ready = $true; break }
    }
    if ($ready) {
        Write-Output "join: server up after ~$([int]((Get-Date) - $t0).TotalSeconds) s; starting the client"
        Start-Sleep -Seconds 10
        $clientArgs = @{ Join = "127.0.0.1:$Port"; Password = $Password; Only = $Only; Timeout = $Timeout; Expect = "radius=$Radius;standard=$StandardHealth;wall=$WallMultiplier" }
        if ($Zip) { $clientArgs.Zip = $Zip }
        # its own process: run-autotest.ps1 ends with exit, and its try/finally must run whole
        $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "$Here\run-autotest.ps1") + ($clientArgs.GetEnumerator() | ForEach-Object { "-$($_.Key)"; "$($_.Value)" })
        $clientOut = & powershell @argList 2>&1
        $clientExit = $LASTEXITCODE
        $clientOut | Set-Content "$Out\client-output.txt" -Encoding utf8
    } else { Write-Output "join: the server never came up within ${Wait}s" }
}
finally {
    $ErrorActionPreference = 'Continue'
    $serverLived = $server -and -not $server.HasExited
    $leftRig = Stop-RigGame $server $Game      # the server, then anything else from this rig's server folder (60 s each)
    Remove-Item Env:\SteamAppId -ErrorAction SilentlyContinue
    cmd /c "reg export `"$RegKey`" `"$Out\registry-after.reg`" /y >nul 2>&1"
    $regDiff = @(Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-after.reg"))
    if ($regDiff.Count -gt 0) { cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"; cmd /c "reg import `"$Out\registry-before.reg`" >nul 2>&1" }
    cmd /c "reg export `"$RegKey`" `"$Out\registry-restored.reg`" /y >nul 2>&1"
}
$regRestored = -not (Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-restored.reg"))

# ---- what the SERVER saw ----------------------------------------------------------------------------------------------
$L = if (Test-Path $log) { Get-Content $log -Encoding utf8 } else { @() }
$C = if (Test-Path "$Out\console.log") { Get-Content "$Out\console.log" -Encoding utf8 } else { @() }
$nMod = @($L | Where-Object { $_ -match "GuildyMcWarface v$([regex]::Escape($Version)) loaded successfully" }).Count
$stdLine = @($L | Where-Object { $_ -match "GuildyMcWarface: OP_Standard: health $StandardHealth \(" }).Count
$wallLine = @($L | Where-Object { $_ -match "GuildyMcWarface: OP_PalisadeWall: health (\d+)" } | ForEach-Object { [regex]::Match($_, 'OP_PalisadeWall: health (\d+) \(vanilla stake_wall (\d+)\)') } | Where-Object { $_.Success -and [int]$_.Groups[1].Value -eq [int]$_.Groups[2].Value * $WallMultiplier }).Count
$letIn = @(($L + $C) | Where-Object { $_ -match 'Got character ZDOID from|Got handshake from client|New peer connected' })
$refused = @(($L + $C) | Where-Object { $_ -match 'incompatible version|wrong password|Peer .* has wrong|ErrorVersion|kicked|Disconnecting .* version' })
$errs = @($L | Where-Object { $_ -match '\[(Error|Fatal)|Exception|NullReference' -and $_ -match 'GuildyMcWarface' })
$allErrs = @($L | Where-Object { $_ -match '\[(Error|Fatal)|Exception|NullReference' })

Write-Output ''
Write-Output '==== the client''s own report'
$clientOut | Where-Object { "$_" -match '^(PASS|FAIL|SKIP|INFO)\s|VERDICT|not assessed|error line|all output|REFUSING|missing|rebuild' } | ForEach-Object { "$_" }
$clientRun = if (Test-Path "$Base\last-run.txt") { (Get-Content "$Base\last-run.txt" -Raw).Trim() } else { '' }
$clientDll = if ($clientRun -and (Test-Path "$clientRun\dll.sha256")) { @(Get-Content "$clientRun\dll.sha256" | Where-Object { $_ -match 'GuildyMcWarface\.dll' } | ForEach-Object { ($_ -split '\s+')[0].ToLower() }) | Select-Object -First 1 } else { '' }
$nPass = @($clientOut | Where-Object { "$_" -match '^PASS\s+N\s+N[1-4]' }).Count

Write-Output ''
Write-Output '==== the server''s side'
$checks = @(
    @("the client's own run: exit $clientExit (0 PASS, 1 FAIL, 4 NOT ASSESSED)", ($clientExit -eq 0)),
    @("phase N on the client: $nPass of 4 checks passed (client of the server; the server's settings in use; the server's health on new pieces; everything built still stands)", ($nPass -eq 4)),
    @("the server ran GuildyMcWarface $Version and stayed up until it was stopped", ($nMod -eq 1 -and $serverLived)),
    @("the server and the client ran the same DLL ($($serverDll.Substring(0,16)) and $(if ($clientDll) { $clientDll.Substring(0,16) } else { 'unknown' }))", ($clientDll -and $clientDll -eq $serverDll)),
    @("the server read its own settings: the standard at $StandardHealth health, the wall at $WallMultiplier x the stake wall", ($stdLine -ge 1 -and $wallLine -ge 1)),
    @("the server let the client in ($($letIn.Count) line(s): $(($letIn | Select-Object -First 1) -replace '^.*?: ', ''))", ($letIn.Count -ge 1)),
    @("the server refused nobody for a version or password ($($refused.Count) line(s))", ($refused.Count -eq 0)),
    @("0 error / exception lines naming GuildyMcWarface in the server's log ($($errs.Count); $($allErrs.Count - $errs.Count) other)", ($errs.Count -eq 0)),
    @("no Valheim process from this rig's server folder is left running when the run ends ($leftRig left)", ($leftRig -eq 0)),
    @("registry $RegKey exactly as before", $regRestored)
)
# FAIL > NOT ASSESSED > PASS. A client run that could not start or was not assessed is not a failure of the mod: its own
# line (the first check) then counts as not assessed, and every other check still counts.
$notRun = (-not $ready) -or ($clientExit -ge 2)
$nf = 0; $i = 0
foreach ($c in $checks) {
    $word = if ($c[1]) { 'PASS' } elseif ($notRun -and $i -lt 2) { 'N/A ' } else { $nf++; 'FAIL' }
    Write-Output ("{0}  {1}" -f $word, $c[0]); $i++
}
$why = ''
if (-not $ready) { $why = "the server never came up within ${Wait}s" }
elseif ($clientExit -eq 4) { $why = 'the client''s run was NOT ASSESSED (see its report)' }
elseif ($clientExit -ge 2) { $why = "the client could not run (exit $clientExit)" }
$v = if ($nf -gt 0) { 'FAIL' } elseif ($why) { 'NOT ASSESSED' } else { 'PASS' }
Write-Output "==== VERDICT: $v  ($nf failed of $($checks.Count) checks on the join; the client's own counts are in its report above)"
if ($why) { Write-Output "     not assessed because: $why" }
Write-Output '     note: ONE client. Not shown: a second player''s screen, a player without the mod being refused, the world saved and loaded again.'
Write-Output "all output: $Out  (client: $clientRun)"
exit $(switch ($v) { 'PASS' { 0 } 'FAIL' { 1 } default { 4 } })
