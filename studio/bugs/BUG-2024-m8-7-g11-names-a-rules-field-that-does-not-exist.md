# BUG-2024: M8-7's G11 design names `ai.expandReach`, a rules field that does not exist

| Field | Value |
| --- | --- |
| Severity | S2 (the Producer's M8-7 QA focus: "a wrong factual claim about today's code = FAIL for one fix round") |
| Status | fixed |
| Found | 2026-12-01-0345, task M8-7 |
| System | docs/03 "Design (M8-7): the Shadow computer player", G11 |
| Fixed by | M8-7 fix round 1 (0da3bd2d): docs/03 G11 items 1-3 and 5-7 rewritten against BuildOrderExecutor.ExpansionMine/NearestNode/HallNear (ai.expandHallReach is the hall clearance round the mine; there is no reach from the home hall); nearReach is bounded by DataLimits.MaxAiSearchRadius; the new names are listed in the Design intro. QA re-check 2026-12-01-0345: every cited line verified (BuildOrderExecutor 415, 466, 498-527, 530; DataLoader.Ai.cs 451-453; DataLimits.MaxAiSearchRadius = 64; Cells = Ceiling; rules.json expandHallReach 40, CellSize 2) |

## Repro
1. `git -C .claude/worktrees/studio diff 4a014464...HEAD -- docs/03-technical-design.md`, G11 items 2 and 3
   (docs/03 lines 17952 and 17955 on the branch).
2. `grep -rn "expandReach" game/data sim/Rts.Sim` : no field `expandReach`; the rules field is `ai.expandHallReach`
   (`DataLoader.Ai.cs` line 453 -> `AiRulesDef.ExpandReachCells`), 40 m in `game/data/common/rules.json`.

## Expected
G11 describes today's `BuildOrderExecutor.ExpansionMine` (lines 522-527) as it is: the known gold mine nearest the
player's hall (no distance bound from the hall), not marked dropped, with no own or seen/remembered Town Hall within
`ai.expandHallReach` (40 m, Chebyshev in cells, `HallNear`) of the mine. `nearReach`'s bound names a real limit
(e.g. `DataLimits.MaxAiSearchRadius`, the bound `expandHallReach` is loaded under).

## Actual
- Item 3: "today's `ExpansionMine` (the known free mine nearest the hall, clear of halls, within `ai.expandReach`)".
  The field does not exist, and "within" reads as a search reach from the hall that `NearestNode` does not have
  (it only uses the value as the hall-clearance radius round the mine, `clearOfHalls`).
- Item 2: "`nearReach` above 0 and at most `ai.expandReach`'s bound": the bound of a non-existent field.
- `ai.expandReach` appears nowhere else in docs/ (the existing sections say `ai.expandHallReach`, e.g. docs/03
  lines 11217, 11254, 13550).

## Notes
A two-place doc fix: rename to `ai.expandHallReach`, word item 3 as "clear of any own or known hall within
`ai.expandHallReach` of the mine", and give `nearReach` a `DataLimits` bound by name. No code is affected (M8-7 is
docs only); the risk is the G11 builder looking for a reach limit that is not there.
