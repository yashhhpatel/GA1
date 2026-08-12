using UnityEngine;

namespace PuzzleGame.Data.Config
{
    /// <summary>
    /// Tunable, designer-owned settings for the whole application.
    /// <para>
    /// Anything a designer might want to change without a code change belongs here rather than as a
    /// constant in a class. The asset is referenced by the BootstrapConfig, so there is exactly one
    /// instance in the build and no <c>Resources.Load</c> at runtime.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "PuzzleGame/Config/Game Config", order = 0)]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Performance")]
        [SerializeField]
        [Tooltip("Frame rate the game requests on device. 60 is the shipping target; the device may cap lower.")]
        [Range(30, 120)]
        private int targetFrameRate = 60;

        [SerializeField]
        [Tooltip("VSync is left off on mobile — Application.targetFrameRate is the throttle that actually " +
                 "saves battery there, and vSyncCount would override it.")]
        private int vSyncCount;

        [SerializeField]
        [Tooltip("Prevents the screen dimming during a puzzle. Reset to SystemSetting outside gameplay.")]
        private bool preventScreenDimmingInGameplay = true;

        [Header("Bootstrap")]
        [SerializeField]
        [Tooltip("Minimum time the splash/loading screen stays up, so a fast boot does not flash the UI.")]
        [Range(0f, 3f)]
        private float minimumBootDurationSeconds = 0.75f;

        [Header("Progression")]
        [SerializeField]
        [Tooltip("Level index the player starts on in a brand-new save.")]
        private int startingLevelIndex;

        [SerializeField]
        [Tooltip("Unlock every level regardless of progress. Development convenience — never ship enabled.")]
        private bool unlockAllLevels;

        [Header("Persistence")]
        [SerializeField]
        [Tooltip("Seconds between autosave flushes while the save is dirty.")]
        [Range(1f, 60f)]
        private float autoSaveIntervalSeconds = 10f;

        [SerializeField]
        [Tooltip("File name written under Application.persistentDataPath.")]
        private string saveFileName = "player.sav";

        public int TargetFrameRate => targetFrameRate;
        public int VSyncCount => vSyncCount;
        public bool PreventScreenDimmingInGameplay => preventScreenDimmingInGameplay;
        public float MinimumBootDurationSeconds => minimumBootDurationSeconds;
        public int StartingLevelIndex => startingLevelIndex;
        public bool UnlockAllLevels => unlockAllLevels;
        public float AutoSaveIntervalSeconds => autoSaveIntervalSeconds;
        public string SaveFileName => saveFileName;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(saveFileName))
            {
                saveFileName = "player.sav";
            }
        }
    }
}
