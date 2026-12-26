# server-smoke.ps1 [-Wait SEC] : headless dedicated-server smoke for GuildyMcWarface on WINDOWS (9L checks included).
# Adapted from AwayFromHome's tools/server-smoke.ps1 (itself DvergrAllies', BlightedHeart's).
#
# ALWAYS through the machine's gate:
#   powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 6G gmw-server <this file>
#
# Boots a private copy of the dedicated server (%USERPROFILE%\valheim-testbed\autotest-guildymcwarface\server-game) with
# BepInEx 5.4.2360 + GuildyMcWarface (bin/ and the bundle from HexiumDist/plugins), a fresh world and GMW_SELFTEST=1, waits
# for the world, then for the plugin's self-test to finish (every prefab resolves; a live instance of every piece wakes;
# the weapon rack's server half (0.3.0: put, take, reach, kind, wards); the outpost colour of B16.1 as the server resolves it: near, far, nearest, recoloured, removed; then the capture rule's side of a
# standard the SERVER authored: it wakes with the configured health and shows OP_tint, who may paint it, its hover lines), and stops it (a hidden Windows server cannot be sent Ctrl+C: it is killed; the shutdown save is not checked).
# 9L: a Swedish translation override (one real key, one unknown) and a broken French file: the override must load, the
# broken file only warn. The registry (HKCU\Software\IronGate) is exported before and put back after.
# Exit 0 PASS, 1 FAIL, 4 NOT ASSESSED, 2/3 could not run.
# 0.3.0: -Dll tests another copy of the DLL (the chain's staged one, HexiumDist\plugins); -Also installs other mods beside it for a
# joint run (a package .zip, its plugins\*.dll taken, or a .dll), each read only. With -Also, one more check: the weapon rack found
# TerroritySmellatory's territory rule in the running server (the binding; what the rule then decides is NOT ASSESSED here).
param([int]$Wait = 300, [string]$Dll = '', [string[]]$Also = @())
. "$PSScriptRoot\stop-game.ps1"      # Stop-RigGame: never return while a game this rig started is alive
$ErrorActionPreference = 'Stop'
$Mod = (Resolve-Path "$PSScriptRoot\..").Path
$LT = (Resolve-Path "$Mod\..\libs-Tools").Path
$Steam = 'C:\Program Files (x86)\Steam\steamapps\common\Valheim dedicated server'
$Base = "$env:USERPROFILE\valheim-testbed\autotest-guildymcwarface"
$Game = "$Base\server-game"
$Pack = "$Base\pack\BepInExPack_Valheim"
if (-not $Dll) { $Dll = "$Mod\bin\Release\net48\GuildyMcWarface.dll" }
$Pdb = [IO.Path]::ChangeExtension($Dll, ".pdb")
$Bundle = "$Mod\HexiumDist\plugins\guildymcwarface_kit"
$Out = "$Base\server-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
$Version = (Select-String "$Mod\src\Plugin.cs" -Pattern 'PluginVersion = "([^"]+)"').Matches[0].Groups[1].Value
# only the English dictionary's own lines ({ "gmw_key", "text" }, one per line)
$Tokens = ([regex]::Matches((Get-Content "$Mod\src\GmwLocalization.cs" -Raw -Encoding utf8), '(?m)^\s*\{\s*"gmw_\w+",\s*"')).Count
$Pieces = ([regex]::Matches((Get-Content "$Mod\src\Kit.cs" -Raw -Encoding utf8), 'new PieceDef \{ Prefab = "')).Count
# the patch classes the plugin applies (Plugin.PatchTypes), and the outpost-colour and capture-rule checks the self-test runs (SelfTest.OutpostChecks, SelfTest.CaptureChecks)
$PatchClasses = ([regex]::Matches([regex]::Match((Get-Content "$Mod\src\Plugin.cs" -Raw -Encoding utf8), '(?s)PatchTypes\s*=\s*\{(.*?)\};').Groups[1].Value, 'typeof\(')).Count
$OutpostChecks = @([regex]::Matches([regex]::Match((Get-Content "$Mod\src\SelfTest.cs" -Raw -Encoding utf8), '(?s)OutpostChecks\s*=\s*\{(.*?)\};').Groups[1].Value, '"([\w-]+)"') | ForEach-Object { $_.Groups[1].Value })
$CaptureChecks = @([regex]::Matches([regex]::Match((Get-Content "$Mod\src\SelfTest.cs" -Raw -Encoding utf8), '(?s)CaptureChecks\s*=\s*\{(.*?)\};').Groups[1].Value, '"([\w-]+)"') | ForEach-Object { $_.Groups[1].Value })
$RackChecks = @([regex]::Matches([regex]::Match((Get-Content "$Mod\src\SelfTest.cs" -Raw -Encoding utf8), '(?s)RackChecks\s*=\s*\{(.*?)\};').Groups[1].Value, '"([\w-]+)"') | ForEach-Object { $_.Groups[1].Value })

foreach ($f in @($Dll, $Bundle, "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip", "$Steam\valheim_server.exe")) { if (-not (Test-Path $f)) { Write-Output "smoke: missing $f"; exit 2 } }
$newer = @(Get-ChildItem "$Mod\src", "$Mod\Translations" -Include *.cs, *.json -Recurse -File | Where-Object { $_.LastWriteTime -gt (Get-Item $Dll).LastWriteTime })
if ($newer.Count) { Write-Output "smoke: $($newer[0].Name) is newer than the DLL - rebuild first"; exit 2 }
# GmwFit.cs is the fit TEST (it reads the tents, it puts nothing in the bundle): changing it does not make the bundle stale
$newerArt = @(Get-ChildItem "$Mod\Unity\Assets\Editor\*.cs", "$Mod\art\export\*.fbx", "$Mod\art\textures\op_*.png" -File | Where-Object { $_.Name -ne 'GmwFit.cs' -and $_.LastWriteTime -gt (Get-Item $Bundle).LastWriteTime })
if ($newerArt.Count) { Write-Output "smoke: $($newerArt[0].Name) is newer than the bundle - run tools\unity-build.ps1 first"; exit 2 }
if (@(Get-Process valheim_server -ErrorAction SilentlyContinue).Count -gt 0) { Write-Output 'smoke: a valheim_server is already running: not starting'; exit 3 }

New-Item -ItemType Directory -Force $Out, "$Out\saves" | Out-Null
# 2026-12-14: hard links to one shared read-only game copy (Autotester Standard 2.3, rule 2.2), not a full private copy
. (Join-Path $env:USERPROFILE "WubarrkCODING\ValheimMods\libs-Tools\rig\Sync-LinkedGame.ps1")
$sync = Sync-LinkedGame -Steam $Steam -Game $Game
if (-not $sync.Ok) { Write-Output "smoke: copying the server failed ($($sync.Error))"; exit 2 }
if (-not (Test-Path $Pack)) { Expand-Archive "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip" (Split-Path $Pack) -Force }
Copy-Item "$Pack\winhttp.dll", "$Pack\doorstop_config.ini" $Game -Force

$Prof = "$Out\profile"
$plug = "$Prof\BepInEx\plugins\Wubarrk-GuildyMcWarface"
$tr = "$Prof\BepInEx\config\GuildyMcWarface\Translations"
foreach ($d in 'BepInEx\plugins\Wubarrk-GuildyMcWarface', 'BepInEx\patchers', 'BepInEx\config') { New-Item -ItemType Directory -Force "$Prof\$d" | Out-Null }
New-Item -ItemType Directory -Force "$tr\Swedish", "$tr\French" | Out-Null
Copy-Item "$Pack\BepInEx\core" "$Prof\BepInEx\" -Recurse
Copy-Item "$Pack\BepInEx\config\BepInEx.cfg" "$Prof\BepInEx\config\"
Copy-Item $Dll, $Pdb, $Bundle $plug
Write-Output "smoke: GuildyMcWarface DLL sha256 $((Get-FileHash $Dll).Hash.ToLower()) ($Dll)"
$jointNames = @()
foreach ($a in $Also) {
  $jd = "$Prof\BepInEx\plugins\Joint"; New-Item -ItemType Directory -Force $jd | Out-Null
  if ($a -like '*.zip') {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $z = [IO.Compression.ZipFile]::OpenRead($a)
    foreach ($e in $z.Entries | Where-Object { $_.FullName -like 'plugins/*.dll' }) { [IO.Compression.ZipFileExtensions]::ExtractToFile($e, (Join-Path $jd $e.Name), $true); $jointNames += $e.Name }
    $z.Dispose()
  } else { Copy-Item $a $jd; $jointNames += (Split-Path $a -Leaf) }
}
if ($jointNames.Count) { Write-Output "smoke: joint run with $($jointNames -join ', ')" }
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText("$tr\Swedish\test.json", "{ `"gmw_wall_name`": `"Palissadvägg`", `"gmw_not_a_key`": `"x`" }`n", $utf8)
[IO.File]::WriteAllText("$tr\French\broken.json", "{ `"gmw_wall_name`": `"oops", $utf8)

$RegKey = 'HKCU\Software\IronGate'
cmd /c "reg export `"$RegKey`" `"$Out\registry-before.reg`" /y >nul 2>&1"
$used = @(Get-NetUDPEndpoint -ErrorAction SilentlyContinue | ForEach-Object LocalPort)
$Port = @(2594, 2596, 2598, 2600) | Where-Object { $used -notcontains $_ -and $used -notcontains ($_ + 1) } | Select-Object -First 1
if (-not $Port) { Write-Output 'smoke: ports 2594-2601 are all in use'; exit 3 }
"date $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss'); GuildyMcWarface $Version sha256 $((Get-FileHash $Dll).Hash.ToLower()); bundle sha256 $((Get-FileHash $Bundle).Hash.ToLower()); port $Port" | Tee-Object "$Out\run-info.txt"

$log = "$Prof\BepInEx\LogOutput.log"
$env:SteamAppId = '892970'
$env:GMW_SELFTEST = '1'
$p = Start-Process -FilePath "$Game\valheim_server.exe" -WorkingDirectory $Game -PassThru -WindowStyle Hidden -ArgumentList @(
  '--doorstop-enabled', 'true', '--doorstop-target-assembly', "`"$Prof\BepInEx\core\BepInEx.Preloader.dll`"",
  '-nographics', '-batchmode', '-name', 'GmwSmoke', '-port', "$Port", '-world', 'GmwDedi', '-password', 'gmwsmoke1234',
  '-public', '0', '-savedir', "`"$Out\saves`"", '-logFile', "`"$Out\console.log`"")
Write-Output "smoke: server pid $($p.Id), port $Port, waiting up to ${Wait}s"
$ready = $false; $tested = $false; $t0 = Get-Date
$leftRig = -1
try {
while (-not $p.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt $Wait) {
  Start-Sleep -Seconds 5
  # Test-Path first: with ErrorActionPreference Stop, Select-String on a file that is not there yet ends the script
  if (-not $ready -and (Test-Path "$Out\console.log") -and (Select-String -Path "$Out\console.log" -Pattern 'Game server connected|Done generating locations|Opened Steam server' -Quiet)) {
    $ready = $true; Write-Output "smoke: server up after ~$([int]((Get-Date) - $t0).TotalSeconds) s; waiting for the self-test"
  }
  # the capture-rule checks run last, in the same frame as the outpost checks' end line
  if ($ready -and (Test-Path $log) -and (Select-String -Path $log -Pattern 'selftest capture (end|NOT ASSESSED)' -Quiet)) { $tested = $true; Start-Sleep -Seconds 5; break }
}
$exitedEarly = $p.HasExited
}
finally { $leftRig = Stop-RigGame $p $Game }      # waits for the exit, then for anything else from $Game (60 s each)
Remove-Item Env:\SteamAppId -ErrorAction SilentlyContinue
Remove-Item Env:\GMW_SELFTEST -ErrorAction SilentlyContinue
cmd /c "reg export `"$RegKey`" `"$Out\registry-after.reg`" /y >nul 2>&1"
$regDiff = @(Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-after.reg") | ForEach-Object { $_.InputObject })
$regKeys = @($regDiff | Where-Object { $_ -match '^"' } | ForEach-Object { ($_ -split '=')[0].Trim('"') } | Sort-Object -Unique)
$regForeign = @($regKeys | Where-Object { $_ -notmatch '^(unity\.player_session|unity_connect\.)' })
if ($regDiff.Count -gt 0) { cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"; cmd /c "reg import `"$Out\registry-before.reg`" >nul 2>&1" }
cmd /c "reg export `"$RegKey`" `"$Out\registry-restored.reg`" /y >nul 2>&1"
$regRestored = -not (Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-restored.reg"))

$L = if (Test-Path $log) { Get-Content $log -Encoding utf8 } else { @() }
Write-Output '==== GuildyMcWarface lines (BepInEx log)'
$L | Where-Object { $_ -match 'GuildyMcWarface' } | Select-Object -First 80
$allErrs = @($L | Where-Object { $_ -match '\[(Error|Fatal)|Exception|NullReference' })
$errs = @($allErrs | Where-Object { $_ -match 'GuildyMcWarface' })
Write-Output "==== $($allErrs.Count) error / exception line(s), $($errs.Count) naming GuildyMcWarface"
$allErrs | Group-Object | ForEach-Object { "  $($_.Count)x $($_.Name)" } | Select-Object -First 30

# error lines between the self-test's spawn markers: a component of a kit piece that threw while waking logs there
$iBegin = -1; $iEnd = -1
for ($i = 0; $i -lt $L.Count; $i++) { if ($L[$i] -match 'selftest spawn begin') { $iBegin = $i }; if ($L[$i] -match 'selftest spawn end') { $iEnd = $i } }
$spawnErrs = if ($iBegin -ge 0 -and $iEnd -gt $iBegin) { @($L[$iBegin..$iEnd] | Where-Object { $_ -match '\[(Error|Fatal)|Exception|NullReference' }) } else { @() }
if ($spawnErrs.Count) { Write-Output '==== error lines while the kit pieces were spawned'; $spawnErrs | Select-Object -First 20 }

$nMod = @($L | Where-Object { $_ -match "GuildyMcWarface v$([regex]::Escape($Version)) loaded successfully" }).Count
$patchFails = @($L | Where-Object { $_ -match 'GuildyMcWarface: failed to patch' }).Count
$patched = @($L | Where-Object { $_ -match 'GuildyMcWarface: patched \w+ successfully' }).Count
$regLine = @($L | Where-Object { $_ -match "GuildyMcWarface: $Pieces of $Pieces pieces registered in ZNetScene" }).Count
$prefabOk = @($L | Where-Object { $_ -match 'selftest prefab OP_\w+ OK' } | ForEach-Object { [regex]::Match($_, 'selftest prefab (OP_\w+)').Groups[1].Value } | Sort-Object -Unique).Count
$prefabFail = @($L | Where-Object { $_ -match 'selftest prefab OP_\w+ FAIL' }).Count
$resolveLine = @($L | Where-Object { $_ -match "selftest prefabs: $Pieces of $Pieces resolve on this server" }).Count
$hammerLine = @($L | Where-Object { $_ -match "selftest hammer: $Pieces of $Pieces pieces in the hammer's table" }).Count
$spawnOk = @($L | Where-Object { $_ -match 'selftest spawn OP_\w+ OK' } | ForEach-Object { [regex]::Match($_, 'selftest spawn (OP_\w+)').Groups[1].Value } | Sort-Object -Unique).Count
$spawnFail = @($L | Where-Object { $_ -match 'selftest spawn OP_\w+ FAIL' }).Count
$gateSwung = @($L | Where-Object { $_ -match 'selftest spawn OP_PalisadeGate OK.*leaves swung open' }).Count
# B16.1: one 'selftest outpost <check> OK|FAIL' line per check, then the end line; every expected check must say OK
$outOk = @($L | Where-Object { $_ -match 'selftest outpost [\w-]+ OK' } | ForEach-Object { [regex]::Match($_, 'selftest outpost ([\w-]+) OK').Groups[1].Value } | Sort-Object -Unique)
$outFail = @($L | Where-Object { $_ -match 'selftest outpost ([\w-]+ )?FAIL' }).Count
$outMissing = @($OutpostChecks | Where-Object { $outOk -notcontains $_ })
$outEnd = @($L | ForEach-Object { [regex]::Match($_, 'selftest outpost (end: .*|NOT ASSESSED.*)$') } | Where-Object { $_.Success } | ForEach-Object { $_.Groups[1].Value.Trim() }) | Select-Object -First 1
$oBegin = -1; $oEnd = -1
for ($i = 0; $i -lt $L.Count; $i++) { if ($L[$i] -match 'selftest outpost begin') { $oBegin = $i }; if ($L[$i] -match 'selftest outpost end') { $oEnd = $i } }
$outErrs = if ($oBegin -ge 0 -and $oEnd -gt $oBegin) { @($L[$oBegin..$oEnd] | Where-Object { $_ -match '\[(Error|Fatal)|Exception|NullReference' -and $_ -notmatch 'selftest outpost [\w-]+ FAIL' }) } else { @() }
if ($outErrs.Count) { Write-Output '==== error lines while the outpost colour was checked'; $outErrs | Select-Object -First 20 }
# 0.2.0, the capture rule's side of the standard: a standard the server AUTHORED (no builder, no health key, the OP_outpost keys on it)
# woken the way the game wakes one; one 'selftest capture <check> OK|FAIL' line per check, then the end line
$capOk = @($L | Where-Object { $_ -match 'selftest capture [\w-]+ OK' } | ForEach-Object { [regex]::Match($_, 'selftest capture ([\w-]+) OK').Groups[1].Value } | Sort-Object -Unique)
$capFail = @($L | Where-Object { $_ -match 'selftest capture ([\w-]+ )?FAIL' }).Count
$capMissing = @($CaptureChecks | Where-Object { $capOk -notcontains $_ })
$capEnd = @($L | ForEach-Object { [regex]::Match($_, 'selftest capture (end: .*|NOT ASSESSED.*)$') } | Where-Object { $_.Success } | ForEach-Object { $_.Groups[1].Value.Trim() }) | Select-Object -First 1
$cBegin = -1; $cEnd = -1
for ($i = 0; $i -lt $L.Count; $i++) { if ($L[$i] -match 'selftest capture begin') { $cBegin = $i }; if ($L[$i] -match 'selftest capture end') { $cEnd = $i } }
$capErrs = if ($cBegin -ge 0 -and $cEnd -gt $cBegin) { @($L[$cBegin..$cEnd] | Where-Object { $_ -match '\[(Error|Fatal)|Exception|NullReference' -and $_ -notmatch 'selftest capture [\w-]+ FAIL' }) } else { @() }
if ($capErrs.Count) { Write-Output '==== error lines while the capture-rule standard was checked'; $capErrs | Select-Object -First 20 }
# 0.3.0, the weapon rack's server half: RackServer.Put / Take on a rack ZDO the server authors, asked by made-up players
$rackOk = @($L | Where-Object { $_ -match 'selftest rack [\w-]+ OK' } | ForEach-Object { [regex]::Match($_, 'selftest rack ([\w-]+) OK').Groups[1].Value } | Sort-Object -Unique)
$rackFail = @($L | Where-Object { $_ -match 'selftest rack ([\w-]+ )?FAIL' }).Count
$rackMissing = @($RackChecks | Where-Object { $rackOk -notcontains $_ })
$rackEnd = @($L | ForEach-Object { [regex]::Match($_, 'selftest rack (end: .*|NOT ASSESSED.*)$') } | Where-Object { $_.Success } | ForEach-Object { $_.Groups[1].Value.Trim() }) | Select-Object -First 1
$rBegin = -1; $rEnd = -1
for ($i = 0; $i -lt $L.Count; $i++) { if ($L[$i] -match 'selftest rack begin') { $rBegin = $i }; if ($L[$i] -match 'selftest rack end') { $rEnd = $i } }
$rackErrs = if ($rBegin -ge 0 -and $rEnd -gt $rBegin) { @($L[$rBegin..$rEnd] | Where-Object { $_ -match '\[(Error|Fatal)|Exception|NullReference' -and $_ -notmatch 'selftest rack [\w-]+ FAIL' }) } else { @() }
if ($rackErrs.Count) { Write-Output '==== error lines while the weapon rack was checked'; $rackErrs | Select-Object -First 20 }
$numbers = @($L | Where-Object { $_ -match 'GuildyMcWarface: OP_\w+: health [\d.]+ \(vanilla \w+ [\d.]+\), cost ' } | ForEach-Object { [regex]::Match($_, ': (OP_\w+): health').Groups[1].Value } | Sort-Object -Unique).Count
$bundleLine = @($L | Where-Object { $_ -match 'GuildyMcWarface: art bundle opened in \d+ ms' }) | Select-Object -First 1
$locLine = @($L | Where-Object { $_ -match 'GuildyMcWarface: Localization: ' }) | Select-Object -First 1
$svOk = @($L | Where-Object { $_ -match 'translation override loaded: Swedish/test\.json' }).Count -eq 1
$unkOk = @($L | Where-Object { $_ -match 'Swedish.test\.json: 1 unknown key\(s\) ignored' -and $_ -match '\[Warning' }).Count -eq 1
$brokenWarn = @($L | Where-Object { $_ -match 'French/broken\.json skipped' -and $_ -match '\[Warning' }).Count -eq 1
$locOk = $locLine -match 'Localization: 11 languages' -and $locLine -match 'Swedish 1' -and $locLine -match "of $Tokens tokens"
$tmpl = Test-Path "$Prof\BepInEx\config\GuildyMcWarface\Translations\TEMPLATE-English.json"
$cfg = "$Prof\BepInEx\config\wubarrk.guildymcwarface.cfg"
$cfgCosts = if (Test-Path $cfg) { @(Select-String -Path $cfg -Pattern '^Cost = ').Count } else { 0 }

$why = ''
if (-not (Test-Path $log)) { $why = 'no BepInEx log: BepInEx never started' }
elseif ($exitedEarly) { $why = 'the server exited by itself before it was stopped' }
elseif (-not $ready) { $why = "the world never came up within ${Wait}s" }
elseif ($nMod -eq 0) { $why = "no 'GuildyMcWarface v$Version loaded successfully' line" }
elseif (-not $tested) { $why = "the plugin's self-test did not finish within ${Wait}s" }
$checks = @(
  @("GuildyMcWarface $Version loaded on a dedicated server", ($nMod -eq 1)),
  @("every Harmony patch class applied ($patched patched of $PatchClasses, $patchFails failed)", ($patchFails -eq 0 -and $PatchClasses -gt 0 -and $patched -eq $PatchClasses)),
  @("the art bundle beside the DLL opened: $bundleLine", [bool]$bundleLine),
  @("$Pieces of $Pieces pieces registered in ZNetScene", ($regLine -ge 1)),
  @("every piece's prefab resolves on the server by name and by hash, with its components ($prefabOk OK of $Pieces, $prefabFail failed)", ($prefabOk -eq $Pieces -and $prefabFail -eq 0 -and $resolveLine -eq 1)),
  @("$Pieces of $Pieces pieces are in the hammer's table", ($hammerLine -eq 1)),
  @("a live instance of every piece woke with a valid ZDO ($spawnOk OK of $Pieces, $spawnFail failed)", ($spawnOk -eq $Pieces -and $spawnFail -eq 0)),
  @("the gate's leaves swing when the vanilla Door's state is set", ($gateSwung -eq 1)),
  @("0 error / exception lines while the kit pieces were spawned ($($spawnErrs.Count))", ($spawnErrs.Count -eq 0 -and $iEnd -gt $iBegin)),
  @("0.3.0 weapon rack, the server deciding a put and a take: $($rackOk.Count) OK of $($RackChecks.Count) checks, $rackFail failed$(if ($rackMissing.Count) { "; not OK: $($rackMissing -join ', ')" }) ($rackEnd)", ($RackChecks.Count -gt 0 -and $rackMissing.Count -eq 0 -and $rackFail -eq 0 -and $rackEnd -match "^end: $($RackChecks.Count) of $($RackChecks.Count) checks OK")),
  @("0 error / exception lines while the weapon rack was checked, beside its own FAIL lines ($($rackErrs.Count))", ($rackErrs.Count -eq 0 -and $rEnd -gt $rBegin)),
  @("B16.1 outpost colour on the server: $($outOk.Count) OK of $($OutpostChecks.Count) checks, $outFail failed$(if ($outMissing.Count) { "; not OK: $($outMissing -join ', ')" }) ($outEnd)", ($OutpostChecks.Count -gt 0 -and $outMissing.Count -eq 0 -and $outFail -eq 0 -and $outEnd -match "^end: $($OutpostChecks.Count) of $($OutpostChecks.Count) checks OK")),
  @("0 error / exception lines while the outpost colour was checked, beside its own FAIL lines ($($outErrs.Count))", ($outErrs.Count -eq 0 -and $oEnd -gt $oBegin)),
  @("0.2.0 capture rule, a server-authored standard: $($capOk.Count) OK of $($CaptureChecks.Count) checks, $capFail failed$(if ($capMissing.Count) { "; not OK: $($capMissing -join ', ')" }) ($capEnd)", ($CaptureChecks.Count -gt 0 -and $capMissing.Count -eq 0 -and $capFail -eq 0 -and $capEnd -match "^end: $($CaptureChecks.Count) of $($CaptureChecks.Count) checks OK")),
  @("0 error / exception lines while the capture-rule standard was checked, beside its own FAIL lines ($($capErrs.Count))", ($capErrs.Count -eq 0 -and $cEnd -gt $cBegin)),
  @("health and cost of every piece read from its vanilla donor and logged ($numbers of $Pieces)", ($numbers -eq $Pieces)),
  @("the config file was written with a Cost for every piece ($cfgCosts of $Pieces)", ($cfgCosts -eq $Pieces)),
  @("9L: 11 languages (10 built in + the Swedish override) of $Tokens tokens: $locLine", [bool]$locOk),
  @('9L: Swedish override loaded', $svOk),
  @('9L: its unknown key ignored with a warning', $unkOk),
  @('9L: broken French file skipped with a warning', $brokenWarn),
  @('9L: TEMPLATE-English.json written beside the overrides', $tmpl),
  @("0 error / exception lines naming GuildyMcWarface ($($errs.Count); $($allErrs.Count - $errs.Count) other)", ($errs.Count -eq 0)),
  $(if ($jointNames.Count) { ,@("joint: the weapon rack found TerroritySmellatory's territory rule in this server ($($jointNames -join ', '))", (@($L | Where-Object { $_ -match "weapon racks also follow TerroritySmellatory's territories" }).Count -ge 1)) } else { $null }),
  @("no Valheim process from this rig's own game folder is left running when the run ends ($leftRig left)", ($leftRig -eq 0)),
  @("registry $RegKey exactly as before ($(if ($regKeys.Count) { "the run wrote $($regKeys -join ', '); put back" } else { 'untouched' }))", $regRestored),
  @("registry: no player setting written ($(if ($regForeign.Count) { $regForeign -join ', ' } else { 'only Unity session bookkeeping' }))", ($regForeign.Count -eq 0))
)
$checks = @($checks | Where-Object { $_ -ne $null })
$nf = 0
foreach ($c in $checks) { if (-not $c[1]) { $nf++ }; Write-Output ("{0}  {1}" -f $(if ($c[1]) { 'PASS' } else { 'FAIL' }), $c[0]) }
$v = if ($nf -gt 0) { 'FAIL' } elseif ($why) { 'NOT ASSESSED' } else { 'PASS' }      # FAIL > NOT ASSESSED > PASS
Write-Output "==== VERDICT: $v  ($nf failed of $($checks.Count) checks; ready=$ready; self-test finished=$tested)"
if ($why) { Write-Output "     not assessed because: $why" }
Write-Output '     note: the shutdown save is not checked on Windows (the hidden server is killed); no client joined; a server has no graphics, so nothing here says anything about the look'
Write-Output "all output: $Out"
exit $(switch ($v) { 'PASS' { 0 } 'FAIL' { 1 } default { 4 } })
