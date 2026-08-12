using UnityEngine;

namespace PuzzleGame.Utilities
{
    /// <summary>
    /// Insets a RectTransform to the device safe area so UI never lands under a notch, a punch-hole
    /// camera or the iOS home indicator.
    /// <para>
    /// Attach to a full-screen child of the Canvas and put the actual content inside it. The component
    /// re-applies on orientation and resolution changes, which also covers the editor's Device Simulator.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [DisallowMultipleComponent]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Apply the safe-area inset on the left and right edges.")]
        private bool applyHorizontal = true;

        [SerializeField]
        [Tooltip("Apply the safe-area inset on the top and bottom edges.")]
        private bool applyVertical = true;

        private RectTransform _rectTransform;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;
        private ScreenOrientation _lastOrientation;

        private void Awake() => _rectTransform = GetComponent<RectTransform>();

        private void OnEnable() => Apply(force: true);

        private void Update()
        {
            // Cheap guard: only recompute when something actually changed.
            if (Screen.safeArea != _lastSafeArea ||
                Screen.width != _lastScreenSize.x ||
                Screen.height != _lastScreenSize.y ||
                Screen.orientation != _lastOrientation)
            {
                Apply(force: false);
            }
        }

        private void Apply(bool force)
        {
            Rect safeArea = Screen.safeArea;
            if (!force && safeArea == _lastSafeArea)
            {
                return;
            }

            _lastSafeArea = safeArea;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            _lastOrientation = Screen.orientation;

            if (Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Vector2 anchorMin = safeArea.position;
            Vector2 anchorMax = safeArea.position + safeArea.size;

            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;

            if (!applyHorizontal)
            {
                anchorMin.x = 0f;
                anchorMax.x = 1f;
            }

            if (!applyVertical)
            {
                anchorMin.y = 0f;
                anchorMax.y = 1f;
            }

            _rectTransform.anchorMin = anchorMin;
            _rectTransform.anchorMax = anchorMax;
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }
    }
}
