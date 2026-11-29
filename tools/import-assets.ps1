# Rebuilds every unit model and the shared animation library in tools/asset-manifest.json from the raw packs
# (docs/04 "Import process"). Blender (background mode) does the model work (tools/art/build_unit.py); Godot then imports
# the results with the settings below. The outputs are committed, so a clone without Blender or asset-sources/ still
# builds and runs; this script only regenerates them.
#
# M6-V26: and every static building model in the manifest's "buildings" (tools/art/build_building.py), imported like a unit
# model (no animations, its atlas extracted beside it with the same texture settings). M6-V30: an entry's "teamFaces" rules
# (roof faces to the team tile) are the builder's; this script only prints how many faces they moved. M6-V31: so are an
# entry's "kit" (parts the builder makes, with or without a pack "source") and "keep" (a crop of the source); it prints the
# kit's part and triangle counts.
# M6-V33: and every rigid unit model in the manifest's "rigidModels" (a siege machine made wholly from kit parts:
# tools/art/build_building.py --unit), imported like a building model (no animations, its atlas extracted beside it); the
# summary prints its size in meters as kitted (a unit is never fitted). M6-V35: and its moving parts (an entry's
# "movingParts": the Catapult's arm and the stone in its bucket, nodes of their own in the same file).
#
# Usage: powershell -File tools/import-assets.ps1 [-SourceRoot <dir>] [-Blender <blender.exe>] [-Only <model, building or rigid model id>|library] [-NoGodot] [-CheckOnly]
#   Blender: -Blender, else $env:BLENDER (process, then user), else C:\Program Files\Blender Foundation\Blender 5.2\blender.exe.
#   Sources: -SourceRoot, else <repo>/asset-sources, else (in a git worktree) the main checkout's asset-sources.
#   Godot import: $env:GODOT (process, then user); without it the Blender outputs are written and the import is left to you.
# Godot import settings written here (each .import keeps its uid, so a re-run gives the same files):
#   a model .glb: no animations, no tangents (no normal maps), its texture extracted beside it; its clip map and (M6-V24)
#   atlas layout ride in it as glTF extras on the armature node, which Godot imports as metadata (M6-V21);
#   an extracted texture: VRAM compressed with mipmaps (docs/04 "Look test (M6-V10)"), alpha border fix off (M6-V24: the
#   atlas alpha is the team mask); a texture of an earlier build that the model no longer holds is deleted;
#   the library .glb: imported as an AnimationLibrary, every clip looping (root motion is off: in-place sources).
# Exit 0 on success; 1 when a build or import fails (M6-VH10: a Godot import that exits non-zero or is killed fails too;
# tools/art/test-import-exit.ps1 proves it with stand-in exes); 2 when Blender, the manifest or the sources are missing.
# M6-VH11: after the Godot import, every .import the run wrote is read back (Test-Imports): missing, a stub Godot never
# filled in or one cut short, an imported file it names that is not there, or a setting written into it that is gone, is a
# FAIL line naming the file and exit 1, before PASS. -CheckOnly runs that check alone on the files as they are (no Blender,
# no sources, no Godot; prints IMPORT ASSETS CHECK PASS); tools/art/test-import-check.ps1 proves both ways.
param(
    [string]$SourceRoot = '',
    [string]$Blender = '',
    [string]$Only = '',
    [switch]$NoGodot,
    [switch]$CheckOnly
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$manifestPath = Join-Path $PSScriptRoot 'asset-manifest.json'
$builder = Join-Path $PSScriptRoot 'art\build_unit.py'
$buildingBuilder = Join-Path $PSScriptRoot 'art\build_building.py'

if (-not $Blender) { $Blender = $env:BLENDER }
if (-not $Blender) { $Blender = [Environment]::GetEnvironmentVariable('BLENDER', 'User') }
if (-not $Blender) { $Blender = 'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe' }
if (-not $CheckOnly -and -not (Test-Path -LiteralPath $Blender -PathType Leaf)) {
    Write-Host "FAIL: Blender not found at '$Blender' (install Blender 5.2, or set `$env:BLENDER / -Blender to blender.exe)"
    exit 2
}
if (-not (Test-Path -LiteralPath $manifestPath)) { Write-Host "FAIL: no manifest at $manifestPath"; exit 2 }
$m = Get-Content -Raw -Encoding UTF8 $manifestPath | ConvertFrom-Json

if (-not $SourceRoot -and -not $CheckOnly) {
    $SourceRoot = Join-Path $root $m.sourceRoot
    # asset-sources/ is gitignored, so a git worktree (the studio's) has none: use the main checkout's.
    if (-not (Test-Path -LiteralPath $SourceRoot)) {
        $common = (& git -C $root rev-parse --path-format=absolute --git-common-dir 2>$null)
        if ($common) {
            $alt = Join-Path (Split-Path $common -Parent) $m.sourceRoot
            if (Test-Path -LiteralPath $alt) { $SourceRoot = $alt }
        }
    }
}
if (-not $CheckOnly -and -not (Test-Path -LiteralPath $SourceRoot)) { Write-Host "FAIL: sources not found at '$SourceRoot' (pass -SourceRoot)"; exit 2 }
Write-Host "blender: $Blender"
Write-Host "sources: $SourceRoot"

# Every pack's licence is read at import time: a pack whose licence file is gone or no longer says CC0 stops the run.
foreach ($rel in @(if (-not $CheckOnly) { $m.licences })) {
    $file = Join-Path $SourceRoot $rel
    if (-not (Test-Path -LiteralPath $file)) { Write-Host "FAIL: licence file missing: $rel"; exit 2 }
    $line = Get-Content -LiteralPath $file | Where-Object { $_ -match 'CC0' } | Select-Object -First 1
    if (-not $line) { Write-Host "FAIL: licence file no longer says CC0: $rel"; exit 1 }
    Write-Host ("licence: {0}: {1}" -f (Split-Path (Split-Path $rel -Parent) -Leaf), $line.Trim())
}

$work = Join-Path ([IO.Path]::GetTempPath()) "rts-import-assets-$PID"
New-Item -ItemType Directory -Force $work | Out-Null

# One Blender run; returns the parsed RESULT object, or stops the script on a FAIL line or a missing RESULT.
function Invoke-Build([string]$what, [string[]]$extra, [string]$script = $builder) {
    $log = Join-Path $work "$what.log"
    $argList = @('-b', '--factory-startup', '-P', "`"$script`"", '--', '--manifest', "`"$manifestPath`"",
        '--source-root', "`"$SourceRoot`"", '--repo', "`"$root`"", '--work', "`"$work`"") + $extra
    $p = Start-Process -FilePath $Blender -ArgumentList ($argList -join ' ') -NoNewWindow -Wait -PassThru `
        -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $lines = @(Get-Content -LiteralPath $log)
    $failLine = $lines | Where-Object { $_ -like 'FAIL *' } | Select-Object -First 1
    $result = $lines | Where-Object { $_ -like 'RESULT *' } | Select-Object -Last 1
    if ($failLine -or -not $result -or $p.ExitCode -ne 0) {
        if (-not $failLine) { $failLine = "Blender exited $($p.ExitCode) without a result (log: $log)" }
        Write-Host "FAIL: $what`: $($failLine -replace '^FAIL ', '')"
        exit 1
    }
    return ($result.Substring(7) | ConvertFrom-Json)
}

# M6-VH11: every .import this run writes (or, with -CheckOnly, would write), with the settings written into it; checked
# after the Godot import by Test-Imports before the script may print PASS.
$written = New-Object System.Collections.Generic.List[object]

# Writes a minimal .import (importer, the uid Godot gave the file before, the given params); Godot fills in the rest.
function Set-Import([string]$file, [string]$importer, [string]$type, [string[]]$params) {
    $import = "$file.import"
    $written.Add([pscustomobject]@{ Import = $import; Params = $params })
    if ($CheckOnly) { return }
    $uid = $null
    if (Test-Path -LiteralPath $import) {
        $hit = Select-String -LiteralPath $import -Pattern '^uid="([^"]+)"' | Select-Object -First 1
        if ($hit) { $uid = $hit.Matches[0].Groups[1].Value }
    }
    $text = "[remap]`n`nimporter=`"$importer`"`ntype=`"$type`"`n"
    if ($uid) { $text += "uid=`"$uid`"`n" }
    $text += "`n[params]`n`n" + ($params -join "`n") + "`n"
    [IO.File]::WriteAllText($import, $text)
    # Godot notices an edited .import by its mtime, in whole seconds: one rewritten in the second of the last import is
    # missed. Its .md5 gone, the next import redoes the file whatever the clock says.
    $imported = Join-Path $root 'game\.godot\imported'
    if (Test-Path -LiteralPath $imported) {
        Get-ChildItem -LiteralPath $imported -Filter "$(Split-Path $file -Leaf)-*.md5" | Remove-Item -Force
    }
}

# A built model's .glb import settings, and (M6-V24) the textures Godot extracted from an earlier build that the model no
# longer holds (the role textures the atlas replaced) removed with their .import and imported copy.
function Set-ModelImport($r) {
    Set-Import (Join-Path $root $r.destination) 'scene' 'PackedScene' @(
        'animation/import=false', 'meshes/ensure_tangents=false', 'gltf/embedded_image_handling=1')
    if ($CheckOnly) { return }
    $dir = Split-Path (Join-Path $root $r.destination) -Parent
    $keep = @($r.textures.PSObject.Properties | ForEach-Object { "$($r.id)_$($_.Name).png" })
    foreach ($old in @(Get-ChildItem -LiteralPath $dir -Filter "$($r.id)_*.png" -File)) {
        if ($keep -contains $old.Name) { continue }
        Write-Host "    removing $($old.Name) (no longer in the model)"
        Remove-Item -LiteralPath $old.FullName, "$($old.FullName).import" -Force -ErrorAction SilentlyContinue
        $imported = Join-Path $root 'game\.godot\imported'
        if (Test-Path -LiteralPath $imported) { Get-ChildItem -LiteralPath $imported -Filter "$($old.Name)-*" | Remove-Item -Force }
    }
}

$results = @()
$verb = if ($CheckOnly) { 'checking' } else { 'building' }
foreach ($model in $m.models) {
    if ($Only -and $Only -ne $model.id) { continue }
    Write-Host "$verb $($model.id) ..."
    $r = if ($CheckOnly) { [pscustomobject]@{ id = $model.id; destination = $model.destination } } else { Invoke-Build $model.id @('--model', $model.id) }
    $results += $r
    Set-ModelImport $r
}
# M6-V26: the static building models.
$buildingResults = @()
foreach ($b in @($m.buildings)) {
    if (-not $b -or ($Only -and $Only -ne $b.id)) { continue }
    Write-Host "$verb $($b.id) ..."
    $r = if ($CheckOnly) { [pscustomobject]@{ id = $b.id; destination = $b.destination } } else { Invoke-Build $b.id @('--building', $b.id) $buildingBuilder }
    $buildingResults += $r
    Set-ModelImport $r
}
# M6-V33: the rigid unit models (kit parts alone, by the building builder; their files are a building's).
foreach ($u in @($m.rigidModels)) {
    if (-not $u -or ($Only -and $Only -ne $u.id)) { continue }
    Write-Host "$verb $($u.id) (rigid unit model) ..."
    $r = if ($CheckOnly) { [pscustomobject]@{ id = $u.id; destination = $u.destination } } else { Invoke-Build $u.id @('--unit', $u.id) $buildingBuilder }
    $buildingResults += $r
    Set-ModelImport $r
}
$library = $null
if (-not $Only -or $Only -eq 'library') {
    Write-Host "$verb the animation library ..."
    if (-not $CheckOnly) { $library = Invoke-Build 'library' @('--library') }
    # Every clip loops: the builder names each glTF animation <name>_loop, which Godot's importer reads as the loop flag
    # and drops from the name (per-clip _subresources would write every default slice, a 400 KB .import).
    Set-Import (Join-Path $root $m.library.destination) 'animation_library' 'AnimationLibrary' @('animation/fps=30')
}

$godot = $env:GODOT
if (-not $godot) { $godot = [Environment]::GetEnvironmentVariable('GODOT', 'User') }
# M6-VH10 (BUG-1831): an import that did not finish fails the run as an ERROR line does: a non-zero exit (Godot's own, or
# the process or its cmd killed: taskkill /F leaves exit code 1), or a size-0 *.tmp written during this import left in
# .godot/imported (a texture compression cut off). Before, only the log was read, so a killed import still ended
# IMPORT ASSETS PASS.
function Invoke-GodotImport {
    $log = Join-Path $work 'godot-import.log'
    $started = (Get-Date).AddSeconds(-2)
    cmd /c "`"$godot`" --headless --path `"$(Join-Path $root 'game')`" --import > `"$log`" 2>&1"
    $code = $LASTEXITCODE
    $lines = @(if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log })
    $bad = @($lines | Where-Object { $_ -cmatch 'ERROR' -and $_ -notmatch '^\s+\[\d+\]' })
    if ($bad.Count -gt 0) { $bad | Select-Object -First 10 | ForEach-Object { Write-Host "    | $_" }; Write-Host "FAIL: Godot import"; exit 1 }
    if ($code -ne 0) {
        $lines | Select-Object -Last 5 | ForEach-Object { Write-Host "    | $_" }
        Write-Host "FAIL: Godot import exited $code (killed, crashed or failed; log: $log)"
        exit 1
    }
    $imported = Join-Path $root 'game\.godot\imported'
    $cut = @(if (Test-Path -LiteralPath $imported) { Get-ChildItem -LiteralPath $imported -Filter '*.tmp' -File | Where-Object { $_.Length -eq 0 -and $_.LastWriteTime -ge $started } })
    if ($cut.Count -gt 0) {
        $cut | Select-Object -First 5 | ForEach-Object { Write-Host "    | $($_.Name)" }
        Write-Host "FAIL: Godot import left $($cut.Count) empty .tmp file(s) in game/.godot/imported (an import cut off)"
        exit 1
    }
}
# M6-VH11: every .import this run wrote, read back after the Godot import: there, with the uid it keeps, the imported files
# its dest_files names present under game/.godot/imported, and every setting written into it still in it. A missing file or
# a stub (Godot never filled it in, or it was cut short) is a FAIL line naming it and exit 1, before any PASS.
function Test-Imports {
    $bad = 0
    $seen = @{}
    foreach ($w in $written) {
        if ($seen.ContainsKey($w.Import)) { continue }
        $seen[$w.Import] = $true
        $rel = $w.Import.Substring($root.Length + 1).Replace('\', '/')
        $why = $null
        if (-not (Test-Path -LiteralPath $w.Import -PathType Leaf)) { $why = 'is missing' }
        else {
            $text = [IO.File]::ReadAllText($w.Import)
            $dest = [regex]::Match($text, '(?m)^dest_files=\[(.*)\]\s*$')
            if ($text -notmatch '(?m)^uid="uid://[^"]+"') { $why = 'has no uid (a stub: cut short, or never imported)' }
            elseif (-not $dest.Success) { $why = 'has no dest_files (a stub: Godot did not import it)' }
            else {
                foreach ($d in [regex]::Matches($dest.Groups[1].Value, '"res://([^"]+)"')) {
                    if (-not (Test-Path -LiteralPath (Join-Path (Join-Path $root 'game') $d.Groups[1].Value) -PathType Leaf)) { $why = "names res://$($d.Groups[1].Value), which is not there"; break }
                }
                if (-not $why) { foreach ($p in $w.Params) { if (-not $text.Contains("`n$p`n") -and -not $text.EndsWith("`n$p")) { $why = "lost the setting $p"; break } } }
            }
        }
        if ($why) { Write-Host "FAIL: $rel $why"; $bad++ }
    }
    if ($bad -gt 0) { Write-Host "FAIL: $bad of $($seen.Count) .import file(s) not as written and imported"; exit 1 }
    Write-Host "checked $($seen.Count) .import files: each there, imported, with its settings"
}
if ($CheckOnly) {
    # The textures each model's import extracted beside it, with the settings the full run writes for them.
    foreach ($r in @($results) + @($buildingResults)) {
        $dir = Split-Path (Join-Path $root $r.destination) -Parent
        foreach ($png in @(if (Test-Path -LiteralPath $dir) { Get-ChildItem -LiteralPath $dir -Filter '*.png' })) {
            Set-Import $png.FullName 'texture' 'CompressedTexture2D' @('compress/mode=2', 'mipmaps/generate=true', 'detect_3d/compress_to=0', 'process/fix_alpha_border=false')
        }
    }
    Test-Imports
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
    Write-Host "IMPORT ASSETS CHECK PASS"
    exit 0
}
if ($NoGodot -or -not $godot -or -not (Test-Path -LiteralPath $godot)) {
    Write-Host "note: Godot import skipped; run: & `$env:GODOT --headless --path game --import, then this script again"
} else {
    Write-Host "importing in Godot ..."
    # M7-V5: Godot's glTF import overwrites a texture it extracted only when the .png.import names the md5 it wrote
    # (generator_parameters); Set-Import below writes the file without it, so a texture changed in the manifest (a tint)
    # never reached the game. Each rebuilt model's texture imports get a placeholder md5: the import below extracts every
    # texture again (the same bytes when nothing changed) and keeps each uid; Set-Import then writes them as before.
    foreach ($r in @($results) + @($buildingResults)) {
        $dir = Split-Path (Join-Path $root $r.destination) -Parent
        foreach ($imp in Get-ChildItem -LiteralPath $dir -Filter "$($r.id)_*.png.import") {
            $text = [IO.File]::ReadAllText($imp.FullName)
            if ($text -notmatch 'generator_parameters=') {
                $text = $text -replace '(?m)^(uid="[^"]*")$', "`$1`ngenerator_parameters={`"md5`": `"stale`"}"
                [IO.File]::WriteAllText($imp.FullName, $text)
            }
        }
    }
    Invoke-GodotImport
    # The textures Godot extracted from each model: VRAM compressed with mipmaps, then imported again. M6-V24: the atlas
    # alpha is the team mask, so the importer must leave the colours under it alone (fix_alpha_border off; no texel is
    # transparent anyway).
    foreach ($r in @($results) + @($buildingResults)) {
        $dir = Split-Path (Join-Path $root $r.destination) -Parent
        foreach ($png in Get-ChildItem -LiteralPath $dir -Filter '*.png') {
            Set-Import $png.FullName 'texture' 'CompressedTexture2D' @('compress/mode=2', 'mipmaps/generate=true', 'detect_3d/compress_to=0', 'process/fix_alpha_border=false')
        }
    }
    Invoke-GodotImport
    Test-Imports
}

# Summary: every generated file with its size, the triangles and textures of each model, the library's clips.
$total = 0
foreach ($r in @($results) + @($buildingResults)) {
    if ($r.kind -eq 'unit') {
        # M6-V33: a rigid unit model: its kit's triangles through the hidden faces, its size in meters as kitted (width x
        # depth x height; drawn at the data scale, never fitted).
        Write-Host ("{0}: {1} triangles (kit {2} parts, {3} triangles; {4} after the hidden faces), {5} x {6} x {7} m as kitted, materials [{8}]" -f $r.id, $r.triangles, $r.kitParts, $r.kitTriangles, $r.afterHiddenFaces, $r.size[0], $r.size[1], $r.size[2], ($r.materials -join ' '))
        # M6-V35: the moving parts' nodes (a swing, the shot it carries) and their triangles, in the total above.
        if ($r.parts) { Write-Host ("    moving parts: " + (($r.parts.PSObject.Properties | ForEach-Object { "$($_.Name) ($($_.Value) triangles)" }) -join ', ')) }
    } elseif ($r.sourceTriangles) {
        # M6-V26: a building: its triangles from the source's through the hidden faces and the decimation, its size as
        # built (width x depth x height in the pack's units; the view fits it to the footprint).
        Write-Host ("{0}: {1} triangles (source {2}, {3} after the hidden faces), {4} x {5} x {6} as built, materials [{7}]" -f $r.id, $r.triangles, $r.sourceTriangles, $r.afterHiddenFaces, $r.size[0], $r.size[1], $r.size[2], ($r.materials -join ' '))
        foreach ($d in $r.decimated.PSObject.Properties) { Write-Host ("    decimated {0}: {1} -> {2} triangles" -f $d.Name, $d.Value[0], $d.Value[1]) }
        # M6-V30: the faces the entry's teamFaces rules moved to the team tile (its roofs).
        if ($r.teamFaces) { Write-Host ("    teamFaces: {0} faces moved to the team tile" -f $r.teamFaces) }
        # M6-V31: the parts the entry's kit added (made by the builder, before the hidden faces).
        if ($r.kitParts) { Write-Host ("    kit: {0} parts, {1} triangles" -f $r.kitParts, $r.kitTriangles) }
    } else {
        Write-Host ("{0}: {1} triangles, {2:0.00} m tall, feet at {3} m, materials [{4}]" -f $r.id, $r.triangles, $r.height, $r.feet, ($r.materials -join ' '))
    }
    foreach ($t in $r.textures.PSObject.Properties) { Write-Host ("    texture {0} {1} x {2}" -f $t.Name, $t.Value[0], $t.Value[1]) }
    # M6-V24: the atlas's tiles (column, row from the top-left).
    if ($r.atlas) { Write-Host ("    atlas {0} x {1} tiles of {2}: {3}" -f $r.atlas.grid[0], $r.atlas.grid[1], $r.atlas.tile, (($r.atlas.tiles.PSObject.Properties | ForEach-Object { "$($_.Name) ($($_.Value -join ', '))" }) -join ' ')) }
    # M6-V21: the clip map written into the model (state name -> library clip).
    if ($r.clips) { Write-Host ("    clips " + (($r.clips.PSObject.Properties | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ' ')) }
    $dir = Split-Path (Join-Path $root $r.destination) -Parent
    foreach ($f in Get-ChildItem -LiteralPath $dir -File | Sort-Object Name) {
        if ($f.Extension -ne '.import') { $total += $f.Length }
        # M6-V24: each binary's SHA-256 (the first 16 hex digits), so two runs can be compared byte for byte.
        $hash = if ($f.Extension -ne '.import') { '  ' + (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash.Substring(0, 16) } else { '' }
        Write-Host ("    {0,10:N0}  {1}{2}" -f $f.Length, $f.FullName.Substring($root.Length + 1).Replace('\', '/'), $hash)
    }
}
if ($library) {
    Write-Host "library: $($library.destination) ($($library.bones) bones animated, $($library.dropped) finger bones dropped)"
    foreach ($c in $library.clips.PSObject.Properties) { Write-Host ("    {0,-12} <- {1} ({2} s)" -f $c.Name, $c.Value, $library.seconds.($c.Name)) }
    $lib = Get-Item (Join-Path $root $library.destination)
    $total += $lib.Length
    Write-Host ("    {0,10:N0}  {1}  {2}" -f $lib.Length, $library.destination, (Get-FileHash -LiteralPath $lib.FullName -Algorithm SHA256).Hash.Substring(0, 16))
}
Write-Host ("binaries written: {0:N0} bytes ({1:0.00} MB)" -f $total, ($total / 1MB))
Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
Write-Host "IMPORT ASSETS PASS"
exit 0
