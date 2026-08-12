using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using PuzzleGame.Utilities;
using UnityEngine;

namespace PuzzleGame.CameraSystem
{
    /// <summary>
    /// Owns gameplay camera framing and feedback.
    /// <para>
    /// Portrait phones range from 4:3 tablets to 20:9 phones, so a fixed orthographic size either crops
    /// the board or wastes half the screen. <see cref="FrameBoard"/> solves for the size that fits the
    /// board on the constraining axis, then biases it into the safe area so the board is not sitting
    /// under a notch or the home indicator.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class CameraService : MonoBehaviour, ICameraService, IInitializable
    {
        [SerializeField]
        [Tooltip("Orthographic size used before a board has been framed.")]
        private float defaultOrthographicSize = 5f;

        [SerializeField]
        [Tooltip("Suppresses shake for players who enabled the reduced-motion accessibility option.")]
        private bool respectReducedMotion = true;

        private UnityEngine.Camera _camera;
        private Vector3 _restPosition;
        private float _shakeAmplitude;
        private float _shakeRemaining;
        private float _shakeDuration;

        /// <inheritdoc />
        public UnityEngine.Camera GameplayCamera => _camera;

        /// <summary>
        /// Set by the settings screen. Kept as a plain flag rather than a save-service dependency so the
        /// camera assembly stays free of persistence concerns.
        /// </summary>
        public bool ReducedMotionEnabled { get; set; }

        /// <summary>
        /// This is a <i>scene-scoped</i> service: unlike the persistent managers installed at bootstrap,
        /// it lives on the Gameplay scene's camera and therefore registers itself on Awake and withdraws
        /// on destroy, so nothing can resolve a reference to a camera that has been unloaded.
        /// </summary>
        private void Awake()
        {
            _camera = GetComponent<UnityEngine.Camera>();
            _restPosition = transform.position;

            if (!ServiceLocator.IsRegistered<ICameraService>())
            {
                ServiceLocator.Register<ICameraService>(this);
            }
        }

        private void OnDestroy()
        {
            if (ServiceLocator.TryGet(out ICameraService registered) && ReferenceEquals(registered, this))
            {
                ServiceLocator.Unregister<ICameraService>();
            }
        }

        /// <inheritdoc />
        public void Initialize()
        {
            if (_camera == null)
            {
                _camera = GetComponent<UnityEngine.Camera>();
            }

            _camera.orthographic = true;
            _camera.orthographicSize = defaultOrthographicSize;
            GameLog.Info(GameLog.Category.Core, "Camera service ready.");
        }

        /// <inheritdoc />
        public void FrameBoard(Vector2 boardWorldSize, float paddingWorldUnits = 0.5f)
        {
            if (_camera == null || boardWorldSize.x <= 0f || boardWorldSize.y <= 0f)
            {
                return;
            }

            float aspect = _camera.aspect;
            float safeAreaHeightRatio = Screen.height > 0
                ? Mathf.Clamp01(Screen.safeArea.height / Screen.height)
                : 1f;

            // Size needed to fit the board vertically, and the size needed to fit it horizontally
            // (orthographicSize is the half-height, so the width constraint divides by the aspect).
            float verticalSize = (boardWorldSize.y * 0.5f + paddingWorldUnits) / Mathf.Max(safeAreaHeightRatio, 0.5f);
            float horizontalSize = (boardWorldSize.x * 0.5f + paddingWorldUnits) / Mathf.Max(aspect, 0.01f);

            _camera.orthographicSize = Mathf.Max(verticalSize, horizontalSize);
            _restPosition = transform.position;
        }

        /// <inheritdoc />
        public void Shake(float amplitude, float durationSeconds)
        {
            if (respectReducedMotion && ReducedMotionEnabled)
            {
                return;
            }

            // Take the stronger of the in-flight shake and the new one rather than stacking them,
            // so a burst of simultaneous hits cannot throw the camera off-screen.
            _shakeAmplitude = Mathf.Max(_shakeAmplitude, amplitude);
            _shakeDuration = Mathf.Max(_shakeDuration, durationSeconds);
            _shakeRemaining = Mathf.Max(_shakeRemaining, durationSeconds);
        }

        private void LateUpdate()
        {
            if (_shakeRemaining <= 0f)
            {
                return;
            }

            _shakeRemaining -= Time.unscaledDeltaTime;

            if (_shakeRemaining <= 0f)
            {
                transform.position = _restPosition;
                _shakeAmplitude = 0f;
                return;
            }

            float falloff = _shakeDuration > 0f ? _shakeRemaining / _shakeDuration : 0f;
            Vector2 offset = Random.insideUnitCircle * (_shakeAmplitude * falloff);
            transform.position = _restPosition + new Vector3(offset.x, offset.y, 0f);
        }
    }
}
