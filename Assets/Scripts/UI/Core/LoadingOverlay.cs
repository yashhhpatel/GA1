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
