# BUG-1986: An empty `game/tests/MachineWreckTest.cs` was left in the owner's main checkout during M6-V35

| Field | Value |
| --- | --- |
| Severity | S3 |
| Status | open |
| Found | 2026-11-29-0917, task M6-V35 (QA) |
| System | studio workflow (worktree isolation, rule 87) |
| Fixed by | |

## Repro
1. In the owner's main checkout `C:\Dev\rtsGameProject` (not a studio worktree): `git status --short`.
2. `Get-Item C:\Dev\rtsGameProject\game\tests\MachineWreckTest.cs`.

```
?? game/tests/MachineWreckTest.cs
Length 0, LastWriteTime 2026-11-29 11:18:56
```

## Expected
Nothing written in the owner's main checkout by the studio (M6-V35 brief, Constraints: "Write only inside your worktree
or your own scratch folders ... never change directory into the owner's main checkout (rule 87)").

## Actual
A zero-byte, untracked `game/tests/MachineWreckTest.cs` sits in the main checkout, written at 11:18 today, inside the
M6-V35 developer's working window (the scene of that name is the branch's; the worktree's copy is the real 385-line
file). QA only read it and left it in place (outside QA's working directory).

## Notes
- Harm: once the branch is merged to `main`, the owner's `git pull` in that checkout stops with "untracked working tree
  files would be overwritten by merge: game/tests/MachineWreckTest.cs" until the empty file is deleted. Opening the
  Godot project there before that compiles an empty file (harmless) but is confusing.
- Older strays of the same kind are also there (`ModelShots.cs` at the repo root, 0 bytes, 2026-11-13; a file named with
  an emoji, 2026-11-24): not this session's, listed for the conductor's clean-up.
- Fix: the conductor (or the owner) deletes the empty file before the merge is pulled; worth checking how a tool call
  with a relative path or a bare `cd` reached the main checkout.
