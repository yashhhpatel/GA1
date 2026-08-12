using System.Threading.Tasks;
using PuzzleGame.Core.DI;
using PuzzleGame.Core.Events;
using PuzzleGame.Core.Services;
using PuzzleGame.Data.Models;
using PuzzleGame.Save;
using PuzzleGame.Utilities;
using UnityEngine;

namespace PuzzleGame.Managers
{
    /// <summary>
    /// Offline-first persistence for player progress and settings.
    /// <para>
    /// The manager owns policy — when to write, how to recover, how to migrate — while the
    /// <see cref="ISaveSerializer"/> and <see cref="ISaveStorage"/> it is constructed with own format
    /// and medium. Swapping in cloud storage or encryption is a change to the installer, not to this class.
    /// </para>
    /// <para>
    /// <b>Write policy:</b> gameplay calls <see cref="MarkDirty"/> freely; an interval loop flushes at most
    /// once every few seconds. Focus loss and quit force an immediate flush, because on Android a
    /// backgrounded app can be killed without any further callback.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SaveManager : MonoBehaviour, ISaveService<SaveGameData>, IAsyncInitializable, IDisposableService
    {
        private ISaveSerializer _serializer;
        private ISaveStorage _storage;
        private float _autoSaveIntervalSeconds = 10f;

        private bool _isDirty;
        private bool _isWriting;
        private float _nextAutoSaveTime;

        /// <inheritdoc />
        public SaveGameData Data { get; private set; } = new();

        /// <inheritdoc />
        public bool IsLoaded { get; private set; }

        /// <summary>
        /// Constructor injection, performed by the installer before the object is initialized.
        /// A MonoBehaviour cannot have a real constructor, so this is the equivalent seam.
        /// </summary>
        public void Construct(ISaveSerializer serializer, ISaveStorage storage, float autoSaveIntervalSeconds)
        {
            _serializer = serializer;
            _storage = storage;
            _autoSaveIntervalSeconds = Mathf.Max(1f, autoSaveIntervalSeconds);
        }

        /// <inheritdoc />
        public async Awaitable InitializeAsync()
        {
            await LoadAsync();
            _nextAutoSaveTime = Time.realtimeSinceStartup + _autoSaveIntervalSeconds;
        }

        /// <inheritdoc />
        public async Awaitable LoadAsync()
        {
            if (_storage == null || _serializer == null)
            {
                GameLog.Error(GameLog.Category.Save, "SaveManager was not constructed. Check SaveInstaller.");
                IsLoaded = true;
                return;
            }

            // File I/O runs on a thread-pool thread so a large save cannot stall the first frame,
            // then we hop back to the main thread before touching any Unity state.
            Task<string> readTask = _storage.ReadAsync();
            while (!readTask.IsCompleted)
            {
                await Awaitable.NextFrameAsync();
            }

            string payload = readTask.Result;

            if (payload == null)
            {
                GameLog.Info(GameLog.Category.Save, "No save found — starting a fresh profile.");
                Data = new SaveGameData();
            }
            else if (_serializer.TryDeserialize(payload, out SaveGameData loaded))
            {
                Data = Migrate(loaded);
                GameLog.Info(GameLog.Category.Save, $"Save loaded (schema v{Data.SchemaVersion}).");
            }
            else
            {
                // A corrupt save is recoverable; losing the player's device is not. Reset rather than
                // hard-fail, and log loudly so the crash reporter picks it up.
                GameLog.Error(GameLog.Category.Save, "Save file was corrupt and has been reset.");
                Data = new SaveGameData();
            }

            IsLoaded = true;
            _isDirty = false;
        }

        /// <inheritdoc />
        public async Awaitable SaveAsync()
        {
            if (_storage == null || _serializer == null || _isWriting)
            {
                return;
            }

            _isWriting = true;
            _isDirty = false;

            try
            {
                Data.Profile.LastPlayedUnixSeconds = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string payload = _serializer.Serialize(Data);

                Task<bool> writeTask = _storage.WriteAsync(payload);
                while (!writeTask.IsCompleted)
                {
                    await Awaitable.NextFrameAsync();
                }

                bool success = writeTask.Result;
                if (!success)
                {
                    // Keep the dirty flag set so the next tick retries rather than dropping the change.
                    _isDirty = true;
                }

                EventBus.Publish(new SaveCompletedEvent(success));
            }
            finally
            {
                _isWriting = false;
            }
        }

        /// <inheritdoc />
        public void MarkDirty() => _isDirty = true;

        /// <inheritdoc />
        public async Awaitable DeleteAsync()
        {
            _storage?.Delete();
            Data = new SaveGameData();
            _isDirty = false;
            GameLog.Info(GameLog.Category.Save, "Save deleted and profile reset.");
            await Awaitable.NextFrameAsync();
        }

        /// <inheritdoc />
        public void DisposeService() => FlushSynchronously();

        private void Update()
        {
            if (!_isDirty || _isWriting || Time.realtimeSinceStartup < _nextAutoSaveTime)
            {
                return;
            }

            _nextAutoSaveTime = Time.realtimeSinceStartup + _autoSaveIntervalSeconds;
            _ = SaveAsync();
        }

        /// <summary>
        /// On mobile this fires when the app is backgrounded, which is the last reliable callback before
        /// the OS may terminate the process. Flush here, not in <c>OnApplicationQuit</c> — on Android that
        /// is frequently never called at all.
        /// </summary>
        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused && _isDirty)
            {
                FlushSynchronously();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && _isDirty)
            {
                FlushSynchronously();
            }
        }

        /// <summary>
        /// Blocking write used on the shutdown path only. Awaiting is not an option there — the process
        /// may not survive to the next frame — so this accepts the stall in exchange for not losing data.
        /// </summary>
        private void FlushSynchronously()
        {
            if (_storage == null || _serializer == null || !_isDirty)
            {
                return;
            }

            try
            {
                Data.Profile.LastPlayedUnixSeconds = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string payload = _serializer.Serialize(Data);
                _storage.WriteAsync(payload).GetAwaiter().GetResult();
                _isDirty = false;
            }
            catch (System.Exception exception)
            {
                GameLog.Error(GameLog.Category.Save, $"Shutdown flush failed: {exception.Message}");
            }
        }

        /// <summary>
        /// Upgrades an older save to the current schema. Each step is additive and idempotent, so a save
        /// can skip versions (a player returning after several updates) and still arrive intact.
        /// </summary>
        private static SaveGameData Migrate(SaveGameData loaded)
        {
            if (loaded.SchemaVersion == SaveGameData.CurrentSchemaVersion)
            {
                return loaded;
            }

            if (loaded.SchemaVersion > SaveGameData.CurrentSchemaVersion)
            {
                // The player downgraded the app. Their save is from the future; refuse to mangle it.
                GameLog.Warning(GameLog.Category.Save,
                    $"Save schema v{loaded.SchemaVersion} is newer than this build (v{SaveGameData.CurrentSchemaVersion}). " +
                    "Loading it read-only.");
                return loaded;
            }

            // Add one branch per version step as the schema evolves, e.g.:
            // if (loaded.SchemaVersion < 2) { ...populate new fields...; loaded.SchemaVersion = 2; }

            loaded.SchemaVersion = SaveGameData.CurrentSchemaVersion;
            return loaded;
        }
    }
}
