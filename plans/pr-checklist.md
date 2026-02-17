# Feature PR Checklist (Strict)

Use this checklist for **every feature PR**. A PR is not ready to merge until all required items are checked.

## 1) Scope and Ownership (Required)

- [ ] PR has a clear scope statement (what changed, why, and what is intentionally out of scope).
- [ ] Every changed file is labeled as either `engine` (`managed/`, `native/`, `cli/`, `templates/`) or `game` (`game_logic/`).
- [ ] Layer ownership is justified for each non-trivial file.

## 2) Engine vs Game Boundary (Required)

Use this decision rule:

- Put code in `managed/` only if it is reusable engine capability (generic and game-agnostic).
- Put code in `game_logic/` if it is game-specific behavior, rules, tuning, controls, or content.

Hard checks:

- [ ] No game-specific rules in `managed/` (scoring, win/lose, level rules, enemy AI policy, quest logic, balancing values).
- [ ] No native/platform plumbing in `game_logic/` (P/Invoke declarations, runtime bootstrapping, renderer internals).
- [ ] Input meaning is in `game_logic/` (key mapping, movement policy, sprint/jump/dash behavior). Input polling APIs may remain in engine.
- [ ] Constants that designers tune frequently are in `game_logic/GameConstants.cs` (or game-level config), not engine internals.

## 3) System and Runtime Safety (Required)

- [ ] System registration order in `game_logic/Game.cs` is intentional and documented in PR notes.
- [ ] `RenderSyncSystem` stays last.
- [ ] If physics behavior changed: fixed-step behavior is preserved and verified.
- [ ] If hot-reload behavior changed: tested with `safi dev` (or `make dev`) and behavior is correct after reload.
- [ ] No hidden static state bugs introduced in hot-reloadable game logic.

## 4) Native Bridge Rule (Conditional, Required if Applicable)

If PR adds/changes native callable functions:

- [ ] Updated native implementation (`native/renderer.h` + relevant `native/**/*.cpp`).
- [ ] Updated bridge export (`native/bridge.cpp`).
- [ ] Updated managed declaration (`managed/rendering/NativeBridge.cs` or `managed/physics/PhysicsBridge.cs`).
- [ ] Signature compatibility verified (types/order/calling expectations match).

## 5) CLI/Template Compatibility (Required for Engine/Template Changes)

If PR changes starter gameplay or project scaffolding:

- [ ] Updated `templates/game_logic/` to reflect intended starter behavior.
- [ ] Ran `safi new <tmp-project>` and verified generated files build and run.
- [ ] Verified `safi run` and `safi dev` still compile only `game_logic/**/*.cs` against installed `Engine.dll`.
- [ ] If engine behavior changed, version/update notes are included.

## 6) Testing and Validation (Required)

- [ ] Build passes (`make run` in engine repo or project-appropriate command).
- [ ] For CLI-affecting PRs: tested `safi new`, `safi run`, and `safi dev`.
- [ ] Manual gameplay validation done for the feature path and one failure path.
- [ ] Regression check performed on camera, input, physics, and rendering interactions affected by the change.

## 7) Performance and Stability (Required)

- [ ] No per-frame allocations added in hot paths without justification.
- [ ] No unbounded growth structures added (lists/maps/caches) without cleanup strategy.
- [ ] Native resources created are cleaned up on despawn/reset/shutdown.
- [ ] Error handling at boundaries is explicit (native calls, file IO, dynamic loading).

## 8) Documentation and Developer UX (Required)

- [ ] Updated docs for any user-visible behavior or workflow changes.
- [ ] Added/updated code comments only where needed for non-obvious logic.
- [ ] PR description includes: architecture decision, validation steps, and known limitations.

## 9) Final Merge Gate (All Must Pass)

- [ ] Checklist fully completed.
- [ ] No unresolved reviewer comments.
- [ ] No TODOs/FIXMEs left without linked follow-up issue.
- [ ] Feature is reproducible from a clean checkout with documented commands.

---

## Fast Decision Table

| Question                                          | If Yes               | If No                 |
| ------------------------------------------------- | -------------------- | --------------------- |
| Would this be reused by most games unchanged?     | Put in `managed/`    | Keep in `game_logic/` |
| Is this game policy/rule/tuning/content?          | Put in `game_logic/` | Consider engine layer |
| Do we need hot reload for this behavior?          | Put in `game_logic/` | Engine is acceptable  |
| Does this touch native/runtime platform plumbing? | Engine layer         | Game layer            |
