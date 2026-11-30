# BUG-1985: The kit builder accepts moving-part lists the view cannot draw (two swings, two shots, no body left)

| Field | Value |
| --- | --- |
| Severity | S4 |
| Status | fixed (M6-V36) |
| Found | 2026-11-29-0917, task M6-V35 (QA) |
| System | art pipeline (`tools/art/build_building.py` `check_moving`) / unit models (`UnitModels.ReadParts`) |
| Fixed by | M6-V36 (`tools/art/build_building.py` `check_moving`) |

## Repro
`powershell -File tools/qa/qa-m6v35-kit-moving.ps1` (Blender 5.2; scratch manifests only):

```
twoswings  ok    RESULT exit 0 ...
twoshots   ok    RESULT exit 0 ...
allmoving  ok    RESULT exit 0 ...   (every kit part has "part": "arm": the body node keeps no part)
```

## Expected
docs/04 (M6-V35) describes one `swing` and one `shot` riding it, and `UnitModels.Parts` holds one of each. A list the
view cannot honour should be refused with a named `FAIL` line, as the seven other moving-part mistakes are
(`tools/art/test-unit-kit-errors.ps1`).

## Actual
The builder writes the model. `UnitModels.ReadParts` walks the body's `parts` extras and keeps the last `swing` and the
last `shot` it meets, so a second arm is drawn but never moves and a second stone is never hidden, with no warning. An
entry whose every kit part belongs to the arm builds a body with no geometry of its own (what the view does with it,
and the wreck drawn from that empty body, is untested).

## Notes
- Nothing shipped is affected: the Catapult has one swing and one shot; the Ram has none.
- Cure: in `check_moving`, refuse a second `swing`, a second `shot`, and an entry with no kit part left on the body; add
  the three rows to `test-unit-kit-errors.ps1`.

## Fix (M6-V36)
- `check_moving` refuses a second `swing`, a second `shot`, a second `hang` (M6-V36's third motion) and an entry whose every kit
  part belongs to a moving part, each with a named `FAIL` line; rows `twoswings`, `twoshots`, `twohangs`, `nobodyleft` in
  `tools/art/test-unit-kit-errors.ps1` (with the hang's own rows). `tools/qa/qa-m6v35-kit-moving.ps1` stays green (its
  `twoswings` / `twoshots` rows print the new FAIL lines; `allmoving` is refused, no crash).
