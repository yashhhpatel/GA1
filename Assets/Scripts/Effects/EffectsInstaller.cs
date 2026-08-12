using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using UnityEngine;

namespace PuzzleGame.Effects
{
    /// <summary>
    /// Builds the effects subsystem, or binds the no-op implementation when effects are disabled.
    /// <para>
    /// The <see cref="disableEffects"/> switch is how a low-end device profile strips particles: the
    /// binding changes, every call site stays the same.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "EffectsInstaller", menuName = "PuzzleGame/Installers/Effects", order = 11)]
    public sealed class EffectsInstaller : ServiceInstaller
    {
        [SerializeField]
        [Tooltip("Prefab carrying the configured EffectsService component and its effect list.")]
        private EffectsService effectsPrefab;

        [SerializeField]
        [Tooltip("Bind the null implementation instead — used for low-end device profiles and test rigs.")]
        private bool disableEffects;

        /// <inheritdoc />
        public override void InstallBindings(Transform servicesRoot)
        {
            if (disableEffects || effectsPrefab == null)
            {
                ServiceLocator.Register<IEffectsService>(new NullEffectsService());
                return;
            }

            EffectsService instance = Instantiate(effectsPrefab, servicesRoot);
            instance.name = nameof(EffectsService);

            ServiceLocator.Register<IEffectsService>(instance);
        }
    }
}
