# Builds one static building model from the Ultimate Fantasy RTS pack (docs/04 "Building models, as built", M6-V26).
# Run by tools/import-assets.ps1 inside Blender (background mode); never edit the outputs by hand, re-run instead.
#
#   blender -b --factory-startup -P tools/art/build_building.py -- --manifest tools/asset-manifest.json
#       --source-root <asset-sources dir> --repo <repo root> --work <temp dir> --building <id> [--preview <png>]
#
# A building: the source glTF's one mesh, its vertices merged, the faces no camera above the ground can see dropped
# (hidden_faces: a building is only ever seen from above), the manifest's materials decimated to their triangle counts,
# moved so its origin is the centre of its ground plan at its lowest point, turned by the yaw fix, flat shaded; every
# source material becomes one flat-colour tile of one atlas (the manifest's palette colour, or the team grey), the mesh's
# one material is "team" and the atlas alpha marks the team texels, exactly as a unit model's since M6-V24, so
# team_colour.gdshader draws it with no change. The atlas layout rides in the file as glTF extras on the mesh node.
# Prints one "RESULT {json}" line the PowerShell script reads; exits 1 with a "FAIL <why>" line on any problem.
#
# M6-V31: an entry may also (or instead of a `source`) carry a `kit`: a list of simple parts (boxes, ridge prisms,
# pyramids, cones, cylinders, poles, flat awnings) the builder makes here, each with a size, a position and a role. A role
# is a material: one of the entry's `team` (cloth, drawn in the player colour) or `colours` (frames, poles, props). The
# parts then go through the same hidden-face pass, atlas and export as a pack source's faces. A `keep` box crops a source
# to the faces inside it (one market stall of the pack's four). An entry with neither runs no new line.
#
# M6-V33: `--unit <id>` instead of `--building <id>` builds a rigid unit model (a siege machine) from an entry of the
# manifest's `rigidModels`: kit parts alone (no `source`, no `keep`), checked by the same check_kit with no footprint (a
# unit is drawn in meters as kitted, never fitted), through the same hidden-face pass, atlas and export, so the file is a
# building's file: one mesh, one `team` surface, the atlas layout in the extras, no skeleton, no clip map. The origin is the
# centre of the ground plan at its lowest point (as a building's); the kit is written with its front toward -Z, the way a
# unit figure faces (docs/04 "Scale and dimensions"), so no yaw is applied.
# M6-V34 (BUG-1954): a unit kit has no footprint, so check_kit bounds it instead: a part reaching beyond UNIT_REACH (10 m)
# from the origin along any axis, or to a point that is not finite, is refused with its label like every other bad part.
# M6-V35: a unit kit may name moving parts. A kit part with `"part": "<name>"` belongs to the entry's `movingParts` entry of
# that name instead of the body: `{ "name", "motion": "swing", "pivot": [x, y, z], "axis": "x"|"y"|"z", "swingDegrees" }`
# (a part the view turns about the pivot, from rest to `swingDegrees` and back: the Catapult's throwing arm) or
# `{ "name", "motion": "shot", "parent": <a swing's name> }` (the stone lying in the bucket, which rides the swing and which the
# view hides while its shot is in the air). Each moving part becomes its own mesh node in the same file, a child of the body
# (a shot: of its swing), its origin at the pivot (a shot: the centre of its parts); still one material, one atlas, one file.
# The hidden-face pass keeps every face some camera sees in some pose: the body's faces against the body alone, a moving
# part's at rest, halfway and at the swing's end. The view reads the parts from the body node's extras (`parts`).
# M6-V36: a third motion, `{ "name", "motion": "hang", "pivot": [x, y, z], "axis", "swingDegrees", "ropeLength" }`: a part
# slung on parallel ropes (the Battering Ram's log). The ropes are tied at the pivot's height and hang `ropeLength` meters;
# the view swings them about the axis from rest to `swingDegrees` (less than a quarter turn) and back, and the part moves
# along the arc of their lower ends without turning (it stays level). A kit part of the hang with `"rope": true` is one of
# its ropes: it goes into a second node, `<name>_ropes`, which the view turns with the ropes (a shear about the pivot that
# keeps each rope's top where it is tied). BUG-1985: an entry has at most one swing, one shot and one hang, and keeps at
# least one kit part on its body.
import bmesh
import bpy
import json
import math
import os
import sys

import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

# The unit builder's atlas alpha codes (build_unit.py ALPHA_*; team_colour.gdshader reads them back). build_unit.py runs
# its main() when imported, so the few helpers shared with it are repeated here.
ALPHA_PLAIN, ALPHA_TEAM = 1.0, 0.5
# M6-V30: the material the `teamFaces` rules move their faces to; a team part, so it lands on the team tile.
TEAM_FACES = "team_faces"


def fail(why):
    print(f"FAIL {why}")
    sys.stdout.flush()
    os._exit(1)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_gltf(path):
    if not os.path.isfile(path):
        fail(f"source not found: {path}")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def triangles(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def hex_rgb(text):
    text = text.lstrip("#")
    return [int(text[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]


def palette_blocks(count):
    """The side of a square grid of `count` tiles: a power of two, so each tile's edges fall on the atlas's mip
    boundaries (build_unit.py's rule for the props' colours)."""
    side = 1
    while side * side < count:
        side *= 2
    return side


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = {"preview": None}
    for i in range(0, len(argv) - 1, 2):
        out[argv[i][2:].replace("-", "_")] = argv[i + 1]
    for need in ("manifest", "source_root", "repo", "work"):
        if need not in out:
            fail(f"missing --{need.replace('_', '-')}")
    # M6-V33: a building, or a rigid unit model.
    if ("building" in out) == ("unit" in out):
        fail("give one of --building <id> or --unit <id>")
    return out


def view_directions(min_elevation):
    """Unit vectors toward the sky a camera can look from: every 22.5 degrees of azimuth at elevations from
    `min_elevation` to 75 degrees in 15-degree steps, and straight down. Fixed, so every run drops the same faces."""
    dirs = []
    elev = float(min_elevation)
    while elev < 89.0:
        e = math.radians(elev)
        for k in range(16):
            a = math.radians(k * 22.5)
            dirs.append(Vector((math.cos(e) * math.cos(a), math.cos(e) * math.sin(a), math.sin(e))))
        elev += 15.0
    dirs.append(Vector((0.0, 0.0, 1.0)))
    return dirs


def hidden_faces(bm, min_elevation):
    """The faces of `bm` no ray toward the sky reaches: from the face's centre and from three points near its corners,
    nudged off the face, every direction of view_directions on the face's front side is blocked by the model itself.
    The game's camera looks down at 35-55 degrees from 20-60 m and buildings never turn, so those faces (undersides,
    the backs of blocks set against a wall, faces inside other parts) are never drawn on screen."""
    bvh = BVHTree.FromBMesh(bm)
    dirs = view_directions(min_elevation)
    lo = Vector((min(v.co[i] for v in bm.verts) for i in range(3)))
    hi = Vector((max(v.co[i] for v in bm.verts) for i in range(3)))
    size = (hi - lo).length or 1.0
    nudge = 1e-4 * size
    dead = []
    for f in bm.faces:
        n = f.normal
        centre = f.calc_center_median()
        points = [centre] + [centre + (v.co - centre) * 0.85 for v in f.verts]
        seen = False
        for p in points:
            for d in dirs:
                if n.dot(d) <= 0.0:
                    continue
                hit, _, _, _ = bvh.ray_cast(p + n * nudge + d * nudge, d)
                if hit is None:
                    seen = True
                    break
            if seen:
                break
        if not seen:
            dead.append(f)
    return dead


def mark_team_faces(b, bm, me, names):
    """M6-V30: the faces each `teamFaces` rule picks move to one new material, TEAM_FACES, drawn on the team tile. A rule
    picks the faces of its `materials` that face the sky (the normal's vertical part at least `minUp`) and stand high
    (the face's centre at least `above` of the model's height over its lowest point): a timber roof, when the pack drew the
    roof in the same material as the walls (the First Age buildings, whose only own team material is a few banner
    triangles). Returns the faces moved. A building without `teamFaces` never comes here, so its file is unchanged."""
    slot = len(me.materials)
    me.materials.append(bpy.data.materials.new(TEAM_FACES))
    z0 = min(v.co.z for v in bm.verts)
    z1 = max(v.co.z for v in bm.verts)
    moved = 0
    for rule in b["teamFaces"]:
        wanted = {i for i, n in enumerate(names) if n in rule["materials"]}
        up, floor = float(rule["minUp"]), z0 + float(rule["above"]) * (z1 - z0)
        for f in bm.faces:
            if f.material_index in wanted and f.normal.z >= up and f.calc_center_median().z >= floor:
                f.material_index = slot
                moved += 1
    return moved


# ---- M6-V31: the kit ----

KIT_SHAPES = ("box", "ridge", "pyramid", "cone", "cylinder", "pole", "awning")
# BUG-1911: every key a part may carry; any other (a typo: "turn" for "rotate") is refused, not ignored.
KIT_KEYS = ("shape", "size", "at", "role", "rotate", "sides", "axis", "top", "part", "rope")
# M6-V35: a moving part's keys, its motions, and the axes a swing turns about. M6-V36: the hang and its rope length.
MOVING_KEYS = ("name", "motion", "pivot", "axis", "swingDegrees", "parent", "ropeLength")
MOTIONS = ("swing", "shot", "hang")
# M6-V36: the largest turn of a hang's ropes, degrees (exclusive): at a quarter turn the ropes lie flat and the drawn ropes'
# shear folds them onto a line.
HANG_MAX_DEGREES = 90.0
# M6-V36: the name of a hang's rope node is the hang's name with this after it.
ROPES_SUFFIX = "_ropes"
SWING_AXES = {"x": (1.0, 0.0, 0.0), "y": (0.0, 1.0, 0.0), "z": (0.0, 0.0, 1.0)}
# The axes a shape takes (shape_geometry): a ridge's ridge line, a cylinder's axis.
KIT_AXES = {"ridge": ("x", "z"), "cylinder": ("x", "y", "z")}
# The gap the view keeps between a fitted model and each footprint edge (game/scripts/BuildingModels.cs FitMargin). A kit
# with no source is drawn in meters at that fit, so its parts must stay inside it.
FIT_MARGIN = 0.25
CELL_SIZE = 2.0  # meters a map cell (Rts.Sim MapConstants.CellSize)
# The thickest an awning may be: it is a flat sheet; a thicker one is a box.
AWNING_MAX = 0.3
# M6-V34 (BUG-1954): how far from its origin (meters, along any axis) a rigid unit kit's part may reach. A unit has no
# footprint to bound it, and a part 1e308 m wide overflowed float32 and was dropped from the model without a word; a
# machine is about 2 m long, so 10 m only catches a slip (1e3 typed for 1.0).
UNIT_REACH = 10.0
# M6-V35: the face layer that records each kit face's moving part while the model is built (removed before export).
PART_LAYER = "rts_part"


def godot_to_blender(v):
    """A point in Godot's axes (x east, y up, z toward the camera: a building's front) in Blender's (x, -z, y): the glTF
    exporter turns Blender's z-up back into Godot's y-up. The map is a proper rotation, so a face's winding is kept."""
    return Vector((v[0], -v[2], v[1]))


def blender_to_godot(v):
    return Vector((v[0], v[2], -v[1]))


def ring(n, rx, rz, y):
    """`n` points round an ellipse of radii rx (x) and rz (z) at height y, the first on +x, counter-clockwise from above."""
    return [Vector((rx * math.cos(2.0 * math.pi * k / n), y, -rz * math.sin(2.0 * math.pi * k / n))) for k in range(n)]


def shape_geometry(part):
    """A part's corners and faces in its own frame (Godot's axes, meters or source units): every shape fills the box
    x in [-w/2, w/2], y in [0, h], z in [-d/2, d/2] of its `size` [w, h, d], its base centre at the origin. Faces are lists
    of corner indices; their winding is set outward by the caller (every shape is convex)."""
    w, h, d = (float(s) for s in part["size"])
    x, z = w / 2.0, d / 2.0
    shape = part["shape"]
    if shape in ("box", "pole", "awning"):
        v = [Vector((sx * x, sy * h, sz * z)) for sy in (0, 1) for sz in (-1, 1) for sx in (-1, 1)]
        f = [(0, 1, 3, 2), (4, 5, 7, 6), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5)]
        return v, f
    if shape == "ridge":
        # A tent's prism: the ridge line at the top runs along `axis` ("z": front to back, the gable faces the camera; "x").
        base = [Vector((-x, 0, -z)), Vector((x, 0, -z)), Vector((x, 0, z)), Vector((-x, 0, z))]
        if part.get("axis", "z") == "z":
            v = base + [Vector((0, h, -z)), Vector((0, h, z))]
            f = [(0, 1, 2, 3), (0, 3, 5, 4), (1, 2, 5, 4), (0, 1, 4), (3, 2, 5)]
        else:
            v = base + [Vector((-x, h, 0)), Vector((x, h, 0))]
            f = [(0, 1, 2, 3), (0, 1, 5, 4), (3, 2, 5, 4), (0, 3, 4), (1, 2, 5)]
        return v, f
    if shape == "pyramid":
        v = [Vector((-x, 0, -z)), Vector((x, 0, -z)), Vector((x, 0, z)), Vector((-x, 0, z)), Vector((0, h, 0))]
        return v, [(0, 1, 2, 3), (0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)]
    n = int(part.get("sides", 8))
    if n < 3:
        fail(f"a {shape} part needs at least 3 sides, has {n}")
    if shape == "cone":
        # `top` > 0: a cut cone (a frustum) whose top ring is that share of the base's.
        top = float(part.get("top", 0.0))
        v = ring(n, x, z, 0.0)
        f = [tuple(range(n))]
        if top <= 0.0:
            v.append(Vector((0, h, 0)))
            f += [(k, (k + 1) % n, n) for k in range(n)]
        else:
            v += ring(n, x * top, z * top, h)
            f += [tuple(range(n, 2 * n))] + [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)]
        return v, f
    # cylinder: its axis "y" (standing), "x" or "z" (lying, a log); the round section fills the other two sizes.
    axis = part.get("axis", "y")
    if axis == "y":
        v = ring(n, x, z, 0.0) + ring(n, x, z, h)
    else:
        v = []
        for end in (-1, 1):
            for k in range(n):
                a, b = math.cos(2.0 * math.pi * k / n), math.sin(2.0 * math.pi * k / n)
                v.append(Vector((end * x, h / 2.0 + a * h / 2.0, b * z)) if axis == "x" else Vector((a * x, h / 2.0 + b * h / 2.0, end * z)))
    f = [tuple(range(n)), tuple(range(n, 2 * n))] + [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)]
    return v, f


def kit_part_matrix(part):
    """The part's frame to its parent's (Godot's axes): turned by `rotate` [x, y, z] degrees (x first) about its base
    centre, then moved to `at`."""
    rx, ry, rz = (math.radians(float(a)) for a in part.get("rotate", [0, 0, 0]))
    rot = Matrix.Rotation(rz, 4, 'Z') @ Matrix.Rotation(ry, 4, 'Y') @ Matrix.Rotation(rx, 4, 'X')
    return Matrix.Translation(Vector([float(a) for a in part["at"]])) @ rot


def is_number(x):
    """A finite JSON number: not a bool (Python's bool is an int), not NaN or Infinity (json.load reads both)."""
    return isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x)


def check_kit(b, footprint, reach=None):
    """Fails with a clear line on a bad kit: no parts, a part key the builder does not know (a typo would be ignored),
    an unknown shape, a size not three finite numbers over 0, an at or rotate not three finite numbers (BUG-1911: NaN
    passes every comparison, and the part vanished from the model), an awning thicker than AWNING_MAX, a role with no
    colour, a part below the ground or (a kit with no source, drawn in meters) outside its footprint less FIT_MARGIN.
    M6-V34 (BUG-1954): with `reach` (a rigid unit kit, which has no footprint), also a part with a corner that is not finite
    (numbers so large they overflow) or farther than `reach` meters from the origin along any axis."""
    parts = b["kit"]
    if not isinstance(parts, list) or not parts:
        fail(f"{b['id']}: kit has no parts")
    roles = set(b.get("colours", {})) | set(b.get("team", []))
    for i, p in enumerate(parts):
        # M6-VH11 (BUG-1952): a part that is not an object, or a role that is not one name, named before anything reads it.
        if not isinstance(p, dict):
            fail(f"{b['id']}: kit part {i} is a {type(p).__name__} ({json.dumps(p)}), not an object with a shape, size, at and role")
        if "role" in p and not isinstance(p["role"], str):
            fail(f"{b['id']}: kit part {i} ({p.get('shape', '?')}): role {json.dumps(p['role'])} is a {type(p['role']).__name__}, not one role name")
        label = f"{b['id']}: kit part {i} ({p.get('shape', '?')}, role {p.get('role', '?')})"
        unknown = sorted(k for k in p if k not in KIT_KEYS)
        if unknown:
            fail(f"{label}: unknown key {', '.join(unknown)} (a part takes {', '.join(KIT_KEYS)})")
        if p.get("shape") not in KIT_SHAPES:
            fail(f"{label}: shape not one of {', '.join(KIT_SHAPES)}")
        size, at, rotate = p.get("size"), p.get("at"), p.get("rotate", [0, 0, 0])
        if not isinstance(size, list) or len(size) != 3 or any(not is_number(s) or s <= 0 for s in size):
            fail(f"{label}: size {size} is not three finite sizes over 0")
        if not isinstance(at, list) or len(at) != 3 or any(not is_number(a) for a in at):
            fail(f"{label}: at {at} is not three finite numbers")
        if not isinstance(rotate, list) or len(rotate) != 3 or any(not is_number(a) for a in rotate):
            fail(f"{label}: rotate {rotate} is not three finite numbers")
        if "top" in p and (not is_number(p["top"]) or p["top"] < 0):
            fail(f"{label}: top {p['top']} is not a finite number of at least 0")
        if "sides" in p and (not isinstance(p["sides"], int) or isinstance(p["sides"], bool) or p["sides"] < 3):
            fail(f"{label}: sides {p['sides']}: a part needs a whole number of at least 3 sides")
        if "axis" in p and p["axis"] not in KIT_AXES.get(p["shape"], ()):
            fail(f"{label}: axis {p['axis']} is not one of {', '.join(KIT_AXES.get(p['shape'], ())) or 'none (this shape has no axis)'}")
        if p["shape"] == "awning" and size[1] > AWNING_MAX:
            fail(f"{label}: an awning {size[1]} thick, over {AWNING_MAX}: a box, not an awning")
        if p.get("role") not in roles:
            fail(f"{label}: role has no colour and is not a team part")
        if "part" in p and p["part"] not in [mp.get("name") for mp in b.get("movingParts", []) if isinstance(mp, dict)]:
            fail(f"{label}: part {json.dumps(p['part'])} is not the name of one of the entry's movingParts")
        m = kit_part_matrix(p)
        corners = [m @ c for c in shape_geometry(p)[0]]
        if reach is not None:
            # Before the ground check: an overflowed corner (inf, or NaN from inf - inf) would read as "under the ground".
            if any(not math.isfinite(v) for c in corners for v in c):
                fail(f"{label}: reaches a point that is not finite (its size and at overflow); a unit kit part stays within {reach:g} m of the origin")
            far = max(max(abs(c.x), abs(c.y), abs(c.z)) for c in corners)
            if far > reach:
                fail(f"{label}: reaches {far:.4g} m from the origin, over {reach:g} m (a unit kit is drawn in meters as kitted; no footprint bounds it)")
        if min(c.y for c in corners) < -1e-6:
            fail(f"{label}: reaches {min(c.y for c in corners):.3f} under the ground")
        if footprint is not None:
            hx, hz = footprint[0] / 2.0 - FIT_MARGIN, footprint[1] / 2.0 - FIT_MARGIN
            worst = max(max(abs(c.x) - hx, abs(c.z) - hz) for c in corners)
            if worst > 1e-6:
                fail(f"{label}: {worst:.3f} m outside its {footprint[0]:g} x {footprint[1]:g} m footprint less {FIT_MARGIN} m")


def check_moving(b, unit):
    """M6-V35: fails with a clear line on a bad `movingParts` list: on a building (buildings never move), not a list of
    objects, an unknown key, a name missing or used twice, a motion not one of MOTIONS, a swing without a finite pivot, an
    axis of x / y / z or a finite swingDegrees within 180, a shot whose parent is not an earlier swing, or a moving part no
    kit part belongs to. Returns the list (empty when the entry has none).
    M6-V36: a hang as a swing (a finite pivot, an axis, a turn under HANG_MAX_DEGREES), with a finite ropeLength over 0 and no
    parent; a ropeLength on anything else; a kit part's `rope` that is not `true` or not on a hang's part. BUG-1985: a second
    swing, shot or hang (the view moves one of each), and an entry whose every kit part moves (no body left)."""
    moving = b.get("movingParts", [])
    if moving and not unit:
        fail(f"{b['id']}: movingParts on a building; only a rigid unit model has moving parts")
    if not isinstance(moving, list):
        fail(f"{b['id']}: movingParts is a {type(moving).__name__}, not a list of moving parts")
    names = []
    seen_motion = {}
    for i, mp in enumerate(moving):
        if not isinstance(mp, dict):
            fail(f"{b['id']}: moving part {i} is a {type(mp).__name__}, not an object")
        label = f"{b['id']}: moving part {i} ({mp.get('name', '?')})"
        unknown = sorted(k for k in mp if k not in MOVING_KEYS)
        if unknown:
            fail(f"{label}: unknown key {', '.join(unknown)} (a moving part takes {', '.join(MOVING_KEYS)})")
        name = mp.get("name")
        if not isinstance(name, str) or not name or name in names or name == b["id"]:
            fail(f"{label}: needs a name of its own (not empty, not used twice, not the entry's id)")
        if mp.get("motion") not in MOTIONS:
            fail(f"{label}: motion {json.dumps(mp.get('motion'))} is not one of {', '.join(MOTIONS)}")
        # BUG-1985: the view moves one swing, one shot and one hang a model; a second would be drawn and never move.
        if mp["motion"] in seen_motion:
            fail(f"{label}: a second {mp['motion']} (the first is {json.dumps(seen_motion[mp['motion']])}); a model has at most one {mp['motion']}")
        seen_motion[mp["motion"]] = name
        if mp["motion"] in ("swing", "hang"):
            pivot = mp.get("pivot")
            if not isinstance(pivot, list) or len(pivot) != 3 or any(not is_number(a) for a in pivot):
                fail(f"{label}: pivot {pivot} is not three finite numbers")
            if mp.get("axis") not in SWING_AXES:
                fail(f"{label}: axis {json.dumps(mp.get('axis'))} is not one of {', '.join(SWING_AXES)}")
            if not is_number(mp.get("swingDegrees")) or abs(mp["swingDegrees"]) > 180.0 or mp["swingDegrees"] == 0:
                fail(f"{label}: swingDegrees {mp.get('swingDegrees')} is not a finite turn within 180 degrees")
            if "parent" in mp:
                fail(f"{label}: a {mp['motion']} {'turns about' if mp['motion'] == 'swing' else 'hangs from'} the body; it takes no parent")
        if mp["motion"] == "hang":
            if abs(mp["swingDegrees"]) >= HANG_MAX_DEGREES:
                fail(f"{label}: swingDegrees {mp['swingDegrees']}: a hang's ropes turn less than {HANG_MAX_DEGREES:g} degrees")
            if not is_number(mp.get("ropeLength")) or mp["ropeLength"] <= 0:
                fail(f"{label}: ropeLength {mp.get('ropeLength')} is not a finite length over 0 (the ropes' length, m)")
        elif "ropeLength" in mp:
            fail(f"{label}: a {mp['motion']} takes no ropeLength (only a hang hangs on ropes)")
        if mp["motion"] == "shot":
            parent = mp.get("parent")
            swings = [m["name"] for m in moving[:i] if isinstance(m, dict) and m.get("motion") == "swing"]
            if parent not in swings:
                fail(f"{label}: a shot rides a swing: parent {json.dumps(parent)} is not an earlier swing's name")
            for key in ("pivot", "axis", "swingDegrees"):
                if key in mp:
                    fail(f"{label}: a shot takes no {key} (it moves with its parent)")
        if not any(isinstance(p, dict) and p.get("part") == name and not p.get("rope") for p in b.get("kit") or []):
            fail(f"{label}: no kit part belongs to it (\"part\": \"{name}\"{', not a rope' if mp['motion'] == 'hang' else ''})")
        names.append(name)
    kit = [p for p in b.get("kit") or [] if isinstance(p, dict)]
    hangs = [mp["name"] for mp in moving if mp["motion"] == "hang"]
    for i, p in enumerate(kit):
        # M6-V36: a rope is a hang's (it turns with the hang's ropes); `true` only, so a typo is not read as "no".
        if "rope" in p and (p["rope"] is not True or p.get("part") not in hangs):
            fail(f"{b['id']}: kit part {i} ({p.get('shape', '?')}, role {p.get('role', '?')}): rope {json.dumps(p['rope'])} on part "
                 f"{json.dumps(p.get('part'))}: a rope is \"rope\": true on a kit part of a hang")
    for h in hangs:
        if any(p.get("rope") and p.get("part") == h for p in kit) and (h + ROPES_SUFFIX in names or h + ROPES_SUFFIX == b["id"]):
            fail(f"{b['id']}: moving part {h + ROPES_SUFFIX}: the name of hang {h}'s rope node; give it another name")
    # BUG-1985: the moving parts ride the body; an entry with nothing left on it builds a body with no geometry.
    if moving and kit and all("part" in p for p in kit):
        fail(f"{b['id']}: every kit part belongs to a moving part; the body keeps none (the moving parts ride on the body)")
    return moving


def visible_faces(coords, polys, normals, test, occluders, dirs, nudge):
    """M6-V35: the indices in `test` of the faces some ray toward the sky reaches past `occluders` (hidden_faces' rule on
    lists: `coords` the vertex positions, `polys` each face's vertex indices, `normals` its normal)."""
    bvh = BVHTree.FromPolygons(coords, [polys[k] for k in occluders])
    seen_set = set()
    for k in test:
        n = normals[k]
        pts = [coords[v] for v in polys[k]]
        centre = sum(pts, Vector()) / len(pts)
        points = [centre] + [centre + (p - centre) * 0.85 for p in pts]
        seen = False
        for p in points:
            for d in dirs:
                if n.dot(d) <= 0.0:
                    continue
                hit, _, _, _ = bvh.ray_cast(p + n * nudge + d * nudge, d)
                if hit is None:
                    seen = True
                    break
            if seen:
                break
        if seen:
            seen_set.add(k)
    return seen_set


def hidden_faces_moving(bm, min_elevation, layer, moving, origin):
    """M6-V35: hidden_faces for a kit with moving parts. A body face is kept when the body alone does not hide it (a moving
    part may swing out of its way); a moving part's face when it is seen at rest, halfway or at the end of its swing (the
    whole model posed so). Returns the faces no camera sees in any pose."""
    dirs = view_directions(min_elevation)
    faces = list(bm.faces)
    verts = list(bm.verts)
    base = [v.co.copy() for v in verts]
    index = {v: i for i, v in enumerate(verts)}
    polys = [[index[v] for v in f.verts] for f in faces]
    lo = Vector((min(c[i] for c in base) for i in range(3)))
    hi = Vector((max(c[i] for c in base) for i in range(3)))
    nudge = 1e-4 * ((hi - lo).length or 1.0)
    part_of = [f[layer] for f in faces]
    body = [k for k in range(len(faces)) if part_of[k] == 0]
    moved = [k for k in range(len(faces)) if part_of[k] != 0]
    keep = visible_faces(base, polys, [f.normal.copy() for f in faces], body, body, dirs, nudge)
    # Which moving part poses each part index (a shot rides its parent swing's; M6-V36: -k is hang k's ropes).
    pose_of = {}
    for i, mp in enumerate(moving):
        pose_of[i + 1] = mp if mp["motion"] != "shot" else next(m for m in moving if m["name"] == mp["parent"])
        if mp["motion"] == "hang":
            pose_of[-(i + 1)] = mp
    for share in (0.0, 0.5, 1.0):
        coords = list(base)
        mats = {}
        for k, mp in pose_of.items():
            mats[k] = pose_matrix(mp, share, origin, k < 0)
        for k in moved:
            m = mats[part_of[k]]
            for v in polys[k]:
                coords[v] = m @ base[v]
        normals = []
        for k in range(len(faces)):
            if part_of[k] > 0:
                normals.append((mats[part_of[k]].to_3x3() @ faces[k].normal).normalized())
            elif part_of[k] < 0:
                # M6-V36: a rope's shear is not a turn: a normal goes through the inverse transpose.
                normals.append((mats[part_of[k]].to_3x3().inverted().transposed() @ faces[k].normal).normalized())
            else:
                normals.append(faces[k].normal.copy())
        keep |= visible_faces(coords, polys, normals, moved, range(len(faces)), dirs, nudge)
    return [faces[k] for k in range(len(faces)) if k not in keep]


def hang_offset(mp, share):
    """M6-V36: how far (Blender's axes) a hang's part has moved with its ropes turned by `share` of `swingDegrees`, and the
    rope's own vector (from its tie down to its lower end) at rest: the rope's end turned about the axis, less where it was."""
    axis = godot_to_blender(SWING_AXES[mp["axis"]])
    rope = godot_to_blender((0.0, -float(mp["ropeLength"]), 0.0))
    turned = Matrix.Rotation(math.radians(float(mp["swingDegrees"]) * share), 3, axis) @ rope
    return turned - rope, rope


def pose_matrix(mp, share, origin, ropes=False):
    """A moving part's pose `share` of the way from rest (Blender's axes; `origin` the point the kit counts from): a swing
    turned about its pivot (M6-V35); M6-V36: a hang moved by hang_offset, without turning; its ropes (`ropes`) sheared about
    the pivot so a point a rope's length under the tie moves by that offset and the tie stays (each rope turns about its own
    tie, so one shear draws every rope of the hang)."""
    pivot = godot_to_blender([float(a) for a in mp["pivot"]]) + origin
    if mp["motion"] == "swing":
        axis = godot_to_blender(SWING_AXES[mp["axis"]])
        return Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(float(mp["swingDegrees"]) * share), 4, axis) @ Matrix.Translation(-pivot)
    d, rope = hang_offset(mp, share)
    if not ropes:
        return Matrix.Translation(d)
    l2 = rope.length_squared
    shear = Matrix.Identity(3)
    for r in range(3):
        for c in range(3):
            shear[r][c] += d[r] * rope[c] / l2
    return Matrix.Translation(pivot) @ shear.to_4x4() @ Matrix.Translation(-pivot)


def split_moving(b, obj, moving, layer_name):
    """M6-V35: moves each moving part's faces out of the body's mesh into a mesh node of its own, a child of the body (a
    shot: of its swing), its origin at its pivot (a shot: the centre of its parts' bounds), sharing the body's one
    material. Returns {name: (object, triangles)} and the extras the view reads (Godot's axes).
    M6-V36: a hang's node is a child of the body with its origin at its pivot, like a swing's; its ropes (layer -k) go into a
    second node beside it, `<name>_ropes`, also at the pivot, named in the hang's extras (`ropes`)."""
    me = obj.data
    mat = me.materials[0]
    out = {}
    extras = {}
    nodes = {}

    def faces_of(value):
        bm = bmesh.new()
        bm.from_mesh(me)
        layer = bm.faces.layers.int[layer_name]
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[layer] != value], context='FACES')
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
        return bm

    def node(name, bm, at, parent_obj, parent_at):
        for v in bm.verts:
            v.co -= at
        pme = bpy.data.meshes.new(name)
        bm.to_mesh(pme)
        bm.free()
        pme.materials.append(mat)
        part = bpy.data.objects.new(name, pme)
        bpy.context.scene.collection.objects.link(part)
        part.parent = parent_obj
        part.location = at - parent_at
        nodes[name] = (part, at)
        pme.calc_loop_triangles()
        out[name] = (part, len(pme.loop_triangles))
        return part

    for i, mp in enumerate(moving):
        bm = faces_of(i + 1)
        if not bm.faces:
            fail(f"{b['id']}: moving part {mp['name']}: every face of it is hidden from every camera")
        if mp["motion"] in ("swing", "hang"):
            at = godot_to_blender([float(a) for a in mp["pivot"]]) + obj_shift(obj)
        else:
            xs, ys, zs = ([v.co[k] for v in bm.verts] for k in range(3))
            at = Vector(((min(xs) + max(xs)) / 2.0, (min(ys) + max(ys)) / 2.0, (min(zs) + max(zs)) / 2.0))
        if mp["motion"] in ("swing", "hang"):
            node(mp["name"], bm, at, obj, Vector((0.0, 0.0, 0.0)))
        else:
            parent_obj, parent_at = nodes[mp["parent"]]
            node(mp["name"], bm, at, parent_obj, parent_at)
        g = blender_to_godot(at)
        entry = {"motion": mp["motion"], "origin": [round(float(c), 6) for c in g]}
        if mp["motion"] in ("swing", "hang"):
            entry["axis"] = list(SWING_AXES[mp["axis"]])
            entry["degrees"] = float(mp["swingDegrees"])
        else:
            entry["parent"] = mp["parent"]
        if mp["motion"] == "hang":
            entry["length"] = float(mp["ropeLength"])
            ropes = faces_of(-(i + 1))
            if ropes.faces:
                name = mp["name"] + ROPES_SUFFIX
                node(name, ropes, at, obj, Vector((0.0, 0.0, 0.0)))
                entry["ropes"] = name
            else:
                ropes.free()
        extras[mp["name"]] = entry
    bm = bmesh.new()
    bm.from_mesh(me)
    layer = bm.faces.layers.int[layer_name]
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[layer] != 0], context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.to_mesh(me)
    bm.free()
    for m in [me] + [o.data for o, _ in out.values()]:
        if layer_name in m.attributes:
            m.attributes.remove(m.attributes[layer_name])
    return out, extras


# M6-V35: the shift build_building gave the mesh (its origin to the ground plan's centre at its lowest point), kept on the
# object so a swing's pivot, written in the kit's frame, follows it.
def obj_shift(obj):
    return Vector(obj.get("_rts_shift", (0.0, 0.0, 0.0)))


def footprint_of(b, repo):
    """The entry's building footprint in meters, from the data (game/data/factions/<faction>/buildings.json; the faction is
    the destination's folder). A kit with no source is checked against it."""
    faction = b["destination"].replace("\\", "/").split("/")[-3]
    path = os.path.join(repo, "game", "data", "factions", faction, "buildings.json")
    if not os.path.isfile(path):
        fail(f"{b['id']}: no {path} to read its footprint from")
    with open(path, encoding="utf-8") as f:
        data = json.load(f)
    row = next((r for r in data.get("buildings", []) if r.get("id") == b["id"]), None)
    if row is None:
        fail(f"{b['id']}: not a building of {path}")
    return (row["footprint"]["width"] * CELL_SIZE, row["footprint"]["height"] * CELL_SIZE)


def material_slot(me, name):
    """The index of material `name` on mesh `me`, added when it has none (a kit role the source lacks)."""
    for i, m in enumerate(me.materials):
        if m.name.split(".")[0] == name:
            return i
    me.materials.append(bpy.data.materials.new(name))
    return len(me.materials) - 1


def add_kit(b, bm, me, origin, layer=None):
    """Adds the kit's parts to `bm` (Blender's axes), each part's faces on its role's material, `origin` (Blender's axes)
    the point the kit's positions count from. Faces wound outward (every shape is convex), then triangulated. Returns the
    triangles added. M6-V35: with `layer` (a face int layer), each face records which moving part it belongs to (0: the
    body; k: the entry's k-th movingParts entry, from 1)."""
    slots = {p["role"]: material_slot(me, p["role"]) for p in b["kit"]}
    part_index = {mp["name"]: i + 1 for i, mp in enumerate(b.get("movingParts", []))}
    added = []
    for p in b["kit"]:
        m = kit_part_matrix(p)
        local, faces = shape_geometry(p)
        size = [float(s) for s in p["size"]]
        centre = godot_to_blender(m @ Vector((0.0, size[1] / 2.0, 0.0))) + origin
        verts = [bm.verts.new(godot_to_blender(m @ c) + origin) for c in local]
        for idx in faces:
            pts = [verts[i].co for i in idx]
            normal = (pts[1] - pts[0]).cross(pts[2] - pts[0])
            mid = sum(pts, Vector()) / len(pts)
            if normal.dot(mid - centre) < 0:
                idx = tuple(reversed(idx))
            face = bm.faces.new([verts[i] for i in idx])
            face.material_index = slots[p["role"]]
            if layer is not None:
                # M6-V36: a hang's rope records its hang's index negated (it is posed by the ropes' shear, not the hang).
                k = part_index.get(p.get("part"), 0)
                face[layer] = -k if k and p.get("rope") is True else k
            added.append(face)
    result = bmesh.ops.triangulate(bm, faces=added)
    return len(result["faces"])


def crop(b, bm):
    """`keep`: only the source's faces whose centre lies inside the box (`min` / `max`, Godot's axes, source units) stay."""
    lo, hi = (Vector([float(a) for a in b["keep"][k]]) for k in ("min", "max"))
    out = []
    for f in bm.faces:
        c = blender_to_godot(f.calc_center_median())
        if not all(lo[i] <= c[i] <= hi[i] for i in range(3)):
            out.append(f)
    if len(out) == len(bm.faces):
        fail(f"{b['id']}: keep box {list(lo)} - {list(hi)} holds no face of {b['source']}")
    bmesh.ops.delete(bm, geom=out, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')


def decimate_material(obj, material_name, target):
    """Decimates (collapse) the faces of one source material to `target` triangles: separated, decimated, joined back."""
    me = obj.data
    index = next((i for i, m in enumerate(me.materials) if m and m.name.split(".")[0] == material_name), None)
    if index is None:
        fail(f"decimate: no material {material_name}")
    bpy.context.view_layer.objects.active = obj
    for o in bpy.context.scene.objects:
        o.select_set(o is obj)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='DESELECT')
    obj.active_material_index = index
    bpy.ops.object.material_slot_select()
    bpy.ops.mesh.separate(type='SELECTED')
    bpy.ops.object.mode_set(mode='OBJECT')
    part = next(o for o in bpy.context.selected_objects if o is not obj)
    have = triangles(part)
    if have > target:
        mod = part.modifiers.new("decimate", 'DECIMATE')
        mod.ratio = target / have
        mod.use_collapse_triangulate = True
        with bpy.context.temp_override(object=part, active_object=part):
            bpy.ops.object.modifier_apply(modifier=mod.name)
    with bpy.context.temp_override(active_object=obj, selected_editable_objects=[obj, part], object=obj):
        bpy.ops.object.join()
    return have, triangles(obj)


def build_building(manifest, b, src_root, repo, work, unit=False):
    reset()
    kit = b.get("kit")
    if unit:
        # M6-V33: a rigid unit model is kit parts alone; check_kit below runs with no footprint (drawn as kitted).
        for key in ("source", "keep"):
            if key in b:
                fail(f"{b['id']}: a unit model is made from kit parts alone; it takes no \"{key}\"")
        if kit is None:
            fail(f"{b['id']}: a unit model needs a kit")
    if not b.get("source") and kit is None:
        fail(f"{b['id']}: neither a source nor a kit")
    if b.get("keep") and not b.get("source"):
        fail(f"{b['id']}: a keep box crops a source, and there is none")
    if "colours" in b and not isinstance(b["colours"], dict):
        # M6-VH11 (BUG-1952): a list (or any other kind) is a "colours" of the wrong kind, not a missing one.
        fail(f"{b['id']}: \"colours\" is a {type(b['colours']).__name__}, not a map of role names to colours "
             f"(every building and unit kit entry needs one, {{}} when every part is a team part)")
    if not isinstance(b.get("colours"), dict):
        # BUG-1911: was a bare KeyError.
        fail(f"{b['id']}: the entry has no \"colours\" map; every building and unit kit entry needs one (its non-team materials and kit "
             f"roles to their colours, {{}} when every part is a team part)")
    if kit is not None:
        # M6-V31: a kit with no source is drawn in meters, so it is checked against the building's footprint (M6-V33: a
        # unit has none; M6-V34, BUG-1954: it is bounded by UNIT_REACH instead).
        check_kit(b, None if b.get("source") or unit else footprint_of(b, repo), UNIT_REACH if unit else None)
    moving = check_moving(b, unit)
    if b.get("source"):
        objs = import_gltf(os.path.join(src_root, b["source"]))
        meshes = [o for o in objs if o.type == 'MESH']
        if len(meshes) != 1:
            fail(f"{b['id']}: {len(meshes)} meshes in {b['source']}, want one")
        obj = meshes[0]
        remove_others = [o for o in objs if o is not obj]
        for o in remove_others:
            bpy.data.objects.remove(o, do_unlink=True)
        obj.parent = None
        obj.data.transform(obj.matrix_world)
        obj.matrix_world = Matrix.Identity(4)
    else:
        # M6-V31: a kit alone starts from an empty mesh.
        obj = bpy.data.objects.new(b["id"], bpy.data.meshes.new(b["id"]))
        bpy.context.scene.collection.objects.link(obj)
    me = obj.data
    source_triangles = triangles(obj)
    if kit is not None:
        for p in kit:
            material_slot(me, p["role"])

    colours = b["colours"]
    team = set(b["team"])
    names = [m.name.split(".")[0] for m in me.materials]
    for name in names:
        if name not in colours and name not in team:
            fail(f"{b['id']}: source material {name} has no colour and is not a team part")
    for name in list(colours) + list(team) + [n for rule in b.get("teamFaces", []) for n in rule["materials"]]:
        if name not in names:
            if not b.get("source"):
                # BUG-1911: a kit alone has no source to blame; the colour (or team role) is simply unused.
                fail(f"{b['id']}: {'colour' if name in colours else 'team role'} {name}: no kit part has role {name}")
            fail(f"{b['id']}: manifest names material {name}, not in the source{' or the kit' if kit is not None else ''}")
    if b.get("teamFaces"):
        team.add(TEAM_FACES)

    # Merge the flat-shaded source's split corners (so a decimation can collapse edges), triangulate, drop what no camera
    # sees.
    bm = bmesh.new()
    bm.from_mesh(me)
    if b.get("keep"):
        crop(b, bm)
    # M6-V31: a mixed entry's kit counts from the (cropped) source's ground-plan centre at its lowest point, in its units.
    origin = Vector((0.0, 0.0, 0.0))
    if kit is not None and bm.verts:
        xs, ys, zs = ([v.co[i] for v in bm.verts] for i in range(3))
        origin = Vector(((min(xs) + max(xs)) / 2.0, (min(ys) + max(ys)) / 2.0, min(zs)))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    # M6-V35: a face layer records which moving part each kit face belongs to (only when the entry has moving parts, so
    # every other file is built exactly as before).
    part_layer = bm.faces.layers.int.new(PART_LAYER) if moving else None
    kit_triangles = add_kit(b, bm, me, origin, part_layer) if kit is not None else 0
    if not b.get("source"):
        source_triangles = kit_triangles
    bm.normal_update()
    if moving:
        dead = hidden_faces_moving(bm, b.get("viewElevationDegrees", 15), part_layer, moving, origin)
    else:
        dead = hidden_faces(bm, b.get("viewElevationDegrees", 15))
    bmesh.ops.delete(bm, geom=dead, context='FACES_ONLY')
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    team_face_count = mark_team_faces(b, bm, me, names) if b.get("teamFaces") else 0
    bm.to_mesh(me)
    bm.free()
    after_hidden = triangles(obj)

    decimated = {}
    for name, target in sorted(b.get("decimate", {}).items()):
        before, _ = decimate_material(obj, name, int(target))
        decimated[name] = [before, None]
    me = obj.data
    # The count per material after every step.
    per_material = {}
    me.calc_loop_triangles()
    for t in me.loop_triangles:
        name = me.materials[me.polygons[t.polygon_index].material_index].name.split(".")[0]
        per_material[name] = per_material.get(name, 0) + 1
    for name in decimated:
        decimated[name][1] = per_material.get(name, 0)

    # Origin at the centre of the ground plan, at its lowest point; then the yaw fix (about the vertical axis).
    co = np.empty(len(me.vertices) * 3, dtype=np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    lo, hi = co.min(axis=0), co.max(axis=0)
    shift = Vector((-(lo[0] + hi[0]) / 2.0, -(lo[1] + hi[1]) / 2.0, -lo[2]))
    yaw = math.radians(float(b.get("yawDegrees", 0)))
    me.transform(Matrix.Rotation(yaw, 4, 'Z') @ Matrix.Translation(shift))
    if moving:
        # M6-V35: a swing's pivot is written in the kit's frame; the shift moves it with the mesh (a unit has no yaw).
        obj["_rts_shift"] = tuple(shift)

    # Flat shading: the pack's low-poly look, and no custom normals left from the source to disagree with the decimation.
    if me.has_custom_normals:
        with bpy.context.temp_override(object=obj, active_object=obj):
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
    me.polygons.foreach_set("use_smooth", np.zeros(len(me.polygons), dtype=bool))

    atlas, layout = build_atlas(b, obj, team, work)
    # M6-V35: the moving parts out of the body into nodes of their own (after the atlas: their faces keep their tiles).
    parts, part_extras = split_moving(b, obj, moving, PART_LAYER) if moving else ({}, {})
    for img in list(bpy.data.images):
        if img is not atlas:
            bpy.data.images.remove(img)

    for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.materials, bpy.data.scenes, bpy.data.images):
        for idb in coll:
            for key in list(idb.keys()):
                del idb[key]
    obj.name = b["id"]
    me.name = b["id"]
    # The atlas layout as glTF extras on the mesh node (UnitModels reads the first node that has extras).
    obj["atlas"] = layout
    if part_extras:
        # M6-V35: the moving parts, by node name (UnitModels.PartsKey).
        obj["parts"] = part_extras

    tris = triangles(obj) + sum(t for _, t in parts.values())
    if tris > int(b["maxTriangles"]):
        fail(f"{b['id']}: {tris} triangles, over the {b['maxTriangles']} cap (from {source_triangles}; {after_hidden} after the hidden faces)")
    if [m.name for m in me.materials] != ["team"]:
        fail(f"{b['id']}: materials {[m.name for m in me.materials]}, want the one team material")
    co = np.empty(len(me.vertices) * 3, dtype=np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    if parts:
        bpy.context.view_layer.update()
    for part, _ in parts.values():
        # M6-V35: the size takes every node at rest (each part's vertices moved by its place under the body).
        pco = np.array([tuple(part.matrix_world @ v.co) for v in part.data.vertices], dtype=np.float64).reshape(-1, 3)
        co = np.concatenate([co, pco])
    lo, hi = co.min(axis=0), co.max(axis=0)
    dest = os.path.join(repo, b["destination"])
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    bpy.ops.export_scene.gltf(filepath=dest, export_format='GLB', export_animations=False, export_skins=False,
                              export_morph=False, export_yup=True, export_apply=False, export_extras=True,
                              export_tangents=False, export_cameras=False, export_lights=False)
    # Blender's x / y / z are glTF's x / -z / y: width (x) and depth (y here) of the ground plan, the height.
    result = {"id": b["id"], "destination": b["destination"], "triangles": tris, "sourceTriangles": source_triangles,
              "afterHiddenFaces": after_hidden, "decimated": decimated, "perMaterial": per_material,
              "teamFaces": team_face_count,
              "size": [round(float(hi[0] - lo[0]), 4), round(float(hi[1] - lo[1]), 4), round(float(hi[2] - lo[2]), 4)],
              "feet": round(float(lo[2]), 4), "materials": sorted(m.name for m in me.materials),
              "textures": {atlas.name: list(atlas.size)}, "atlas": layout}
    if kit is not None:
        # M6-V31: the kit's parts and the triangles they added before the hidden-face pass.
        result["kitParts"] = len(kit)
        result["kitTriangles"] = kit_triangles
    if unit:
        # M6-V33: the import script prints a unit's line (meters as kitted, no fit).
        result["kind"] = "unit"
    if parts:
        # M6-V35: each moving part's node and its triangles (counted in "triangles" too).
        result["parts"] = {name: t for name, (_, t) in parts.items()}
    return result


def build_atlas(b, obj, team, work):
    """One flat-colour tile per source material (the team parts share one, "team"), on a square grid of power-of-two
    side (build_unit.palette_blocks), `tileSize` texels each; every face's three UVs sit on its tile's centre, so the
    face reads one colour at every mip level and team_colour.gdshader's tile clamp keeps the sample there. Team tiles
    hold the team grey (`teamShade`, as a unit's team texture's mean) at alpha 0.5; the others the palette colour at
    alpha 1. Returns the atlas image and the layout written into the file's extras."""
    me = obj.data
    size = int(b["tileSize"])
    names = ["team"] + [n for n in b["colours"]]  # manifest order: the same layout every run
    side = palette_blocks(len(names))
    tiles = {name: (i % side, i // side) for i, name in enumerate(names)}
    width = side * size
    px = np.zeros((width, width, 4), dtype=np.float32)  # Blender's rows run from the bottom
    px[:, :, 3] = ALPHA_PLAIN  # an unused tile too: no texel is transparent
    shade = float(b.get("teamShade", 0.8))
    for name, (c, r) in tiles.items():
        x0, y0 = c * size, (side - 1 - r) * size
        if name == "team":
            px[y0:y0 + size, x0:x0 + size, :3] = shade
            px[y0:y0 + size, x0:x0 + size, 3] = ALPHA_TEAM
        else:
            px[y0:y0 + size, x0:x0 + size, :3] = hex_rgb(b["colours"][name])

    def centre(name):
        c, r = tiles[name]
        return ((c + 0.5) / side, (side - 1 - r + 0.5) / side)  # Blender UV: v up

    tile_of_material = []
    for m in me.materials:
        name = m.name.split(".")[0]
        tile_of_material.append("team" if name in team else name)
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    while len(me.uv_layers) > 1:
        me.uv_layers.remove(me.uv_layers[1])
    me.uv_layers[0].name = "UVMap"
    n_polys = len(me.polygons)
    mat_index = np.empty(n_polys, dtype=np.int32)
    totals = np.empty(n_polys, dtype=np.int32)
    me.polygons.foreach_get("material_index", mat_index)
    me.polygons.foreach_get("loop_total", totals)
    loop_mat = np.repeat(mat_index, totals)
    uv = np.empty((len(me.loops), 2), dtype=np.float32)
    for k, name in enumerate(tile_of_material):
        uv[loop_mat == k] = centre(name)
    me.uv_layers[0].data.foreach_set("uv", uv.ravel())

    old = list(me.materials)
    me.materials.clear()
    for mat in old:
        bpy.data.materials.remove(mat)
    atlas = bpy.data.images.new("atlas", width, width, alpha=True)
    atlas.pixels.foreach_set(px.ravel())
    # Saved as atlas.png, so Godot extracts it beside the model as <id>_atlas.png (the units' name).
    work = os.path.join(work, b["id"])
    os.makedirs(work, exist_ok=True)
    atlas.filepath_raw = os.path.join(work, "atlas.png")
    atlas.file_format = 'PNG'
    atlas.save()
    mat = bpy.data.materials.new("team")
    if mat.node_tree is None:
        mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = 0.9
    tex = nodes.new('ShaderNodeTexImage')
    tex.image = atlas
    tex.interpolation = 'Closest'
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    me.materials.append(mat)
    me.polygons.foreach_set("material_index", np.zeros(n_polys, dtype=np.int32))
    layout = {"grid": [side, side], "tile": size, "tiles": {name: list(tiles[name]) for name in sorted(tiles)}}
    return atlas, layout


def render_preview(path, team_rgb=(0.75, 0.15, 0.12)):
    """Workbench renders of what was just built from the match camera's pitch (55 degrees) on four sides, the team
    texels drawn in a red (the developer's look, not an output)."""
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.color_type = 'TEXTURE'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.show_shadows = True
    scene.render.resolution_x, scene.render.resolution_y = 640, 640
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    cam.data.type = 'ORTHO'
    obj = next(o for o in scene.objects if o.type == 'MESH')
    co = [obj.matrix_world @ v.co for v in obj.data.vertices]
    span = max(max(c[i] for c in co) - min(c[i] for c in co) for i in range(3))
    cam.data.ortho_scale = span * 1.5
    scene.camera = cam
    centre = Vector((0.0, 0.0, max(c[2] for c in co) / 2.0))
    pitch = math.radians(55.0)
    for label, az in (("south", -90.0), ("east", 0.0), ("north", 90.0), ("west", 180.0)):
        a = math.radians(az)
        d = Vector((math.cos(pitch) * math.cos(a), math.cos(pitch) * math.sin(a), math.sin(pitch)))
        cam.location = centre + d * span * 4.0
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = path.replace(".png", f"-{label}.png")
        bpy.ops.render.render(write_still=True)


def main():
    args = parse_args()
    with open(args["manifest"], encoding="utf-8") as f:
        manifest = json.load(f)
    os.makedirs(args["work"], exist_ok=True)
    unit = "unit" in args
    if unit:
        # M6-V33: a rigid unit model (rigidModels), built by the same code as a building.
        b = next((m for m in manifest.get("rigidModels", []) if m["id"] == args["unit"]), None)
        if b is None:
            fail(f"no rigid unit model {args['unit']} in the manifest")
    else:
        b = next((m for m in manifest.get("buildings", []) if m["id"] == args["building"]), None)
        if b is None:
            fail(f"no building {args['building']} in the manifest")
    result = build_building(manifest, b, args["source_root"], args["repo"], args["work"], unit)
    if args.get("preview"):
        render_preview(args["preview"])
    print("RESULT " + json.dumps(result, sort_keys=True))
    sys.stdout.flush()


try:
    main()
except SystemExit:
    raise
except Exception as ex:  # a Blender API error is a FAIL line, not a traceback the script can't read
    import traceback
    traceback.print_exc()
    fail(f"{type(ex).__name__}: {ex}")
