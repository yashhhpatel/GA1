using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using PuzzleGame.Input;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;
using UnityLoadSceneMode = UnityEngine.SceneManagement.LoadSceneMode;

namespace PuzzleGame.Tests.PlayMode
{
    /// <summary>
    /// Shared plumbing for the end-to-end tests: booting the real game, waiting on asynchronous flow
    /// without guessing at frame counts, and failing on anything logged as an error.
    /// </summary>
    public static class PlayModeHarness
    {
        /// <summary>
        /// Ceiling for any single wait. Long enough that a slow machine loading a scene does not fail,
        /// short enough that a genuinely stuck flow reports rather than hanging the test run.
        /// </summary>
        public const float DefaultTimeoutSeconds = 30f;

        /// <summary>
        /// Boots the game exactly as the player does, by loading the Bootstrap scene, and returns once
        /// the service locator is ready and the flow has settled on the main menu.
        /// </summary>
        public static IEnumerator BootGame()
        {
            PreserveTestRunner();

            yield return UnitySceneManager.LoadSceneAsync(SceneId.Bootstrap.ToString(), UnityLoadSceneMode.Single);

            // The bootstrapper loads the first scene itself, also in Single mode, so the runner has to
            // be protected again on the far side of every load it performs.
            PreserveTestRunner();

            yield return WaitUntil(() => ServiceLocator.IsReady,
                "the service locator never became ready — an installer failed during boot");

            yield return WaitUntil(
                () => ServiceLocator.TryGet(out IGameFlowService flow) && flow.CurrentState == GameState.MainMenu,
                "the game never reached the main menu after booting");
        }

        /// <summary>
        /// Moves the test runner's own objects into <c>DontDestroyOnLoad</c> so they survive the game's
        /// scene loads.
        /// <para>
        /// The runner lives in the active scene. This game loads every scene in
        /// <see cref="UnityLoadSceneMode.Single"/> mode — correctly, since its services live under
        /// <c>DontDestroyOnLoad</c> and the scenes are meant to be swapped wholesale — which destroys the
        /// runner along with everything else in the old scene. The coroutine driving the test dies with
        /// it, so the run does not fail: it hangs forever with no output, which is exactly what it did.
        /// </para>
        /// <para>
        /// Detected by assembly rather than by object name, because the runner's GameObject name is an
        /// implementation detail of the test framework and has changed between versions.
        /// </para>
        /// </summary>
        private static void PreserveTestRunner()
        {
            foreach (MonoBehaviour behaviour in
                     UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (behaviour == null)
                {
                    continue;
                }

                string assemblyName = behaviour.GetType().Assembly.GetName().Name;

                if (assemblyName.Contains("TestRunner") || assemblyName.Contains("TestTools"))
                {
                    UnityEngine.Object.DontDestroyOnLoad(behaviour.transform.root.gameObject);
                }
            }
        }

        /// <summary>
        /// Polls <paramref name="condition"/> once per frame until it holds, then returns. Fails the test
        /// with <paramref name="description"/> on timeout.
        /// <para>
        /// Polling an observable condition rather than awaiting the returned <c>Awaitable</c> is
        /// deliberate: it asserts on what the rest of the game can actually see, and it does not depend
        /// on the shape of any single async signature.
        /// </para>
        /// </summary>
        public static IEnumerator WaitUntil(
            Func<bool> condition, string description, float timeoutSeconds = DefaultTimeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;

            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    Assert.Fail($"Timed out after {timeoutSeconds:F0}s waiting for: {description}.");
                    yield break;
                }

                yield return null;
            }
        }

        /// <summary>Waits for the flow service to settle on <paramref name="state"/>.</summary>
        public static IEnumerator WaitForState(GameState state, float timeoutSeconds = DefaultTimeoutSeconds)
        {
            IGameFlowService flow = ServiceLocator.Get<IGameFlowService>();
            yield return WaitUntil(() => flow.CurrentState == state,
                $"the game to enter '{state}' (it is in '{flow.CurrentState}')", timeoutSeconds);
        }

        /// <summary>
        /// Waits for <paramref name="screen"/> to reach the top of the navigation stack.
        /// <para>
        /// Not the same moment as the state change. Pushing a full-screen destination first awaits the
        /// fade-out of the screen beneath it, so the stack updates a transition later than the state
        /// machine does. Asserting on the screen immediately after a state change is a race that passes
        /// on a fast machine and fails on a loaded one.
        /// </para>
        /// </summary>
        public static IEnumerator WaitForScreen(ScreenId screen, float timeoutSeconds = DefaultTimeoutSeconds)
        {
            IUIService ui = ServiceLocator.Get<IUIService>();
            yield return WaitUntil(() => ui.CurrentScreen == screen,
                $"the '{screen}' screen to be shown (showing '{ui.CurrentScreen}')", timeoutSeconds);
        }

        /// <summary>
        /// Collects everything Unity logs as an error or an exception while it is active.
        /// <para>
        /// Missing references, unassigned prefabs and failed scene loads all surface as console errors
        /// rather than as thrown exceptions, so a flow can complete "successfully" while being visibly
        /// broken. This turns those into test failures.
        /// </para>
        /// </summary>
        public sealed class ErrorLogWatcher : IDisposable
        {
            private readonly List<string> _errors = new();

            public ErrorLogWatcher() => Application.logMessageReceived += OnLogMessage;

            /// <summary>Everything logged at error severity since this watcher was created.</summary>
            public IReadOnlyList<string> Errors => _errors;

            private void OnLogMessage(string condition, string stackTrace, LogType type)
            {
                if (type is LogType.Error or LogType.Exception or LogType.Assert)
                {
                    _errors.Add(condition);
                }
            }

            /// <summary>Fails the test if anything was logged as an error.</summary>
            public void AssertNoErrors(string stage)
            {
                Assert.That(_errors, Is.Empty,
                    $"{stage} logged {_errors.Count} error(s):{Environment.NewLine}" +
                    string.Join(Environment.NewLine, _errors));
            }

            public void Dispose() => Application.logMessageReceived -= OnLogMessage;
        }
    }

    /// <summary>
    /// A scriptable stand-in for touch and mouse input.
    /// <para>
    /// <c>InputService.SetSource</c> exists precisely so the pointer can be driven by something other
    /// than the device. Injecting this lets a test exercise the real chain — InputService to
    /// BoardInputController to the entry point to the rules — instead of calling the rules directly and
    /// leaving the input path unverified.
    /// </para>
    /// </summary>
    public sealed class FakePointerSource : IPointerInputSource
    {
        public bool PressedThisFrame { get; set; }
        public bool IsHeld { get; set; }
        public bool ReleasedThisFrame { get; set; }
        public bool BackPressedThisFrame { get; set; }
        public Vector2 Position { get; set; }

        /// <summary>Clears every one-frame flag.</summary>
        public void Clear()
        {
            PressedThisFrame = false;
            IsHeld = false;
            ReleasedThisFrame = false;
            BackPressedThisFrame = false;
        }

        /// <summary>
        /// Performs a swipe from one screen position to another, spread over several frames.
        /// <para>
        /// The drag is delivered in steps because two separate thresholds have to be crossed before a
        /// swipe counts: <c>InputService</c> suppresses movement below its own drag threshold, and
        /// <c>BoardInputController</c> ignores drags shorter than a fraction of the screen. Teleporting
        /// the pointer in one frame satisfies both, but stepping proves the real gesture works.
        /// </para>
        /// </summary>
        public IEnumerator Swipe(Vector2 from, Vector2 to, int steps = 4)
        {
            Clear();
            Position = from;
            PressedThisFrame = true;
            yield return null;

            Clear();
            IsHeld = true;

            for (int i = 1; i <= steps; i++)
            {
                Position = Vector2.Lerp(from, to, i / (float)steps);
                yield return null;
            }

            Clear();
            Position = to;
            ReleasedThisFrame = true;
            yield return null;

            Clear();
            yield return null;
        }
    }
}
