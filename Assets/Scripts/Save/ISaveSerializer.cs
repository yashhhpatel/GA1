using System;
using UnityEngine;

namespace PuzzleGame.Save
{
    /// <summary>
    /// Converts the save model to and from its on-disk representation.
    /// <para>
    /// Split from storage on purpose: the format (JSON today, binary or encrypted later) and the medium
    /// (file, PlayerPrefs, cloud) change for different reasons, so they are separate abstractions.
    /// </para>
    /// </summary>
    public interface ISaveSerializer
    {
        /// <summary>Serializes <paramref name="model"/> to a string payload.</summary>
        string Serialize<TModel>(TModel model) where TModel : class;

        /// <summary>
        /// Deserializes <paramref name="payload"/>. Returns <c>false</c> on malformed input rather than
        /// throwing, so the save service can fall back to a fresh profile.
        /// </summary>
        bool TryDeserialize<TModel>(string payload, out TModel model) where TModel : class;
    }

    /// <summary>
    /// JSON serializer built on <see cref="JsonUtility"/>.
    /// <para>
    /// Chosen over Newtonsoft for a mobile build: it is IL2CPP/AOT-safe with no reflection-based code
    /// generation, allocates far less, and adds nothing to the build size. The cost is that it only
    /// handles <c>[Serializable]</c> fields — which is exactly what the save model is written as.
    /// </para>
    /// </summary>
    public sealed class JsonSaveSerializer : ISaveSerializer
    {
        private readonly bool _prettyPrint;

        /// <param name="prettyPrint">Readable output in the editor; compact on device to cut file size.</param>
        public JsonSaveSerializer(bool prettyPrint = false) => _prettyPrint = prettyPrint;

        /// <inheritdoc />
        public string Serialize<TModel>(TModel model) where TModel : class
            => JsonUtility.ToJson(model, _prettyPrint);

        /// <inheritdoc />
        public bool TryDeserialize<TModel>(string payload, out TModel model) where TModel : class
        {
            model = null;

            if (string.IsNullOrWhiteSpace(payload))
            {
                return false;
            }

            try
            {
                model = JsonUtility.FromJson<TModel>(payload);
                return model != null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[JsonSaveSerializer] Failed to parse save payload: {exception.Message}");
                return false;
            }
        }
    }
}
