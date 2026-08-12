using System;
using System.Collections.Generic;
using PuzzleGame.Core.Services;
using UnityEngine;
using UnityEngine.Audio;

namespace PuzzleGame.Data.Config
{
    /// <summary>A named clip, looked up by key so calling code never holds a direct asset reference.</summary>
    [Serializable]
    public sealed class AudioEntry
    {
        [SerializeField]
        [Tooltip("Stable lookup key used by IAudioService. Keep these in a constants class, not typed inline.")]
        private string key;

        [SerializeField]
        private AudioClip clip;

        [SerializeField]
        [Range(0f, 1f)]
        private float volume = 1f;

        [SerializeField]
        [Tooltip("Random pitch spread applied on playback, to stop repeated SFX sounding mechanical.")]
        [Range(0f, 0.5f)]
        private float pitchVariance = 0.05f;

        public string Key => key;
        public AudioClip Clip => clip;
        public float Volume => volume;
        public float PitchVariance => pitchVariance;
    }

    /// <summary>
    /// The audio bank plus mixer wiring. One asset holds every clip the game can play, which keeps the
    /// audio service free of hard-coded asset references and makes the whole soundscape reviewable in
    /// a single Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioConfig", menuName = "PuzzleGame/Config/Audio Config", order = 1)]
    public sealed class AudioConfig : ScriptableObject
    {
        [Header("Mixer")]
        [SerializeField]
        private AudioMixer mixer;

        [SerializeField]
        [Tooltip("Exposed mixer parameter names, in the same order as the AudioChannel enum: " +
                 "Master, Music, Sfx, Ui.")]
        private string[] exposedVolumeParameters =
        {
            "MasterVolume", "MusicVolume", "SfxVolume", "UiVolume"
        };

        [Header("Banks")]
        [SerializeField]
        private List<AudioEntry> musicEntries = new();

        [SerializeField]
        private List<AudioEntry> sfxEntries = new();

        [Header("Pooling")]
        [SerializeField]
        [Tooltip("Number of AudioSources prewarmed for one-shot SFX. Overlapping sounds beyond this are dropped.")]
        [Range(2, 32)]
        private int sfxSourcePoolSize = 8;

        [SerializeField]
        [Tooltip("Volume in dB the mixer is set to when a channel is muted.")]
        private float mutedDecibels = -80f;

        public AudioMixer Mixer => mixer;
        public IReadOnlyList<AudioEntry> MusicEntries => musicEntries;
        public IReadOnlyList<AudioEntry> SfxEntries => sfxEntries;
        public int SfxSourcePoolSize => sfxSourcePoolSize;
        public float MutedDecibels => mutedDecibels;

        /// <summary>Returns the exposed mixer parameter backing <paramref name="channel"/>.</summary>
        public string GetVolumeParameter(AudioChannel channel)
        {
            int index = (int)channel;
            return index >= 0 && index < exposedVolumeParameters.Length
                ? exposedVolumeParameters[index]
                : string.Empty;
        }

        /// <summary>Finds a music entry by key, or <c>null</c>.</summary>
        public AudioEntry FindMusic(string key) => Find(musicEntries, key);

        /// <summary>Finds an SFX entry by key, or <c>null</c>.</summary>
        public AudioEntry FindSfx(string key) => Find(sfxEntries, key);

        private static AudioEntry Find(List<AudioEntry> entries, string key)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (string.Equals(entries[i].Key, key, StringComparison.Ordinal))
                {
                    return entries[i];
                }
            }

            return null;
        }
    }
}
