using System.Collections.Generic;
using PuzzleGame.Core.DI;
using UnityEngine;

namespace PuzzleGame.Core.Bootstrap
{
    /// <summary>
    /// The composition root as data: the ordered list of installers the bootstrapper runs, and the
    /// scene it hands control to afterwards.
    /// <para>
    /// Keeping this as an asset rather than code means the boot sequence is reviewable in the Inspector,
    /// and a variant build (a demo without ads, an automated test rig without audio) is a second asset
    /// rather than a branch in the bootstrapper.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "BootstrapConfig", menuName = "PuzzleGame/Config/Bootstrap Config", order = -10)]
    public sealed class BootstrapConfig : ScriptableObject
    {
        [SerializeField]
        [Tooltip("Installers run in ascending InstallOrder, then in list order. Every service the game " +
                 "needs must be contributed by one of these.")]
        private List<ServiceInstaller> installers = new();

        [SerializeField]
        [Tooltip("Scene loaded once every service is initialized. Normally MainMenu.")]
        private Services.SceneId firstScene = Services.SceneId.MainMenu;

        [SerializeField]
        [Tooltip("Log the duration of each installer. Useful for keeping cold start under the store's " +
                 "recommended budget on low-end devices.")]
        private bool logTimings = true;

        /// <summary>Installers sorted into their execution order.</summary>
        public IReadOnlyList<ServiceInstaller> Installers => installers;

        /// <summary>Scene entered after bootstrap completes.</summary>
        public Services.SceneId FirstScene => firstScene;

        /// <summary>Whether the bootstrapper reports per-installer timings.</summary>
        public bool LogTimings => logTimings;

        private void OnValidate()
        {
            // Sorting here rather than at runtime keeps the boot path free of allocation and makes the
            // real execution order visible in the Inspector.
            installers.Sort(static (a, b) =>
            {
                if (a == null) return b == null ? 0 : 1;
                if (b == null) return -1;
                return a.InstallOrder.CompareTo(b.InstallOrder);
            });
        }
    }
}
