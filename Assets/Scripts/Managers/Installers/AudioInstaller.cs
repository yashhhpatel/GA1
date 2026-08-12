using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using PuzzleGame.Data.Config;
using PuzzleGame.Data.Models;
using UnityEngine;

namespace PuzzleGame.Managers.Installers
{
    /// <summary>
    /// Builds the audio subsystem. Depends on the save service for the player's volume settings.
    /// <para>
    /// <b>One installer per file, named after the class.</b> Unity resolves a ScriptableObject's script
    /// reference by matching the type name to the file name. Several installer types sharing one file
    /// produced assets whose script reference could not be resolved: they deserialized to null at
    /// runtime, and <c>AssetDatabase.LoadAssetAtPath</c> could not find them either, so every setup run
    /// recreated them with fresh GUIDs and silently broke the references already held by
    /// <c>BootstrapConfig</c>.
    /// </para>
    /// </summary>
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
}
