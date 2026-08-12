using System.Collections.Generic;
using PuzzleGame.Core.DI;
using PuzzleGame.Core.Events;
using PuzzleGame.Core.Services;
using PuzzleGame.Utilities;
using UnityEngine;

namespace PuzzleGame.UI.Core
{
    /// <summary>
    /// Presents screens as a navigation stack and owns the loading overlay.
    /// <para>
    /// A stack rather than a flat "show one screen" model, because it gives the Android back button a
    /// single, correct definition: pop. Without it, every screen ends up hard-coding which screen it
    /// came from, and reaching Settings from both the main menu and the pause modal becomes a special case.
    /// </para>
    /// <para>
    /// Screens are found once at initialization and cached by <see cref="ScreenId"/>, so navigation
    /// never searches the hierarchy at runtime.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIManager : MonoBehaviour, IUIService, IInitializable, IDisposableService
    {
        [SerializeField]
        [Tooltip("Root the persistent screens live under. Assigned on the UIRoot prefab.")]
        private Transform screenRoot;

        [SerializeField]
        [Tooltip("Blocking overlay shown during scene transitions.")]
        private LoadingOverlay loadingOverlay;

        [SerializeField]
        [Tooltip("Screen pushed automatically when the UI is initialized. None to start empty.")]
        private ScreenId initialScreen = ScreenId.None;

        private readonly Dictionary<ScreenId, UIScreen> _screens = new(12);
        private readonly List<ScreenId> _navigationStack = new(8);

        private IInputService _inputService;
        private int _loadingRefCount;

        /// <inheritdoc />
        public ScreenId CurrentScreen => _navigationStack.Count > 0
            ? _navigationStack[^1]
            : ScreenId.None;

        /// <summary>Injected by the installer before initialization.</summary>
        public void Construct(IInputService inputService) => _inputService = inputService;

        /// <inheritdoc />
        public void Initialize()
        {
            RegisterScreens();

            if (_inputService != null)
            {
                _inputService.BackRequested += OnBackRequested;
            }

            loadingOverlay?.SetVisible(false);

            if (initialScreen != ScreenId.None)
            {
                _ = ShowScreenAsync(initialScreen);
            }

            GameLog.Info(GameLog.Category.UI, $"UI service ready with {_screens.Count} screen(s).");
        }

        private void RegisterScreens()
        {
            Transform root = screenRoot != null ? screenRoot : transform;

            // includeInactive: true — screens start hidden, and a hidden screen must still be findable.
            UIScreen[] found = root.GetComponentsInChildren<UIScreen>(includeInactive: true);

            for (int i = 0; i < found.Length; i++)
            {
                UIScreen screen = found[i];

                if (screen.Id == ScreenId.None)
                {
                    GameLog.Warning(GameLog.Category.UI, $"Screen '{screen.name}' has no ScreenId and was skipped.", screen);
                    continue;
                }

                if (!_screens.TryAdd(screen.Id, screen))
                {
                    GameLog.Error(GameLog.Category.UI,
                        $"Duplicate screen id '{screen.Id}' on '{screen.name}'. Ids must be unique.", screen);
                    continue;
                }

                screen.SetVisibleInstant(false);
            }
        }

        /// <inheritdoc />
        public async Awaitable ShowScreenAsync(ScreenId screen)
        {
            if (!_screens.TryGetValue(screen, out UIScreen target))
            {
                GameLog.Error(GameLog.Category.UI, $"No screen registered for '{screen}'.");
                return;
            }

            if (CurrentScreen == screen)
            {
                return;
            }

            // A full-screen destination hides what is underneath so the GPU is not shading occluded UI;
            // a modal leaves it visible but non-interactive.
            if (_navigationStack.Count > 0 && target.IsFullScreen)
            {
                ScreenId below = _navigationStack[^1];
                if (_screens.TryGetValue(below, out UIScreen belowScreen))
                {
                    await belowScreen.HideAsync();
                }
            }

            _navigationStack.Remove(screen);
            _navigationStack.Add(screen);

            await target.ShowAsync();
            EventBus.Publish(new ScreenOpenedEvent(screen));
        }

        /// <inheritdoc />
        public async Awaitable HideScreenAsync(ScreenId screen)
        {
            if (!_screens.TryGetValue(screen, out UIScreen target))
            {
                return;
            }

            bool wasTop = CurrentScreen == screen;
            _navigationStack.Remove(screen);

            await target.HideAsync();
            EventBus.Publish(new ScreenClosedEvent(screen));

            if (wasTop && CurrentScreen != ScreenId.None &&
                _screens.TryGetValue(CurrentScreen, out UIScreen revealed))
            {
                await revealed.ShowAsync();
            }
        }

        /// <inheritdoc />
        public async Awaitable<bool> GoBackAsync()
        {
            if (_navigationStack.Count == 0)
            {
                return false;
            }

            ScreenId top = _navigationStack[^1];

            // Give the screen first refusal — a screen with an open sub-panel should close that instead.
            if (_screens.TryGetValue(top, out UIScreen screen) && screen.HandleBackRequest())
            {
                return true;
            }

            // The last screen on the stack has nowhere to go back to; let the caller decide
            // (typically: show a quit confirmation).
            if (_navigationStack.Count == 1)
            {
                return false;
            }

            await HideScreenAsync(top);
            return true;
        }

        /// <inheritdoc />
        public void ShowLoadingOverlay()
        {
            if (AcquireLoadingOverlay())
            {
                loadingOverlay?.SetVisible(true);
            }
        }

        /// <inheritdoc />
        public void HideLoadingOverlay()
        {
            if (ReleaseLoadingOverlay())
            {
                loadingOverlay?.SetVisible(false);
            }
        }

        /// <inheritdoc />
        public async Awaitable ShowLoadingOverlayAsync()
        {
            if (!AcquireLoadingOverlay() || loadingOverlay == null)
            {
                return;
            }

            await loadingOverlay.FadeAsync(true);
        }

        /// <inheritdoc />
        public async Awaitable HideLoadingOverlayAsync()
        {
            if (!ReleaseLoadingOverlay() || loadingOverlay == null)
            {
                return;
            }

            await loadingOverlay.FadeAsync(false);
        }

        /// <summary>
        /// Takes a reference on the overlay. Returns true only for the outermost acquisition, which is
        /// the one that should actually run the fade.
        /// <para>
        /// Reference counted because a scene load can happen inside another async flow that also wants
        /// the overlay up; without this, the inner flow's completion tears the cover away while the outer
        /// one is still working.
        /// </para>
        /// </summary>
        private bool AcquireLoadingOverlay()
        {
            _loadingRefCount++;
            return _loadingRefCount == 1;
        }

        /// <summary>Releases a reference. Returns true when the last one is gone and the overlay should hide.</summary>
        private bool ReleaseLoadingOverlay()
        {
            _loadingRefCount = Mathf.Max(0, _loadingRefCount - 1);
            return _loadingRefCount == 0;
        }

        /// <inheritdoc />
        public void SetLoadingProgress(float progress) => loadingOverlay?.SetProgress(progress);

        private void OnBackRequested()
        {
            _ = GoBackAsync();
        }

        /// <inheritdoc />
        public void DisposeService()
        {
            if (_inputService != null)
            {
                _inputService.BackRequested -= OnBackRequested;
            }
        }
    }
}
