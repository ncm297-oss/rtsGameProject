# M6-V33: proves that tools/art/build_building.py --unit (a rigid unit model from the manifest's "rigidModels", kit parts
# alone) refuses a bad unit kit with a clear FAIL line and writes no model, and builds a good one: check_kit's refusals
# (tools/art/test-kit-errors.ps1, the buildings' rows) hold for a unit kit too. Each case is one entry in a scratch manifest,
# built by Blender into a scratch repo root, so nothing under the real repo is written. A unit has no footprint, so a
# part far from the origin is no error (the "wide" row). Cases:
#   ok          a three-part machine                                -> RESULT ("kind": "unit"), a .glb written
#   wide        a part 3 m from the origin (no footprint to leave)  -> RESULT
#   nan         a part whose size holds NaN                         -> FAIL ... not three finite sizes over 0
#   inf         a part whose at holds Infinity                      -> FAIL ... not three finite numbers
#   unknownkey  a part with "turn" (not "rotate")                   -> FAIL ... unknown key turn
#   nocolours   an entry with no "colours" key                      -> FAIL ... has no "colours" map
#   source      an entry with a pack "source"                       -> FAIL ... kit parts alone; it takes no "source"
#   nokit       an entry with no kit                                -> FAIL ... a unit model needs a kit
#   under       a part reaching under the ground                    -> FAIL ... under the ground
#   noid        --unit names an id the manifest's rigidModels lacks -> FAIL ... no rigid unit model
# M6-V34 (BUG-1954): a unit kit part must stay within 10 m of the origin along every axis (build_building.py UNIT_REACH):
#   inside      a small part whose corners reach 9.95 m             -> RESULT
#   far         a small part 10.5 m out on x (corner 10.6)          -> FAIL ... reaches 10.6 m from the origin, over 10 m
#   farneg      a small part 12 m out on -z                         -> FAIL ... reaches 12.1 m
#   tall        a pole 10.2 m tall                                  -> FAIL ... reaches 10.2 m
#   huge        a size of 1e308 (finite in JSON, inf in float32)    -> FAIL ... reaches a point that is not finite
#   overflow    a size and at of 1.7e308 (their sum overflows)      -> FAIL ... reaches a point that is not finite
# M6-V35: moving parts (an entry's "movingParts", a part's "part"):
#   moving      an arm (a swing) carrying a stone (a shot)          -> RESULT with "parts": arm and stone, a .glb written
#   partname    a part naming no movingParts entry                  -> FAIL ... is not the name of one of the entry's movingParts
#   nobody      a movingParts entry no kit part belongs to          -> FAIL ... no kit part belongs to it
#   shotparent  a shot whose parent is not a swing                  -> FAIL ... a shot rides a swing
#   swingaxis   a swing about axis "w"                              -> FAIL ... axis "w" is not one of x, y, z
#   swingzero   a swing of 0 degrees                                -> FAIL ... is not a finite turn within 180 degrees
#   movingkey   a moving part with "turn"                           -> FAIL ... unknown key turn
# M6-V36 (BUG-1985): the view moves one swing, one shot and one hang, on a body:
#   twoswings   two swings                                          -> FAIL ... a second swing (the first is "arm")
#   twoshots    one swing carrying two shots                        -> FAIL ... a second shot (the first is "stone")
#   twohangs    two hangs                                           -> FAIL ... a second hang (the first is "log")
#   nobodyleft  every kit part on the arm (no body left)            -> FAIL ... the body keeps none
# M6-V36: the hang (a part on ropes, the Ram's log) and its ropes ("rope": true):
#   hang        a log on two ropes                                  -> RESULT with "parts": log and log_ropes
#   hangswing   a swing and a hang in one entry (both drawn)        -> RESULT with "parts": arm, log and log_ropes
#   hangparent  a hang with a parent                                -> FAIL ... a hang hangs from the body; it takes no parent
#   hangturn    a hang of 90 degrees                                -> FAIL ... a hang's ropes turn less than 90 degrees
#   hanglength  a hang with ropeLength 0                            -> FAIL ... ropeLength 0 is not a finite length over 0
#   swinglength a swing with a ropeLength                           -> FAIL ... a swing takes no ropeLength
#   ropeswing   "rope": true on a swing's part                      -> FAIL ... a rope is "rope": true on a kit part of a hang
#   ropesonly   a hang whose only kit parts are ropes               -> FAIL ... no kit part belongs to it ("part": "log", not a rope)
# NaN and Infinity are written as the strings __NaN__ / __Inf__ and replaced in the text by the bare tokens (json.load reads
# them), as test-kit-errors.ps1 does. Needs Blender 5.2 (found as tools/import-assets.ps1 finds it); no pack file is read.
# Usage: powershell -File tools/art/test-unit-kit-errors.ps1   prints UNIT KIT ERRORS TEST PASS and exits 0, else FAIL lines, exit 1.
param([string]$Blender = '')
$ErrorActionPreference = 'Stop'
$builder = Join-Path $PSScriptRoot 'build_building.py'
if (-not $Blender) { $Blender = $env:BLENDER }
if (-not $Blender) { $Blender = [Environment]::GetEnvironmentVariable('BLENDER', 'User') }
if (-not $Blender) { $Blender = 'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe' }
if (-not (Test-Path -LiteralPath $Blender -PathType Leaf)) { Write-Host "FAIL: Blender not found at '$Blender'"; exit 2 }

$work = Join-Path ([IO.Path]::GetTempPath()) "rts-unit-kit-errors-test-$PID"
if (Test-Path -LiteralPath $work) { Remove-Item -Recurse -Force -LiteralPath $work }
$root = Join-Path $work 'root'
New-Item -ItemType Directory -Force $root | Out-Null

$frame = @{ shape = 'box'; size = @(0.8, 0.2, 1.6); at = @(0, 0.3, 0); role = 'timber' }
$wheel = @{ shape = 'cylinder'; axis = 'x'; sides = 8; size = @(0.1, 0.5, 0.5); at = @(0.5, 0, 0.5); role = 'timber' }
$cloth = @{ shape = 'box'; size = @(0.6, 0.2, 0.1); at = @(0, 0.5, -0.7); role = 'cloth' }
$arm = @{ shape = 'box'; size = @(0.1, 1.0, 0.1); at = @(0, 0.4, 0.3); rotate = @(40, 0, 0); role = 'timber'; part = 'arm' }
$stone = @{ shape = 'box'; size = @(0.12, 0.1, 0.12); at = @(0, 1.1, 0.9); role = 'timber'; part = 'stone' }
$swing = [ordered]@{ name = 'arm'; motion = 'swing'; pivot = @(0, 0.4, 0.3); axis = 'x'; swingDegrees = -50 }
$shot = [ordered]@{ name = 'stone'; motion = 'shot'; parent = 'arm' }
# M6-V36 / BUG-1985: a second arm and stone, the same kit all on the arm, and a log on two ropes.
$arm2 = @{ shape = 'box'; size = @(0.1, 1.0, 0.1); at = @(0.3, 0.4, 0.3); rotate = @(40, 0, 0); role = 'timber'; part = 'arm2' }
$stone2 = @{ shape = 'box'; size = @(0.12, 0.1, 0.12); at = @(0, 1.0, 0.8); role = 'timber'; part = 'stone2' }
$swing2 = [ordered]@{ name = 'arm2'; motion = 'swing'; pivot = @(0.3, 0.4, 0.3); axis = 'x'; swingDegrees = -40 }
$shot2 = [ordered]@{ name = 'stone2'; motion = 'shot'; parent = 'arm' }
$frameArm = @{ shape = 'box'; size = @(0.8, 0.2, 1.6); at = @(0, 0.3, 0); role = 'timber'; part = 'arm' }
$clothArm = @{ shape = 'box'; size = @(0.6, 0.2, 0.1); at = @(0, 0.5, -0.7); role = 'cloth'; part = 'arm' }
$log = @{ shape = 'cylinder'; axis = 'z'; sides = 8; size = @(0.2, 0.2, 1.0); at = @(0, 0.6, 0); role = 'timber'; part = 'log' }
$log2 = @{ shape = 'cylinder'; axis = 'z'; sides = 8; size = @(0.2, 0.2, 1.0); at = @(0.4, 0.6, 0); role = 'timber'; part = 'log2' }
$rope1 = @{ shape = 'pole'; size = @(0.03, 0.3, 0.03); at = @(0, 0.8, -0.3); role = 'timber'; part = 'log'; rope = $true }
$rope2 = @{ shape = 'pole'; size = @(0.03, 0.3, 0.03); at = @(0, 0.8, 0.3); role = 'timber'; part = 'log'; rope = $true }
$hang = [ordered]@{ name = 'log'; motion = 'hang'; pivot = @(0, 1.1, 0); axis = 'x'; swingDegrees = 30; ropeLength = 0.3 }
$hang2 = [ordered]@{ name = 'log2'; motion = 'hang'; pivot = @(0.4, 1.1, 0); axis = 'x'; swingDegrees = 30; ropeLength = 0.3 }
$cases = [ordered]@{
    ok         = @{ want = 'RESULT'; kit = @($frame, $wheel, $cloth) }
    wide       = @{ want = 'RESULT'; kit = @($frame, $cloth, @{ shape = 'box'; size = @(0.2, 0.2, 0.2); at = @(3, 0, 0); role = 'timber' }) }
    nan        = @{ want = 'kit part 2 (box, role timber): size [nan, 1, 0.2] is not three finite sizes over 0'; kit = @($frame, $cloth, @{ shape = 'box'; size = @('__NaN__', 1, 0.2); at = @(0, 0, 0); role = 'timber' }) }
    inf        = @{ want = 'kit part 2 (box, role timber): at [inf, 0, 0] is not three finite numbers'; kit = @($frame, $cloth, @{ shape = 'box'; size = @(0.2, 1, 0.2); at = @('__Inf__', 0, 0); role = 'timber' }) }
    unknownkey = @{ want = 'kit part 2 (box, role timber): unknown key turn'; kit = @($frame, $cloth, @{ shape = 'box'; size = @(0.2, 1, 0.6); at = @(0, 0, 0); turn = @(0, 90, 0); role = 'timber' }) }
    nocolours  = @{ want = 'test_machine: the entry has no "colours" map'; kit = @($frame, $cloth); noColours = $true }
    source     = @{ want = 'test_machine: a unit model is made from kit parts alone; it takes no "source"'; kit = @($frame, $cloth); source = 'some-pack/some.gltf' }
    nokit      = @{ want = 'test_machine: a unit model needs a kit'; kit = $null }
    under      = @{ want = 'under the ground'; kit = @($frame, $cloth, @{ shape = 'box'; size = @(0.2, 0.5, 0.2); at = @(0, -0.1, 0); role = 'timber' }) }
    noid       = @{ want = 'no rigid unit model other_machine in the manifest'; kit = @($frame, $cloth); id = 'other_machine' }
    # M6-V34 (BUG-1954): a unit kit part stays within UNIT_REACH (10 m) of the origin along every axis, and finite.
    inside     = @{ want = 'RESULT'; kit = @($frame, $cloth, @{ shape = 'box'; size = @(0.2, 0.2, 0.2); at = @(9.85, 0, -9.85); role = 'timber' }) }
    far        = @{ want = 'kit part 2 (box, role timber): reaches 10.6 m from the origin, over 10 m'; kit = @($frame, $cloth, @{ shape = 'box'; size = @(0.2, 0.2, 0.2); at = @(10.5, 0, 0); role = 'timber' }) }
    farneg     = @{ want = 'kit part 2 (box, role timber): reaches 12.1 m from the origin, over 10 m'; kit = @($frame, $cloth, @{ shape = 'box'; size = @(0.2, 0.2, 0.2); at = @(0, 0, -12); role = 'timber' }) }
    tall       = @{ want = 'kit part 2 (pole, role timber): reaches 10.2 m from the origin, over 10 m'; kit = @($frame, $cloth, @{ shape = 'pole'; size = @(0.05, 10.2, 0.05); at = @(0, 0, 0); role = 'timber' }) }
    huge       = @{ want = 'kit part 2 (box, role timber): reaches a point that is not finite'; kit = @($frame, $cloth, @{ shape = 'box'; size = @(1e308, 1, 0.2); at = @(0, 0, 0); role = 'timber' }) }
    overflow   = @{ want = 'kit part 2 (box, role timber): reaches a point that is not finite'; kit = @($frame, $cloth, @{ shape = 'box'; size = @(1.7e308, 1, 0.2); at = @(1.7e308, 0, 0); role = 'timber' }) }
    # M6-V35: moving parts.
    moving     = @{ want = 'RESULT'; parts = 'arm,stone'; kit = @($frame, $cloth, $arm, $stone); moving = @($swing, $shot) }
    partname   = @{ want = 'kit part 2 (box, role timber): part "lever" is not the name of one of the entry''s movingParts'; kit = @($frame, $cloth, @{ shape = 'box'; size = @(0.1, 1.0, 0.1); at = @(0, 0.4, 0.3); role = 'timber'; part = 'lever' }); moving = @($swing) }
    nobody     = @{ want = 'moving part 1 (stone): no kit part belongs to it'; kit = @($frame, $cloth, $arm); moving = @($swing, $shot) }
    shotparent = @{ want = 'moving part 0 (stone): a shot rides a swing'; kit = @($frame, $cloth, $stone); moving = @($shot) }
    swingaxis  = @{ want = 'moving part 0 (arm): axis "w" is not one of x, y, z'; kit = @($frame, $cloth, $arm); moving = @([ordered]@{ name = 'arm'; motion = 'swing'; pivot = @(0, 0.4, 0.3); axis = 'w'; swingDegrees = -50 }) }
    swingzero  = @{ want = 'moving part 0 (arm): swingDegrees 0 is not a finite turn within 180 degrees'; kit = @($frame, $cloth, $arm); moving = @([ordered]@{ name = 'arm'; motion = 'swing'; pivot = @(0, 0.4, 0.3); axis = 'x'; swingDegrees = 0 }) }
    movingkey  = @{ want = 'moving part 0 (arm): unknown key turn'; kit = @($frame, $cloth, $arm); moving = @([ordered]@{ name = 'arm'; motion = 'swing'; pivot = @(0, 0.4, 0.3); axis = 'x'; swingDegrees = -50; turn = 1 }) }
    # M6-V36 (BUG-1985): one swing, one shot, one hang, and a body.
    twoswings  = @{ want = 'moving part 1 (arm2): a second swing (the first is "arm"); a model has at most one swing'; kit = @($frame, $cloth, $arm, $arm2); moving = @($swing, $swing2) }
    twoshots   = @{ want = 'moving part 2 (stone2): a second shot (the first is "stone"); a model has at most one shot'; kit = @($frame, $cloth, $arm, $stone, $stone2); moving = @($swing, $shot, $shot2) }
    twohangs   = @{ want = 'moving part 1 (log2): a second hang (the first is "log"); a model has at most one hang'; kit = @($frame, $cloth, $log, $log2); moving = @($hang, $hang2) }
    nobodyleft = @{ want = 'test_machine: every kit part belongs to a moving part; the body keeps none'; kit = @($frameArm, $clothArm); moving = @($swing) }
    # M6-V36: the hang and its ropes.
    hang       = @{ want = 'RESULT'; parts = 'log,log_ropes'; kit = @($frame, $cloth, $log, $rope1, $rope2); moving = @($hang) }
    hangswing  = @{ want = 'RESULT'; parts = 'arm,log,log_ropes'; kit = @($frame, $cloth, $arm, $log, $rope1, $rope2); moving = @($swing, $hang) }
    hangparent = @{ want = 'moving part 1 (log): a hang hangs from the body; it takes no parent'; kit = @($frame, $cloth, $arm, $log); moving = @($swing, [ordered]@{ name = 'log'; motion = 'hang'; pivot = @(0, 1.1, 0); axis = 'x'; swingDegrees = 30; ropeLength = 0.3; parent = 'arm' }) }
    hangturn   = @{ want = "moving part 0 (log): swingDegrees 90: a hang's ropes turn less than 90 degrees"; kit = @($frame, $cloth, $log); moving = @([ordered]@{ name = 'log'; motion = 'hang'; pivot = @(0, 1.1, 0); axis = 'x'; swingDegrees = 90; ropeLength = 0.3 }) }
    hanglength = @{ want = 'moving part 0 (log): ropeLength 0 is not a finite length over 0'; kit = @($frame, $cloth, $log); moving = @([ordered]@{ name = 'log'; motion = 'hang'; pivot = @(0, 1.1, 0); axis = 'x'; swingDegrees = 30; ropeLength = 0 }) }
    swinglength = @{ want = 'moving part 0 (arm): a swing takes no ropeLength'; kit = @($frame, $cloth, $arm); moving = @([ordered]@{ name = 'arm'; motion = 'swing'; pivot = @(0, 0.4, 0.3); axis = 'x'; swingDegrees = -50; ropeLength = 0.3 }) }
    ropeswing  = @{ want = 'kit part 3 (box, role timber): rope true on part "arm": a rope is "rope": true on a kit part of a hang'; kit = @($frame, $cloth, $arm, @{ shape = 'box'; size = @(0.1, 1.0, 0.1); at = @(0, 0.4, 0.3); rotate = @(40, 0, 0); role = 'timber'; part = 'arm'; rope = $true }); moving = @($swing) }
    ropesonly  = @{ want = 'moving part 0 (log): no kit part belongs to it ("part": "log", not a rope)'; kit = @($frame, $cloth, $rope1, $rope2); moving = @($hang) }
}
$failures = New-Object System.Collections.Generic.List[string]
foreach ($name in $cases.Keys) {
    $c = $cases[$name]
    $entry = [ordered]@{
        id = 'test_machine'; destination = 'game/assets/models/malazan/test_machine/test_machine.glb'
        maxTriangles = 3000; tileSize = 32; viewElevationDegrees = 15; team = @('cloth'); teamShade = 0.8
        colours = [ordered]@{ timber = '#8a6d4a' }
    }
    if ($null -ne $c.kit) { $entry.kit = @($c.kit) }
    if ($c.source) { $entry.source = $c.source }
    if ($c.noColours) { $entry.Remove('colours') }
    if ($c.moving) { $entry.movingParts = @($c.moving) }
    $manifest = Join-Path $work "$name.json"
    $json = (@{ rigidModels = @($entry) } | ConvertTo-Json -Depth 8) -replace '"__NaN__"', 'NaN' -replace '"__Inf__"', 'Infinity'
    [IO.File]::WriteAllText($manifest, $json)
    $glb = Join-Path $root 'game\assets\models\malazan\test_machine\test_machine.glb'
    Remove-Item -LiteralPath $glb -ErrorAction SilentlyContinue
    $log = Join-Path $work "$name.log"
    $id = if ($c.id) { $c.id } else { 'test_machine' }
    $argList = @('-b', '--factory-startup', '-P', "`"$builder`"", '--', '--manifest', "`"$manifest`"", '--source-root', "`"$work`"",
        '--repo', "`"$root`"", '--work', "`"$(Join-Path $work "w-$name")`"", '--unit', $id)
    $p = Start-Process -FilePath $Blender -ArgumentList ($argList -join ' ') -NoNewWindow -Wait -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $lines = @(Get-Content -LiteralPath $log)
    $fail = $lines | Where-Object { $_ -like 'FAIL *' } | Select-Object -First 1
    $result = $lines | Where-Object { $_ -like 'RESULT *' } | Select-Object -First 1
    if ($c.want -eq 'RESULT') {
        $parsed = if ($result) { $result.Substring(7) | ConvertFrom-Json } else { $null }
        $kind = if ($parsed) { $parsed.kind } else { '' }
        # M6-V35: a case with moving parts names the part nodes the result must list.
        $parts = if ($parsed -and $parsed.parts) { ($parsed.parts.PSObject.Properties | ForEach-Object { $_.Name }) -join ',' } else { '' }
        $ok = $result -and -not $fail -and $p.ExitCode -eq 0 -and (Test-Path -LiteralPath $glb) -and $kind -eq 'unit' -and ($parts -eq "$($c.parts)")
        $said = if ($fail) { $fail } else { "exit $($p.ExitCode), kind '$kind', parts '$parts', model written: $(Test-Path -LiteralPath $glb)" }
    } else {
        # Contains, not -like: a wanted text may hold [ ] (a size), which -like reads as a character class.
        $ok = $fail -and $fail.Contains($c.want) -and -not $result -and $p.ExitCode -ne 0 -and -not (Test-Path -LiteralPath $glb)
        $said = if ($fail) { $fail } else { "no FAIL line (exit $($p.ExitCode))" }
    }
    Write-Host ("{0,-10} {1}  {2}" -f $name, $(if ($ok) { 'ok  ' } else { 'FAIL' }), $said)
    if (-not $ok) { $failures.Add("${name}: want '$($c.want)', got: $said") }
}
Remove-Item -Recurse -Force -LiteralPath $work -ErrorAction SilentlyContinue
foreach ($f in $failures) { Write-Host "UNIT KIT ERRORS TEST FAIL: $f" }
if ($failures.Count -eq 0) { Write-Host 'UNIT KIT ERRORS TEST PASS'; exit 0 }
exit 1
