# run-autotest.ps1 [-Only LETTERS] [-Timeout SEC] [-Zip PATH] [-Keep] [-Dry] [-Join HOST:PORT -Password PW -Expect "radius=17;standard=12345;wall=2"]
# -Join is for run-join.ps1 only: the client joins that rig's dedicated server instead of hosting its own world (phase N).
#
# GuildyMcWarface's unattended in-game test on WINDOWS. Copied from AwayFromHome's tools/afh-autotest/run-autotest.ps1 (2026-12-06).
# The real Valheim client, WINDOWED 1920 x 1080 (Autotester Standard v2.2, 2026-12-08; it was 1280 x 720 to 0.2.0) (animation events must fire: a culled, graphics-less client may not run them), single-player world,
# BepInEx 5.4.2360 + GuildyMcWarface (pure BepInEx, with its art bundle beside the DLL) + the GMWAutoTest driver. No Guilds, no Jotunn in this run.
#
# IT IS ONE HEAVY JOB (a game client): one at a time on this machine, and only with the owner's go.
#
# What it never touches:
#   - the Steam install: the client is MIRRORED to %USERPROFILE%\valheim-testbed\autotest-guildymcwarface\client-game, and BepInEx (winhttp.dll) goes only there;
#   - any Gale profile, any real save: the driver sends every character and world to <run>\saves (Utils.SetSaveDataPath) and refuses to run otherwise;
#   - the game's settings in the registry (HKCU\Software\IronGate): exported before and put back after, then compared;
#   - checked independently: every file under AppData\LocalLow\IronGate and Steam's userdata\*\892970 is hashed before and after.
#
# Exit: 0 PASS, 1 FAIL, 2 setup error (nothing run), 3 not safe to start, 4 NOT ASSESSED (did not finish, or checks skipped).
# -Staged (0.3.0, Order of Ops v1 step 8): test the DLL the chain staged in HexiumDist\plugins, the one that ships, not bin\Release's
param([string]$Only = "", [int]$Timeout = 1800, [string]$Zip = "", [switch]$Keep, [switch]$Dry, [string]$Join = "", [string]$Password = "", [string]$Expect = "", [switch]$Staged)
. "$PSScriptRoot\..\stop-game.ps1"      # Stop-RigGame: never return while a game this rig started is alive
$leftRig = -1
$ErrorActionPreference = "Stop"

$Here = $PSScriptRoot
$Mod = (Resolve-Path "$Here\..\..").Path
$LT = (Resolve-Path "$Mod\..\libs-Tools").Path
$BepZip = "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip"
$SteamClient = "C:\Program Files (x86)\Steam\steamapps\common\Valheim"
$Base = "$env:USERPROFILE\valheim-testbed\autotest-guildymcwarface"
$ClientGame = "$Base\client-game"
$Pack = "$Base\pack"
$ModDll = "$Mod\bin\Release\net48\GuildyMcWarface.dll"
if ($Staged) { $ModDll = "$Mod\HexiumDist\plugins\GuildyMcWarface.dll" }
$Bundle = "$Mod\HexiumDist\plugins\guildymcwarface_kit"      # the art, a file beside the DLL (tools\unity-build.ps1 puts it there)


$DriverDll = "$Here\bin\GMWAutoTest.dll"
$Version = (Select-String "$Mod\src\Plugin.cs" -Pattern 'PluginVersion = "([^"]+)"').Matches[0].Groups[1].Value
$Ts = Get-Date -Format yyyyMMdd-HHmmss
$Run = "$Base\runs\$Ts"
$Results = "$Run\results-rig.txt"

function Log($text) { $line = "[rig $(Get-Date -Format HH:mm:ss)] $text"; Write-Output $line; Add-Content "$Run\rig.log" $line -Encoding utf8 }
function Check($id, $what, [bool]$ok, $why = "") {
    $line = if ($ok) { "PASS`trig`t$id $what`t" } else { "FAIL`trig`t$id $what`t$why" }
    Write-Output ($line -replace "`t", "  "); Add-Content $Results $line -Encoding utf8
}

# ---- preflight (nothing changes before these pass) ------------------------------------------------------------------------------------------------
$need = @($BepZip, "$SteamClient\valheim.exe", $DriverDll)
if ($Zip) { $need += $Zip } else { $need += $ModDll; $need += $Bundle }
foreach ($f in $need) { if (-not (Test-Path $f)) { Write-Output "missing $f"; exit 2 } }
$newer = @(Get-ChildItem "$Mod\src", "$Mod\Translations" -Include *.cs, *.json -Recurse -File | Where-Object { $_.LastWriteTime -gt (Get-Item $ModDll).LastWriteTime })
if (-not $Zip -and $newer.Count -gt 0) { Write-Output "the mod source is newer than $ModDll ($($newer[0].Name)): rebuild first"; exit 2 }
$newerDrv = @(Get-ChildItem "$Here\src" -Filter *.cs -File | Where-Object { $_.LastWriteTime -gt (Get-Item $DriverDll).LastWriteTime })
if ($newerDrv.Count -gt 0) { Write-Output "the driver source is newer than $DriverDll ($($newerDrv[0].Name)): rebuild first"; exit 2 }
if (-not (Get-Process steam -ErrorAction SilentlyContinue)) { Write-Output "REFUSING: Steam is not running (the game cannot start SteamAPI without it)"; exit 3 }
$foreign = if ($Join) { @(Get-Process valheim -ErrorAction SilentlyContinue) } else { @(Get-Process valheim, valheim_server -ErrorAction SilentlyContinue) }   # with -Join the rig's own server is running
if ($foreign.Count -gt 0) { Write-Output "REFUSING: a Valheim client or server is already running (pid $($foreign.Id -join ', ')): the owner may be playing, or another job is running"; exit 3 }
$freeMb = [int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1024)
if ($freeMb -lt 6000) { Write-Output "REFUSING: only $freeMb MB of RAM free (the client needs about 3 GB, plus room for the desktop)"; exit 3 }
$modShown = if ($Zip) { "package $Zip" } else { $ModDll }
Write-Output "GuildyMcWarface $Version ($modShown, sha256 $((Get-FileHash $(if ($Zip) { $Zip } else { $ModDll })).Hash.Substring(0,12))), driver $((Get-FileHash $DriverDll).Hash.Substring(0,12)), phases $(if ($Only) { "A W $Only" } else { 'all' }), timeout ${Timeout}s, $freeMb MB free"
if ($Dry) { exit 0 }

New-Item -ItemType Directory -Force $Run, "$Run\saves" | Out-Null
New-Item -ItemType File -Force $Results | Out-Null
Log "run $Ts"

# ---- private game copy, BepInEx, the mods ---------------------------------------------------------------------------------------------------------
Log "mirroring the client into $ClientGame (first time: a few GB; afterwards only what changed)"
# 2026-12-14: hard links to one shared read-only game copy (Autotester Standard 2.3, rule 2.2), not a full private copy
. (Join-Path $env:USERPROFILE "WubarrkCODING\ValheimMods\libs-Tools\rig\Sync-LinkedGame.ps1")
$sync = Sync-LinkedGame -Steam $SteamClient -Game $ClientGame
if (-not $sync.Ok) { Log "copying the client failed ($($sync.Error))"; exit 2 }
if (-not (Test-Path "$Pack\BepInExPack_Valheim")) { Expand-Archive $BepZip $Pack -Force }
$bp = "$Pack\BepInExPack_Valheim"
Copy-Item "$bp\winhttp.dll", "$bp\doorstop_config.ini" $ClientGame -Force
if (Test-Path "$ClientGame\BepInEx") { Remove-Item "$ClientGame\BepInEx" -Recurse -Force }
New-Item -ItemType Directory -Force "$ClientGame\BepInEx\config", "$ClientGame\BepInEx\plugins\Wubarrk-GuildyMcWarface", "$ClientGame\BepInEx\plugins\GMWAutoTest" | Out-Null
Copy-Item "$bp\BepInEx\core" "$ClientGame\BepInEx\" -Recurse -Force
Copy-Item "$bp\BepInEx\config\BepInEx.cfg" "$ClientGame\BepInEx\config\" -Force
if ($Zip) {
    Expand-Archive $Zip "$Run\pkg" -Force
    Copy-Item "$Run\pkg\plugins\*" "$ClientGame\BepInEx\plugins\Wubarrk-GuildyMcWarface\" -Force
} else { Copy-Item $ModDll, $Bundle "$ClientGame\BepInEx\plugins\Wubarrk-GuildyMcWarface\" -Force }
Copy-Item $DriverDll "$ClientGame\BepInEx\plugins\GMWAutoTest\" -Force
# 9L (phase L): a player's override folder that adds a language (one real key, one unknown), and a broken file that must be skipped
$Tr = "$ClientGame\BepInEx\config\GuildyMcWarface\Translations"
New-Item -ItemType Directory -Force "$Tr\Swedish", "$Tr\French" | Out-Null
Set-Content "$Tr\Swedish\test.json" '{ "gmw_wall_name": "Palissadvagg", "gmw_not_a_key": "x" }' -Encoding ascii
Set-Content "$Tr\French\broken.json" '{ "gmw_wall_name": ' -Encoding ascii
Get-ChildItem "$ClientGame\BepInEx\plugins" -Recurse -Filter *.dll | Get-FileHash | ForEach-Object { "$($_.Hash)  $($_.Path)" } | Set-Content "$Run\dll.sha256"

# ---- safety baseline: the real game data and the registry -----------------------------------------------------------------------------------------
$RealData = @("$env:USERPROFILE\AppData\LocalLow\IronGate") + @(Get-ChildItem "C:\Program Files (x86)\Steam\userdata" -Directory -ErrorAction SilentlyContinue | ForEach-Object { "$($_.FullName)\892970" } | Where-Object { Test-Path $_ })
function Hash-Real { $rows = foreach ($d in $RealData) { if (Test-Path $d) { Get-ChildItem $d -Recurse -File -Force -ErrorAction SilentlyContinue | ForEach-Object { "$((Get-FileHash $_.FullName -ErrorAction SilentlyContinue).Hash)  $($_.FullName)" } } }; @($rows | Sort-Object) }
$realBefore = Hash-Real
$realBefore | Set-Content "$Run\real-data-before.txt"
# The server lists (recent, favorite) are NOT under the save path the driver redirects: joining a server rewrites "recent" in
# the real Steam Cloud folder (first join run, 2026-12-07). The driver switches that off in join mode; this copy is the second
# line of defence: every server-list file is kept, and put back after the run if it changed.
$ListDirs = @($RealData | ForEach-Object { Get-ChildItem $_ -Recurse -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -in 'serverlist', 'serverlist_local' } | ForEach-Object FullName })
$li = 0; $ListKept = @(foreach ($d in $ListDirs) { $dst = "$Run\serverlists-before\$li"; New-Item -ItemType Directory -Force $dst | Out-Null; Copy-Item "$d\*" $dst -Force -ErrorAction SilentlyContinue; [pscustomobject]@{ Dir = $d; Copy = $dst }; $li++ })
$RegKey = "HKCU\Software\IronGate"
$hadReg = $false
cmd /c "reg query `"$RegKey`" >nul 2>&1"
if ($LASTEXITCODE -eq 0) { cmd /c "reg export `"$RegKey`" `"$Run\registry-before.reg`" /y >nul 2>&1"; $hadReg = $true }
Log "safety baseline: $($realBefore.Count) real game-data file(s) hashed in $($RealData.Count) folder(s); registry $RegKey $(if ($hadReg) { 'exported' } else { 'absent' })"

# ---- the run --------------------------------------------------------------------------------------------------------------------------------------
$client = $null; $finished = $false
try {
    $env:SteamAppId = "892970"
    $env:GMW_AUTOTEST_OUT = $Run
    $env:GMW_AUTOTEST_TIMEOUT = "$Timeout"
    $env:GMW_EXPECT_VERSION = ($Version -replace '-(alpha|beta|rc)\.\d+$', '')   # a pre-release package carries a plain X.Y.Z plugin version
    $env:GMW_AUTOTEST_ONLY = $Only
    $env:GMW_AUTOTEST_SAVEDIR = "$Run\saves"
    $env:GMW_AUTOTEST_TRANSLATIONS = "$Mod\Translations"
    $env:GMW_AUTOTEST_JOIN = $Join
    foreach ($pair in ($Expect -split ';' | Where-Object { $_ -match '=' })) {
        $k, $v = $pair -split '=', 2
        switch ($k.Trim()) { 'radius' { $env:GMW_EXPECT_RADIUS = $v } 'standard' { $env:GMW_EXPECT_STANDARD_HEALTH = $v } 'wall' { $env:GMW_EXPECT_WALL_MULTIPLIER = $v } }
    }
    $cliArgs = @("--doorstop-enabled", "true", "--doorstop-target-assembly", "`"$ClientGame\BepInEx\core\BepInEx.Preloader.dll`"",
        "-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080", "-logFile", "`"$Run\Player.log`"")
    if ($Join) { $cliArgs += @("-password", $Password) }      # FejdStartup reads it and answers the server's password prompt with it
    $client = Start-Process "$ClientGame\valheim.exe" -ArgumentList $cliArgs -WorkingDirectory $ClientGame -PassThru
    Log "started the client (pid $($client.Id)); waiting for $Run\done.txt (up to $($Timeout + 180) s)"
    $t0 = Get-Date
    $doneAt = $null
    while (-not $client.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt ($Timeout + 180)) {
        if (-not $doneAt -and (Test-Path "$Run\done.txt")) { $doneAt = Get-Date; $finished = $true; Log "results written after $([int]((Get-Date) - $t0).TotalSeconds) s; letting the game log out and quit" }
        if ($doneAt -and ((Get-Date) - $doneAt).TotalSeconds -gt 120) { Log "the game did not quit 120 s after its results: stopping it"; break }
        Start-Sleep -Seconds 2
    }
    if (-not $finished -and (Test-Path "$Run\done.txt")) { $finished = $true }
    if (-not $client.HasExited) {
        if (-not $doneAt) { Log "no results after $($Timeout + 180) s: stopping the game" }
        $client.CloseMainWindow() | Out-Null
        if (-not $client.WaitForExit(20000)) { $client.Kill(); $client.WaitForExit(10000) | Out-Null }
    }
    Log "the client exited"
}
finally {
    $ErrorActionPreference = "Continue"
    $leftRig = Stop-RigGame $client $ClientGame      # the client, then anything else from this rig's client folder (60 s each)
    foreach ($v in "SteamAppId", "GMW_AUTOTEST_OUT", "GMW_AUTOTEST_TIMEOUT", "GMW_EXPECT_VERSION", "GMW_AUTOTEST_ONLY", "GMW_AUTOTEST_SAVEDIR", "GMW_AUTOTEST_TRANSLATIONS", "GMW_AUTOTEST_JOIN", "GMW_EXPECT_RADIUS", "GMW_EXPECT_STANDARD_HEALTH", "GMW_EXPECT_WALL_MULTIPLIER") { Remove-Item "Env:\$v" -ErrorAction SilentlyContinue }
    Copy-Item "$ClientGame\BepInEx\LogOutput.log" "$Run\LogOutput.log" -ErrorAction SilentlyContinue
    if ($hadReg) {
        cmd /c "reg export `"$RegKey`" `"$Run\registry-after-run.reg`" /y >nul 2>&1"
        $changed = [bool](Compare-Object (Get-Content "$Run\registry-before.reg") (Get-Content "$Run\registry-after-run.reg" -ErrorAction SilentlyContinue))
        cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"
        cmd /c "reg import `"$Run\registry-before.reg`" >nul 2>&1"
        cmd /c "reg export `"$RegKey`" `"$Run\registry-restored.reg`" /y >nul 2>&1"
        $same = -not (Compare-Object (Get-Content "$Run\registry-before.reg") (Get-Content "$Run\registry-restored.reg"))
        Check "R92-registry" "the game's registry settings ($RegKey) are exactly as before ($(if ($changed) { 'the run wrote to them; put back from the export' } else { 'untouched' }))" $same "the restored export differs; see $Run\registry-*.reg"
    } else {
        $exists = $false; cmd /c "reg query `"$RegKey`" >nul 2>&1"; if ($LASTEXITCODE -eq 0) { $exists = $true; cmd /c "reg export `"$RegKey`" `"$Run\registry-created.reg`" /y >nul 2>&1"; cmd /c "reg delete `"$RegKey`" /f >nul 2>&1" }
        Check "R92-registry" "the game's registry settings ($RegKey) did not exist before and do not now$(if ($exists) { ' (the run created them; removed)' })" $true
    }
    $listsPutBack = @(foreach ($k in $ListKept) { foreach ($f in (Get-ChildItem $k.Copy -File -ErrorAction SilentlyContinue)) {
        $live = Join-Path $k.Dir $f.Name
        if (-not (Test-Path $live) -or (Get-FileHash $live).Hash -ne (Get-FileHash $f.FullName).Hash) { Copy-Item $f.FullName $live -Force; (Get-Item $live).LastWriteTime = $f.LastWriteTime; $f.Name } } })
    Check "R91-server-lists" "the game's server lists (recent, favorite: $($ListKept.Count) folder(s)) were not written by the run" ($listsPutBack.Count -eq 0) ("the run rewrote $($listsPutBack -join ', '); put back from the copy taken before it. Steam's own cache file may still differ")
    $realAfter = Hash-Real
    $realAfter | Set-Content "$Run\real-data-after.txt"
    $diff = @(Compare-Object $realBefore $realAfter | ForEach-Object { "$($_.SideIndicator) $($_.InputObject)" })
    Check "R91-no-game-left" "no Valheim process from this rig's client folder is left running when the run ends ($leftRig left)" ($leftRig -eq 0) "$leftRig still running after the waits"
Check "R90-real-data" "the real game data ($($realBefore.Count) file(s) under AppData\LocalLow\IronGate and Steam Cloud's 892970) is byte-identical before and after" ($diff.Count -eq 0) ("SAFETY VIOLATION: " + (($diff | Select-Object -First 5) -join " | "))
}

# ---- report ---------------------------------------------------------------------------------------------------------------------------------------
$errs = @(Select-String -Path "$Run\LogOutput.log" -Pattern "\[(Error|Fatal)|Exception|Feature Lost" -ErrorAction SilentlyContinue | Where-Object { $_.Line -notmatch "RESULT" } | ForEach-Object { $_.Line })
if (-not $Keep) { Remove-Item "$Run\saves" -Recurse -Force -ErrorAction SilentlyContinue }
$rows = @()
if (Test-Path "$Run\results.tsv") { $rows += @(Get-Content "$Run\results.tsv" -Encoding utf8 | Select-Object -Skip 1) }
$rows += @(Get-Content $Results -Encoding utf8)
$p = @($rows | Where-Object { $_ -match "^PASS`t" }).Count
$f = @($rows | Where-Object { $_ -match "^FAIL`t" }).Count
$s = @($rows | Where-Object { $_ -match "^SKIP`t" -and $_ -notmatch "not selected" }).Count
# Every phase of the driver's own table must have written at least one result line (PASS, FAIL, SKIP or INFO): a phase that wrote
# nothing is a FAIL, by name (ALICE's lesson, 2026-12-13). The table is the driver's "phase table" line, never a list kept here.
$tableRow = @($rows | Where-Object { $_ -match "^INFO`ttable`tphase table`t" }) | Select-Object -First 1
$tableIds = if ($tableRow) { ($tableRow -split "`t")[3].Trim() -split '\s+' } else { @() }
$perPhase = foreach ($id in $tableIds) { [pscustomobject]@{ id = $id; lines = @($rows | Where-Object { ($_ -split "`t")[1] -eq $id }).Count } }
$silent = @($perPhase | Where-Object { $_.lines -eq 0 } | ForEach-Object { $_.id })
$phaseLine = "phases: " + (($perPhase | ForEach-Object { "$($_.id) $($_.lines)" }) -join ", ")
if (-not $tableRow) { $f++; $rows += "FAIL`ttable`tthe driver printed its phase table`tno phase table line in results.tsv: which phases should have run is unknown" }
foreach ($id in $silent) { $f++; $rows += "FAIL`t$id`tphase $id wrote a result line`tphase $id of the driver's table wrote nothing: it did not run, and nothing said so" }
$why = ""
if (-not $finished) { $why = "no done.txt: the run never finished" }
elseif ((Get-Content "$Run\done.txt" -Raw) -match "overall timeout|safety refusal") { $why = (Get-Content "$Run\done.txt" -Raw).Trim() }
elseif ($p + $f -eq 0) { $why = "0 checks reported a result" }
elseif ($s -gt 0) { $why = "$s check(s) were skipped" }
Write-Output ""
Write-Output "==== results ($Run\results.txt)"
if (Test-Path "$Run\results.txt") { Get-Content "$Run\results.txt" -Encoding utf8 }
Get-Content $Results -Encoding utf8 | ForEach-Object { $_ -replace "`t", "  " }
Write-Output ""
Write-Output "==== $phaseLine (result lines per phase of the drivers table)"
$silent | ForEach-Object { Write-Output "FAIL  phase $_ of the drivers table wrote no result line" }
Write-Output "==== $($errs.Count) error line(s) in LogOutput.log"
$errs | Select-Object -First 30
$verdict = if ($f -gt 0) { "FAIL" } elseif ($why) { "NOT ASSESSED" } else { "PASS" }
Write-Output ""
Write-Output "==== VERDICT: $verdict  ($p pass, $f fail, $s skipped of $($p + $f + $s) checks; $($errs.Count) error lines)"
if ($why) { Write-Output "     not assessed because: $why" }
Write-Output "all output: $Run"
Set-Content "$Base\last-run.txt" $Run -Encoding ascii
Add-Content "$Run\results.txt" $phaseLine -Encoding utf8
Add-Content "$Run\results.txt" "VERDICT: $verdict" -Encoding utf8
exit $(if ($f -gt 0) { 1 } elseif ($why) { 4 } else { 0 })
