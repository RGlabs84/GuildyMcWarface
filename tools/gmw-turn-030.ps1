# gmw-turn-030.ps1 -Part A|B|C : GuildyMcWarface 0.3.0's turn on the heavy lane, as the lead ordered it on 2026-12-13, back to back.
# Run it from the mod's folder, in a plain PowerShell (it calls the gate itself; do not wrap it in heavy.ps1):
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\gmw-turn-030.ps1 -Part A
#   A  the full client autotest on the staged DLL (every phase, R included: D12/D13, R16, R17, R19, S3a, S3, S3b and the page's
#      pictures). Then build the redo page from that run: python tools\review\make_feature_page.py review\feature-030-r3 <run id>
#   B  the server smoke (owed: Kit.cs and SelfTest.cs changed), the join test, the design check citing the smoke, the translations
#      and the client run of the staged DLL. The joint with TerroritySmellatory is CARRIED (STATUS.md, "0.3.0 release record").
#   C  ONLY after the owner's verdicts on the redo page (a Change could move the DLL): the fold, then the 0.2.0 -> 0.3.0 upgrade
#      (tools\gmw-upgrade\run-upgrade.ps1, both sides: Steam must be running for the client side) on the zip the fold made.
# Every job goes through %USERPROFILE%\valheim-testbed\heavy.ps1, queued, never polled. A step's exit code is its verdict
# (0 PASS, 1 FAIL, 4 NOT ASSESSED, 2/3 could not run); the part stops at the first step that is not 0 and says which.
# Logs: %USERPROFILE%\valheim-testbed\autotest-guildymcwarface\chains\turn-030-<part>-<time>\.
param([Parameter(Mandatory = $true)][ValidateSet('A', 'B', 'C')][string]$Part)
$ErrorActionPreference = 'Stop'
$Mod = (Resolve-Path "$PSScriptRoot\..").Path
Set-Location $Mod
$Gate = "$env:USERPROFILE\valheim-testbed\heavy.ps1"
$Staged = "$Mod\HexiumDist\plugins\GuildyMcWarface.dll"
$Built = "$Mod\bin\Release\net48\GuildyMcWarface.dll"
$Ev = "$env:USERPROFILE\valheim-testbed\autotest-guildymcwarface\chains\turn-030-$Part-" + (Get-Date -Format yyyyMMdd-HHmmss)
New-Item -ItemType Directory -Force $Ev | Out-Null
$PS = @('powershell', '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File')

# The build under test: the staged DLL must be the built one, and no source newer than it.
$sh = (Get-FileHash $Staged).Hash; $bh = (Get-FileHash $Built).Hash
$newer = @(Get-ChildItem "$Mod\src" -Recurse -File | Where-Object { $_.LastWriteTime -gt (Get-Item $Built).LastWriteTime })
Write-Output "[turn] part $Part on DLL $($sh.Substring(0,16).ToLower()) (built $($bh.Substring(0,16).ToLower())); logs $Ev"
if ($sh -ne $bh) { Write-Output "[turn] STOP: the staged DLL is not the built one: stage it first (gate-run step 4)"; exit 3 }
if ($newer.Count -gt 0) { Write-Output "[turn] STOP: $($newer.Count) source file(s) newer than the DLL (e.g. $($newer[0].Name)): rebuild first"; exit 3 }

function Step($label, $cap, [string[]]$cmd) {
  $log = "$Ev\$label.log"
  Write-Output "[turn] $label ($cap): $($cmd -join ' ')"
  $eap = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
  & powershell -NoProfile -ExecutionPolicy Bypass -File $Gate $cap $label @cmd 2>&1 | Where-Object { $_ -notmatch '^heavy.ps1: waiting' } | Tee-Object -FilePath $log | Select-String 'VERDICT|RESULT|failed of|exit|FAIL' | Select-Object -Last 4
  $code = $LASTEXITCODE; $ErrorActionPreference = $eap
  Add-Content "$Ev\turn.txt" "$label exit $code" -Encoding utf8
  if ($code -ne 0) { Write-Output "[turn] $label exited ${code}: the part stops here (0 PASS, 1 FAIL, 4 NOT ASSESSED, 2/3 could not run)"; exit $code }
}

switch ($Part) {
  'A' {
    Step 'gmw-client' '6G' ($PS + @('tools\gmw-autotest\run-autotest.ps1', '-Staged'))
    $run = (Get-Content "$env:USERPROFILE\valheim-testbed\autotest-guildymcwarface\last-run.txt" -ErrorAction SilentlyContinue | Select-Object -First 1)
    Write-Output "[turn] A done. The redo page: python tools\review\make_feature_page.py review\feature-030-r3 $(Split-Path $run -Leaf)"
  }
  'B' {
    Step 'gmw-server' '6G' ($PS + @('tools\server-smoke.ps1', '-Dll', $Staged))
    Step 'gmw-join' '8G' ($PS + @('tools\gmw-autotest\run-join.ps1'))
    Step 'gmw-translations' '4G' @('python', '-X', 'utf8', '-I', 'tools\check_translations.py')
    $dc = @('python', '-I', "$env:USERPROFILE\.claude\skills\design-check\scripts\design_check.py", '--project', '.',
            '--results', "$Ev\gmw-translations.log", '--smoke', "$Ev\gmw-server.log")
    $f = Get-ChildItem "$env:USERPROFILE\valheim-testbed\autotest-guildymcwarface\runs\*\results.txt" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending |
         Where-Object { $h = Join-Path $_.DirectoryName 'dll.sha256'; (Test-Path $h) -and (Select-String -Path $h -SimpleMatch $sh -Quiet) } | Select-Object -First 1
    if ($f) { $dc += @('--results', $f.FullName); Write-Output "[turn] the design check cites the client run $($f.Directory.Name) (it ran this DLL)" }
    else { Write-Output "[turn] no client run of this DLL to cite: run part A first"; exit 3 }
    Step 'gmw-design-check' '4G' $dc
    Write-Output "[turn] B done: smoke, join, design check on DLL $($sh.Substring(0,16).ToLower()). The joint with TerroritySmellatory is carried."
  }
  'C' {
    Step 'gmw-fold' '4G' @('python', '-I', '-B', '-X', 'utf8', 'fold-package.py')
    Step 'gmw-upgrade' '6G' ($PS + @('tools\gmw-upgrade\run-upgrade.ps1'))
    Write-Output "[turn] C done: folded and the 0.2.0 -> 0.3.0 upgrade checked on the zip that ships."
  }
}
