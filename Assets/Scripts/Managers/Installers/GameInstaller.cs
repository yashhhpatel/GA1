using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using PuzzleGame.Data.Config;
using UnityEngine;

namespace PuzzleGame.Managers.Installers
{
    /// <summary>
    /// Builds the flow coordinator. Installed last, because <see cref="GameManager"/> depends on every
    /// other service — its <c>InstallOrder</c> should be the highest in the BootstrapConfig.
    /// </summary>
    [CreateAssetMenu(fileName = "GameInstaller", menuName = "PuzzleGame/Installers/Game", order = 4)]
    public sealed class GameInstaller : ServiceInstaller
    {
        [SerializeField]
        [Tooltip("Supplies the screen-dimming policy used during gameplay.")]
        private GameConfig gameConfig;

        /// <inheritdoc />
        public override void InstallBindings(Transform servicesRoot)
        {
            var host = new GameObject(nameof(GameManager));
            host.transform.SetParent(servicesRoot, false);

            var manager = host.AddComponent<GameManager>();
            manager.Construct(
                ServiceLocator.Get<ISceneService>(),
                ServiceLocator.Get<ILevelService>(),
                ServiceLocator.Get<IUIService>(),
                ServiceLocator.Get<IAudioService>(),
                ServiceLocator.Get<IInputService>(),
                gameConfig == null || gameConfig.PreventScreenDimmingInGameplay);

            ServiceLocator.Register<IGameFlowService>(manager);
        }
    }
}
