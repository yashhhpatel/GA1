using UnityEngine;

namespace PuzzleGame.Core.DI
{
    /// <summary>
    /// A ScriptableObject that knows how to construct and register one subsystem's services.
    /// <para>
    /// Installers are the seam that keeps assemblies acyclic: the bootstrapper only knows about this
    /// abstract type, so the UI, Audio and Save assemblies can each contribute services without the
    /// Core assembly ever referencing them. Adding a subsystem means authoring one asset — no edits
    /// to the bootstrapper.
    /// </para>
    /// </summary>
    public abstract class ServiceInstaller : ScriptableObject
    {
        [SerializeField]
        [Tooltip("Lower values are installed first. Use this only when one installer genuinely needs " +
                 "another's service to already be registered at install time.")]
        private int installOrder;

        /// <summary>Relative ordering of this installer inside the bootstrap sequence.</summary>
        public int InstallOrder => installOrder;

        /// <summary>
        /// Creates the subsystem's objects and registers them with the <see cref="ServiceLocator"/>.
        /// Do not perform I/O here — defer that to <see cref="IAsyncInitializable.InitializeAsync"/>.
        /// </summary>
        /// <param name="servicesRoot">
        /// The persistent, DontDestroyOnLoad GameObject that MonoBehaviour-based services should be parented to.
        /// </param>
        public abstract void InstallBindings(Transform servicesRoot);
    }
}
