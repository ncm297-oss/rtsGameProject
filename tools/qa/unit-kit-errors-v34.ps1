# QA (M6-V34, BUG-1954): the unit kit reach bound (tools/art/build_building.py UNIT_REACH = 10 m) at and around its edge, on
# every axis and sign, through rotation and the non-box shapes; rows the developer's tools/art/test-unit-kit-errors.ps1 does
# not list. Same harness as tools/qa/unit-kit-errors-v33.ps1: each case is one entry in a scratch manifest, built into a
# scratch repo root, nothing under the real repo is written. A refusal case wants a FAIL line holding its text, a non-zero
# exit and no model; an accept case (text 'RESULT') wants a RESULT line, exit 0 and the model written. Cases:
#   edge10      a box whose corner is exactly 10.0 m out on +x (9.75 + 0.25, exact in binary) -> accepted (not over)
#   justover    a box whose corner is 10.01 m out on +x                                     -> FAIL ... reaches 10.01 m
#   rotover     a box 9.95 m out axis-aligned, turned 45 degrees about y: corner 10.03 m    -> FAIL ... reaches 10.03 m
#   negx        a small box at x -11                                                        -> FAIL ... reaches 11.1 m
#   high        a small box up at y 20 (far, small, above the ground; at is its base) -> FAIL ... reaches 20.2 m
#   farsmall    a 1 cm box 50 m out on +z                                                   -> FAIL ... reaches 50 m
#   tall10      a pole exactly 10 m tall from the ground                                    -> accepted
#   ridge       a ridge 21 m long along z                                                   -> FAIL ... reaches 10.5 m
#   cylx        a cylinder 20 m long along x                                                -> accepted (its ends reach exactly 10.0 m: not over)
#   cone        a cone 0.4 m wide at x 10.5                                                 -> FAIL ... reaches 10.7 m
#   neginf      an at of -Infinity                                                          -> FAIL ... at (the finite-number check before the bound)
# Needs Blender 5.2 (as tools/import-assets.ps1 finds it).
# Usage: powershell -File tools/qa/unit-kit-errors-v34.ps1 [-Work <dir>]   prints UNIT KIT ERRORS V34 PASS / FAIL lines; exit 0 / 1.
param([string]$Blender = '', [string]$Work = '')
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$builder = Join-Path $repo 'tools\art\build_building.py'
if (-not $Blender) { $Blender = $env:BLENDER }
if (-not $Blender) { $Blender = [Environment]::GetEnvironmentVariable('BLENDER', 'User') }
if (-not $Blender) { $Blender = 'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe' }
if (-not (Test-Path -LiteralPath $Blender -PathType Leaf)) { Write-Host "FAIL: Blender not found at '$Blender'"; exit 2 }

if (-not $Work) { $Work = Join-Path ([IO.Path]::GetTempPath()) "rts-unit-kit-errors-v34-$PID" }
if (Test-Path -LiteralPath $Work) { Remove-Item -Recurse -Force -LiteralPath $Work }
$root = Join-Path $Work 'root'
New-Item -ItemType Directory -Force $root | Out-Null

$head = '"maxTriangles": 3000, "tileSize": 32, "viewElevationDegrees": 15, "team": ["cloth"], "teamShade": 0.8'
$dest = '"destination": "game/assets/models/malazan/test_machine/test_machine.glb"'
$cloth = '{ "shape": "box", "size": [0.6, 0.2, 0.1], "at": [0, 0.5, -0.7], "role": "cloth" }'
$tc = '{ "timber": "#8a6d4a" }'
function Entry([string]$parts) {
    "{ `"rigidModels`": [ { `"id`": `"test_machine`", $dest, $head, `"colours`": $tc, `"kit`": [ $parts ] } ] }"
}
function Part([string]$shape, [string]$x) { "{ `"shape`": `"$shape`", `"role`": `"timber`", $x }" }
$p1 = 'test_machine: kit part 1'  # parts count from 0: the cloth is part 0
$cases = [ordered]@{
    edge10   = @{ text = 'RESULT'; json = (Entry "$cloth, $(Part box '"size": [0.5, 0.5, 0.5], "at": [9.75, 0, 0]')") }
    justover = @{ text = "$p1 (box, role timber): reaches 10.01 m"; json = (Entry "$cloth, $(Part box '"size": [0.52, 0.5, 0.5], "at": [9.75, 0, 0]')") }
    rotover  = @{ text = "$p1 (box, role timber): reaches 10.03 m"; json = (Entry "$cloth, $(Part box '"size": [0.4, 0.2, 0.4], "at": [9.75, 0, 0], "rotate": [0, 45, 0]')") }
    negx     = @{ text = "$p1 (box, role timber): reaches 11.1 m"; json = (Entry "$cloth, $(Part box '"size": [0.2, 0.2, 0.2], "at": [-11, 0, 0]')") }
    high     = @{ text = "$p1 (box, role timber): reaches 20.2 m"; json = (Entry "$cloth, $(Part box '"size": [0.2, 0.2, 0.2], "at": [0, 20, 0]')") }
    farsmall = @{ text = "$p1 (box, role timber): reaches 50"; json = (Entry "$cloth, $(Part box '"size": [0.01, 0.01, 0.01], "at": [0, 0, 50]')") }
    tall10   = @{ text = 'RESULT'; json = (Entry "$cloth, $(Part pole '"size": [0.05, 10, 0.05], "at": [0, 0, 0]')") }
    ridge    = @{ text = "$p1 (ridge, role timber): reaches 10.5 m"; json = (Entry "$cloth, $(Part ridge '"axis": "z", "size": [0.5, 0.5, 21], "at": [0, 0, 0]')") }
    cylx     = @{ text = 'RESULT'; json = (Entry "$cloth, $(Part cylinder '"axis": "x", "sides": 8, "size": [20, 0.4, 0.4], "at": [0, 0.2, 0]')") }
    cone     = @{ text = "$p1 (cone, role timber): reaches 10.7 m"; json = (Entry "$cloth, $(Part cone '"sides": 8, "size": [0.4, 0.4, 0.4], "at": [10.5, 0, 0]')") }
    neginf   = @{ text = "$p1 (box, role timber): at"; json = ((Entry "$cloth, $(Part box '"size": [0.2, 0.2, 0.2], "at": ["__NInf__", 0, 0]')") -replace '"__NInf__"', '-Infinity') }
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
    if ($c.text -eq 'RESULT') { $ok = $result -and -not $fail -and $p.ExitCode -eq 0 -and $written }
    else { $ok = $fail -and $fail.Contains($c.text) -and -not $result -and $p.ExitCode -ne 0 -and -not $written }
    Write-Host ("{0,-9} {1}  {2,5:0.0} s  {3}" -f $name, $(if ($ok) { 'ok  ' } else { 'FAIL' }), $watch.Elapsed.TotalSeconds, $said)
    if (-not $ok) { $failures.Add("${name}: want '$($c.text)', got: $said") }
}
foreach ($f in $failures) { Write-Host "UNIT KIT ERRORS V34 FAIL: $f" }
if ($failures.Count -eq 0) { Write-Host 'UNIT KIT ERRORS V34 PASS'; exit 0 }
exit 1
