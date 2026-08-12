using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using UnityEngine;

namespace PuzzleGame.Input
{
    /// <summary>Builds the input subsystem and registers it behind <see cref="IInputService"/>.</summary>
    [CreateAssetMenu(fileName = "InputInstaller", menuName = "PuzzleGame/Installers/Input", order = 10)]
    public sealed class InputInstaller : ServiceInstaller
    {
        /// <inheritdoc />
        public override void InstallBindings(Transform servicesRoot)
        {
            var host = new GameObject(nameof(InputService));
            host.transform.SetParent(servicesRoot, false);

            var service = host.AddComponent<InputService>();
            service.SetSource(new UnityPointerInputSource());

            ServiceLocator.Register<IInputService>(service);
        }
    }
}
