# M6-VH11: proves in seconds that tools/import-assets.ps1's .import self-check (Test-Imports, run alone with -CheckOnly)
# passes the committed files as they are and fails, by name and with exit 1, on each way an .import can be wrong after an
# import. No Blender, packs or Godot: a scratch root holds a copy of the script and the manifest, every manifest model's
# .import files and extracted textures, and a stand-in (an empty file) for each imported file their dest_files name under
# game/.godot/imported. Cases (one file each; the scratch root is rebuilt between them):
#   untouched   the copies as committed                          -> IMPORT ASSETS CHECK PASS, exit 0
#   deleted     a rigid model's .glb.import deleted                -> FAIL naming it ("is missing"), exit 1
#   stub        a .glb.import as the script writes it before Godot  -> FAIL naming it ("no dest_files"), exit 1
#   half        a texture's .png.import truncated to half its bytes -> FAIL naming it, exit 1
#   nodest      the imported file a .glb.import names deleted       -> FAIL naming it ("which is not there"), exit 1
#   setting     the library's animation/fps line removed            -> FAIL naming it ("lost the setting"), exit 1
# Usage: powershell -File tools/art/test-import-check.ps1     prints IMPORT CHECK TEST PASS and exits 0, else FAIL lines, exit 1.
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$manifest = Get-Content -Raw -Encoding UTF8 (Join-Path $repo 'tools\asset-manifest.json') | ConvertFrom-Json
$work = Join-Path ([IO.Path]::GetTempPath()) "rts-import-check-test-$PID"
$failures = New-Object System.Collections.Generic.List[string]

$dests = @($manifest.models) + @($manifest.buildings) + @($manifest.rigidModels) | Where-Object { $_ } | ForEach-Object { $_.destination }
$rigid = @($manifest.rigidModels)[0].destination
$library = $manifest.library.destination

function New-Root {
    if (Test-Path -LiteralPath $work) { Remove-Item -Recurse -Force -LiteralPath $work }
    New-Item -ItemType Directory -Force (Join-Path $work 'tools') | Out-Null
    Copy-Item (Join-Path $repo 'tools\import-assets.ps1'), (Join-Path $repo 'tools\asset-manifest.json') (Join-Path $work 'tools')
    $imported = Join-Path $work 'game\.godot\imported'
    New-Item -ItemType Directory -Force $imported | Out-Null
    $dirs = @($dests | ForEach-Object { Split-Path $_ -Parent }) + @(Split-Path $library -Parent) | Sort-Object -Unique
    foreach ($d in $dirs) {
        $from = Join-Path $repo $d
        $to = Join-Path $work $d
        New-Item -ItemType Directory -Force $to | Out-Null
        foreach ($f in @(Get-ChildItem -LiteralPath $from -File | Where-Object { $_.Extension -in '.import', '.png' })) {
            Copy-Item -LiteralPath $f.FullName -Destination $to
            if ($f.Extension -ne '.import') { continue }
            $text = [IO.File]::ReadAllText($f.FullName)
            $m = [regex]::Match($text, '(?m)^dest_files=\[(.*)\]')
            foreach ($r in [regex]::Matches($m.Groups[1].Value, '"res://([^"]+)"')) {
                $stand = Join-Path (Join-Path $work 'game') $r.Groups[1].Value
                New-Item -ItemType Directory -Force (Split-Path $stand -Parent) | Out-Null
                [IO.File]::WriteAllText($stand, '')
            }
        }
    }
}

function Invoke-Check([string]$case) {
    $log = Join-Path ([IO.Path]::GetTempPath()) "rts-import-check-$PID-$case.log"
    $p = Start-Process powershell -ArgumentList '-NoProfile', '-File', "`"$(Join-Path $work 'tools\import-assets.ps1')`"", '-CheckOnly' -NoNewWindow -Wait -PassThru -RedirectStandardOutput $log
    $lines = @(Get-Content -LiteralPath $log)
    Remove-Item -LiteralPath $log -ErrorAction SilentlyContinue
    return @{ Code = $p.ExitCode; Lines = $lines }
}

# The case table: a change to the fresh root, the relative file it touches, the text its FAIL line must hold.
$cases = [ordered]@{
    deleted = @{ file = "$rigid.import"; text = 'is missing'; act = { param($f) Remove-Item -LiteralPath $f } }
    stub    = @{ file = "$rigid.import"; text = 'no dest_files'; act = { param($f) [IO.File]::WriteAllText($f, "[remap]`n`nimporter=`"scene`"`ntype=`"PackedScene`"`nuid=`"uid://stubstub`"`n`n[params]`n`nanimation/import=false`n") } }
    half    = @{ file = ''; text = ''; act = { param($f) $b = [IO.File]::ReadAllBytes($f); [IO.File]::WriteAllBytes($f, $b[0..([int]($b.Length / 2) - 1)]) } }
    nodest  = @{ file = "$rigid.import"; text = 'which is not there'; act = { param($f) $m = [regex]::Match([IO.File]::ReadAllText($f), '(?m)^dest_files=\["res://([^"]+)"'); Remove-Item -LiteralPath (Join-Path (Join-Path $work 'game') $m.Groups[1].Value) } }
    setting = @{ file = "$library.import"; text = 'lost the setting animation/fps=30'; act = { param($f) [IO.File]::WriteAllText($f, ([IO.File]::ReadAllText($f) -replace '(?m)^animation/fps=30\r?\n', '')) } }
}
# The half case: the rigid model's extracted texture's .import (cut inside its dest_files or before it).
$cases.half.file = (Get-ChildItem -LiteralPath (Join-Path $repo (Split-Path $rigid -Parent)) -Filter '*.png.import' | Select-Object -First 1).FullName.Substring($repo.Length + 1).Replace('\', '/')

try {
    New-Root
    $r = Invoke-Check 'untouched'
    $ok = $r.Code -eq 0 -and ($r.Lines -contains 'IMPORT ASSETS CHECK PASS') -and -not ($r.Lines | Where-Object { $_ -like 'FAIL*' })
    Write-Host ("untouched  {0}  exit {1}: {2}" -f $(if ($ok) { 'ok  ' } else { 'FAIL' }), $r.Code, (($r.Lines | Select-Object -Last 2) -join ' | '))
    if (-not $ok) { $failures.Add("untouched: want IMPORT ASSETS CHECK PASS and exit 0, got exit $($r.Code)") }
    foreach ($name in $cases.Keys) {
        $c = $cases[$name]
        New-Root
        $file = Join-Path $work $c.file
        & $c.act $file
        $r = Invoke-Check $name
        $leaf = $c.file
        $line = $r.Lines | Where-Object { $_ -like "FAIL: $leaf*" } | Select-Object -First 1
        $ok = $r.Code -eq 1 -and $line -and $line.Contains($c.text) -and -not ($r.Lines -contains 'IMPORT ASSETS CHECK PASS')
        Write-Host ("{0,-10} {1}  exit {2}: {3}" -f $name, $(if ($ok) { 'ok  ' } else { 'FAIL' }), $r.Code, $(if ($line) { $line } else { ($r.Lines | Select-Object -Last 2) -join ' | ' }))
        if (-not $ok) { $failures.Add("${name}: want a FAIL line naming $leaf holding '$($c.text)' and exit 1, got exit $($r.Code)") }
    }
} finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -Recurse -Force -LiteralPath $work }
}
foreach ($f in $failures) { Write-Host "IMPORT CHECK TEST FAIL: $f" }
if ($failures.Count -eq 0) { Write-Host 'IMPORT CHECK TEST PASS'; exit 0 }
exit 1
