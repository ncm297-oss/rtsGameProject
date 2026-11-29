# QA (M6-VH11): neighbours of BUG-1952's two inputs (a part that is not an object, a role that is a list), built by
# tools/art/build_building.py into a scratch repo root (kit-errors-v32.ps1's harness; nothing under the real repo is written).
# Each case wants a FAIL line holding its text (the entry's id, and where it says so the part), a non-zero exit and no model.
#   rolenull       a part whose role is null                       -> FAIL ... whirlwind_tent: kit part 1
#   roleint        a part whose role is 3                          -> FAIL ... whirlwind_tent: kit part 1
#   roleobj        a part whose role is an object                  -> FAIL ... whirlwind_tent: kit part 1
#   partnum        a part that is the number 5                     -> FAIL ... whirlwind_tent: kit part 1
#   partnull       a part that is null                             -> FAIL ... whirlwind_tent: kit part 1
#   partlist       a part that is a list                           -> FAIL ... whirlwind_tent: kit part 1
#   part0str       the first part a string                         -> FAIL ... whirlwind_tent: kit part 0
#   coloursstr     "colours" is a string                           -> FAIL ... whirlwind_tent
#   coloursnull    "colours" is null                               -> FAIL ... whirlwind_tent
#   coloursval     "colours" maps a role to a list, not a colour   -> FAIL ... whirlwind_tent
#   teamstr        "team" is a string, not a list                  -> FAIL ... whirlwind_tent
#   teamdicts      "team" is a list of objects                     -> FAIL ... whirlwind_tent
#   kitobj         "kit" is an object, not a list                  -> FAIL ... whirlwind_tent
# Needs Blender 5.2 (as tools/import-assets.ps1 finds it).
# Usage: powershell -File tools/qa/kit-errors-vh11.ps1 [-Work <dir>]   prints KIT ERRORS VH11 PASS / FAIL lines; exit 0 / 1.
param([string]$Blender = '', [string]$Work = '')
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$builder = Join-Path $repo 'tools\art\build_building.py'
if (-not $Blender) { $Blender = $env:BLENDER }
if (-not $Blender) { $Blender = [Environment]::GetEnvironmentVariable('BLENDER', 'User') }
if (-not $Blender) { $Blender = 'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe' }
if (-not (Test-Path -LiteralPath $Blender -PathType Leaf)) { Write-Host "FAIL: Blender not found at '$Blender'"; exit 2 }

if (-not $Work) { $Work = Join-Path ([IO.Path]::GetTempPath()) "rts-kit-errors-vh11-$PID" }
if (Test-Path -LiteralPath $Work) { Remove-Item -Recurse -Force -LiteralPath $Work }
$root = Join-Path $Work 'root'
$data = Join-Path $root 'game\data\factions\whirlwind'
New-Item -ItemType Directory -Force $data | Out-Null
Copy-Item (Join-Path $repo 'game\data\factions\whirlwind\buildings.json') $data

$cloth = '{ "shape": "ridge", "size": [2.5, 2.0, 2.5], "at": [0, 0, 0], "role": "cloth" }'
$dest = '"destination": "game/assets/models/whirlwind/whirlwind_tent/whirlwind_tent.glb"'
$common = '"maxTriangles": 5000, "tileSize": 32, "viewElevationDegrees": 15, "teamShade": 0.8'
$pc = '{ "pole": "#5a4330" }'
$goodPole = '{ "shape": "pole", "size": [0.1, 1, 0.1], "at": [0, 0, 0], "role": "pole" }'
function Entry([string]$kit, [string]$colours = $pc, [string]$team = '["cloth"]') {
    "{ `"buildings`": [ { `"id`": `"whirlwind_tent`", $dest, $common, `"team`": $team, `"colours`": $colours, `"kit`": $kit } ] }"
}
function Role([string]$role) { "{ `"shape`": `"box`", `"role`": $role, `"size`": [0.2, 1, 0.2], `"at`": [0, 0, 0] }" }
$p1 = 'whirlwind_tent: kit part 1'
$cases = [ordered]@{
    rolenull    = @{ text = $p1; json = (Entry "[ $cloth, $(Role 'null') ]") }
    roleint     = @{ text = $p1; json = (Entry "[ $cloth, $(Role '3') ]") }
    roleobj     = @{ text = $p1; json = (Entry "[ $cloth, $(Role '{ "name": "pole" }') ]") }
    partnum     = @{ text = $p1; json = (Entry "[ $cloth, 5 ]") }
    partnull    = @{ text = $p1; json = (Entry "[ $cloth, null ]") }
    partlist    = @{ text = $p1; json = (Entry "[ $cloth, [0.2, 1, 0.2] ]") }
    part0str    = @{ text = 'whirlwind_tent: kit part 0'; json = (Entry "[ `"pole`", $cloth ]") }
    coloursstr  = @{ text = 'whirlwind_tent'; json = (Entry "[ $cloth, $goodPole ]" '"pole"') }
    coloursnull = @{ text = 'whirlwind_tent'; json = (Entry "[ $cloth, $goodPole ]" 'null') }
    coloursval  = @{ text = 'whirlwind_tent'; json = (Entry "[ $cloth, $goodPole ]" '{ "pole": ["#5a4330"] }') }
    teamstr     = @{ text = 'whirlwind_tent'; json = (Entry "[ $cloth, $goodPole ]" $pc '"cloth"') }
    teamdicts   = @{ text = 'whirlwind_tent'; json = (Entry "[ $cloth, $goodPole ]" $pc '[{ "role": "cloth" }]') }
    kitobj      = @{ text = 'whirlwind_tent'; json = (Entry "{ `"a`": $cloth }") }
}
$glb = Join-Path $root 'game\assets\models\whirlwind\whirlwind_tent\whirlwind_tent.glb'
$failures = New-Object System.Collections.Generic.List[string]
foreach ($name in $cases.Keys) {
    $c = $cases[$name]
    $manifest = Join-Path $Work "$name.json"
    [IO.File]::WriteAllText($manifest, $c.json)
    Remove-Item -LiteralPath $glb -ErrorAction SilentlyContinue
    $log = Join-Path $Work "$name.log"
    $argList = @('-b', '--factory-startup', '-P', "`"$builder`"", '--', '--manifest', "`"$manifest`"", '--source-root', "`"$Work`"",
        '--repo', "`"$root`"", '--work', "`"$(Join-Path $Work "w-$name")`"", '--building', 'whirlwind_tent')
    $p = Start-Process -FilePath $Blender -ArgumentList ($argList -join ' ') -NoNewWindow -Wait -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $lines = @(Get-Content -LiteralPath $log)
    $fail = $lines | Where-Object { $_ -like 'FAIL *' } | Select-Object -First 1
    $result = $lines | Where-Object { $_ -like 'RESULT *' } | Select-Object -First 1
    $written = Test-Path -LiteralPath $glb
    $said = if ($fail) { $fail } elseif ($result) { "RESULT (exit $($p.ExitCode), model written: $written)" } else { "no FAIL or RESULT line (exit $($p.ExitCode))" }
    $ok = $fail -and $fail.Contains($c.text) -and -not $result -and $p.ExitCode -ne 0 -and -not $written
    Write-Host ("{0,-11} {1}  {2}" -f $name, $(if ($ok) { 'ok  ' } else { 'FAIL' }), $said)
    if (-not $ok) { $failures.Add("${name}: want a FAIL line holding '$($c.text)' and no model, got: $said") }
}
foreach ($f in $failures) { Write-Host "KIT ERRORS VH11 FAIL: $f" }
if ($failures.Count -eq 0) { Write-Host 'KIT ERRORS VH11 PASS'; exit 0 }
exit 1
