# Build and preview the shape pass through the job gate (one small lane, 4G).
#   powershell -NoProfile -ExecutionPolicy Bypass -File run-shapes.ps1 [-Out <folder name under art\preview>] [asset ids | all] [lineup] [blend]
[CmdletBinding(PositionalBinding = $false)]
param([string]$Out = "shapes-v1", [Parameter(ValueFromRemainingArguments = $true)][string[]]$Rest)
$art = Split-Path -Parent $PSScriptRoot
$blender = "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe"
if (-not $Rest) { $Rest = @("all", "lineup", "camp", "blend") }
powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 4G outposts-shapes $blender `
    -b --factory-startup --python-exit-code 1 -P "$PSScriptRoot\op_build.py" -- "$art\preview\$Out" @Rest 2>&1 |
    Select-String -Pattern "OP_STAT|OP_DONE|Error|Traceback|File ""|assert|Exception"
exit $LASTEXITCODE
