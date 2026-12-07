# The tents' fit test (beds, storage, players, the game's shelter rule) through the job gate (one small lane, 4G).
#   powershell -NoProfile -ExecutionPolicy Bypass -File run-fit.ps1 [-Out <folder name under art\preview>]
[CmdletBinding(PositionalBinding = $false)]
param([string]$Out = "shapes-v1")
$art = Split-Path -Parent $PSScriptRoot
$blender = "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe"
powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 4G outposts-fit $blender `
    -b --factory-startup --python-exit-code 1 -P "$PSScriptRoot\op_fit.py" -- "$art\preview\$Out" 2>&1 |
    Select-String -Pattern "OP_FIT|OP_DONE|Error|Traceback|File ""|assert|Exception"
exit $LASTEXITCODE
