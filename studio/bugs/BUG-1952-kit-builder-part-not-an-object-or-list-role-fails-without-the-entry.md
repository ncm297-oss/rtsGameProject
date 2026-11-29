# BUG-1952: The kit builder fails a part that is not an object, or a role that is a list, with a bare Python error that names no entry or part

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | fixed |
| Found | 2026-11-27-1857, task M6-V32 |
| System | `tools/art/build_building.py` `check_kit` (art tooling) |
| Fixed by | M6-VH11 (view track) |

## Repro
1. `powershell -File tools/qa/kit-errors-v32.ps1` (needs Blender 5.2). Cases `rolelist` and `partstr`.

## Expected
BUG-1911's rule: a bad kit input gives a `FAIL` line that names the entry and the part, and no model.

## Actual
No model is written and the exit is non-zero (so nothing bad lands), but the lines name nothing:
```
rolelist    FAIL  FAIL TypeError: unhashable type: 'list'
partstr     FAIL  FAIL AttributeError: 'str' object has no attribute 'get'
```
(`rolelist`: a part `{ "shape": "box", "role": ["pole"], ... }`; `partstr`: a kit `[ {...}, "pole" ]`.)
The other fifteen new cases in the same script (negative size, a string for a number, a `rotate` of NaN or a string, two
parts with one bad, a four-number size, a `top` of -1 or NaN, `sides` 4.5 or true, an `axis` on a box, `colours` a list,
a 1e308 size) all give the right line.

## Notes
`check_kit` builds its label with `p.get(...)` before checking that `p` is a dict, and `p.get("role") not in roles` hashes
the role. A `isinstance(p, dict)` check first and a `isinstance(role, str)` check would cover both. Also cosmetic: a
`colours` that is a list reads "the entry has no "colours" map" (it has one, of the wrong kind).

## Fix (M6-VH11)
`check_kit` now checks each part is an object, and its `role` one name, before anything reads them: `FAIL <id>: kit part <n> is a str (...), not an object with a shape, size, at and role` and `FAIL <id>: kit part <n> (box): role [...] is a list, not one role name`; a `colours` that is a list says `"colours" is a list, not a map of role names to colours`. `tools/qa/kit-errors-v32.ps1`, `tools/qa/unit-kit-errors-v33.ps1`, `tools/art/test-kit-errors.ps1` and `tools/art/test-unit-kit-errors.ps1` all PASS (exit 0).
