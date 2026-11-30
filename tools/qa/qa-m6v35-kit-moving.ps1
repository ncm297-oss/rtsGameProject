# QA M6-V35: moving-part kit cases beyond tools/art/test-unit-kit-errors.ps1 (the same harness: one scratch manifest entry per
# case, built by Blender into a scratch repo root, nothing under the real repo written). Prints what the builder does for
# each case; a case marked 'want' fails the script when the builder does otherwise.
#   twoswings    two swings and one shot                      -> printed (the view reads one swing only)
#   twoshots     one swing carrying two shots                 -> printed (the view reads one shot only)
#   partnolist   a kit part with "part" but no movingParts    -> want FAIL (a part naming no moving part)
#   allmoving    every kit part on the arm (no body left)     -> want FAIL or RESULT with a body (never a crash)
#   dupname      two moving parts named "arm"                 -> want FAIL ... needs a name of its own
#   pivotnan     a swing whose pivot holds NaN                -> want FAIL ... pivot
#   big          swingDegrees 200                             -> want FAIL ... within 180 degrees
#   building     movingParts on a building entry (--building) -> not run here (needs a footprint entry)
# Usage: powershell -File tools/qa/qa-m6v35-kit-moving.ps1   prints QA M6-V35 KIT MOVING PASS / FAIL lines.
param([string]$Blender = '')
$ErrorActionPreference = 'Stop'
$builder = Join-Path $PSScriptRoot '..\art\build_building.py'
if (-not $Blender) { $Blender = $env:BLENDER }
if (-not $Blender) { $Blender = [Environment]::GetEnvironmentVariable('BLENDER', 'User') }
if (-not $Blender) { $Blender = 'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe' }
if (-not (Test-Path -LiteralPath $Blender -PathType Leaf)) { Write-Host "FAIL: Blender not found at '$Blender'"; exit 2 }

$work = Join-Path ([IO.Path]::GetTempPath()) "rts-qa-m6v35-kit-$PID"
if (Test-Path -LiteralPath $work) { Remove-Item -Recurse -Force -LiteralPath $work }
$root = Join-Path $work 'root'
New-Item -ItemType Directory -Force $root | Out-Null

$frame = @{ shape = 'box'; size = @(0.8, 0.2, 1.6); at = @(0, 0.3, 0); role = 'timber' }
$cloth = @{ shape = 'box'; size = @(0.6, 0.2, 0.1); at = @(0, 0.5, -0.7); role = 'cloth' }
$arm = @{ shape = 'box'; size = @(0.1, 1.0, 0.1); at = @(0, 0.4, 0.3); rotate = @(40, 0, 0); role = 'timber'; part = 'arm' }
$arm2 = @{ shape = 'box'; size = @(0.1, 1.0, 0.1); at = @(0.3, 0.4, 0.3); rotate = @(40, 0, 0); role = 'timber'; part = 'arm2' }
$stone = @{ shape = 'box'; size = @(0.12, 0.1, 0.12); at = @(0, 1.1, 0.9); role = 'timber'; part = 'stone' }
$stone2 = @{ shape = 'box'; size = @(0.12, 0.1, 0.12); at = @(0, 1.0, 0.8); role = 'timber'; part = 'stone2' }
$swing = [ordered]@{ name = 'arm'; motion = 'swing'; pivot = @(0, 0.4, 0.3); axis = 'x'; swingDegrees = -50 }
$swing2 = [ordered]@{ name = 'arm2'; motion = 'swing'; pivot = @(0.3, 0.4, 0.3); axis = 'x'; swingDegrees = -40 }
$shot = [ordered]@{ name = 'stone'; motion = 'shot'; parent = 'arm' }
$shot2 = [ordered]@{ name = 'stone2'; motion = 'shot'; parent = 'arm' }
$frameArm = @{ shape = 'box'; size = @(0.8, 0.2, 1.6); at = @(0, 0.3, 0); role = 'timber'; part = 'arm' }
$clothArm = @{ shape = 'box'; size = @(0.6, 0.2, 0.1); at = @(0, 0.5, -0.7); role = 'cloth'; part = 'arm' }
$cases = [ordered]@{
    twoswings  = @{ want = ''; kit = @($frame, $cloth, $arm, $arm2, $stone); moving = @($swing, $swing2, $shot) }
    twoshots   = @{ want = ''; kit = @($frame, $cloth, $arm, $stone, $stone2); moving = @($swing, $shot, $shot2) }
    partnolist = @{ want = 'FAIL'; kit = @($frame, $cloth, $arm) }
    allmoving  = @{ want = 'NOCRASH'; kit = @($frameArm, $clothArm); moving = @($swing) }
    dupname    = @{ want = 'needs a name of its own'; kit = @($frame, $cloth, $arm); moving = @($swing, $swing) }
    pivotnan   = @{ want = 'pivot'; kit = @($frame, $cloth, $arm); moving = @([ordered]@{ name = 'arm'; motion = 'swing'; pivot = @(0, '__NaN__', 0.3); axis = 'x'; swingDegrees = -50 }) }
    big        = @{ want = 'within 180 degrees'; kit = @($frame, $cloth, $arm); moving = @([ordered]@{ name = 'arm'; motion = 'swing'; pivot = @(0, 0.4, 0.3); axis = 'x'; swingDegrees = 200 }) }
}
$failures = New-Object System.Collections.Generic.List[string]
foreach ($name in $cases.Keys) {
    $c = $cases[$name]
    $entry = [ordered]@{
        id = 'test_machine'; destination = 'game/assets/models/malazan/test_machine/test_machine.glb'
        maxTriangles = 3000; tileSize = 32; viewElevationDegrees = 15; team = @('cloth'); teamShade = 0.8
        colours = [ordered]@{ timber = '#8a6d4a' }
        kit = @($c.kit)
    }
    if ($c.moving) { $entry.movingParts = @($c.moving) }
    $manifest = Join-Path $work "$name.json"
    $json = (@{ rigidModels = @($entry) } | ConvertTo-Json -Depth 8) -replace '"__NaN__"', 'NaN'
    [IO.File]::WriteAllText($manifest, $json)
    $glb = Join-Path $root 'game\assets\models\malazan\test_machine\test_machine.glb'
    Remove-Item -LiteralPath $glb -ErrorAction SilentlyContinue
    $log = Join-Path $work "$name.log"
    $argList = @('-b', '--factory-startup', '-P', "`"$builder`"", '--', '--manifest', "`"$manifest`"", '--source-root', "`"$work`"",
        '--repo', "`"$root`"", '--work', "`"$(Join-Path $work "w-$name")`"", '--unit', 'test_machine')
    $p = Start-Process -FilePath $Blender -ArgumentList ($argList -join ' ') -NoNewWindow -Wait -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $lines = @(Get-Content -LiteralPath $log) + @(Get-Content -LiteralPath "$log.err")
    $fail = $lines | Where-Object { $_ -like 'FAIL *' } | Select-Object -First 1
    $result = $lines | Where-Object { $_ -like 'RESULT *' } | Select-Object -First 1
    $trace = $lines | Where-Object { $_ -match 'Traceback|Error:' } | Select-Object -First 3
    $said = if ($fail) { $fail } elseif ($result) { "RESULT exit $($p.ExitCode) $($result.Substring(0, [Math]::Min(200, $result.Length)))" } else { "no FAIL / RESULT line, exit $($p.ExitCode): $($trace -join ' / ')" }
    $ok = switch ($c.want) {
        '' { $true }
        'FAIL' { [bool]$fail -and -not $result }
        'NOCRASH' { [bool]($fail -or $result) -and -not $trace }
        default { $fail -and $fail.Contains($c.want) }
    }
    Write-Host ("{0,-10} {1}  {2}" -f $name, $(if ($ok) { 'ok  ' } else { 'FAIL' }), $said)
    if (-not $ok) { $failures.Add("${name}: want '$($c.want)', got: $said") }
}
Remove-Item -Recurse -Force -LiteralPath $work -ErrorAction SilentlyContinue
foreach ($f in $failures) { Write-Host "QA M6-V35 KIT MOVING FAIL: $f" }
if ($failures.Count -eq 0) { Write-Host 'QA M6-V35 KIT MOVING PASS'; exit 0 }
exit 1
