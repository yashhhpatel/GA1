using System;
using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using PuzzleGame.Utilities;
using UnityEngine;

namespace PuzzleGame.Input
{
    /// <summary>
    /// Where raw pointer state comes from. Isolating this one interface is what lets the project switch
    /// between the legacy Input Manager, the Input System package, or a scripted source in tests without
    /// touching a line of gameplay code.
    /// </summary>
    public interface IPointerInputSource
    {
        /// <summary>True on the frame the primary pointer went down.</summary>
        bool PressedThisFrame { get; }

        /// <summary>True while the primary pointer is held.</summary>
        bool IsHeld { get; }

        /// <summary>True on the frame the primary pointer was released.</summary>
        bool ReleasedThisFrame { get; }

        /// <summary>Primary pointer position in screen pixels.</summary>
        Vector2 Position { get; }

        /// <summary>True on the frame the Android back button or the Escape key was pressed.</summary>
        bool BackPressedThisFrame { get; }
    }

    /// <summary>
    /// Translates raw pointer state into the gameplay-meaningful signals declared by
    /// <see cref="IInputService"/>: pressed, dragged, released, back.
    /// <para>
    /// Gameplay subscribes to these events instead of polling input, so input can be suspended during
    /// scene transitions and modal UI by flipping <see cref="IsEnabled"/> in exactly one place.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InputService : MonoBehaviour, IInputService, IInitializable
    {
        [SerializeField]
        [Tooltip("Screen-pixel distance the pointer must travel before a press is treated as a drag. " +
                 "Scaled by DPI so it feels the same on every device.")]
        private float dragThresholdPixels = 8f;

        private IPointerInputSource _source;
        private Vector2 _pressPosition;
        private bool _isDragging;

        /// <inheritdoc />
        public bool IsEnabled { get; set; } = true;

        /// <inheritdoc />
        public event Action<Vector2> Pressed;

        /// <inheritdoc />
        public event Action<Vector2> Dragged;

        /// <inheritdoc />
        public event Action<Vector2> Released;

        /// <inheritdoc />
        public event Action BackRequested;

        /// <summary>
        /// Replaces the pointer source. Called by the installer at bootstrap, and by tests to inject a fake.
        /// </summary>
        public void SetSource(IPointerInputSource source)
            => _source = source ?? throw new ArgumentNullException(nameof(source));

        /// <inheritdoc />
        public void Initialize()
        {
            _source ??= new UnityPointerInputSource();
            GameLog.Info(GameLog.Category.Input, $"Input source: {_source.GetType().Name}");
        }

        private void Update()
        {
            if (_source == null)
            {
                return;
            }

            // The back button is deliberately processed even when gameplay input is suspended,
            // so the player can always dismiss a modal or leave a loading screen.
            if (_source.BackPressedThisFrame)
            {
                BackRequested?.Invoke();
            }

            if (!IsEnabled)
            {
                // Drop any in-flight gesture so re-enabling input does not fire a stale release.
                _isDragging = false;
                return;
            }

            Vector2 position = _source.Position;

            if (_source.PressedThisFrame)
            {
                _pressPosition = position;
                _isDragging = false;
                Pressed?.Invoke(position);
                return;
            }

            if (_source.IsHeld)
            {
                if (!_isDragging && Vector2.Distance(position, _pressPosition) >= ScaledDragThreshold)
                {
                    _isDragging = true;
                }

                if (_isDragging)
                {
                    Dragged?.Invoke(position);
                }

                return;
            }

            if (_source.ReleasedThisFrame)
            {
                _isDragging = false;
                Released?.Invoke(position);
            }
        }

        /// <summary>
        /// The drag threshold in actual pixels for this device. A fixed pixel value feels tiny on a
        /// 500 DPI phone and huge on a tablet, so it is normalised against a 160 DPI baseline.
        /// </summary>
        private float ScaledDragThreshold
        {
            get
            {
                float dpi = Screen.dpi > 0f ? Screen.dpi : 160f;
                return dragThresholdPixels * (dpi / 160f);
            }
        }
    }

    /// <summary>
    /// Pointer source backed by Unity's built-in input, covering touch on device and mouse in the editor.
    /// <para>
    /// Guarded by <c>ENABLE_LEGACY_INPUT_MANAGER</c>: set Player Settings → Active Input Handling to
    /// "Both" (the setup wizard does this) so this compiles while leaving room for an Input System
    /// implementation of <see cref="IPointerInputSource"/> alongside it.
    /// </para>
    /// </summary>
    public sealed class UnityPointerInputSource : IPointerInputSource
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        public bool PressedThisFrame =>
            (UnityEngine.Input.touchCount > 0 && UnityEngine.Input.GetTouch(0).phase == TouchPhase.Began)
            || UnityEngine.Input.GetMouseButtonDown(0);

        public bool IsHeld =>
            (UnityEngine.Input.touchCount > 0 && UnityEngine.Input.GetTouch(0).phase is TouchPhase.Moved or TouchPhase.Stationary)
            || UnityEngine.Input.GetMouseButton(0);

        public bool ReleasedThisFrame =>
            (UnityEngine.Input.touchCount > 0 && UnityEngine.Input.GetTouch(0).phase is TouchPhase.Ended or TouchPhase.Canceled)
            || UnityEngine.Input.GetMouseButtonUp(0);

        public Vector2 Position => UnityEngine.Input.touchCount > 0
            ? UnityEngine.Input.GetTouch(0).position
            : (Vector2)UnityEngine.Input.mousePosition;

        public bool BackPressedThisFrame => UnityEngine.Input.GetKeyDown(KeyCode.Escape);
#else
        public bool PressedThisFrame => false;
        public bool IsHeld => false;
        public bool ReleasedThisFrame => false;
        public Vector2 Position => Vector2.zero;
        public bool BackPressedThisFrame => false;

        public UnityPointerInputSource() => GameLog.Error(GameLog.Category.Input,
            "Legacy input is disabled. Set Player Settings > Active Input Handling to 'Both', " +
            "or register an Input System implementation of IPointerInputSource.");
#endif
    }
}
