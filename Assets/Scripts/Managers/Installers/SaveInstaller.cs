using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using PuzzleGame.Data.Config;
using PuzzleGame.Data.Models;
using PuzzleGame.Save;
using UnityEngine;

namespace PuzzleGame.Managers.Installers
{
    /// <summary>
    /// Builds the persistence subsystem. Runs first, because the audio and level services both read
    /// player state during their own initialization.
    /// <para>
    /// The serializer and storage are chosen <i>here</i> and injected, which is the whole point of the
    /// installer: shipping an encrypted save, or a PlayerPrefs fallback for a WebGL build, means editing
    /// this one asset's bindings rather than the manager.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "SaveInstaller", menuName = "PuzzleGame/Installers/Save", order = 0)]
    public sealed class SaveInstaller : ServiceInstaller
    {
        [SerializeField]
        [Tooltip("Supplies the save file name and the autosave interval.")]
        private GameConfig gameConfig;

        [SerializeField]
        [Tooltip("Human-readable JSON. Convenient while developing, wasteful on device.")]
        private bool prettyPrintInEditor = true;

        /// <inheritdoc />
        public override void InstallBindings(Transform servicesRoot)
        {
            var host = new GameObject(nameof(SaveManager));
            host.transform.SetParent(servicesRoot, false);
            var manager = host.AddComponent<SaveManager>();

            bool prettyPrint = prettyPrintInEditor && Application.isEditor;
            var serializer = new JsonSaveSerializer(prettyPrint);

            // persistentDataPath must be read on the main thread; the storage object then uses the
            // captured string from background threads safely.
            var storage = new FileSaveStorage(
                Application.persistentDataPath,
                gameConfig != null ? gameConfig.SaveFileName : "player.sav");

            manager.Construct(serializer, storage, gameConfig != null ? gameConfig.AutoSaveIntervalSeconds : 10f);

            // Registered under both contracts: the generic one for code that reads player data, and the
            // non-generic one for code that only needs to trigger a save.
            ServiceLocator.Register<ISaveService<SaveGameData>>(manager);
            ServiceLocator.Register<ISaveService>(manager);
        }
    }
}
