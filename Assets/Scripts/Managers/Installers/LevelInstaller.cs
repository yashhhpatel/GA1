using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using PuzzleGame.Data.Config;
using PuzzleGame.Data.Levels;
using PuzzleGame.Data.Models;
using UnityEngine;

namespace PuzzleGame.Managers.Installers
{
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
}
