using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using UnityEngine;

namespace PuzzleGame.Core.Bootstrap
{
    /// <summary>
    /// The single entry point of the application. Lives in the Bootstrap scene and is the only object
    /// there that does anything.
    /// <para>
    /// <b>The boot contract:</b> nothing outside this class may assume a service exists until
    /// <c>ServiceLocator.IsReady</c> is true. In exchange, this class guarantees that by the time the
    /// first real scene loads, every service has been constructed, wired and initialized in a
    /// deterministic order — which removes the whole class of "manager was null in Awake" race
    /// conditions that scene-order-dependent singletons produce.
    /// </para>
    /// <para>
    /// <b>Sequence:</b> apply performance settings → run installers → initialize services →
    /// hold for the minimum splash duration → load the first scene.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [Header("Composition")]
        [SerializeField]
        [Tooltip("The installer list that defines this build's services.")]
        private BootstrapConfig bootstrapConfig;

        [Header("Performance")]
        [SerializeField, Range(30, 120)]
        [Tooltip("Requested frame rate. 60 is the target; the device may cap lower under thermal load.")]
        private int targetFrameRate = 60;

        [SerializeField]
        [Tooltip("Left at 0 on mobile: vSyncCount overrides targetFrameRate, and the frame-rate cap is " +
                 "what actually saves battery on a handheld.")]
        private int vSyncCount;

        [SerializeField, Range(0f, 3f)]
        [Tooltip("Minimum time the boot screen is held, so a fast device does not flash it for one frame.")]
        private float minimumBootSeconds = 0.75f;

        [Header("Diagnostics")]
        [SerializeField]
        [Tooltip("Halt on a failed installer instead of continuing into a half-built game. " +
                 "Leave enabled — a partial boot produces confusing downstream errors.")]
        private bool abortOnInstallerFailure = true;

        private Transform _servicesRoot;

        private void Awake()
        {
            // Survives the load of the first real scene; everything registered below is parented here.
            DontDestroyOnLoad(gameObject);

            ApplyPerformanceSettings();
            CreateServicesRoot();
        }

        private async void Start()
        {
            float bootStart = Time.realtimeSinceStartup;

            if (bootstrapConfig == null)
            {
                Debug.LogError("[Bootstrap] No BootstrapConfig assigned. The game cannot start.", this);
                return;
            }

            if (!RunInstallers())
            {
                return;
            }

            await ServiceLocator.InitializeAllAsync();

            float elapsed = Time.realtimeSinceStartup - bootStart;
            if (elapsed < minimumBootSeconds)
            {
                await Awaitable.WaitForSecondsAsync(minimumBootSeconds - elapsed);
            }

            Debug.Log($"[Bootstrap] Ready in {Time.realtimeSinceStartup - bootStart:F2}s. " +
                      $"Entering '{bootstrapConfig.FirstScene}'.");

            await EnterFirstSceneAsync();
        }

        /// <summary>
        /// Applies the frame-rate and quality settings that must be in effect before the first frame
        /// is rendered, not after the first scene loads.
        /// </summary>
        private void ApplyPerformanceSettings()
        {
            QualitySettings.vSyncCount = vSyncCount;
            Application.targetFrameRate = targetFrameRate;

            // A portrait puzzle game has no landscape layout; locking here avoids a costly relayout if
            // the device is held sideways during launch.
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
        }

        private void CreateServicesRoot()
        {
            var root = new GameObject("[Services]");
            root.transform.SetParent(transform, false);
            _servicesRoot = root.transform;
        }

        private bool RunInstallers()
        {
            System.Collections.Generic.IReadOnlyList<ServiceInstaller> installers = bootstrapConfig.Installers;

            for (int i = 0; i < installers.Count; i++)
            {
                ServiceInstaller installer = installers[i];
                if (installer == null)
                {
                    Debug.LogWarning($"[Bootstrap] Installer slot {i} is empty and was skipped.", this);
                    continue;
                }

                float start = Time.realtimeSinceStartup;

                try
                {
                    installer.InstallBindings(_servicesRoot);
                }
                catch (System.Exception exception)
                {
                    Debug.LogError($"[Bootstrap] Installer '{installer.name}' threw: {exception}", this);

                    if (abortOnInstallerFailure)
                    {
                        return false;
                    }
                }

                if (bootstrapConfig.LogTimings)
                {
                    Debug.Log($"[Bootstrap] {installer.name} installed in " +
                              $"{(Time.realtimeSinceStartup - start) * 1000f:F1} ms.");
                }
            }

            return true;
        }

        private async Awaitable EnterFirstSceneAsync()
        {
            if (!ServiceLocator.TryGet(out ISceneService sceneService))
            {
                Debug.LogError("[Bootstrap] No ISceneService was registered; cannot leave the Bootstrap scene.", this);
                return;
            }

            await sceneService.LoadSceneAsync(bootstrapConfig.FirstScene);

            if (ServiceLocator.TryGet(out IGameFlowService gameFlow))
            {
                gameFlow.ChangeState(GameState.MainMenu);
            }
        }

        /// <summary>
        /// Tears down every service in reverse order. This is what gives services with unmanaged state —
        /// notably the save manager — a final chance to flush.
        /// </summary>
        private void OnApplicationQuit() => ServiceLocator.Clear();
    }
}
