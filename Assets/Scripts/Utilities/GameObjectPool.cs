using System.Collections.Generic;
using UnityEngine;

namespace PuzzleGame.Utilities
{
    /// <summary>
    /// Optional callback for pooled components that need to reset themselves between uses
    /// (stop a particle system, clear a trail, reset a tween).
    /// </summary>
    public interface IPoolable
    {
        /// <summary>Called immediately after the object is taken from the pool and activated.</summary>
        void OnSpawned();

        /// <summary>Called immediately before the object is returned to the pool and deactivated.</summary>
        void OnDespawned();
    }

    /// <summary>
    /// A prewarmed pool of prefab instances.
    /// <para>
    /// Instantiate/Destroy is the single biggest source of frame spikes on mobile, so every repeated
    /// visual — tiles, particles, floating score text — comes from a pool that is filled during the
    /// loading screen rather than mid-gameplay.
    /// </para>
    /// </summary>
    public sealed class GameObjectPool
    {
        private readonly GameObject _prefab;
        private readonly Transform _parent;
        private readonly Stack<GameObject> _available;
        private readonly int _maxSize;

        /// <summary>Number of instances currently idle in the pool.</summary>
        public int AvailableCount => _available.Count;

        /// <summary>
        /// Creates a pool for <paramref name="prefab"/>.
        /// </summary>
        /// <param name="prefab">The prefab to clone.</param>
        /// <param name="parent">Container the inactive instances are parented to, to keep the hierarchy tidy.</param>
        /// <param name="prewarmCount">How many instances to create up front, during loading.</param>
        /// <param name="maxSize">
        /// Upper bound on retained instances. Returns beyond this are destroyed so a pathological spike
        /// does not permanently inflate the memory footprint.
        /// </param>
        public GameObjectPool(GameObject prefab, Transform parent, int prewarmCount = 0, int maxSize = 128)
        {
            _prefab = prefab != null ? prefab : throw new System.ArgumentNullException(nameof(prefab));
            _parent = parent;
            _maxSize = Mathf.Max(1, maxSize);
            _available = new Stack<GameObject>(Mathf.Max(prewarmCount, 4));

            for (int i = 0; i < prewarmCount; i++)
            {
                GameObject instance = Object.Instantiate(_prefab, _parent);
                instance.SetActive(false);
                _available.Push(instance);
            }
        }

        /// <summary>Takes an instance from the pool, growing it if empty.</summary>
        public GameObject Spawn(Vector3 position, Quaternion rotation)
        {
            GameObject instance = _available.Count > 0
                ? _available.Pop()
                : Object.Instantiate(_prefab, _parent);

            Transform instanceTransform = instance.transform;
            instanceTransform.SetPositionAndRotation(position, rotation);
            instance.SetActive(true);

            if (instance.TryGetComponent(out IPoolable poolable))
            {
                poolable.OnSpawned();
            }

            return instance;
        }

        /// <summary>Returns an instance to the pool, or destroys it when the pool is already at capacity.</summary>
        public void Despawn(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            if (instance.TryGetComponent(out IPoolable poolable))
            {
                poolable.OnDespawned();
            }

            instance.SetActive(false);

            if (_available.Count >= _maxSize)
            {
                Object.Destroy(instance);
                return;
            }

            instance.transform.SetParent(_parent, false);
            _available.Push(instance);
        }

        /// <summary>Destroys every idle instance. Call between levels when the prefab is no longer needed.</summary>
        public void Clear()
        {
            while (_available.Count > 0)
            {
                GameObject instance = _available.Pop();
                if (instance != null)
                {
                    Object.Destroy(instance);
                }
            }
        }
    }
}
