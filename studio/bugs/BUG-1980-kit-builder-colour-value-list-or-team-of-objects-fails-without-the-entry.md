# BUG-1980: The kit builder fails a colour that is a list, or a "team" of objects, with a bare Python error naming no entry

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | open |
| Found | 2026-11-28-2357, task M6-VH11 (QA) |
| System | art tools (`tools/art/build_building.py`, kit checks) |
| Fixed by | |

## Repro
1. `powershell -File tools/qa/kit-errors-vh11.ps1` (needs Blender 5.2; writes only to a temp work folder).
2. Cases `coloursval` and `teamdicts`.

## Expected
As BUG-1952's two inputs now do (and the eleven other neighbours in the same script do): a FAIL line naming the entry
(`whirlwind_tent`) and the wrong field, exit non-zero, no model.

## Actual
```
coloursval  FAIL  FAIL AttributeError: 'list' object has no attribute 'lstrip'
teamdicts   FAIL  FAIL TypeError: unhashable type: 'dict'
```
`"colours": { "pole": ["#5a4330"] }` reaches the colour parser (`lstrip` on a list); `"team": [{ "role": "cloth" }]`
reaches `set(b.get("team", []))` in `check_kit`. The top-level `except` turns both into a FAIL line, but it names
neither the entry nor the field. Exit is non-zero and no model is written, so nothing ships wrong.

## Notes
- The other eleven neighbours pass: role null / int / object, a part that is a number / null / list / a string first,
  `colours` a string / null, `team` a string (fails as "role has no colour"), `kit` an object ("kit has no parts").
- Fix: check each `colours` value is a string colour and `team` is a list of strings, by entry name, before use.
