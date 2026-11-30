# BUG-1973: `M6S15QaTests.AnAiThink_OnTheNewPaths_AllocatesNothing(path: "spend")` failed once in a full default loop (3,928 bytes), green on every rerun

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | fixed (M6-SH4 G, 2026-11-29: BUG-0914's cure; not seen again in 20 class runs and two default loops) |
| Found | 2026-11-28-2357, the Producer's ACCEPT run on the merged tree (sim `8a04af2f` + view `c5a14777` + data `8c8fd784`) |
| System | sim tests (a flaky 0-byte allocation row; BUG-0914's and BUG-0017's family) |
| Fixed by | M6-SH4 G (sim, session 2026-11-29-0917): `QA/M6S15QaTests.AnAiThink_OnTheNewPaths_AllocatesNothing` runs each scene once whole, unmeasured, before the measured run, counts bytes a tick at a time and names the first allocating tick, its bytes and the twin's figures on failure |

## Repro
1. Not reproduced on demand. Seen once: `dotnet test sim/Rts.Sim.Tests --no-build --filter "Category!=Perf&Category!=Stress&Category!=Soak"`
   on the merged scratch clone, first run: 11,430 passed / **1 failed** / 19 skipped of 11,450 in 25 m 7 s.
   `spend: 3928 bytes over 2,000 ticks; Trains sent 4 in the warm-up, 5 measured` (`QA/M6S15QaTests.cs` line 475).
2. Then, same clone, same binaries: the row alone 3 / 3 green, the class 26 / 26 twice, and the whole default
   loop again 11,431 / 0 / 19 of 11,450 in 25 m 17 s.

## Expected
0 bytes on every run (the class is in `SerialCollection`).

## Actual
3,928 bytes once in two full loops on the merged tree. The sim branch's four full loops this session (developer
and QA, 11,384 and 11,408 rows) and the data branch's two were green.

## Notes
- The scene is Malazan-only on forged data, so D42's Teblor lists and the view's files cannot reach it. M8-6
  touched one thing on this path: `World.Draw`'s lazily built "can still train" list (built on the seat's first
  `CanStillTrain`; it allocated before M8-6 too). The sim has no process-wide cache (grep at the ACCEPT), so a
  scene's allocation should be the same every run: the odd run points at the runtime (a first-use allocation
  that lands in the measured window on some schedules), as BUG-0914 did.
- Cure to try first (BUG-0914's): an unmeasured twin run of the same scene before the measured one, and print
  the first allocating tick so the next failure names its cause. For the sim's clean-up (M6-SH4): flaky tests
  are that session's work.
- Until fixed, a full-loop red on exactly this row is rerun alone before it counts (as a Perf row is).
- **M6-SH4 G:** the class run 20 times in a row (the worktree, Debug, beside the other test runs' load): 26 / 26 each time, every path 0 bytes in the twin and in the measured run. The default loop twice on the final tree: green on this row both times (figures in docs/03 "Implementation (M6-SH4)"). If it fails again, the message names the first allocating tick: that tick and its cause are the next finding.
