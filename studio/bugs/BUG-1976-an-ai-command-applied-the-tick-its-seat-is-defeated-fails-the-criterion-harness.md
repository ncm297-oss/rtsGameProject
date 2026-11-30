# BUG-1976: An AI command that applies the tick its seat is defeated is refused as `PlayerDefeated`, which the criterion harness calls an error

| Field | Value |
| --- | --- |
| Severity | S3 (a harness gap: the refusal is the sim's rule; a row on such a seed stops with an error) |
| Status | open |
| Found | 2026-11-29-0917, task M6-SH4 (rule 45's seed search for the 2v2 criterion row) |
| System | test harness `Ai/CriterionMatch` (check (e), `CriterionMatch.Documented`) |
| Fixed by | |

## Repro
A scratch probe on the final tree: `CriterionMatch.Play(CriterionMatch.Build("vathar_crossing", 2, 4, new[] { 1, 2, 1, 2 }), 72000, checks: true)`.

## Expected
A command an AI seat sent at its last think, applying the tick that seat is defeated, is refused and the match goes on. On
the base 47efdca2 the same seed's match ends clean at 43,801 (team 1).

## Actual
`error tick 27261: player 1's Gather refused as Gather:PlayerDefeated, a kind not documented`: seat 1 is defeated at 27,261
(27,276 on the base) and its Gather sent at 27,260 applies that tick. The documented list has no `PlayerDefeated` kind, so the
row stops with an error. A's line of play reaches the coincidence.

## Notes
- Fix candidate: document `<kind>:PlayerDefeated` for a command that applies at its own seat's defeat tick in
  `CriterionMatch.Documented`, with the cause. Not done in M6-SH4 (out of its scope; the criterion row moved to seed 3).
- **QA, 2026-11-29-0917:** reproduced on a scratch copy of ae49c409 (Release, a probe row calling
  `CriterionMatch.Play(CriterionMatch.Build("vathar_crossing", 2, 4, new[] { 1, 2, 1, 2 }), 72000, checks: true)`): "tick 27261:
  player 1's Gather refused as Gather:PlayerDefeated, a kind not documented". S3 agreed.
