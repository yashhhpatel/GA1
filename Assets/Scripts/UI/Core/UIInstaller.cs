using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using UnityEngine;

namespace PuzzleGame.UI.Core
{
    /// <summary>
    /// Builds the persistent UI root and registers <see cref="IUIService"/>.
    /// <para>
    /// The UI root is instantiated once at bootstrap and survives every scene load. Rebuilding a Canvas
    /// per scene is both a visible hitch and the reason transitions flicker, so the screens live above
    /// the scene lifetime and only their content changes.
    /// </para>
    /// <para>
    /// This installer lives in the UI assembly, which is what allows the UI to contribute a service
    /// without the bootstrapper's assembly ever referencing UI code.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "UIInstaller", menuName = "PuzzleGame/Installers/UI", order = 12)]
    public sealed class UIInstaller : ServiceInstaller
    {
        [SerializeField]
        [Tooltip("Prefab containing the Canvas, the EventSystem, every UIScreen and the LoadingOverlay.")]
        private UIManager uiRootPrefab;

        /// <inheritdoc />
        public override void InstallBindings(Transform servicesRoot)
        {
            if (uiRootPrefab == null)
            {
                Debug.LogError("[UIInstaller] No UI root prefab assigned; the game will have no UI.", this);
                return;
            }

            UIManager instance = Instantiate(uiRootPrefab, servicesRoot);
            instance.name = "[UIRoot]";
            instance.Construct(ServiceLocator.Get<IInputService>());

            ServiceLocator.Register<IUIService>(instance);
        }
    }
}
