# QA (M6-V33): bad rigid unit kits (tools/art/build_building.py --unit, the manifest's "rigidModels") the developer's
# tools/art/test-unit-kit-errors.ps1 does not list: BUG-1952's shapes and kit-errors-v32's rows on a unit entry, plus the
# shapes only a unit can take (no footprint bounds it). Same harness as tools/qa/kit-errors-v32.ps1: each case is one entry
# in a scratch manifest, built into a scratch repo root, nothing under the real repo is written. Each refusal case wants a
# FAIL line holding its text, a non-zero exit and no model. Cases:
#   negsize     a size [-0.2, 1, 0.2]                               -> FAIL ... kit part 1 ... not three finite sizes over 0
#   strsize     a size ["0.2", 1, 0.2]                              -> FAIL ... kit part 1 ... size
#   rotnan      a rotate [0, NaN, 0]                                -> FAIL ... kit part 1 ... rotate
#   sidesfloat  a cylinder with sides 4.5                           -> FAIL ... kit part 1 ... sides
#   emptykit    "kit": []                                           -> FAIL ... kit has no parts
#   kitmap      "kit": {} (a map, not a list)                       -> FAIL ... kit has no parts
#   colourslist "colours" is a list, not a map                      -> FAIL ... test_machine
#   unknownrole a part whose role is in neither colours nor team    -> FAIL ... role has no colour
#   keep        an entry with a "keep" box                          -> FAIL ... it takes no "keep"
#   rolelist    a part whose role is a list (BUG-1952's shape)      -> FAIL ... test_machine (a FAIL line, not only a traceback)
#   partstr     a part that is a string (BUG-1952's shape)          -> FAIL ... test_machine
#   huge        a size of 1e308 (finite): no footprint bounds a unit -> FAIL (any clear line) and no model
#   noteam      no part has a team role: the model has no team surface, so the view would silently draw a capsule -> FAIL
# rolelist / partstr fail on buildings too (BUG-1952, open); here they show the unit path shares it.
# Needs Blender 5.2 (as tools/import-assets.ps1 finds it).
# Usage: powershell -File tools/qa/unit-kit-errors-v33.ps1 [-Work <dir>]   prints UNIT KIT ERRORS V33 PASS / FAIL lines; exit 0 / 1.
param([string]$Blender = '', [string]$Work = '')
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$builder = Join-Path $repo 'tools\art\build_building.py'
if (-not $Blender) { $Blender = $env:BLENDER }
if (-not $Blender) { $Blender = [Environment]::GetEnvironmentVariable('BLENDER', 'User') }
if (-not $Blender) { $Blender = 'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe' }
if (-not (Test-Path -LiteralPath $Blender -PathType Leaf)) { Write-Host "FAIL: Blender not found at '$Blender'"; exit 2 }

if (-not $Work) { $Work = Join-Path ([IO.Path]::GetTempPath()) "rts-unit-kit-errors-v33-$PID" }
if (Test-Path -LiteralPath $Work) { Remove-Item -Recurse -Force -LiteralPath $Work }
$root = Join-Path $Work 'root'
New-Item -ItemType Directory -Force $root | Out-Null

$head = '"maxTriangles": 3000, "tileSize": 32, "viewElevationDegrees": 15, "team": ["cloth"], "teamShade": 0.8'
$dest = '"destination": "game/assets/models/malazan/test_machine/test_machine.glb"'
$cloth = '{ "shape": "box", "size": [0.6, 0.2, 0.1], "at": [0, 0.5, -0.7], "role": "cloth" }'
$frame = '{ "shape": "box", "size": [0.8, 0.2, 1.6], "at": [0, 0.3, 0], "role": "timber" }'
$tc = '{ "timber": "#8a6d4a" }'
function Entry([string]$parts, [string]$colours = $tc, [string]$extra = '') {
    "{ `"rigidModels`": [ { `"id`": `"test_machine`", $dest, $head, `"colours`": $colours, `"kit`": [ $parts ]$extra } ] }"
}
function Raw([string]$kit) { "{ `"rigidModels`": [ { `"id`": `"test_machine`", $dest, $head, `"colours`": $tc, `"kit`": $kit } ] }" }
function Part([string]$x) { "{ `"shape`": `"box`", `"role`": `"timber`", $x }" }
$p1 = 'test_machine: kit part 1'
$cases = [ordered]@{
    negsize     = @{ text = "$p1 (box, role timber): size"; json = (Entry "$cloth, $(Part '"size": [-0.2, 1, 0.2], "at": [0, 0, 0]')") }
    strsize     = @{ text = "$p1 (box, role timber): size"; json = (Entry "$cloth, $(Part '"size": ["0.2", 1, 0.2], "at": [0, 0, 0]')") }
    rotnan      = @{ text = "$p1 (box, role timber): rotate"; json = (Entry "$cloth, $(Part '"size": [0.2, 1, 0.2], "at": [0, 0, 0], "rotate": [0, NaN, 0]')") }
    sidesfloat  = @{ text = "$p1 (cylinder, role timber): sides"; json = (Entry "$cloth, { `"shape`": `"cylinder`", `"role`": `"timber`", `"size`": [0.4, 1, 0.4], `"at`": [0, 0, 0], `"sides`": 4.5 }") }
    emptykit    = @{ text = 'test_machine: kit has no parts'; json = (Raw '[]') }
    kitmap      = @{ text = 'test_machine: kit has no parts'; json = (Raw '{}') }
    colourslist = @{ text = 'test_machine'; json = (Entry "$cloth, $frame" '["#8a6d4a"]') }
    unknownrole = @{ text = "$p1 (box, role brass): role has no colour"; json = (Entry "$cloth, { `"shape`": `"box`", `"role`": `"brass`", `"size`": [0.2, 1, 0.2], `"at`": [0, 0, 0] }") }
    keep        = @{ text = 'it takes no "keep"'; json = (Entry "$cloth, $frame" $tc ', "keep": { "min": [0, 0, 0], "max": [1, 1, 1] }') }
    rolelist    = @{ text = 'test_machine'; json = (Entry "$cloth, { `"shape`": `"box`", `"role`": [`"timber`"], `"size`": [0.2, 1, 0.2], `"at`": [0, 0, 0] }") }
    partstr     = @{ text = 'test_machine'; json = (Entry "$cloth, `"timber`"") }
    huge        = @{ text = 'test_machine'; json = (Entry "$cloth, $(Part '"size": [1e308, 1, 0.2], "at": [0, 0, 0]')") }
    noteam      = @{ text = 'test_machine'; json = (Entry "$frame") }
}
$glb = Join-Path $root 'game\assets\models\malazan\test_machine\test_machine.glb'
$failures = New-Object System.Collections.Generic.List[string]
foreach ($name in $cases.Keys) {
    $c = $cases[$name]
    $manifest = Join-Path $Work "$name.json"
    [IO.File]::WriteAllText($manifest, $c.json)
    Remove-Item -LiteralPath $glb -ErrorAction SilentlyContinue
    $log = Join-Path $Work "$name.log"
    $argList = @('-b', '--factory-startup', '-P', "`"$builder`"", '--', '--manifest', "`"$manifest`"", '--source-root', "`"$Work`"",
        '--repo', "`"$root`"", '--work', "`"$(Join-Path $Work "w-$name")`"", '--unit', 'test_machine')
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $Blender -ArgumentList ($argList -join ' ') -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $null = $p.Handle
    if (-not $p.WaitForExit(300000)) { cmd /c "taskkill /T /F /PID $($p.Id) >nul 2>&1"; $p.WaitForExit(10000) | Out-Null }
    $lines = @(Get-Content -LiteralPath $log)
    $fail = $lines | Where-Object { $_ -like 'FAIL *' } | Select-Object -First 1
    $result = $lines | Where-Object { $_ -like 'RESULT *' } | Select-Object -First 1
    $trace = @(Get-Content -LiteralPath "$log.err") + $lines | Where-Object { $_ -match 'Traceback|Error:' } | Select-Object -First 1
    $written = Test-Path -LiteralPath $glb
    $said = if ($fail) { $fail } elseif ($result) { "RESULT (exit $($p.ExitCode), model written: $written)" } else { "no FAIL or RESULT line (exit $($p.ExitCode)) $trace" }
    $ok = $fail -and $fail.Contains($c.text) -and -not $result -and $p.ExitCode -ne 0 -and -not $written
    Write-Host ("{0,-11} {1}  {2,5:0.0} s  {3}" -f $name, $(if ($ok) { 'ok  ' } else { 'FAIL' }), $watch.Elapsed.TotalSeconds, $said)
    if (-not $ok) { $failures.Add("${name}: want a FAIL line holding '$($c.text)' and no model, got: $said") }
}
foreach ($f in $failures) { Write-Host "UNIT KIT ERRORS V33 FAIL: $f" }
if ($failures.Count -eq 0) { Write-Host 'UNIT KIT ERRORS V33 PASS'; exit 0 }
exit 1
