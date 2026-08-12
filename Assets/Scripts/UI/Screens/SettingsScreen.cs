using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using PuzzleGame.Data.Models;

namespace PuzzleGame.UI.Screens
{
    /// <summary>
    /// Options screen. Reachable from both the main menu and the pause modal, which is exactly why it is
    /// pushed onto the navigation stack rather than owned by either parent.
    /// <para>
    /// Every control writes through the owning service (audio volumes through <see cref="IAudioService"/>,
    /// accessibility flags through the save model) rather than mutating state directly, so the screen
    /// holds no settings state of its own and cannot drift out of sync with what is persisted.
    /// </para>
    /// </summary>
    public sealed class SettingsScreen : GameScreenBase
    {
        private ISaveService<SaveGameData> _saveService;

        private ISaveService<SaveGameData> Save => _saveService ??= ServiceLocator.Get<ISaveService<SaveGameData>>();

        /// <summary>Hooked to the master volume slider's OnValueChanged.</summary>
        public void OnMasterVolumeChanged(float value) => Audio.SetVolume(AudioChannel.Master, value);

        /// <summary>Hooked to the music volume slider's OnValueChanged.</summary>
        public void OnMusicVolumeChanged(float value) => Audio.SetVolume(AudioChannel.Music, value);

        /// <summary>Hooked to the SFX volume slider's OnValueChanged.</summary>
        public void OnSfxVolumeChanged(float value) => Audio.SetVolume(AudioChannel.Sfx, value);

        /// <summary>Hooked to the haptics toggle.</summary>
        public void OnHapticsToggled(bool isOn)
        {
            Save.Data.Settings.HapticsEnabled = isOn;
            Save.MarkDirty();
        }

        /// <summary>Hooked to the reduced-motion accessibility toggle.</summary>
        public void OnReducedMotionToggled(bool isOn)
        {
            Save.Data.Settings.ReducedMotion = isOn;
            Save.MarkDirty();
        }

        /// <summary>
        /// Hooked to the Reset Progress button. The button itself should sit behind a confirmation
        /// dialog. This method performs the deletion unconditionally.
        /// </summary>
        public void OnResetProgressConfirmed() => _ = Save.DeleteAsync();

        /// <summary>Hooked to the Back button.</summary>
        public void OnBackPressed() => _ = GoBackAsync();

        /// <inheritdoc />
        public override bool HandleBackRequest()
        {
            _ = GoBackAsync();
            return true;
        }

        private async UnityEngine.Awaitable GoBackAsync()
        {
            // Settings sits on top of whatever pushed it, so returning is a stack pop rather than a
            // hard-coded jump back to a specific screen.
            await ServiceLocator.Get<IUIService>().HideScreenAsync(ScreenId.Settings);

            GameFlow.ChangeState(GameFlow.IsPaused ? GameState.Paused : GameState.MainMenu);
        }

        /// <inheritdoc />
        protected override void OnBeforeShow()
        {
            // Reading current values here, rather than caching them, is what keeps the sliders correct
            // when the screen is reopened after a change made elsewhere.
            SettingsData settings = Save.Data.Settings;
            RefreshControls(settings);
        }

        /// <summary>
        /// Override point for the concrete UI binding. Left empty here so the architecture module does
        /// not commit to a specific widget toolkit.
        /// </summary>
        private void RefreshControls(SettingsData settings)
        {
            // Wire sliders/toggles to `settings` values here when the settings UI prefab is authored.
        }
    }
}
