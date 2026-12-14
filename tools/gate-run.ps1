# gate-run.ps1 [-WithScreen] [-SkipFit] [-Fold] [-Dry] : GuildyMcWarface's test chain, in the order of Order of Ops v1
# (libs-Tools\ORDER-OF-OPS-v1.md). Written 2026-12-13 for 0.3.0 from Fatty's tools\fatty-autotest\gate-run.ps1 (its Step function and
# hash line); until then this mod had no chain script (a gap under hard rule 1, closed in this release).
#
# ONE GATE JOB PER STEP: the chain is started plainly, each step is its own heavy.ps1 call with its own cap, the chain stops at the
# first step that does not pass, and the verdict is the worst step: FAIL over NOT ASSESSED over PASS. A step the chain did not run
# is NOT ASSESSED, by name, never a pass.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\gate-run.ps1               steps 1 to 7: nobody needed
#   ... -WithScreen    adds steps 8 and 9 (the client autotest, the join test): they TAKE THE SCREEN, only on the owner's go
#   ... -SkipFit       step 3b (the tents' fit test in the Unity editor) is reported NOT ASSESSED by name instead of run: it needs
#                      Unity Hub running and signed in (tools\unity-build.ps1), which only the owner can start
#   ... -Fold          adds step 12 (fold the zip, then the zip's DLL must be the staged one)
#   -Dry               prints the plan and runs nothing
#
# Steps (Order of Ops v1, section 2):
#   1 build, Release, warnings as errors (4G)     2 reference check, client then server (4G)
#   3 offline: the translation checker (4G); 3b the tents' fit test in the Unity editor (6G, tools\unity-build.ps1 -Method Gmw.Fit.Run)
#   4 stage the DLL and PDB (a copy)              5 build the driver (4G)          6 server smoke, the staged DLL (6G)
#   7 joint test: the server smoke again with TerroritySmellatory 0.7.2's published package beside it (6G): the weapon rack must
#     find that mod's territory rule (src\WeaponRack.cs, RackAccess)
#   8 client autotest (6G, screen, the staged DLL)   9 join test, a dedicated server and the client (8G, screen)
#   10 pictures on a review page (a person)          11 design check (4G)          12 fold + the DLL hash check (4G)
# After step 4 any rebuild starts the chain again from step 1.
param([switch]$WithScreen, [switch]$SkipFit, [switch]$Fold, [switch]$Dry)
$ErrorActionPreference = "Stop"
$Mod = (Resolve-Path "$PSScriptRoot\..").Path
$LT = (Resolve-Path "$Mod\..\libs-Tools").Path
$Gate = "$env:USERPROFILE\valheim-testbed\heavy.ps1"
$Dll = "$Mod\bin\Release\net48\GuildyMcWarface.dll"
$Pdb = "$Mod\bin\Release\net48\GuildyMcWarface.pdb"
$Staged = "$Mod\HexiumDist\plugins\GuildyMcWarface.dll"
$Version = (Select-String "$Mod\src\Plugin.cs" -Pattern 'PluginVersion = "([^"]+)"').Matches[0].Groups[1].Value
$Joint = "$Mod\..\TerroritySmellatory\HexiumDist\TerroritySmellatory-v0.7.2.zip"
$Ev = "$env:USERPROFILE\valheim-testbed\autotest-guildymcwarface\chains\chain-" + (Get-Date -Format yyyyMMdd-HHmmss)
$PS = "powershell"; $PSArgs = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File")

$script:ran = @(); $script:worst = "PASS"; $script:notRun = @()
function Rank($v) { switch ($v) { "FAIL" { 3 } "NOT ASSESSED" { 2 } default { 1 } } }
function Note($n, $what, $verdict, $detail) {
    $script:ran += "step $n $what : $verdict $detail"
    Write-Output ("[chain] step {0,-3} {1,-48} {2}  {3}" -f $n, $what, $verdict, $detail)
    if ((Rank $verdict) -gt (Rank $script:worst)) { $script:worst = $verdict }
}
function Finish($why) {
    if ($script:worst -eq "PASS" -and $script:notRun.Count -gt 0) { $script:worst = "NOT ASSESSED" }
    $sha = if (Test-Path $Staged) { (Get-FileHash $Staged).Hash.ToLower() } else { "none staged" }
    $line = "==== CHAIN: $($script:worst) at $why ($($script:ran.Count) step lines reported of 12 steps; $($script:notRun.Count) NOT ASSESSED: $($script:notRun -join '; ')); staged DLL sha256 $sha"
    Write-Output $line
    New-Item -ItemType Directory -Force $Ev | Out-Null
    [IO.File]::WriteAllText("$Ev\chain.txt", (($script:ran + $line) -join "`n") + "`n", (New-Object System.Text.UTF8Encoding($false)))
    Write-Output "evidence: $Ev\chain.txt"
    exit $(switch ($script:worst) { "PASS" { 0 } "FAIL" { 1 } default { 4 } })
}
function Step($n, $what, $cap, $label, [string[]]$cmd, [int[]]$ok = @(0)) {
    if ($Dry) { Write-Output "[plan] step $n $what : heavy.ps1 $cap $label $($cmd -join ' ')"; return }
    # Native tools write notes to stderr (Unity, Blender, the README forge). Under ErrorActionPreference Stop, Windows PowerShell 5.1
    # turns such a line into a terminating error through 2>&1 and kills the chain, and through the gate's job object the step with it
    # (found on ALICE's chain, 2026-12-13; the same fix as its tools\gate-run.ps1). The verdict comes from the exit code only.
    $eap = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $out = & $PS @PSArgs $Gate $cap $label @cmd 2>&1 | ForEach-Object { "$_" } | Where-Object { $_ -notmatch 'heavy\.ps1: waiting' }
    $code = $LASTEXITCODE
    $ErrorActionPreference = $eap
    New-Item -ItemType Directory -Force $Ev | Out-Null
    $out | ForEach-Object { "$_" } | Add-Content "$Ev\step-$n-$label.log" -Encoding utf8
    $tail = ($out | Select-Object -Last 3 | ForEach-Object { "$_".Trim() }) -join " | "
    $verdict = if ($ok -contains $code) { "PASS" } elseif ($code -eq 4) { "NOT ASSESSED" } else { "FAIL" }
    Note $n $what $verdict "(exit $code) $tail"
    if ($verdict -ne "PASS") { Finish "step $n $what" }
}

Set-Location $Mod
Write-Output "[chain] GuildyMcWarface $($Version): screen steps $(if ($WithScreen) { 'ON' } else { 'off' }), fit test $(if ($SkipFit) { 'skipped' } else { 'ON' }), fold $(if ($Fold) { 'ON' } else { 'off' }); evidence $Ev"

Step 1 "build, Release, warnings as errors" "4G" "gmw-build" @("dotnet", "build", "GuildyMcWarface.csproj", "-c", "Release", "-nologo", "-v", "q", "-warnaserror")
Step 2 "reference check, client (1.0.32)" "4G" "gmw-refcheck" @("dotnet", "run", "--project", "$LT\refcheck", "-c", "Release", "--", $Dll, "--refs", "$LT\1.0\client", "--refs", $LT)
Step 2 "reference check, dedicated server (1.0.32)" "4G" "gmw-refcheck" @("dotnet", "run", "--project", "$LT\refcheck", "-c", "Release", "--", $Dll, "--refs", "$LT\1.0\server", "--refs", $LT)
Step 3 "offline: the translation checker" "4G" "gmw-translations" @("python", "-X", "utf8", "-I", "tools\check_translations.py")
if ($SkipFit) { $script:notRun += "step 3b the tents' fit test (needs Unity Hub running and signed in; -SkipFit)" }
else { Step "3b" "offline: the tents' fit test (Unity editor)" "6G" "gmw-unity-fit" (@($PS) + $PSArgs + @("tools\unity-build.ps1", "-Method", "Gmw.Fit.Run")) }

if ($Dry) { Write-Output "[plan] step 4 stage the DLL and PDB into HexiumDist\plugins and compare hashes (no gate job: a copy)" }
else {
    New-Item -ItemType Directory -Force "$Mod\HexiumDist\plugins" | Out-Null
    Copy-Item $Dll, $Pdb "$Mod\HexiumDist\plugins\" -Force
    $a = (Get-FileHash $Dll).Hash; $b = (Get-FileHash $Staged).Hash
    Note 4 "stage the DLL and PDB" $(if ($a -eq $b) { "PASS" } else { "FAIL" }) "DLL sha256 $($a.ToLower()) (staged $($b.Substring(0,12).ToLower()))"
    if ($a -ne $b) { Finish "step 4 stage" }
}

Step 5 "build the driver" "4G" "gmw-driver-build" @("dotnet", "build", "tools\gmw-autotest\GMWAutoTest.csproj", "-c", "Release", "-nologo", "-v", "q")
Step 6 "server smoke (the staged DLL)" "6G" "gmw-server" (@($PS) + $PSArgs + @("tools\server-smoke.ps1", "-Dll", $Staged))
if (Test-Path $Joint) { Step 7 "joint: server smoke with TerroritySmellatory 0.7.2" "6G" "gmw-joint" (@($PS) + $PSArgs + @("tools\server-smoke.ps1", "-Dll", $Staged, "-Also", $Joint)) }
else { $script:notRun += "step 7 joint test (TerroritySmellatory 0.7.2's package is not at $Joint)" }

if ($WithScreen) {
    Step 8 "client autotest (takes the screen)" "6G" "gmw-client" (@($PS) + $PSArgs + @("tools\gmw-autotest\run-autotest.ps1", "-Staged"))
    Step 9 "join test (takes the screen)" "8G" "gmw-join" (@($PS) + $PSArgs + @("tools\gmw-autotest\run-join.ps1"))
} else {
    $script:notRun += "step 8 client autotest (needs -WithScreen and the owner's go)"
    $script:notRun += "step 9 join test (needs -WithScreen and the owner's go)"
}
$script:notRun += "step 10 pictures approved on a review page (a person)"

$dc = @("python", "-I", "$env:USERPROFILE\.claude\skills\design-check\scripts\design_check.py", "--project", ".",
        "--results", "$Ev\step-3-gmw-translations.log", "--smoke", "$Ev\step-6-gmw-server.log")
$stagedHash = (Get-FileHash $Staged).Hash
$f = Get-ChildItem "$env:USERPROFILE\valheim-testbed\autotest-guildymcwarface\runs\*\results.txt" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending |
    Where-Object { $h = Join-Path $_.DirectoryName "dll.sha256"; (Test-Path $h) -and (Select-String -Path $h -SimpleMatch $stagedHash -Quiet) } | Select-Object -First 1
if ($f) { $dc += @("--results", $f.FullName); Write-Output "[chain] step 11 cites $($f.FullName) (ran on the staged DLL $($stagedHash.Substring(0,12).ToLower()))" }
else { Write-Output "[chain] step 11: no client run tested the staged DLL $($stagedHash.Substring(0,12).ToLower()): none cited" }
# Order of Ops puts the design check after the client run: rows whose evidence is a client run cannot hold without one
# (2026-12-13, the first run of this chain failed step 11 that way). Without -WithScreen it is NOT ASSESSED, by name.
if ($WithScreen) { Step 11 "design check" "4G" "gmw-design-check" $dc @(0, 4) }
else { $script:notRun += "step 11 design check (runs after the client autotest: needs -WithScreen)" }

if ($Fold) {
    Step 12 "fold: README, CHANGELOG, zip" "4G" "gmw-fold" @("python", "-I", "-B", "-X", "utf8", "fold-package.py")
    if (-not $Dry) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = "$Mod\HexiumDist\GuildyMcWarface-v$Version.zip"
        $z = [IO.Compression.ZipFile]::OpenRead($zip); $s = $z.GetEntry("plugins/GuildyMcWarface.dll").Open(); $ms = New-Object IO.MemoryStream; $s.CopyTo($ms); $s.Dispose(); $z.Dispose()
        $zh = [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($ms.ToArray())).Replace("-", "")
        $same = $zh -eq (Get-FileHash $Staged).Hash
        Note 12 "the zip's DLL is the staged and tested DLL" $(if ($same) { "PASS" } else { "FAIL" }) "zip $($zh.Substring(0,12).ToLower()), staged $((Get-FileHash $Staged).Hash.Substring(0,12).ToLower())"
        if (-not $same) { Finish "step 12 hash check" }
    }
} else { $script:notRun += "step 12 fold and the hash check (needs -Fold)" }

if ($Dry) { exit 0 }
Finish "the end"
