# Core game framework

The application shell: flow control, state, scenes, UI, persistence and audio. Everything the game needs
in order to *be a game*, with none of the puzzle rules — those live in
[the gameplay module](GameplayModule.md).

## The six systems

| System | Contract | Implementation |
|---|---|---|
| Game manager | `IGameFlowService` | `Assets/Scripts/Managers/GameManager.cs` |
| State machine | `IGameState` | `Assets/Scripts/Core/StateMachine/GameStateMachine.cs` |
| Scene loader | `ISceneService` | `Assets/Scripts/Managers/SceneManager.cs` |
| UI manager | `IUIService` | `Assets/Scripts/UI/Core/UIManager.cs` |
| Save manager | `ISaveService<SaveGameData>` | `Assets/Scripts/Managers/SaveManager.cs` |
| Audio manager | `IAudioService` | `Assets/Scripts/Managers/AudioManager.cs` |

Every one is registered by **interface** in the `ServiceLocator`, never by concrete type. No system
references another's implementation, and each lives in its own assembly definition, so the compiler
enforces the boundary rather than a convention.

## States

`GameState` is the single enum, and every legal transition is declared in one table in
`GameManager.BuildStateMachine`. An illegal transition is refused and logged rather than half-applied.

| Concept | `GameState` member | State class |
|---|---|---|
| Boot | `Booting` | `BootingState` |
| Main menu | `MainMenu` | `MainMenuState` |
| Loading | `Loading` | `LoadingState` |
| Gameplay | `Playing` | `PlayingState` |
| Paused | `Paused` | `PausedState` |
| Victory | `LevelComplete` | `LevelCompleteState` |
| Defeat | `LevelFailed` | `LevelFailedState` |
| *(extra)* | `LevelSelection` | `LevelSelectionState` |
| *(extra)* | `Settings` | `SettingsState` |

`LevelComplete` / `LevelFailed` are this project's names for victory and defeat. They are level-scoped
rather than run-scoped, which matches a campaign of discrete levels: the player does not win *the game*,
they clear *a level*.

Each state is a plain C# class holding only the services it uses, so its `Enter`/`Exit` logic is
readable and testable without a scene.

## Event-driven transitions

Two directions, and the distinction is the core of the architecture:

- **Commands go through interfaces.** Something that needs a job done and an answer calls a service.
- **Facts go through the event bus.** Something announcing what happened publishes and does not care who
  listens.

So gameplay never calls `GameManager.Victory()`. It publishes `LevelCompletedEvent`; the game manager
subscribes, records the result through `ILevelService`, and transitions. Every transition then publishes
`GameStateChangedEvent`, which anything — audio, analytics, UI — can observe without gameplay knowing.

Events are `readonly struct`, so publishing does not allocate.

## Flow operations

| Operation | Entry point | Behaviour |
|---|---|---|
| Start level | `StartLevelAsync(int)` | Refuses locked levels and overlapping loads; Loading → load → Playing |
| Restart level | `RestartLevelAsync()` | Re-runs `StartLevelAsync` on the current index |
| Next level | `LoadNextLevelAsync()` | Falls back to level selection at the end of the campaign |
| Pause / resume | `SetPaused(bool)` | `Time.timeScale`, input gate, state change, `GamePausedEvent` |
| Quit to menu | `QuitToMenuAsync()` | Clears pause first so the game does not return frozen |

Pause is only permitted from `Playing` — pausing on a menu would freeze the UI's own animations, since
they are what `timeScale` would stop. UI and audio transitions use **unscaled** time precisely so they
keep running while `timeScale` is zero.

`OnApplicationPause` forces a pause on mobile focus loss. The player did not choose to leave — a call
came in — and returning to a level that kept running loses their progress for them.

## Scene loading

`SceneManager` is the only place in the project permitted to call `UnityEngine.SceneManagement`. That
buys three things scattered `LoadScene` calls cannot:

1. **A guaranteed loading screen** around every transition.
2. **One guard against overlapping loads.** Double-tapping a menu button is otherwise a reliable way to
   corrupt scene state.
3. **A deterministic cleanup point** — `UnloadUnusedAssets` and a GC collect run while the screen is
   covered, rather than as a hitch during play.

Activation is held at `progress >= 0.9` so the progress bar can visually complete *before* the frame
where the new scene's `Awake`/`Start` runs and inevitably costs a spike.

## Fade transitions

Two layers, both on unscaled time:

- **Screens** fade via `CanvasGroup` alpha in `UIScreen.FadeAsync`. Interactivity is dropped at the start
  of a hide so a second tap during the fade cannot re-trigger a button.
- **Scene transitions** fade the `LoadingOverlay` in `LoadingOverlay.FadeAsync`, and `SceneManager`
  **awaits** it. This matters: firing the fade and loading immediately shows the player the old scene
  being torn down through a translucent cover, which is the exact flicker the overlay exists to hide.

Raycast blocking switches on at the *start* of a fade-in and off at the *start* of a fade-out. During a
transition the screen is neither the old UI nor the new one, and a tap landing in that window would reach
a button the player can no longer see.

## Error handling

| Failure | Handling |
|---|---|
| Illegal state transition | Refused and logged; the machine stays in a valid state |
| Unregistered state | Logged as an error, transition refused |
| No `BootstrapConfig` | Boot aborts with a clear error rather than null-referencing later |
| Installer throws | Caught per installer, logged with the installer name; aborts by default rather than continuing into a half-built game |
| Missing service | `ServiceLocator.Get` throws immediately — a missing dependency is a bootstrap bug, not something to discover three frames later |
| Duplicate registration | Rejected and logged |
| Scene not in build settings | Logged with the fix (run the setup wizard) instead of a null `AsyncOperation` crash |
| Scene load failure | Overlay hidden in a `finally`, so a failure can never strand the player behind it |
| Corrupt save | Falls back to a backup copy, then to a fresh profile |
| Save write | Temp file plus atomic replace, so a process kill mid-write cannot corrupt the file |
| Screen id missing / duplicated | Logged with the offending object attached for one-click inspection |

## Composition root

The bootstrapper owns one guarantee: **nothing may assume a service exists until
`ServiceLocator.IsReady`**. In exchange, by the time the first real scene loads, every service is
constructed, wired and initialized in a deterministic order.

Sequence: performance settings → run installers → sync init → async init → hold minimum splash → load
first scene.

Installers are ScriptableObjects listed on `BootstrapConfig`, which makes the boot sequence reviewable in
the Inspector and lets a variant build (a demo, a test rig without audio) be a second asset rather than a
branch in the bootstrapper.

Install order is dependency-derived, not arbitrary — each installer resolves what it needs *at install
time*, so one that runs too early throws:

| Order | Installer | Needs |
|---|---|---|
| 0 | Save | — (audio and level both read player data) |
| 10 | Input | — (UI resolves `IInputService`) |
| 20 | Audio | `ISaveService` |
| 30 | Effects | — |
| 40 | Level | `ISaveService` |
| 50 | Scene | — |
| 60 | UI | `IInputService` |
| 70 | Game | every other service |

Run `Tools > PuzzleGame > Wire Composition Root` to (re)generate and connect all of it. It only fills
empty reference slots, so a reference you deliberately swapped survives a re-run.

## One installer per file

Every `ServiceInstaller` subclass lives in a file named after it. This is not style — it is load-bearing.

Unity binds a `ScriptableObject` asset to its script by matching the type name to the file name. Three
installers (`LevelInstaller`, `SceneInstaller`, `GameInstaller`) originally shared one
`SubsystemInstallers.cs`, so their assets serialized a script reference Unity could not resolve. The
consequences were entirely silent:

- the assets deserialized to `null` at runtime, and the bootstrapper skipped those slots;
- `AssetDatabase.LoadAssetAtPath` could not find them either, so the setup tool recreated them on every
  run, issuing fresh GUIDs and quietly invalidating the references `BootstrapConfig` already held.

Compilation passed. The tests passed. The player built and shipped a 96 MB executable. The game booted
into a shell with no scene service and stopped at `[Bootstrap] No ISceneService was registered`.

Nothing short of *running the built player* would have caught it, which is why that is now part of
verification rather than an afterthought. `CompositionRootSetup.VerifyInstallersResolve` re-reads the
saved config after writing it and reports any slot that fails to resolve.

## Verification

| Check | Result |
|---|---|
| Player build (Windows standalone) | Succeeded, 96 MB |
| EditMode tests | 79/79 passing |
| Runtime boot | 8/8 installers, ready in 0.94s, enters MainMenu, no errors |
| Headless setup | Whole wizard runs via `-executeMethod`, so a fresh clone is CI-verifiable |

The boot check is the one that matters most: a green build is not evidence that the game runs.
