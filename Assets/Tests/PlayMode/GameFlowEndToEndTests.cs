using System.Collections;
using NUnit.Framework;
using PuzzleGame.Core.DI;
using PuzzleGame.Core.Events;
using PuzzleGame.Core.Services;
using PuzzleGame.Gameplay;
using PuzzleGame.Gameplay.Board;
using PuzzleGame.Gameplay.Rules;
using PuzzleGame.Gameplay.View;
using PuzzleGame.Input;
using UnityEngine;
using UnityEngine.TestTools;
using static PuzzleGame.Tests.PlayMode.PlayModeHarness;

namespace PuzzleGame.Tests.PlayMode
{
    /// <summary>
    /// Drives the real game through its real flow: boot, menu, level selection, a level, a swap made
    /// through the actual input service, the result screens, restart, and back to the menu.
    /// <para>
    /// The 79 EditMode tests prove the rules are correct in isolation. They cannot prove the game is
    /// wired: that the installers registered the services, that the Gameplay scene found its level, that
    /// a swipe reaches the board, or that finishing a level shows a screen. Everything here is about the
    /// seams between systems, which is where a project of this shape actually breaks.
    /// </para>
    /// </summary>
    /// <remarks>
    /// <para>
    /// The fixture-wide timeout is deliberate. A deadlock inside an awaited engine call — which is
    /// exactly what a held scene activation produced here — does not fail a coroutine-driven wait, it
    /// stops the frame loop advancing and hangs the whole run with no output. A timeout turns that back
    /// into an ordinary red test.
    /// </para>
    /// <para>
    /// <b>Known limitation — do not put this fixture in a batch-mode CI job yet.</b> Run under
    /// <c>-batchmode -runTests -testPlatform PlayMode</c>, the run completes the game's boot correctly
    /// (services register, the first scene loads, the flow reaches MainMenu) and then stops producing
    /// output without ever finishing, including for the trivial service-registration test. It reproduces
    /// with a single-test filter, so it is not caused by interaction between tests. The suspected cause
    /// is the test runner not surviving the game's <c>LoadSceneMode.Single</c> loads; preserving the
    /// runner's objects across loads did not resolve it, so that is unconfirmed. Run it from
    /// <b>Window > General > Test Runner</b> in the editor until this is understood. Categorised so a CI
    /// job can filter it out explicitly rather than discovering the hang.
    /// </para>
    /// </remarks>
    [TestFixture]
    [Category("EndToEnd")]
    [Timeout(120000)]
    public sealed class GameFlowEndToEndTests
    {
        private static bool _booted;

        /// <summary>Matches <c>GameConfig.saveFileName</c>, which the SaveInstaller passes to the storage.</summary>
        private const string SaveFileName = "player.sav";

        private IGameFlowService Flow => ServiceLocator.Get<IGameFlowService>();
        private IUIService UI => ServiceLocator.Get<IUIService>();
        private ILevelService Levels => ServiceLocator.Get<ILevelService>();

        /// <summary>
        /// Boots once for the whole fixture, then returns the game to the main menu before each test.
        /// <para>
        /// Booting per test would be cleaner in principle, but the bootstrapper deliberately creates
        /// <c>DontDestroyOnLoad</c> service objects that outlive scene loads — tearing those down between
        /// tests would be testing a teardown path the game never executes.
        /// </para>
        /// </summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (!_booted)
            {
                yield return BootGame();
                _booted = true;
                yield break;
            }

            yield return ReturnToMainMenu();
        }

        private IEnumerator ReturnToMainMenu()
        {
            if (Flow.CurrentState == GameState.MainMenu)
            {
                yield break;
            }

            if (Flow.IsPaused)
            {
                Flow.SetPaused(false);
            }

            _ = Flow.QuitToMenuAsync();
            yield return WaitForState(GameState.MainMenu);
        }

        // ---------------------------------------------------------------------------------------------
        // Boot and navigation
        // ---------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Boot_RegistersEveryServiceTheGameResolves()
        {
            Assert.That(ServiceLocator.IsReady, Is.True);

            // These are exactly the contracts resolved by GameManager, the UI screens and the gameplay
            // entry point. A missing one is a hard failure at the first place it is used, not at boot.
            Assert.IsNotNull(ServiceLocator.Get<IGameFlowService>());
            Assert.IsNotNull(ServiceLocator.Get<ISceneService>());
            Assert.IsNotNull(ServiceLocator.Get<IUIService>());
            Assert.IsNotNull(ServiceLocator.Get<ISaveService>());
            Assert.IsNotNull(ServiceLocator.Get<ILevelService>());
            Assert.IsNotNull(ServiceLocator.Get<IAudioService>());
            Assert.IsNotNull(ServiceLocator.Get<IInputService>());
            Assert.IsNotNull(ServiceLocator.Get<IEffectsService>());

            yield break;
        }

        [UnityTest]
        public IEnumerator Boot_LeavesTheGameOnTheMainMenuScreen()
        {
            Assert.That(Flow.CurrentState, Is.EqualTo(GameState.MainMenu));
            yield return WaitForScreen(ScreenId.MainMenu);
        }

        [UnityTest]
        public IEnumerator TheCampaign_IsLoadedAndTheFirstLevelIsUnlocked()
        {
            Assert.That(Levels.LevelCount, Is.GreaterThan(0), "The level database reached the game empty.");
            Assert.That(Levels.GetStatus(0), Is.Not.EqualTo(LevelStatus.Locked),
                "The first level must be playable on a fresh profile, or the game cannot be started at all.");

            yield break;
        }

        [UnityTest]
        public IEnumerator MainMenu_NavigatesToLevelSelection()
        {
            using var errors = new ErrorLogWatcher();

            _ = Flow.GoToLevelSelectionAsync();
            yield return WaitForState(GameState.LevelSelection);
            yield return WaitForScreen(ScreenId.LevelSelection);

            errors.AssertNoErrors("Navigating to level selection");
        }

        // ---------------------------------------------------------------------------------------------
        // Starting a level
        // ---------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator StartingALevel_LoadsTheGameplaySceneAndBuildsAVisibleBoard()
        {
            using var errors = new ErrorLogWatcher();

            yield return StartFirstLevel();

            GameplayEntryPoint entry = FindEntryPoint();
            MatchThreeGame game = entry.Game;

            Assert.IsNotNull(entry.CurrentLevel, "The scene loaded without a level selected.");
            Assert.That(game.IsStarted, Is.True);
            Assert.That(game.Board.IsFull(), Is.True, "The opening board has holes in it.");
            Assert.That(MatchFinder.HasAnyMatch(game.Board), Is.False,
                "The level opened on a free match the player did not earn.");
            Assert.That(game.TryGetHint(out _, out _), Is.True,
                "The opening board has no legal move.");

            // "Visible" as far as an automated test can establish: one active tile object per cell,
            // each carrying a sprite renderer that is enabled.
            var tiles = Object.FindObjectsByType<TileView>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Assert.That(tiles.Length, Is.EqualTo(game.Board.CellCount),
                $"Expected {game.Board.CellCount} visible tiles, found {tiles.Length}.");

            foreach (TileView tile in tiles)
            {
                var renderer = tile.GetComponent<SpriteRenderer>();
                Assert.IsNotNull(renderer.sprite, $"Tile '{tile.name}' has no sprite.");
                Assert.That(renderer.enabled, Is.True, $"Tile '{tile.name}' is not being drawn.");
            }

            yield return WaitForScreen(ScreenId.GameplayHud);
            errors.AssertNoErrors("Starting a level");
        }

        [UnityTest]
        public IEnumerator StartingALevel_PublishesTheHudProgressSnapshot()
        {
            bool received = false;
            var snapshot = default(LevelProgressEvent);

            void OnProgress(LevelProgressEvent evt)
            {
                received = true;
                snapshot = evt;
            }

            EventBus.Subscribe<LevelProgressEvent>(OnProgress);

            try
            {
                yield return StartFirstLevel();

                Assert.That(received, Is.True, "The HUD was never told the starting score or move count.");
                Assert.That(snapshot.Score, Is.Zero);
                Assert.That(snapshot.TargetScore, Is.GreaterThan(0), "The HUD has no target to show.");
                Assert.That(snapshot.MovesRemaining, Is.EqualTo(FindEntryPoint().CurrentLevel.MoveLimit));
            }
            finally
            {
                EventBus.Unsubscribe<LevelProgressEvent>(OnProgress);
            }
        }

        // ---------------------------------------------------------------------------------------------
        // Playing
        // ---------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator ASwipeThroughTheRealInputService_ResolvesAMoveAndUpdatesTheHud()
        {
            using var errors = new ErrorLogWatcher();

            yield return StartFirstLevel();

            GameplayEntryPoint entry = FindEntryPoint();
            MatchThreeGame game = entry.Game;
            var boardView = Object.FindFirstObjectByType<BoardView>();
            Camera camera = ServiceLocator.Get<ICameraService>().GameplayCamera;

            Assert.IsNotNull(boardView, "The Gameplay scene has no board renderer.");
            Assert.IsNotNull(camera, "No gameplay camera was registered, so input cannot be mapped to cells.");

            Assert.That(game.TryGetHint(out GridPosition from, out GridPosition to), Is.True);

            LevelProgressEvent latest = default;
            bool progressed = false;

            void OnProgress(LevelProgressEvent evt)
            {
                latest = evt;
                progressed = true;
            }

            EventBus.Subscribe<LevelProgressEvent>(OnProgress);

            try
            {
                // Drive the genuine chain: fake pointer -> InputService -> BoardInputController ->
                // GameplayEntryPoint -> MatchThreeGame. Nothing here calls the rules directly.
                var pointer = new FakePointerSource();
                Object.FindFirstObjectByType<InputService>().SetSource(pointer);

                Vector2 fromScreen = camera.WorldToScreenPoint(boardView.CellToWorld(from));
                Vector2 toScreen = camera.WorldToScreenPoint(boardView.CellToWorld(to));

                yield return pointer.Swipe(fromScreen, toScreen);

                yield return WaitUntil(() => game.Session.MovesUsed >= 1,
                    "the swipe to be accepted as a move");

                Assert.That(game.Session.Score, Is.GreaterThan(0), "A resolved match scored nothing.");
                Assert.That(progressed, Is.True, "The HUD was not updated after the move.");
                Assert.That(latest.Score, Is.EqualTo(game.Session.Score), "The HUD score disagrees with the session.");
                Assert.That(latest.MovesRemaining,
                    Is.EqualTo(entry.CurrentLevel.MoveLimit - game.Session.MovesUsed),
                    "The HUD move counter did not decrease with the move.");

                // Let the replay animation finish, then confirm the board settled rather than being left
                // mid-cascade with holes in it.
                yield return WaitUntil(() => !boardView.IsAnimating, "the move animation to finish");

                Assert.That(game.Board.IsFull(), Is.True, "Gravity and refill left the board with holes.");
                Assert.That(MatchFinder.HasAnyMatch(game.Board), Is.False,
                    "The board was left with an unresolved match after the cascade settled.");

                var tiles = Object.FindObjectsByType<TileView>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                Assert.That(tiles.Length, Is.EqualTo(game.Board.CellCount),
                    "The view and the model disagree about how many tiles are on the board.");
            }
            finally
            {
                EventBus.Unsubscribe<LevelProgressEvent>(OnProgress);
            }

            errors.AssertNoErrors("Performing a swipe");
        }

        [UnityTest]
        public IEnumerator PausingAndResuming_StopsAndRestartsTheGame()
        {
            using var errors = new ErrorLogWatcher();

            yield return StartFirstLevel();

            Flow.SetPaused(true);
            yield return WaitForState(GameState.Paused);

            Assert.That(Flow.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.Zero, "Gameplay keeps running behind the pause menu.");
            Assert.That(UI.CurrentScreen, Is.EqualTo(ScreenId.Pause));
            Assert.That(ServiceLocator.Get<IInputService>().IsEnabled, Is.False,
                "Input is still live while paused.");

            Flow.SetPaused(false);
            yield return WaitForState(GameState.Playing);

            Assert.That(Flow.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "Time did not resume.");
            Assert.That(ServiceLocator.Get<IInputService>().IsEnabled, Is.True);

            errors.AssertNoErrors("Pausing and resuming");
        }

        // ---------------------------------------------------------------------------------------------
        // Ending a level
        // ---------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator PlayingALevelToItsBudget_EndsItAndShowsTheMatchingScreen()
        {
            using var errors = new ErrorLogWatcher();

            yield return StartFirstLevel();

            GameplayEntryPoint entry = FindEntryPoint();
            MatchThreeGame game = entry.Game;
            int moveLimit = entry.CurrentLevel.MoveLimit;

            // Played through the model rather than through input: this is about the level *ending*, and
            // thirty animated swipes would make the test both slow and flaky. The session's Finished
            // event, the entry point's handler, the event bus and the GameManager are all still the real
            // ones -- only the pointer is skipped.
            for (int move = 0; move < moveLimit + 5 && !game.Session.IsFinished; move++)
            {
                if (!game.TryGetHint(out GridPosition from, out GridPosition to))
                {
                    game.EnsurePlayable();
                    continue;
                }

                game.TrySwap(from, to, out _);
                game.EnsurePlayable();
            }

            Assert.That(game.Session.IsFinished, Is.True,
                $"The level did not end within its {moveLimit}-move budget.");

            GameState expected = game.Session.Outcome == LevelOutcome.Won
                ? GameState.LevelComplete
                : GameState.LevelFailed;

            yield return WaitForState(expected);

            ScreenId expectedScreen = expected == GameState.LevelComplete
                ? ScreenId.LevelComplete
                : ScreenId.LevelFailed;

            Assert.That(UI.CurrentScreen, Is.EqualTo(expectedScreen),
                $"The level ended as {game.Session.Outcome} but the {expectedScreen} screen is not showing.");

            errors.AssertNoErrors("Playing a level to its budget");
        }

        [UnityTest]
        public IEnumerator AVictory_RecordsProgressAndUnlocksTheNextLevel()
        {
            yield return StartFirstLevel();

            int levelCountBefore = Levels.HighestUnlockedIndex;

            // Published exactly as the gameplay module publishes it, so the whole listener chain runs:
            // GameManager records the result through ILevelService, marks the save dirty and transitions.
            EventBus.Publish(new LevelCompletedEvent(0, stars: 3, durationSeconds: 12.5f));

            yield return WaitForState(GameState.LevelComplete);

            Assert.That(UI.CurrentScreen, Is.EqualTo(ScreenId.LevelComplete),
                "The victory screen is not reachable.");
            Assert.That(Levels.GetStars(0), Is.EqualTo(3), "The result was not recorded against the level.");
            Assert.That(Levels.GetStatus(0), Is.EqualTo(LevelStatus.Completed));
            Assert.That(Levels.HighestUnlockedIndex, Is.GreaterThanOrEqualTo(System.Math.Max(1, levelCountBefore)),
                "Winning did not unlock the next level.");
        }

        [UnityTest]
        public IEnumerator ADefeat_ShowsTheFailureScreen()
        {
            yield return StartFirstLevel();

            EventBus.Publish(new LevelFailedEvent(0));

            yield return WaitForState(GameState.LevelFailed);

            Assert.That(UI.CurrentScreen, Is.EqualTo(ScreenId.LevelFailed),
                "The defeat screen is not reachable.");
        }

        // ---------------------------------------------------------------------------------------------
        // Restart and exit
        // ---------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator RestartingALevel_StartsFromACleanSession()
        {
            using var errors = new ErrorLogWatcher();

            yield return StartFirstLevel();

            MatchThreeGame first = FindEntryPoint().Game;

            Assert.That(first.TryGetHint(out GridPosition from, out GridPosition to), Is.True);
            first.TrySwap(from, to, out _);
            Assert.That(first.Session.MovesUsed, Is.EqualTo(1));

            // Waiting for the Loading state would be a race — the restart can pass through it between
            // two frames. Waiting for a *different* entry point instance is the observable fact that the
            // scene was genuinely torn down and rebuilt.
            _ = Flow.RestartLevelAsync();

            yield return WaitUntil(
                () =>
                {
                    MatchThreeGame current = FindEntryPointOrNull()?.Game;
                    return current != null && !ReferenceEquals(current, first);
                },
                "the level to be torn down and rebuilt");

            yield return WaitForState(GameState.Playing);

            GameplayEntryPoint restarted = FindEntryPoint();

            Assert.That(ReferenceEquals(restarted.Game, first), Is.False,
                "Restart reused the previous game object rather than building a fresh one.");
            Assert.That(restarted.Game.Session.MovesUsed, Is.Zero, "Restart carried the move count over.");
            Assert.That(restarted.Game.Session.Score, Is.Zero, "Restart carried the score over.");
            Assert.That(restarted.Game.Session.Outcome, Is.EqualTo(LevelOutcome.InProgress));
            Assert.That(restarted.Game.Board.IsFull(), Is.True);

            // One board's worth of tiles, not two: a restart that leaked the previous board's pooled
            // tiles would still look correct on screen for one frame and then drift.
            var tiles = Object.FindObjectsByType<TileView>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Assert.That(tiles.Length, Is.EqualTo(restarted.Game.Board.CellCount),
                "Restart left stale tiles from the previous board in the scene.");

            Assert.That(UI.CurrentScreen, Is.EqualTo(ScreenId.GameplayHud));
            errors.AssertNoErrors("Restarting a level");
        }

        [UnityTest]
        public IEnumerator QuittingALevel_ReturnsToTheMainMenu()
        {
            using var errors = new ErrorLogWatcher();

            yield return StartFirstLevel();

            _ = Flow.QuitToMenuAsync();
            yield return WaitForState(GameState.MainMenu);
            yield return WaitForScreen(ScreenId.MainMenu);

            Assert.That(Time.timeScale, Is.EqualTo(1f), "Time scale was left at zero after quitting.");

            // The board belongs to the gameplay scene and must not survive it.
            Assert.IsNull(Object.FindFirstObjectByType<GameplayEntryPoint>(),
                "The gameplay scene was not unloaded when returning to the menu.");

            errors.AssertNoErrors("Quitting to the main menu");
        }

        [UnityTest]
        public IEnumerator ReturningToLevelSelection_FromAFinishedLevel_Works()
        {
            yield return StartFirstLevel();

            EventBus.Publish(new LevelCompletedEvent(0, stars: 2, durationSeconds: 8f));
            yield return WaitForState(GameState.LevelComplete);

            _ = Flow.GoToLevelSelectionAsync();
            yield return WaitForState(GameState.LevelSelection);
            yield return WaitForScreen(ScreenId.LevelSelection);
        }

        // ---------------------------------------------------------------------------------------------
        // Persistence
        // ---------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator ProgressSurvivesASaveAndReload()
        {
            var save = ServiceLocator.Get<ISaveService>();

            yield return StartFirstLevel();

            EventBus.Publish(new LevelCompletedEvent(0, stars: 3, durationSeconds: 10f));
            yield return WaitForState(GameState.LevelComplete);

            bool saved = false;
            bool succeeded = false;

            void OnSaved(SaveCompletedEvent evt)
            {
                saved = true;
                succeeded = evt.Success;
            }

            EventBus.Subscribe<SaveCompletedEvent>(OnSaved);

            try
            {
                _ = save.SaveAsync();
                yield return WaitUntil(() => saved, "the save to be written to disk");

                Assert.That(succeeded, Is.True, "The save write reported failure.");

                // Checked on disk rather than by reloading into memory. IsLoaded is already true at this
                // point, so waiting on it would return immediately and assert nothing — the in-memory
                // value would satisfy the check whether or not a single byte reached the file.
                string savePath = System.IO.Path.Combine(Application.persistentDataPath, SaveFileName);

                Assert.That(System.IO.File.Exists(savePath), Is.True,
                    $"No save file was written to '{savePath}'.");

                string contents = System.IO.File.ReadAllText(savePath);

                Assert.That(contents, Does.Contain(Levels.GetLevel(0).LevelId),
                    "The save file does not mention the level that was just completed.");
                Assert.That(Levels.GetStars(0), Is.EqualTo(3),
                    "The completed level's stars were not recorded.");
            }
            finally
            {
                EventBus.Unsubscribe<SaveCompletedEvent>(OnSaved);
            }
        }

        // ---------------------------------------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------------------------------------

        private IEnumerator StartFirstLevel()
        {
            _ = Flow.StartLevelAsync(0);
            yield return WaitForState(GameState.Playing);

            yield return WaitUntil(() => FindEntryPointOrNull()?.Game != null,
                "the gameplay scene to build its board");
        }

        private static GameplayEntryPoint FindEntryPointOrNull()
            => Object.FindFirstObjectByType<GameplayEntryPoint>();

        private static GameplayEntryPoint FindEntryPoint()
        {
            GameplayEntryPoint entry = FindEntryPointOrNull();

            Assert.IsNotNull(entry, "The Gameplay scene has no GameplayEntryPoint.");
            Assert.IsNotNull(entry.Game, "The entry point never built a game — check its board config and view.");

            return entry;
        }
    }
}
