using UnityEngine;

namespace PuzzleGame.Utilities
{
    /// <summary>
    /// Base class for the very small set of objects that genuinely must be globally reachable and
    /// unique <i>as scene objects</i> — in this project that is the persistent services root and the
    /// coroutine runner, nothing else.
    /// <para>
    /// <b>Deliberate constraint:</b> managers do <i>not</i> derive from this. They are registered in the
    /// <c>ServiceLocator</c> behind interfaces instead, because a static <c>Instance</c> on a manager
    /// hard-codes the dependency at every call site and makes the class impossible to fake in a test.
    /// This type exists for infrastructure, and using it for gameplay is a code smell.
    /// </para>
    /// </summary>
    /// <typeparam name="T">The concrete subclass (curiously recurring template pattern).</typeparam>
    [DefaultExecutionOrder(-1000)]
    public abstract class MonoSingleton<T> : MonoBehaviour where T : MonoSingleton<T>
    {
        private static T _instance;
        private static bool _isQuitting;

        /// <summary>
        /// The live instance, or <c>null</c> during application shutdown. This never lazily creates the
        /// object: infrastructure is placed in the Bootstrap scene explicitly, so a missing instance means
        /// the scene is misconfigured and should be reported rather than papered over.
        /// </summary>
        public static T Instance
        {
            get
            {
                if (_isQuitting)
                {
                    return null;
                }

                if (_instance == null)
                {
                    GameLog.Error(GameLog.Category.Core,
                        $"'{typeof(T).Name}' was requested before it existed. " +
                        "Enter play mode from the Bootstrap scene, or add it to that scene.");
                }

                return _instance;
            }
        }

        /// <summary>True when an instance currently exists, without logging an error.</summary>
        public static bool Exists => !_isQuitting && _instance != null;

        /// <summary>Claims the singleton slot. Override and call <c>base.Awake()</c> first.</summary>
        protected virtual void Awake()
        {
            if (_instance != null && _instance != this)
            {
                GameLog.Warning(GameLog.Category.Core,
                    $"A second '{typeof(T).Name}' was found and destroyed. Check for a duplicate in the loaded scenes.", this);
                Destroy(gameObject);
                return;
            }

            _instance = (T)this;

            if (transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        /// <summary>Releases the singleton slot. Override and call <c>base.OnDestroy()</c>.</summary>
        protected virtual void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void OnApplicationQuit() => _isQuitting = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isQuitting = false;
        }
    }
}
