using UnityEngine;

namespace PuzzleGame.UI.Core
{
    /// <summary>
    /// The blocking overlay shown during scene transitions.
    /// <para>
    /// Deliberately not a <see cref="UIScreen"/>: it sits above the navigation stack, is never pushed or
    /// popped, and must be able to appear over any screen including a modal. Treating it as a screen
    /// would put it into the back-button stack, where it does not belong.
    /// </para>
    /// <para>
    /// The progress fill is driven by a RectTransform scale rather than a UI Image fill amount, so this
    /// component carries no dependency on the uGUI assembly and works with any visual treatment.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    [DisallowMultipleComponent]
    public sealed class LoadingOverlay : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Optional. Horizontally scaled from 0..1 to represent progress.")]
        private RectTransform progressFill;

        [SerializeField]
        [Tooltip("Optional. Rotated continuously while the overlay is visible.")]
        private RectTransform spinner;

        [SerializeField]
        [Tooltip("Spinner rotation speed in degrees per second.")]
        private float spinnerDegreesPerSecond = 180f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("How quickly the bar catches up to the reported progress. Smoothing hides the fact " +
                 "that real load progress arrives in large, uneven jumps.")]
        private float progressSmoothing = 0.25f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Fade duration for the overlay itself. Uses unscaled time, so a transition started from " +
                 "the pause menu still animates at Time.timeScale 0.")]
        private float fadeSeconds = 0.2f;

        private CanvasGroup _canvasGroup;
        private Canvas _canvas;
        private float _targetProgress;
        private float _displayedProgress;

        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _canvas = GetComponent<Canvas>();
            SetVisible(false);
        }

        /// <summary>Shows or hides the overlay immediately and resets its progress.</summary>
        public void SetVisible(bool visible)
        {
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = visible ? 1f : 0f;
                _canvasGroup.blocksRaycasts = visible;
                _canvasGroup.interactable = visible;
            }

            ApplyVisibility(visible);
        }

        /// <summary>
        /// Fades the overlay in or out and returns when the fade has finished.
        /// <para>
        /// Raycast blocking is switched on at the <i>start</i> of a fade-in and off at the start of a
        /// fade-out, rather than at the end of either. During a transition the screen is neither the old
        /// UI nor the new one, and a tap that lands in that window reaches a button the player can no
        /// longer see.
        /// </para>
        /// </summary>
        public async Awaitable FadeAsync(bool visible)
        {
            if (_canvasGroup == null)
            {
                SetVisible(visible);
                return;
            }

            if (visible)
            {
                _canvasGroup.blocksRaycasts = true;
                _canvasGroup.interactable = true;
                ApplyVisibility(true);
            }
            else
            {
                _canvasGroup.blocksRaycasts = false;
                _canvasGroup.interactable = false;
            }

            float from = _canvasGroup.alpha;
            float to = visible ? 1f : 0f;

            if (fadeSeconds <= 0f || Mathf.Approximately(from, to))
            {
                _canvasGroup.alpha = to;
                ApplyVisibility(visible);
                return;
            }

            float elapsed = 0f;

            while (elapsed < fadeSeconds)
            {
                // Unscaled: a transition started from the pause menu runs at Time.timeScale 0, and a
                // fade driven by scaled time would hang there forever.
                elapsed += Time.unscaledDeltaTime;
                _canvasGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / fadeSeconds));
                await Awaitable.NextFrameAsync(destroyCancellationToken);
            }

            _canvasGroup.alpha = to;
            ApplyVisibility(visible);
        }

        /// <summary>
        /// Switches the canvas and this component's Update loop on or off, and resets progress on show.
        /// Disabling the Canvas stops the overlay being drawn at all once it is hidden.
        /// </summary>
        private void ApplyVisibility(bool visible)
        {
            if (_canvas != null)
            {
                _canvas.enabled = visible;
            }

            enabled = visible;

            if (visible)
            {
                _targetProgress = 0f;
                _displayedProgress = 0f;
                ApplyFill(0f);
            }
        }

        /// <summary>Sets the target progress, 0..1. The displayed bar eases towards it.</summary>
        public void SetProgress(float progress) => _targetProgress = Mathf.Clamp01(progress);

        private void Update()
        {
            // Unscaled time throughout: a transition triggered from the pause menu runs at timeScale 0.
            float deltaTime = Time.unscaledDeltaTime;

            if (spinner != null)
            {
                spinner.Rotate(0f, 0f, -spinnerDegreesPerSecond * deltaTime);
            }

            if (progressFill == null)
            {
                return;
            }

            _displayedProgress = progressSmoothing > 0f
                ? Mathf.MoveTowards(_displayedProgress, _targetProgress, deltaTime / progressSmoothing)
                : _targetProgress;

            ApplyFill(_displayedProgress);
        }

        private void ApplyFill(float normalized)
        {
            if (progressFill == null)
            {
                return;
            }

            Vector3 scale = progressFill.localScale;
            scale.x = Mathf.Clamp01(normalized);
            progressFill.localScale = scale;
        }
    }
}
