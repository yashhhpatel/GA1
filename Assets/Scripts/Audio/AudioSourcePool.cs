using System.Collections.Generic;
using UnityEngine;

namespace PuzzleGame.Audio
{
    /// <summary>
    /// A fixed set of AudioSources reused for one-shot playback.
    /// <para>
    /// <c>AudioSource.PlayClipAtPoint</c> creates and destroys a GameObject per sound, which is a
    /// guaranteed GC spike in a match-3 cascade. This pool caps the number of concurrent voices instead —
    /// a hard bound on both allocation and the mixer's CPU cost, which matters on low-end Android.
    /// </para>
    /// </summary>
    public sealed class AudioSourcePool
    {
        private readonly List<AudioSource> _sources;
        private int _nextIndex;

        /// <param name="parent">Transform the sources are parented to.</param>
        /// <param name="size">Maximum simultaneous voices.</param>
        /// <param name="outputGroup">Mixer group every source routes through.</param>
        public AudioSourcePool(Transform parent, int size, UnityEngine.Audio.AudioMixerGroup outputGroup)
        {
            _sources = new List<AudioSource>(size);

            for (int i = 0; i < size; i++)
            {
                var host = new GameObject($"SfxSource_{i}");
                host.transform.SetParent(parent, false);

                var source = host.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                // 2D playback: a portrait puzzle board has no meaningful spatial audio, and forcing
                // spatialBlend to 0 avoids per-source panning work.
                source.spatialBlend = 0f;
                source.outputAudioMixerGroup = outputGroup;

                _sources.Add(source);
            }
        }

        /// <summary>
        /// Plays a clip on the next free source. When every voice is busy, the oldest is stolen —
        /// dropping the sound entirely is more noticeable to a player than cutting one short.
        /// </summary>
        public void Play(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || _sources.Count == 0)
            {
                return;
            }

            AudioSource source = FindFreeSource();
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.Play();
        }

        /// <summary>Stops every voice. Used on scene transitions so sounds do not bleed across screens.</summary>
        public void StopAll()
        {
            for (int i = 0; i < _sources.Count; i++)
            {
                _sources[i].Stop();
            }
        }

        private AudioSource FindFreeSource()
        {
            for (int i = 0; i < _sources.Count; i++)
            {
                if (!_sources[i].isPlaying)
                {
                    return _sources[i];
                }
            }

            AudioSource stolen = _sources[_nextIndex];
            _nextIndex = (_nextIndex + 1) % _sources.Count;
            return stolen;
        }
    }
}
