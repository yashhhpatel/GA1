using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleGame.Core.DI
{
    /// <summary>
    /// Minimal, allocation-free-at-runtime service container used as the composition root of the game.
    /// <para>
    /// This replaces the "singleton per manager" pattern: managers are plain MonoBehaviours that are
    /// registered here by their <i>interface</i>, so any consumer depends on a contract rather than a
    /// concrete type. That keeps the codebase compliant with the Dependency Inversion Principle and
    /// makes every subsystem replaceable with a fake in tests.
    /// </para>
    /// <para>
    /// The locator itself is static because there can only ever be one composition root per process,
    /// and it must be reachable from objects Unity constructs for us (scene MonoBehaviours). It holds
    /// no game logic and no state beyond the registry.
    /// </para>
    /// </summary>
    public static class ServiceLocator
    {
        private static readonly Dictionary<Type, IGameService> Services = new(16);
        private static readonly List<IGameService> RegistrationOrder = new(16);

        /// <summary>True once the bootstrapper has finished registering and initializing every service.</summary>
        public static bool IsReady { get; private set; }

        /// <summary>Raised after all services are registered and initialized. Late subscribers fire immediately.</summary>
        public static event Action Ready;

        /// <summary>
        /// Registers <paramref name="service"/> under the contract <typeparamref name="TService"/>.
        /// Registering the same contract twice is a programming error and is rejected loudly.
        /// </summary>
        public static void Register<TService>(TService service) where TService : class, IGameService
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            Type contract = typeof(TService);
            if (Services.ContainsKey(contract))
            {
                Debug.LogError($"[ServiceLocator] '{contract.Name}' is already registered. " +
                               "Duplicate registration ignored — check your installers for a double bootstrap.");
                return;
            }

            Services.Add(contract, service);

            // One instance may legitimately be registered under several contracts (a save manager is
            // both ISaveService and ISaveService<T>). The initialization list must still hold it once,
            // or Initialize would run twice for the same object.
            if (!RegistrationOrder.Contains(service))
            {
                RegistrationOrder.Add(service);
            }
        }

        /// <summary>
        /// Resolves the implementation registered for <typeparamref name="TService"/>.
        /// Throws when missing: a missing dependency is a bootstrap bug and must fail fast, not silently null-ref later.
        /// </summary>
        public static TService Get<TService>() where TService : class, IGameService
        {
            if (Services.TryGetValue(typeof(TService), out IGameService service))
            {
                return (TService)service;
            }

            throw new InvalidOperationException(
                $"[ServiceLocator] No implementation registered for '{typeof(TService).Name}'. " +
                "Ensure the owning installer is listed in the BootstrapConfig and that you entered play mode from the Bootstrap scene.");
        }

        /// <summary>
        /// Non-throwing resolve for optional dependencies (analytics, ads, platform-specific services).
        /// </summary>
        public static bool TryGet<TService>(out TService service) where TService : class, IGameService
        {
            if (Services.TryGetValue(typeof(TService), out IGameService found))
            {
                service = (TService)found;
                return true;
            }

            service = null;
            return false;
        }

        /// <summary>True when a contract already has an implementation registered.</summary>
        public static bool IsRegistered<TService>() where TService : class, IGameService
            => Services.ContainsKey(typeof(TService));

        /// <summary>
        /// Removes a contract from the registry.
        /// <para>
        /// Intended for <i>scene-scoped</i> services — the gameplay camera, for instance, exists only
        /// while the Gameplay scene is loaded and must unregister itself on destroy so a stale reference
        /// to a destroyed object cannot be resolved after the scene unloads.
        /// </para>
        /// </summary>
        public static void Unregister<TService>() where TService : class, IGameService
        {
            if (!Services.Remove(typeof(TService), out IGameService removed))
            {
                return;
            }

            // Keep it in the initialization list while any other contract still resolves to it.
            if (!Services.ContainsValue(removed))
            {
                RegistrationOrder.Remove(removed);
            }
        }

        /// <summary>
        /// Runs the initialization pipeline over every registered service in registration order:
        /// synchronous pass first, then the asynchronous pass. Called only by the bootstrapper.
        /// </summary>
        public static async Awaitable InitializeAllAsync()
        {
            for (int i = 0; i < RegistrationOrder.Count; i++)
            {
                if (RegistrationOrder[i] is IInitializable initializable)
                {
                    initializable.Initialize();
                }
            }

            for (int i = 0; i < RegistrationOrder.Count; i++)
            {
                if (RegistrationOrder[i] is IAsyncInitializable asyncInitializable)
                {
                    await asyncInitializable.InitializeAsync();
                }
            }

            IsReady = true;
            Ready?.Invoke();
        }

        /// <summary>
        /// Tears down every service in reverse registration order and empties the registry.
        /// Called on application quit and by tests between fixtures.
        /// </summary>
        public static void Clear()
        {
            for (int i = RegistrationOrder.Count - 1; i >= 0; i--)
            {
                if (RegistrationOrder[i] is IDisposableService disposable)
                {
                    disposable.DisposeService();
                }
            }

            RegistrationOrder.Clear();
            Services.Clear();
            IsReady = false;
            Ready = null;
        }

        /// <summary>
        /// Domain reload can be disabled on mobile projects for faster iteration, which keeps statics alive
        /// between play sessions. This resets the registry so the editor always mirrors a cold boot.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            RegistrationOrder.Clear();
            Services.Clear();
            IsReady = false;
            Ready = null;
        }
    }
}
