using PuzzleGame.Core.Services;
using UnityEngine;

namespace PuzzleGame.UI.Core
{
    /// <summary>
    /// Base class for every screen. A screen is a self-contained panel that the <c>UIManager</c> shows
    /// and hides; it never navigates by enabling another screen's GameObject directly.
    /// <para>
    /// Show/hide runs through a CanvasGroup rather than <c>SetActive</c>. Toggling a GameObject forces
    /// Unity to rebuild the canvas and re-run every layout group underneath it, which is one of the most
    /// expensive things a mobile UI can do; fading a CanvasGroup and disabling raycasts costs nothing by
    /// comparison. The screen's Canvas is disabled once it is fully hidden so it also stops being drawn.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    [DisallowMultipleComponent]
    public abstract class UIScreen : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Identifier this screen registers under. Must be unique within a UI root.")]
        private ScreenId screenId;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Fade duration. Uses unscaled time so transitions still play while the game is paused.")]
        private float transitionSeconds = 0.15f;

        [SerializeField]
        [Tooltip("A screen that fully covers what is below it. The UIManager hides the screen underneath " +
                 "a covering screen to save fill rate; a modal leaves it visible.")]
        private bool isFullScreen = true;

        private CanvasGroup _canvasGroup;
        private Canvas _canvas;

        /// <summary>The identifier this screen answers to.</summary>
        public ScreenId Id => screenId;

        /// <summary>True when this screen occludes everything beneath it.</summary>
        public bool IsFullScreen => isFullScreen;

        /// <summary>True while the screen is visible and accepting input.</summary>
        public bool IsVisible { get; private set; }

        protected virtual void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _canvas = GetComponent<Canvas>();
            ApplyVisibility(false, instant: true);
        }

        /// <summary>
        /// Fades the screen in. Override <see cref="OnBeforeShow"/> to populate content — it runs before
        /// the first visible frame, so the player never sees stale data.
        /// </summary>
        public async Awaitable ShowAsync()
        {
            if (IsVisible)
            {
                return;
            }

            OnBeforeShow();
            IsVisible = true;

            if (_canvas != null)
            {
                _canvas.enabled = true;
            }

            await FadeAsync(0f, 1f);

            _canvasGroup.interactable = true;
            _canvasGroup.blocksRaycasts = true;
            OnAfterShow();
        }

        /// <summary>Fades the screen out and stops it rendering.</summary>
        public async Awaitable HideAsync()
        {
            if (!IsVisible)
            {
                return;
            }

            OnBeforeHide();

            // Drop interactivity immediately so a second tap during the fade cannot re-trigger a button.
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            await FadeAsync(1f, 0f);

            IsVisible = false;
            ApplyVisibility(false, instant: true);
            OnAfterHide();
        }

        /// <summary>Shows or hides without a transition. Used when restoring state after a scene load.</summary>
        public void SetVisibleInstant(bool visible)
        {
            IsVisible = visible;
            ApplyVisibility(visible, instant: true);
        }

        private async Awaitable FadeAsync(float from, float to)
        {
            if (transitionSeconds <= 0f)
            {
                _canvasGroup.alpha = to;
                return;
            }

            float elapsed = 0f;
            _canvasGroup.alpha = from;

            while (elapsed < transitionSeconds)
            {
                // Unscaled: the pause menu must still animate in while Time.timeScale is 0.
                elapsed += Time.unscaledDeltaTime;
                _canvasGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / transitionSeconds));
                await Awaitable.NextFrameAsync();
            }

            _canvasGroup.alpha = to;
        }

        private void ApplyVisibility(bool visible, bool instant)
        {
            if (_canvasGroup == null)
            {
                return;
            }

            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;

            if (_canvas != null && instant)
            {
                _canvas.enabled = visible;
            }
        }

        /// <summary>Populate content here — runs before the screen becomes visible.</summary>
        protected virtual void OnBeforeShow() { }

        /// <summary>Start animations or subscribe to live data here — runs once the screen is interactive.</summary>
        protected virtual void OnAfterShow() { }

        /// <summary>Cancel anything time-based here — runs as the hide transition starts.</summary>
        protected virtual void OnBeforeHide() { }

        /// <summary>Release references here — runs once the screen is fully hidden.</summary>
        protected virtual void OnAfterHide() { }

        /// <summary>
        /// Handles a hardware back press while this screen is on top. Return true to consume it;
        /// return false to let the UI manager pop the stack.
        /// </summary>
        public virtual bool HandleBackRequest() => false;
    }
}
