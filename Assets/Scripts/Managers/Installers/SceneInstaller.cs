using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using UnityEngine;

namespace PuzzleGame.Managers.Installers
{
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
}
