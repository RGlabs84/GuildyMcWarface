# unity-build.ps1 [-Method Gmw.Bundle.All] : runs one editor step of the kit's Unity project in batch mode, WITH a
# graphics device (never -nographics: renders and texture bakes come back empty with no error).
#
# ALWAYS through the machine's gate:
#   powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 6G gmw-unity powershell -NoProfile -ExecutionPolicy Bypass -File <this file>
#
# Gmw.Bundle.All = import, materials, prefabs, the tents' fit test, icons, the LZ4 bundle and the probe of the built file.
# Each step writes Unity\Reports\<step>.txt ending in a VERDICT line; the bundle goes to Unity\AssetBundles\ and is
# copied to HexiumDist\plugins\ when every step passed.
# Unity needs its licence: Unity Hub must be RUNNING and signed in, or the editor exits 198 ("No valid Unity Editor license").
# Exit 0 every step passed, 1 a step failed, 2 could not run.
param([string]$Method = 'Gmw.Bundle.All')
$ErrorActionPreference = 'Stop'
$Mod = (Resolve-Path "$PSScriptRoot\..").Path
$Proj = "$Mod\Unity"
$Editor = 'C:\Program Files\Unity\Hub\Editor\6000.0.85f2\Editor\Unity.exe'
if (-not (Test-Path $Editor)) { Write-Output "unity-build: $Editor is missing (the game's Unity version, see libs-Tools\CURRENT-GAME-VERSION.md)"; exit 2 }
if (@(Get-Process 'Unity Hub' -ErrorAction SilentlyContinue).Count -eq 0) { Write-Output 'unity-build: Unity Hub is not running; the editor will have no licence. Start the Hub (signed in) and run this again.'; exit 2 }

# the art, as exported: FBX and textures are copied in, never edited here
New-Item -ItemType Directory -Force "$Proj\Assets\Outposts\Models", "$Proj\Assets\Outposts\Textures", "$Proj\Reports", "$Proj\Logs" | Out-Null
Copy-Item "$Mod\art\export\OP_*.fbx" "$Proj\Assets\Outposts\Models\" -Force
Get-ChildItem "$Mod\art\textures\op_*.png" | Copy-Item -Destination "$Proj\Assets\Outposts\Textures\" -Force
Get-ChildItem "$Proj\Reports\*.txt" -ErrorAction SilentlyContinue | Remove-Item -Force

$log = "$Proj\Logs\" + ($Method -replace '[^\w]', '_') + '.log'
$p = Start-Process -FilePath $Editor -PassThru -Wait -ArgumentList @('-batchmode', '-projectPath', "`"$Proj`"", '-executeMethod', $Method, '-logFile', "`"$log`"")
$code = $p.ExitCode
Write-Output "unity-build: $Method exited $code (log $log)"
if ($code -eq 198) { Write-Output 'unity-build: exit 198 = no licence. Is Unity Hub signed in?' }
Get-ChildItem "$Proj\Reports\*.txt" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | ForEach-Object { '{0,-10} {1}' -f $_.BaseName, ((Get-Content $_.FullName | Select-String '^VERDICT' | Select-Object -Last 1).Line) }
if (-not (Get-ChildItem "$Proj\Reports\*.txt" -ErrorAction SilentlyContinue)) {
  Write-Output 'unity-build: no report was written; compile errors, if any:'
  Select-String -Path $log -Pattern 'error CS\d+' -ErrorAction SilentlyContinue | Select-Object -First 20 | ForEach-Object { $_.Line }
}
if ($code -eq 0 -and $Method -eq 'Gmw.Bundle.All') {
  New-Item -ItemType Directory -Force "$Mod\HexiumDist\plugins" | Out-Null
  Copy-Item "$Proj\AssetBundles\guildymcwarface_kit" "$Mod\HexiumDist\plugins\" -Force
  Write-Output "unity-build: bundle copied to HexiumDist\plugins ($([int]((Get-Item "$Mod\HexiumDist\plugins\guildymcwarface_kit").Length / 1KB)) KB)"
}
exit $(if ($code -eq 0) { 0 } elseif ($code -eq 1) { 1 } else { 2 })
