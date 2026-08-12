# Gameplay module — match-3 board

The application shell (Core, Managers, UI, Save, Audio, Input, Camera) decides *what the app is doing*.
This module decides *what the puzzle does*. The two meet at exactly two points, and nowhere else.

## The boundary

```
                 pulls                                     pushes
  ILevelService  ────────►  ┌──────────────────────┐  ────────────►  LevelCompletedEvent
  IInputService  ────────►  │  GameplayEntryPoint  │  ────────────►  LevelFailedEvent
  ICameraService ────────►  │      (wiring)        │  ────────────►  LevelProgressEvent
  IAudioService  ────────►  └──────────────────────┘
                                      │
                             ┌────────┴────────┐
                             │  MatchThreeGame │   ← all rules, no UnityEngine
                             └────────┬────────┘
                                      │  MoveResult (a recording)
                             ┌────────┴────────┐
                             │    BoardView    │   ← all visuals, no rules
                             └─────────────────┘
```

Gameplay **pulls** services and **pushes** events. It never calls `GameManager` to change state — it
reports that a level was completed and the shell decides what that means. That is what keeps the rules
testable in isolation and stops the shell and the board from learning each other's internals.

## The layers

| Layer | Namespace | Depends on Unity? | What it owns |
|---|---|---|---|
| Board | `PuzzleGame.Gameplay.Board` | No | Grid state, gravity, refill, match detection, deadlock detection, generation |
| Rules | `PuzzleGame.Gameplay.Rules` | No[^1] | Swap legality, cascade resolution, scoring, the win condition |
| View | `PuzzleGame.Gameplay.View` | Yes | Sprites, pooling, animation, pointer-to-cell mapping |
| Wiring | `PuzzleGame.Gameplay` | Yes | `GameplayEntryPoint`, `BoardConfig` |

[^1]: `LevelSession` references `ILevelDefinition` from Core, which is a plain interface.

Board and Rules contain no `MonoBehaviour`, no `Vector2Int`, and no `UnityEngine.Random`. That is why
`MatchThreeGameTests` can play a hundred moves per seed across five seeds in milliseconds, asserting after
every single move that the board is still full, still settled and still playable.

## The central design decision: resolution is synchronous and complete

`MoveResolver.TryResolveSwap` returns only when the board has finished cascading. The `MoveResult` it
produces is a **recording** of everything that happened — matches, falls, spawns, score, per step — and
`BoardView` replays it afterwards.

The alternative, stepping the cascade one frame at a time driven by the animation, is how match-3 code
usually ends up with:

- board state that depends on frame rate,
- input arriving mid-cascade against a board that is halfway through falling,
- a save written while the board is in an illegal intermediate state.

Here the board is only ever observed settled, and a dropped frame or a backgrounded app can distort the
presentation but cannot corrupt the game.

## Fairness guarantees

Two invariants the player never sees but always feels, both enforced in code and covered by a
200-seed sweep in `BoardGeneratorTests`:

1. **A level never opens on a free match.** `BoardGenerator` rejects, per cell, any colour that would
   complete a run — one comparison per cell, rather than generating and discarding whole boards.
2. **The board always has a legal move.** `DeadlockDetector` is checked after every resolved move.
   A dead board is *reshuffled*, preserving the exact multiset of tiles the player was looking at;
   replacing them with fresh colours reads as the game cheating.

## The win condition

Implemented in `LevelSession`, and deliberately not "the level ends when you hit the target":

1. Each resolved swap adds its score and spends one move. **A rejected swap costs nothing.**
2. The attempt ends when the move budget or the time budget runs out.
3. A level with neither budget ends when the three-star score is reached, so it can still end.
4. The player wins if the final score reached the one-star threshold.

Rule 2 is the interesting one: reaching the target does *not* end the level. The player keeps their
remaining moves and can push for a second or third star, which is what makes the star thresholds worth
reading before playing rather than after.

## Scoring

`ScoreRules.Default`: 60 points per tile, +40 per tile beyond three, and a ×0.5 multiplier step per
cascade. Both curves are superlinear on purpose — a player who spots a five-tile L or engineers a
three-deep chain should out-score a player making the same number of three-matches by a wide margin,
because that is the skill the game is asking for.

At these numbers the shipped star thresholds (1000 / 2500 / 5000) sit at roughly 6, 12 and 22 competent
moves.

## Difficulty levers

Everything a designer needs, with no code change:

| Where | Field | Effect |
|---|---|---|
| `BoardConfig` | `colorCount` (3–6) | Fewer colours → denser matches → easier |
| `LevelData` | `gridWidth`/`gridHeight` | Board size |
| `LevelData` | `moveLimit` | 0 = unlimited |
| `LevelData` | `timeLimitSeconds` | 0 = untimed |
| `LevelData` | `starThresholds` | The target score is the first entry |

## Input

`BoardInputController` supports **both** interaction styles the genre has trained players to expect,
because players arrive with a habit and will not switch:

- **Swipe** a tile toward a neighbour (threshold: 3% of the shorter screen edge, floor of 12px).
- **Tap** one tile, then an adjacent one.

They share selection state, so a swipe that does not travel far enough leaves the tile selected and
becomes the first half of a tap-tap swap. A rejected swap is animated — the tiles travel most of the way
and come back — because silently ignoring it reads as dropped input, and the player's next assumption is
that the touch controls are broken.

## Reproducibility

Every draw of randomness goes through `IRandomSource`. Set `debugSeed` on `GameplayEntryPoint` to a
non-zero value and the board is identical every run, which is what makes a bug report actionable.
`SameSeed_ProducesTheSameBoard` locks that behaviour down.

## Test coverage

`Assets/Tests/EditMode/Gameplay/`, all EditMode — no scene, no play mode, no frames:

| Fixture | Covers |
|---|---|
| `BoardModelTests` | Gravity compaction, refill, spawn staggering, bounds behaviour |
| `MatchFinderTests` | Runs of 3/4, L and T shapes merging into one group, empty cells |
| `MoveResolverTests` | Swap legality, board restoration on rejection, cascades, settled output |
| `BoardGeneratorTests` | 200-seed sweep for no-free-match and has-a-move; shuffle preservation |
| `DeadlockDetectorTests` | Known-live and known-dead (checkerboard) boards |
| `LevelSessionTests` | Win/lose at each budget, stars, unlimited levels, single `Finished` |
| `ScoreRulesTests` | Group-size and cascade curves |
| `MatchThreeGameTests` | 100-move soak per seed; refusal before start and after the level ends |
| `GridPositionTests` | Adjacency, including the diagonal case |

Boards in tests are written as string art via `BoardTestHelpers.BoardFrom`, rows top-down as they appear
on screen. A match-3 test is only worth writing if the board it describes is readable at a glance.

## Setup

`Tools > PuzzleGame > Project Setup Wizard` generates the tile sprite, the tile prefab, `BoardConfig`,
a ten-level starter campaign, and a Gameplay scene with the board wired to the entry point. Re-running it
is safe — nothing existing is overwritten — so it doubles as a repair tool. `ProjectSetupWizard.RunSetup`
is the dialog-free entry point for `-executeMethod`.

### About the starter campaign

`LevelContentSetup` generates ten levels: move budgets tightening from 30 to 20, with two timed levels
swapped in so the pacing changes rather than only getting harder.

**The star thresholds in it are derived, not tuned.** They are computed as 40% / 62% / 85% of
`moveBudget × 250`, where 250 is an assumed average score per move. That is a defensible starting point
from the score model, but it is not play data — expect to move these numbers after the first playtest.
The assumption is a single constant, `LevelContentSetup.AssumedScorePerMove`, so it is cheap to revise.
