namespace PuzzleGame.Core.DI
{
    /// <summary>
    /// Marker contract for every service that can be registered in the <see cref="ServiceLocator"/>.
    /// Implementing this instead of exposing a static instance keeps subsystems swappable and testable.
    /// </summary>
    public interface IGameService
    {
    }

    /// <summary>
    /// Implemented by services that need a synchronous, deterministic initialization pass
    /// during the bootstrap sequence.
    /// </summary>
    public interface IInitializable
    {
        /// <summary>Called once, after every service has been registered but before the first scene loads.</summary>
        void Initialize();
    }

    /// <summary>
    /// Implemented by services whose start-up work is I/O bound (save file reads, remote config,
    /// Addressables catalogue warm-up). Awaited sequentially by the bootstrapper so ordering stays explicit.
    /// </summary>
    public interface IAsyncInitializable
    {
        /// <summary>Called once during bootstrap, after all <see cref="IInitializable.Initialize"/> calls.</summary>
        UnityEngine.Awaitable InitializeAsync();
    }

    /// <summary>
    /// Implemented by services that own unmanaged or event-subscription resources and must release
    /// them on application shutdown.
    /// </summary>
    public interface IDisposableService
    {
        /// <summary>Called on application quit, in reverse registration order.</summary>
        void DisposeService();
    }
}
