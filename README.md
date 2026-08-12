# GA1 — mobile match-3 puzzle

A Unity 6 puzzle game built as two clean halves: an application shell that owns flow, persistence, audio
and navigation, and a gameplay module that owns the puzzle. Neither knows the other's internals.

- **Engine:** Unity `6000.5.6f1`
- **Target:** portrait mobile, 60 FPS, IL2CPP, ARM64, Android API 24+ / iOS 13+
- **Offline-first:** no network dependency at launch

## Getting started

1. Open the project folder in Unity 6.
2. Run **Tools > PuzzleGame > Project Setup Wizard**. It creates the five scenes, the config and
   installer assets, the tile sprite and prefab, a ten-level starter campaign, registers the build
   settings scene list, and applies the mobile player settings. Re-running it is safe — it never
   overwrites what already exists, so it doubles as a repair tool.

   The same setup runs headlessly, which is what CI should call on a fresh clone:

   ```bash
   Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod PuzzleGame.Editor.Setup.ProjectSetupWizard.RunSetup -logFile setup.log
   ```
3. Restart the editor if the wizard reports that Active Input Handling changed.
4. Open `Assets/Scenes/Bootstrap.unity` and press Play. From any other scene, use
   **Tools > PuzzleGame > Play From Bootstrap** — services are installed at bootstrap, and entering play
   mode from a bare Gameplay scene is deliberately reported as an error rather than left to fail deeper.

## Architecture

```
Assets/Scripts/
  Core/        Service locator, event bus, state machine, service contracts   (no dependencies)
  Utilities/   Logging, pooling, singletons, safe area                        (no dependencies)
  Data/        ScriptableObject configs, level data, save model
  Save/        Serialization and atomic file storage
  Audio/       Mixer-backed playback and source pooling
  Input/       Pointer abstraction over touch/mouse
  Camera/      Safe-area board framing and shake
  Effects/     Pooled particles and haptics (with a no-op implementation for low-end devices)
  UI/          Screen stack, loading overlay, HUD
  Managers/    GameManager, SceneManager, SaveManager, LevelManager, application states
  Gameplay/    The match-3 board — see Documentation/GameplayModule.md
```

Each folder is a separate assembly definition, and the reference graph is acyclic with `Core` and
`Utilities` at the bottom. Consequences worth knowing:

- **Services are resolved through contracts, never concrete types.** `IGameFlowService`, `ISaveService`,
  `ILevelService` and friends all live in `Core`; their implementations live in `Managers` and are
  registered by `ScriptableObject` installers listed on `BootstrapConfig`.
- **Cross-assembly messages go through `EventBus`.** Every event is a readonly struct, so publishing
  does not allocate.
- **The UI assembly does not reference uGUI.** Progress bars are driven by `RectTransform` scale, so the
  screens work with any visual treatment.
- **Gameplay depends on the shell; the shell does not depend on gameplay.** The board reports what
  happened; the shell decides what it means.

## Builds

```bash
Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod PuzzleGame.Editor.Setup.BuildTools.BuildWindows -logFile build.log
```

`BuildTools.BuildAndroid` produces an APK with the shipping settings (IL2CPP, ARM64, portrait). Both
exit non-zero on failure and print the build report's errors, so CI fails loudly rather than reporting a
green run over a broken player.

## Tests

EditMode tests live in `Assets/Tests/EditMode/`. Run them from **Window > General > Test Runner**, or
headlessly:

```bash
Unity.exe -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile unity.log
```

The gameplay rules carry no dependency on `UnityEngine`, so the entire rule set — match detection,
gravity, cascades, scoring, the win condition, deadlock recovery — is covered without a scene or a single
frame of play mode.

`Assets/Tests/EditMode/Integration/` additionally checks the things unit tests structurally cannot: that
the composition root is wired, that no asset loads with a missing script, that every button invokes a
method that exists, and that every shipped level is winnable within its own move budget.

### PlayMode end-to-end suite

`Assets/Tests/PlayMode/` drives the real flow — boot, menu, level selection, a swipe through the actual
input service, the result screens, restart. **It does not currently complete under `-batchmode`**: boot
succeeds and the run then stops producing output without finishing, reproducibly, even for a single
trivial test. Run it from **Window > General > Test Runner** until that is understood. It carries the
`EndToEnd` category so a batch job can exclude it deliberately:

```bash
Unity.exe -batchmode -runTests -testPlatform PlayMode -testCategory "!EndToEnd"
```

## Documentation

- [Gameplay module](Documentation/GameplayModule.md) — board layers, the win condition, fairness
  guarantees, scoring curves and difficulty levers.
