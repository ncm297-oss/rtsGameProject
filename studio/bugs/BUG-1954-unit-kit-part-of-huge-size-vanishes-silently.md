# BUG-1954: A rigid unit kit has no size bound: a part 1e308 m wide is dropped from the model without a word (exit 0)

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | fixed (M6-V34, 65587e6a; verified by QA and at the 2026-11-28-1607 ACCEPT) |
| Found | 2026-11-28-0327, task M6-V33 |
| System | import tooling (`tools/art/build_building.py --unit`, `check_kit` with no footprint) |
| Fixed by | M6-V34 (65587e6a, 2026-11-28-1607) |

## Repro
1. `powershell -File tools/qa/unit-kit-errors-v33.ps1` (needs Blender 5.2).
2. Read the `huge` row: a `rigidModels` entry whose second part is `{ "shape": "box", "role": "timber", "size": [1e308, 1, 0.2], "at": [0, 0, 0] }`.

## Expected
A clear `FAIL <id>: kit part 1 ...` line, a non-zero exit and no model, as for every other bad part (`check_kit`'s
contract since BUG-1911: a part never silently vanishes). On a building the same part is refused by the footprint check
(`tools/qa/kit-errors-v32.ps1` row `huge`: "outside its ... footprint"); a unit kit has no footprint, so nothing bounds it.

## Actual
```
huge        FAIL    5.6 s  RESULT (exit 0, model written: True)
RESULT {... "kind": "unit", "kitParts": 2, "kitTriangles": 24, "materials": ["team"], "perMaterial": {"cloth": 10},
        "size": [0.6, 0.1, 0.2], "triangles": 10}
```
The timber part is gone from the written `.glb` (its float32 vertices overflow; the hidden-face pass drops every face),
and the import reports a 0.6 x 0.1 x 0.2 m machine as if nothing happened.

## Notes
Outside any documented range (a typo of `1e3` for `1.0` is the realistic shape), so S4. A cheap fix: a unit kit's parts
within some generous box (say 10 m from the origin, or the `maxTriangles`-style per-entry bound the manifest already uses),
refused with the part's label like the other rows. The same script shows BUG-1952's two rows (`rolelist`, `partstr`) fail
the same way on the unit path (`TypeError` / `AttributeError` with no entry id); every other bad-input shape QA tried on a
unit kit is refused cleanly (negative and string sizes, NaN rotate, fractional sides, empty or map kit, colours as a list,
an unknown role, a `keep`, no team part).

## Fix (M6-V34)
`check_kit` takes a `reach` on the unit path (`UNIT_REACH` = 10 m, the bug's suggestion): a part with a corner that is not
finite, or farther than 10 m from the origin along any axis, is refused before the ground check with
`FAIL <id>: kit part <n> (<shape>, role <role>): reaches a point that is not finite ...` or `... reaches <d> m from the
origin, over 10 m ...`, a non-zero exit and no model. The building path is unchanged (its footprint bounds it). A size of
1e308 is finite in JSON but infinite in Blender's single-precision vectors, so the `huge` row reads "not finite".
Regression rows: `tools/art/test-unit-kit-errors.ps1` `inside` (a part reaching 9.95 m builds), `far` (10.6 m), `farneg`
(12.1 m on -z), `tall` (a 10.2 m pole), `huge` (1e308), `overflow` (1.7e308 + 1.7e308); `tools/qa/unit-kit-errors-v33.ps1`
row `huge` now ok (the script still exits 1 on BUG-1952's `rolelist` and `partstr`).
