using System.Collections.Generic;
using PuzzleGame.Core.DI;
using PuzzleGame.Core.Events;
using PuzzleGame.Core.Services;
using PuzzleGame.Utilities;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;
using UnityLoadSceneMode = UnityEngine.SceneManagement.LoadSceneMode;

namespace PuzzleGame.Managers
{
    /// <summary>
    /// The only place in the project allowed to call <c>UnityEngine.SceneManagement</c>.
    /// <para>
    /// Centralising scene loading buys three things that scattered <c>LoadScene</c> calls cannot:
    /// a guaranteed loading screen around every transition, a single guard against overlapping loads
    /// (double-tapping a menu button is otherwise a reliable way to corrupt scene state), and a
    /// deterministic point to run cleanup — an unloaded-assets pass and a manual GC collect while the
    /// loading screen is up, rather than as a hitch during play.
    /// </para>
    /// <para>
    /// <b>Naming note:</b> this type intentionally matches the requested name. Files that need Unity's
    /// own <c>SceneManager</c> alias it (see the <c>using</c> directives above) so the two never collide.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SceneManager : MonoBehaviour, ISceneService, IInitializable
    {
        [SerializeField]
        [Tooltip("Scene that stays loaded for the whole session and owns the service objects.")]
        private SceneId persistentScene = SceneId.Bootstrap;

        [SerializeField]
        [Tooltip("Seconds the loading screen is held after the load finishes, so a fast transition " +
                 "does not read as a flicker.")]
        [Range(0f, 1f)]
        private float minimumLoadingScreenSeconds = 0.35f;

        [SerializeField]
        [Tooltip("Run an unused-asset unload and a GC collect while the loading screen covers the swap.")]
        private bool collectGarbageBetweenScenes = true;

        private readonly HashSet<SceneId> _additiveScenes = new(4);

        /// <inheritdoc />
        public SceneId ActiveScene { get; private set; } = SceneId.Bootstrap;

        /// <inheritdoc />
        public bool IsLoading { get; private set; }

        /// <inheritdoc />
        public void Initialize()
        {
            ActiveScene = persistentScene;
            GameLog.Info(GameLog.Category.Scene, "Scene service ready.");
        }

        /// <inheritdoc />
        public async Awaitable LoadSceneAsync(SceneId scene)
        {
            if (IsLoading)
            {
                GameLog.Warning(GameLog.Category.Scene,
                    $"Ignored a request to load '{scene}' — '{ActiveScene}' is still loading.");
                return;
            }

            IsLoading = true;
            EventBus.Publish(new SceneLoadStartedEvent(scene));

            IUIService ui = ServiceLocator.TryGet(out IUIService uiService) ? uiService : null;

            // Awaited, not fire-and-forget: the scene must not be swapped until the cover is opaque.
            if (ui != null)
            {
                await ui.ShowLoadingOverlayAsync();
            }

            ui?.SetLoadingProgress(0f);

            float startTime = Time.realtimeSinceStartup;

            try
            {
                await UnloadAdditiveScenesAsync();

                // Single mode unloads the previous scene for us; the Bootstrap scene survives because
                // the service objects live under DontDestroyOnLoad, not in the loaded scene.
                AsyncOperation operation = UnitySceneManager.LoadSceneAsync(scene.ToString(), UnityLoadSceneMode.Single);
                if (operation == null)
                {
                    GameLog.Error(GameLog.Category.Scene,
                        $"Scene '{scene}' is not in Build Settings. Run Tools > PuzzleGame > Project Setup Wizard.");
                    return;
                }

                // Hold activation at 0.9 so the progress bar can finish visually before the frame
                // where the new scene's Awake/Start runs and inevitably costs a spike.
                operation.allowSceneActivation = false;

                while (operation.progress < 0.9f)
                {
                    float normalized = Mathf.Clamp01(operation.progress / 0.9f);
                    ui?.SetLoadingProgress(normalized);
                    EventBus.Publish(new SceneLoadProgressEvent(scene, normalized));
                    await Awaitable.NextFrameAsync();
                }

                ui?.SetLoadingProgress(1f);
                EventBus.Publish(new SceneLoadProgressEvent(scene, 1f));

                float elapsed = Time.realtimeSinceStartup - startTime;
                if (elapsed < minimumLoadingScreenSeconds)
                {
                    await Awaitable.WaitForSecondsAsync(minimumLoadingScreenSeconds - elapsed);
                }

                operation.allowSceneActivation = true;
                while (!operation.isDone)
                {
                    await Awaitable.NextFrameAsync();
                }

                // Cleanup runs *after* activation, never before it.
                //
                // Resources.UnloadUnusedAssets cannot complete while a scene load is parked with
                // allowSceneActivation set to false: the unload waits on the pending activation, and the
                // activation waits on this method to set the flag. Awaiting it above deadlocked the game
                // permanently on its very first scene transition.
                //
                // Running it here still costs nothing visible, because the loading overlay is not
                // dismissed until the finally block below.
                if (collectGarbageBetweenScenes)
                {
                    await Resources.UnloadUnusedAssets();
                    System.GC.Collect();
                }

                ActiveScene = scene;
                GameLog.Info(GameLog.Category.Scene, $"Loaded '{scene}' in {Time.realtimeSinceStartup - startTime:F2}s.");
                EventBus.Publish(new SceneLoadCompletedEvent(scene));
            }
            finally
            {
                // In a finally block so a load failure can never strand the player behind the overlay.
                // IsLoading is cleared before the fade so a queued transition is not rejected for the
                // duration of an animation that is purely cosmetic.
                IsLoading = false;

                if (ui != null)
                {
                    await ui.HideLoadingOverlayAsync();
                }
            }
        }

        /// <inheritdoc />
        public async Awaitable LoadSceneAdditiveAsync(SceneId scene)
        {
            if (_additiveScenes.Contains(scene))
            {
                return;
            }

            AsyncOperation operation = UnitySceneManager.LoadSceneAsync(scene.ToString(), UnityLoadSceneMode.Additive);
            if (operation == null)
            {
                GameLog.Error(GameLog.Category.Scene, $"Additive scene '{scene}' is not in Build Settings.");
                return;
            }

            while (!operation.isDone)
            {
                await Awaitable.NextFrameAsync();
            }

            _additiveScenes.Add(scene);
            EventBus.Publish(new SceneLoadCompletedEvent(scene));
        }

        /// <inheritdoc />
        public async Awaitable UnloadSceneAsync(SceneId scene)
        {
            if (!_additiveScenes.Remove(scene))
            {
                return;
            }

            AsyncOperation operation = UnitySceneManager.UnloadSceneAsync(scene.ToString());
            if (operation == null)
            {
                return;
            }

            while (!operation.isDone)
            {
                await Awaitable.NextFrameAsync();
            }
        }

        private async Awaitable UnloadAdditiveScenesAsync()
        {
            if (_additiveScenes.Count == 0)
            {
                return;
            }

            var pending = new List<SceneId>(_additiveScenes);
            for (int i = 0; i < pending.Count; i++)
            {
                await UnloadSceneAsync(pending[i]);
            }
        }
    }
}
