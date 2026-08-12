using System;
using System.Collections.Generic;
using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using PuzzleGame.Utilities;
using UnityEngine;

namespace PuzzleGame.Effects
{
    /// <summary>A named particle prefab, pooled by key.</summary>
    [Serializable]
    public sealed class EffectEntry
    {
        [SerializeField] private string key;
        [SerializeField] private GameObject prefab;

        [SerializeField, Min(0)]
        [Tooltip("Instances created during loading so gameplay never pays the Instantiate cost mid-frame.")]
        private int prewarmCount = 4;

        public string Key => key;
        public GameObject Prefab => prefab;
        public int PrewarmCount => prewarmCount;
    }

    /// <summary>
    /// Pooled particle playback and haptics.
    /// <para>
    /// Every effect goes through a pool built during <see cref="Initialize"/>, so the gameplay loop never
    /// calls <c>Instantiate</c>. On low-end devices the installer can register <see cref="NullEffectsService"/>
    /// instead — the call sites are identical, which is the point of routing this through an interface.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EffectsService : MonoBehaviour, IEffectsService, IInitializable
    {
        [SerializeField]
        private List<EffectEntry> effects = new();

        [SerializeField]
        [Tooltip("Seconds before a spawned effect is automatically returned to its pool.")]
        [Range(0.1f, 10f)]
        private float autoDespawnSeconds = 2f;

        private readonly Dictionary<string, GameObjectPool> _pools = new(8);
        private readonly List<PendingDespawn> _pending = new(32);

        /// <summary>Set from the settings screen; when false, <see cref="PlayHaptic"/> is a no-op.</summary>
        public bool HapticsEnabled { get; set; } = true;

        private readonly struct PendingDespawn
        {
            public readonly GameObject Instance;
            public readonly GameObjectPool Pool;
            public readonly float DespawnTime;

            public PendingDespawn(GameObject instance, GameObjectPool pool, float despawnTime)
            {
                Instance = instance;
                Pool = pool;
                DespawnTime = despawnTime;
            }
        }

        /// <inheritdoc />
        public void Initialize()
        {
            for (int i = 0; i < effects.Count; i++)
            {
                EffectEntry entry = effects[i];
                if (entry.Prefab == null || string.IsNullOrEmpty(entry.Key))
                {
                    GameLog.Warning(GameLog.Category.Gameplay, $"Effect entry {i} is incomplete and was skipped.", this);
                    continue;
                }

                var container = new GameObject($"Pool_{entry.Key}");
                container.transform.SetParent(transform, false);
                _pools[entry.Key] = new GameObjectPool(entry.Prefab, container.transform, entry.PrewarmCount);
            }

            GameLog.Info(GameLog.Category.Gameplay, $"Effects service ready with {_pools.Count} pool(s).");
        }

        /// <inheritdoc />
        public void PlayEffect(string effectKey, Vector3 worldPosition)
        {
            if (!_pools.TryGetValue(effectKey, out GameObjectPool pool))
            {
                GameLog.Warning(GameLog.Category.Gameplay, $"No effect registered for key '{effectKey}'.");
                return;
            }

            GameObject instance = pool.Spawn(worldPosition, Quaternion.identity);
            _pending.Add(new PendingDespawn(instance, pool, Time.time + autoDespawnSeconds));
        }

        /// <inheritdoc />
        public void PlayHaptic(float intensity = 1f)
        {
            if (!HapticsEnabled)
            {
                return;
            }

#if UNITY_ANDROID || UNITY_IOS
            // Handheld.Vibrate is the lowest common denominator and ignores intensity. A production build
            // would route this to a platform plugin (CoreHaptics / VibrationEffect) behind this same call.
            if (!Application.isEditor)
            {
                Handheld.Vibrate();
            }
#endif
        }

        private void Update()
        {
            if (_pending.Count == 0)
            {
                return;
            }

            float now = Time.time;
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                PendingDespawn pending = _pending[i];
                if (now < pending.DespawnTime)
                {
                    continue;
                }

                pending.Pool.Despawn(pending.Instance);
                _pending.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Do-nothing implementation registered on low-end devices or in automated tests. Because callers
    /// depend on <see cref="IEffectsService"/>, stripping effects needs no branching at any call site.
    /// </summary>
    public sealed class NullEffectsService : IEffectsService
    {
        public void PlayEffect(string effectKey, Vector3 worldPosition) { }
        public void PlayHaptic(float intensity = 1f) { }
    }
}
