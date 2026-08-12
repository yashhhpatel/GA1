using System;
using PuzzleGame.Core.DI;
using UnityEngine;

namespace PuzzleGame.Core.Services
{
    /// <summary>
    /// Owns the application-level state machine and the coarse game flow (start level, pause, quit to menu).
    /// Everything that wants to change "what the game is doing" goes through this contract.
    /// </summary>
    public interface IGameFlowService : IGameService
    {
        /// <summary>The state the application is currently in.</summary>
        GameState CurrentState { get; }

        /// <summary>True while the game is paused, whether by the player or by an OS focus loss.</summary>
        bool IsPaused { get; }

        /// <summary>Requests a transition to <paramref name="state"/>. Invalid transitions are rejected and logged.</summary>
        void ChangeState(GameState state);

        /// <summary>Loads and starts the level at <paramref name="levelIndex"/>, transitioning through Loading.</summary>
        Awaitable StartLevelAsync(int levelIndex);

        /// <summary>Restarts the level currently being played.</summary>
        Awaitable RestartLevelAsync();

        /// <summary>Advances to the next level in the campaign, or returns to level selection when finished.</summary>
        Awaitable LoadNextLevelAsync();

        /// <summary>Abandons the current level and returns to the main menu.</summary>
        Awaitable QuitToMenuAsync();

        /// <summary>Loads the level-selection scene and enters the matching state.</summary>
        Awaitable GoToLevelSelectionAsync();

        /// <summary>Pauses or resumes gameplay and publishes <c>GamePausedEvent</c>.</summary>
        void SetPaused(bool isPaused);
    }

    /// <summary>
    /// Asynchronous, additive-capable scene loading with a single choke point for the loading screen.
    /// Nothing outside this service is allowed to call <c>UnityEngine.SceneManagement</c> directly.
    /// </summary>
    public interface ISceneService : IGameService
    {
        /// <summary>The scene currently marked active (excluding the persistent Bootstrap scene).</summary>
        SceneId ActiveScene { get; }

        /// <summary>True while a transition is in flight. Guard your UI buttons with this.</summary>
        bool IsLoading { get; }

        /// <summary>
        /// Unloads the current scene and loads <paramref name="scene"/> with a loading screen in between.
        /// Progress is broadcast on the event bus.
        /// </summary>
        Awaitable LoadSceneAsync(SceneId scene);

        /// <summary>Loads <paramref name="scene"/> additively without tearing down the current one.</summary>
        Awaitable LoadSceneAdditiveAsync(SceneId scene);

        /// <summary>Unloads an additively loaded scene.</summary>
        Awaitable UnloadSceneAsync(SceneId scene);
    }

    /// <summary>
    /// Presents and dismisses screens. Implemented as a stack so "back" behaviour and the Android
    /// hardware back button have one consistent definition.
    /// </summary>
    public interface IUIService : IGameService
    {
        /// <summary>The screen currently on top of the navigation stack.</summary>
        ScreenId CurrentScreen { get; }

        /// <summary>Pushes a screen onto the stack, hiding but not destroying the one below it.</summary>
        Awaitable ShowScreenAsync(ScreenId screen);

        /// <summary>Pops the top screen and re-shows the one beneath it.</summary>
        Awaitable HideScreenAsync(ScreenId screen);

        /// <summary>Pops the top screen. Returns false when the stack is already empty.</summary>
        Awaitable<bool> GoBackAsync();

        /// <summary>Shows the blocking loading overlay. Reference counted — pair every show with a hide.</summary>
        void ShowLoadingOverlay();

        /// <summary>Hides the blocking loading overlay.</summary>
        void HideLoadingOverlay();

        /// <summary>
        /// Shows the loading overlay and returns once it has finished fading in — i.e. once the screen is
        /// genuinely covered.
        /// <para>
        /// Scene loading must await this rather than the synchronous version. Swapping scenes while the
        /// cover is still translucent shows the player the old scene being torn down, which is the exact
        /// flicker the overlay exists to hide.
        /// </para>
        /// </summary>
        Awaitable ShowLoadingOverlayAsync();

        /// <summary>Fades the loading overlay out and returns once it is fully hidden.</summary>
        Awaitable HideLoadingOverlayAsync();

        /// <summary>Drives the loading overlay's progress bar. <paramref name="progress"/> is 0..1.</summary>
        void SetLoadingProgress(float progress);
    }

    /// <summary>
    /// Offline-first persistence. Writes are atomic (temp file plus replace) so a mid-write process kill
    /// on mobile can never leave a corrupt save behind.
    /// </summary>
    public interface ISaveService : IGameService
    {
        /// <summary>True once the save file has been read (or created) during bootstrap.</summary>
        bool IsLoaded { get; }

        /// <summary>Reads the save file from disk, falling back to a fresh profile when absent or corrupt.</summary>
        Awaitable LoadAsync();

        /// <summary>Writes the in-memory save to disk. Safe to call frequently; writes are debounced.</summary>
        Awaitable SaveAsync();

        /// <summary>Marks the save as changed so the autosave loop will flush it.</summary>
        void MarkDirty();

        /// <summary>Deletes the save file and resets to a fresh profile. Used by "reset progress" in settings.</summary>
        Awaitable DeleteAsync();
    }

    /// <summary>
    /// Typed access to the persisted model. Core deliberately does not know what <typeparamref name="TModel"/>
    /// looks like — the save format lives in the Data assembly, and only the assemblies that actually read
    /// player data take a dependency on it.
    /// </summary>
    /// <typeparam name="TModel">The serializable root of the save file.</typeparam>
    public interface ISaveService<out TModel> : ISaveService where TModel : class
    {
        /// <summary>
        /// The in-memory save. Mutate it, then call <see cref="ISaveService.MarkDirty"/> so the autosave
        /// loop flushes the change.
        /// </summary>
        TModel Data { get; }
    }

    /// <summary>
    /// Playback for music, one-shot SFX and UI sounds, backed by an AudioMixer and a pooled source set.
    /// </summary>
    public interface IAudioService : IGameService
    {
        /// <summary>Crossfades the background music to <paramref name="clipKey"/>.</summary>
        void PlayMusic(string clipKey, float fadeSeconds = 0.5f);

        /// <summary>Fades out and stops the background music.</summary>
        void StopMusic(float fadeSeconds = 0.5f);

        /// <summary>Plays a one-shot sound effect from the pool. No-op when the key is unknown.</summary>
        void PlaySfx(string clipKey, float volumeScale = 1f);

        /// <summary>Sets a mixer channel's volume in linear 0..1 space and persists it.</summary>
        void SetVolume(AudioChannel channel, float linearVolume);

        /// <summary>Reads a mixer channel's current linear 0..1 volume.</summary>
        float GetVolume(AudioChannel channel);

        /// <summary>Mutes or unmutes a channel without losing its volume setting.</summary>
        void SetMuted(AudioChannel channel, bool isMuted);
    }

    /// <summary>
    /// Owns the level catalogue and the player's progression through it. Pure data and rules — it never
    /// spawns gameplay objects; that is the gameplay assembly's job.
    /// </summary>
    public interface ILevelService : IGameService
    {
        /// <summary>The level the player is currently on, or <c>null</c> outside gameplay.</summary>
        ILevelDefinition CurrentLevel { get; }

        /// <summary>Total number of levels in the campaign.</summary>
        int LevelCount { get; }

        /// <summary>Highest level index the player has unlocked.</summary>
        int HighestUnlockedIndex { get; }

        /// <summary>Returns the definition for <paramref name="levelIndex"/>, or <c>null</c> when out of range.</summary>
        ILevelDefinition GetLevel(int levelIndex);

        /// <summary>Returns the lock/unlock/complete status of a level for the current save.</summary>
        LevelStatus GetStatus(int levelIndex);

        /// <summary>Stars earned on a level, 0..3.</summary>
        int GetStars(int levelIndex);

        /// <summary>Selects a level as current so gameplay can read it after the scene loads.</summary>
        void SetCurrentLevel(int levelIndex);

        /// <summary>Records a win, unlocks the next level and marks the save dirty.</summary>
        void RecordCompletion(int levelIndex, int stars, float durationSeconds);
    }

    /// <summary>
    /// Abstracts touch, mouse and editor input behind gameplay-meaningful signals, so the gameplay
    /// assembly never talks to the Input System directly and can be driven by a fake in tests.
    /// </summary>
    public interface IInputService : IGameService
    {
        /// <summary>True when input is being forwarded to gameplay. The UI layer disables this during transitions.</summary>
        bool IsEnabled { get; set; }

        /// <summary>Fired on touch/click down, with the position in screen space.</summary>
        event Action<Vector2> Pressed;

        /// <summary>Fired every frame the pointer moves while held, with the position in screen space.</summary>
        event Action<Vector2> Dragged;

        /// <summary>Fired on touch/click up, with the position in screen space.</summary>
        event Action<Vector2> Released;

        /// <summary>Fired when the Android hardware back button or the Escape key is pressed.</summary>
        event Action BackRequested;
    }

    /// <summary>
    /// Spawns pooled visual effects. Kept behind an interface so effects can be stripped on low-end
    /// devices by registering a no-op implementation instead of branching at every call site.
    /// </summary>
    public interface IEffectsService : IGameService
    {
        /// <summary>Plays a pooled particle effect at a world position.</summary>
        void PlayEffect(string effectKey, Vector3 worldPosition);

        /// <summary>Triggers device haptics if the platform and the player's settings allow it.</summary>
        void PlayHaptic(float intensity = 1f);
    }

    /// <summary>
    /// Camera framing for a portrait board that must fit varying aspect ratios and notch cut-outs.
    /// </summary>
    public interface ICameraService : IGameService
    {
        /// <summary>The camera currently rendering gameplay.</summary>
        Camera GameplayCamera { get; }

        /// <summary>Adjusts orthographic size so a board of the given world size fits the safe area.</summary>
        void FrameBoard(Vector2 boardWorldSize, float paddingWorldUnits = 0.5f);

        /// <summary>Runs a short, non-blocking screen shake. Amplitude is in world units.</summary>
        void Shake(float amplitude, float durationSeconds);
    }
}
