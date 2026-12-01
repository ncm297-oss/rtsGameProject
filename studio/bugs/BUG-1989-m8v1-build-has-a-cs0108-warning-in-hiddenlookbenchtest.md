# BUG-1989: M8-V1's build is not 0 / 0: CS0108 in `HiddenLookBenchTest`

| Field | Value |
| --- | --- |
| Severity | S2 (M8-V1 acceptance criterion 12: `dotnet build RtsGame.sln --no-incremental` 0 / 0) |
| Status | fixed (M8-V1 fix round 1, QA-checked 2026-11-30-2120) |
| Found | 2026-11-30-0427, task M8-V1 (QA) |
| System | view tests: `game/tests/HiddenLookBenchTest.cs` |
| Fixed by | M8-V1 fix round 1 (`9e936ef6`) |

## Repro
1. In the view worktree at `4eb61bb5`: `dotnet build RtsGame.sln --no-incremental`.
2. The same on a fresh `git clone -b studio/2026-11-30-0427-view` (scratch `qa-m8v1-clone`): the same warning.

## Expected
Criterion 12: 0 warnings, 0 errors after the last edit. The developer's report says "0 warnings / 0 errors".

## Actual
```
game\tests\HiddenLookBenchTest.cs(29,23): warning CS0108: 'HiddenLookBenchTest.Owner' hides inherited member 'Node.Owner'. Use the new keyword if hiding was intended.
    1 Warning(s)
    0 Error(s)
```

## Notes
`private const int Owner = 1;` hides Godot's `Node.Owner`. Rename the constant (for example `CrowdOwner`). It is a test
file, so it changes nothing at run time, but the criterion is exact and the report claimed 0 / 0. An incremental build
that did not recompile `RtsGame` would not print the warning again, which may be how the developer missed it.

## Re-confirmed (2026-11-30-2120, resumed QA)
At `0955f94a` (implement + recovered work), `dotnet build RtsGame.sln --no-incremental` in the view worktree: the same
CS0108 at `HiddenLookBenchTest.cs(29,23)`, 1 warning, 0 errors. Producer ruling for the fix round: S2 stands; rename the
constant, the build must be 0 / 0.

## Fix (M8-V1 fix round 1)
`HiddenLookBenchTest`'s constant renamed `Owner` -> `BenchOwner` (its three uses with it). `dotnet build RtsGame.sln
--no-incremental` in the view worktree: 0 Warning(s), 0 Error(s). Regression check: the clean build itself (the warning
was the failing case).

## QA re-check (2026-11-30-2120, fix round 1): verified
At `9e936ef6`, `dotnet build RtsGame.sln --no-incremental` in the view worktree: 0 Warning(s), 0 Error(s) (13 s). On a
fresh clone of `studio/2026-11-30-0427-view`, `tools/qa/smoke.ps1` (which builds) printed PASS. No `Owner` constant is left
in `HiddenLookBenchTest.cs`. Status: fixed.
