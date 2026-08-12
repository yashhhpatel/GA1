using PuzzleGame.Audio;
using PuzzleGame.Core.DI;
using PuzzleGame.Core.Events;
using PuzzleGame.Core.Services;
using PuzzleGame.Data.Config;
using PuzzleGame.Data.Models;
using PuzzleGame.Utilities;
using UnityEngine;
using UnityEngine.Audio;

namespace PuzzleGame.Managers
{
    /// <summary>
    /// Music, SFX and mixer volume control.
    /// <para>
    /// Two music sources exist so a track change can crossfade rather than cut, which is the difference
    /// between a menu-to-gameplay transition feeling polished or abrupt. One-shot SFX come from a fixed
    /// voice pool so a cascade of matches cannot allocate.
    /// </para>
    /// <para>
    /// Volume is the one piece of state this manager both owns and persists: it reads the player's
    /// settings from the save on initialize and writes back through <see cref="ISaveService"/> on change,
    /// so the mixer and the save file can never disagree.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioManager : MonoBehaviour, IAudioService, IInitializable, IDisposableService
    {
        [SerializeField]
        [Tooltip("Seconds of crossfade applied when PlayMusic is called with a fade duration of 0.")]
        private float defaultCrossfadeSeconds = 0.5f;

        private AudioConfig _config;
        private ISaveService<SaveGameData> _saveService;

        private AudioSource _musicSourceA;
        private AudioSource _musicSourceB;
        private bool _isSourceAActive;
        private AudioSourcePool _sfxPool;

        private readonly float[] _channelVolumes = { 1f, 0.7f, 1f, 1f };
        private readonly bool[] _channelMuted = new bool[4];

        /// <summary>Injected by the installer before initialization.</summary>
        public void Construct(AudioConfig config, ISaveService<SaveGameData> saveService)
        {
            _config = config;
            _saveService = saveService;
        }

        /// <inheritdoc />
        public void Initialize()
        {
            if (_config == null)
            {
                GameLog.Error(GameLog.Category.Audio, "AudioManager has no AudioConfig. Check AudioInstaller.");
                return;
            }

            CreateSources();
            RestoreVolumesFromSave();
            GameLog.Info(GameLog.Category.Audio, "Audio service ready.");
        }

        private void CreateSources()
        {
            AudioMixerGroup musicGroup = FindGroup("Music");
            AudioMixerGroup sfxGroup = FindGroup("Sfx");

            _musicSourceA = CreateMusicSource("MusicSourceA", musicGroup);
            _musicSourceB = CreateMusicSource("MusicSourceB", musicGroup);
            _isSourceAActive = true;

            _sfxPool = new AudioSourcePool(transform, _config.SfxSourcePoolSize, sfxGroup);
        }

        private AudioSource CreateMusicSource(string sourceName, AudioMixerGroup group)
        {
            var host = new GameObject(sourceName);
            host.transform.SetParent(transform, false);

            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.outputAudioMixerGroup = group;
            return source;
        }

        private AudioMixerGroup FindGroup(string groupName)
        {
            if (_config.Mixer == null)
            {
                return null;
            }

            AudioMixerGroup[] groups = _config.Mixer.FindMatchingGroups(groupName);
            return groups is { Length: > 0 } ? groups[0] : null;
        }

        private void RestoreVolumesFromSave()
        {
            if (_saveService?.Data == null)
            {
                return;
            }

            SettingsData settings = _saveService.Data.Settings;
            ApplyVolume(AudioChannel.Master, settings.MasterVolume);
            ApplyVolume(AudioChannel.Music, settings.MusicVolume);
            ApplyVolume(AudioChannel.Sfx, settings.SfxVolume);
            ApplyVolume(AudioChannel.Ui, settings.UiVolume);
        }

        /// <inheritdoc />
        public void PlayMusic(string clipKey, float fadeSeconds = 0.5f)
        {
            AudioEntry entry = _config != null ? _config.FindMusic(clipKey) : null;
            if (entry?.Clip == null)
            {
                GameLog.Warning(GameLog.Category.Audio, $"No music registered for key '{clipKey}'.");
                return;
            }

            AudioSource incoming = _isSourceAActive ? _musicSourceB : _musicSourceA;
            AudioSource outgoing = _isSourceAActive ? _musicSourceA : _musicSourceB;

            if (outgoing.isPlaying && outgoing.clip == entry.Clip)
            {
                return;
            }

            incoming.clip = entry.Clip;
            incoming.Play();
            _isSourceAActive = !_isSourceAActive;

            _ = CrossfadeAsync(incoming, outgoing, entry.Volume, fadeSeconds <= 0f ? defaultCrossfadeSeconds : fadeSeconds);
        }

        /// <inheritdoc />
        public void StopMusic(float fadeSeconds = 0.5f)
        {
            AudioSource active = _isSourceAActive ? _musicSourceA : _musicSourceB;
            _ = CrossfadeAsync(null, active, 0f, fadeSeconds <= 0f ? defaultCrossfadeSeconds : fadeSeconds);
        }

        private static async Awaitable CrossfadeAsync(AudioSource incoming, AudioSource outgoing, float targetVolume, float duration)
        {
            float elapsed = 0f;
            float outgoingStart = outgoing != null ? outgoing.volume : 0f;

            while (elapsed < duration)
            {
                // Unscaled time: music must keep fading while the game is paused with timeScale at 0.
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                if (incoming != null)
                {
                    incoming.volume = Mathf.Lerp(0f, targetVolume, t);
                }

                if (outgoing != null)
                {
                    outgoing.volume = Mathf.Lerp(outgoingStart, 0f, t);
                }

                await Awaitable.NextFrameAsync();
            }

            if (incoming != null)
            {
                incoming.volume = targetVolume;
            }

            if (outgoing != null)
            {
                outgoing.volume = 0f;
                outgoing.Stop();
            }
        }

        /// <inheritdoc />
        public void PlaySfx(string clipKey, float volumeScale = 1f)
        {
            AudioEntry entry = _config != null ? _config.FindSfx(clipKey) : null;
            if (entry?.Clip == null)
            {
                GameLog.Warning(GameLog.Category.Audio, $"No SFX registered for key '{clipKey}'.");
                return;
            }

            float pitch = 1f + Random.Range(-entry.PitchVariance, entry.PitchVariance);
            _sfxPool?.Play(entry.Clip, entry.Volume * volumeScale, pitch);
        }

        /// <inheritdoc />
        public void SetVolume(AudioChannel channel, float linearVolume)
        {
            ApplyVolume(channel, linearVolume);
            PersistVolume(channel, _channelVolumes[(int)channel]);
            EventBus.Publish(new AudioSettingsChangedEvent(channel, _channelVolumes[(int)channel]));
        }

        /// <inheritdoc />
        public float GetVolume(AudioChannel channel) => _channelVolumes[(int)channel];

        /// <inheritdoc />
        public void SetMuted(AudioChannel channel, bool isMuted)
        {
            _channelMuted[(int)channel] = isMuted;
            PushToMixer(channel);
        }

        private void ApplyVolume(AudioChannel channel, float linearVolume)
        {
            _channelVolumes[(int)channel] = Mathf.Clamp01(linearVolume);
            PushToMixer(channel);
        }

        private void PushToMixer(AudioChannel channel)
        {
            if (_config?.Mixer == null)
            {
                return;
            }

            string parameter = _config.GetVolumeParameter(channel);
            if (string.IsNullOrEmpty(parameter))
            {
                return;
            }

            float decibels = _channelMuted[(int)channel]
                ? _config.MutedDecibels
                : VolumeConversion.LinearToDecibels(_channelVolumes[(int)channel]);

            _config.Mixer.SetFloat(parameter, decibels);
        }

        private void PersistVolume(AudioChannel channel, float linearVolume)
        {
            if (_saveService?.Data == null)
            {
                return;
            }

            SettingsData settings = _saveService.Data.Settings;
            switch (channel)
            {
                case AudioChannel.Master: settings.MasterVolume = linearVolume; break;
                case AudioChannel.Music: settings.MusicVolume = linearVolume; break;
                case AudioChannel.Sfx: settings.SfxVolume = linearVolume; break;
                case AudioChannel.Ui: settings.UiVolume = linearVolume; break;
            }

            _saveService.MarkDirty();
        }

        /// <inheritdoc />
        public void DisposeService() => _sfxPool?.StopAll();
    }
}
