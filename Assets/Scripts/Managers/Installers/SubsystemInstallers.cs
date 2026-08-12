using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using PuzzleGame.Data.Config;
using PuzzleGame.Data.Levels;
using PuzzleGame.Data.Models;
using UnityEngine;

namespace PuzzleGame.Managers.Installers
{
    /// <summary>Builds the audio subsystem. Depends on the save service for the player's volume settings.</summary>
    [CreateAssetMenu(fileName = "AudioInstaller", menuName = "PuzzleGame/Installers/Audio", order = 1)]
    public sealed class AudioInstaller : ServiceInstaller
    {
        [SerializeField]
        [Tooltip("The mixer wiring and the clip banks for this build.")]
        private AudioConfig audioConfig;

        /// <inheritdoc />
        public override void InstallBindings(Transform servicesRoot)
        {
            var host = new GameObject(nameof(AudioManager));
            host.transform.SetParent(servicesRoot, false);

            var manager = host.AddComponent<AudioManager>();
            manager.Construct(audioConfig, ServiceLocator.Get<ISaveService<SaveGameData>>());

            ServiceLocator.Register<IAudioService>(manager);
        }
    }

    /// <summary>Builds the level subsystem from the campaign database.</summary>
    [CreateAssetMenu(fileName = "LevelInstaller", menuName = "PuzzleGame/Installers/Level", order = 2)]
    public sealed class LevelInstaller : ServiceInstaller
    {
        [SerializeField]
        [Tooltip("The ordered campaign. Consumed through the ILevelCatalog interface.")]
        private LevelDatabase levelDatabase;

        [SerializeField]
        [Tooltip("Supplies the unlock-all development flag.")]
        private GameConfig gameConfig;

        /// <inheritdoc />
        public override void InstallBindings(Transform servicesRoot)
        {
            var host = new GameObject(nameof(LevelManager));
            host.transform.SetParent(servicesRoot, false);

            var manager = host.AddComponent<LevelManager>();
            manager.Construct(
                levelDatabase,
                ServiceLocator.Get<ISaveService<SaveGameData>>(),
                gameConfig != null && gameConfig.UnlockAllLevels);

            ServiceLocator.Register<ILevelService>(manager);
        }
    }

    /// <summary>Builds the scene-loading subsystem.</summary>
    [CreateAssetMenu(fileName = "SceneInstaller", menuName = "PuzzleGame/Installers/Scene", order = 3)]
    public sealed class SceneInstaller : ServiceInstaller
    {
        /// <inheritdoc />
        public override void InstallBindings(Transform servicesRoot)
        {
            var host = new GameObject(nameof(SceneManager));
            host.transform.SetParent(servicesRoot, false);

            var manager = host.AddComponent<SceneManager>();
            ServiceLocator.Register<ISceneService>(manager);
        }
    }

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
