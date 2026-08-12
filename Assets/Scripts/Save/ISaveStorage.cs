using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using PuzzleGame.Utilities;

namespace PuzzleGame.Save
{
    /// <summary>
    /// Where the serialized payload physically lives. Implementations must be safe to call from a
    /// background thread — they never touch the Unity API.
    /// </summary>
    public interface ISaveStorage
    {
        /// <summary>True when a save already exists.</summary>
        bool Exists();

        /// <summary>Reads the payload, or returns <c>null</c> when absent or unreadable.</summary>
        Task<string> ReadAsync();

        /// <summary>Writes the payload. Returns false on failure rather than throwing into the game loop.</summary>
        Task<bool> WriteAsync(string payload);

        /// <summary>Removes the save and any backup. Used by "reset progress".</summary>
        void Delete();
    }

    /// <summary>
    /// File-backed storage under <c>Application.persistentDataPath</c> — the offline-first default and
    /// the only location that survives app updates on both Android and iOS.
    /// <para>
    /// <b>Crash safety:</b> writes go to a temporary file, which is flushed and only then swapped over the
    /// real save, with the previous file kept as a <c>.bak</c>. A process kill mid-write (very common on
    /// Android, where the OS can terminate a backgrounded app at any moment) therefore leaves either the
    /// old save or the new one intact — never a truncated file.
    /// </para>
    /// </summary>
    public sealed class FileSaveStorage : ISaveStorage
    {
        private readonly string _savePath;
        private readonly string _tempPath;
        private readonly string _backupPath;

        /// <param name="directory">Usually <c>Application.persistentDataPath</c>, captured on the main thread.</param>
        /// <param name="fileName">File name including extension.</param>
        public FileSaveStorage(string directory, string fileName)
        {
            _savePath = Path.Combine(directory, fileName);
            _tempPath = _savePath + ".tmp";
            _backupPath = _savePath + ".bak";
        }

        /// <summary>Absolute path of the save file, surfaced for debug UI and bug reports.</summary>
        public string SavePath => _savePath;

        /// <inheritdoc />
        public bool Exists() => File.Exists(_savePath) || File.Exists(_backupPath);

        /// <inheritdoc />
        public async Task<string> ReadAsync()
        {
            string payload = await ReadFileAsync(_savePath);
            if (payload != null)
            {
                return payload;
            }

            // The primary file is missing or unreadable — fall back to the last known-good copy.
            payload = await ReadFileAsync(_backupPath);
            if (payload != null)
            {
                GameLog.Warning(GameLog.Category.Save, "Primary save was unreadable; recovered from backup.");
            }

            return payload;
        }

        /// <inheritdoc />
        public async Task<bool> WriteAsync(string payload)
        {
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(payload);

                await using (var stream = new FileStream(
                                 _tempPath, FileMode.Create, FileAccess.Write, FileShare.None,
                                 bufferSize: 4096, useAsync: true))
                {
                    await stream.WriteAsync(bytes, 0, bytes.Length);
                    await stream.FlushAsync();
                }

                if (File.Exists(_savePath))
                {
                    // Replace keeps the old contents as the backup in a single atomic operation.
                    File.Replace(_tempPath, _savePath, _backupPath, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(_tempPath, _savePath);
                }

                return true;
            }
            catch (Exception exception)
            {
                GameLog.Error(GameLog.Category.Save, $"Write failed: {exception.Message}");
                TryDelete(_tempPath);
                return false;
            }
        }

        /// <inheritdoc />
        public void Delete()
        {
            TryDelete(_savePath);
            TryDelete(_backupPath);
            TryDelete(_tempPath);
        }

        private static async Task<string> ReadFileAsync(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                using var reader = new StreamReader(path, Encoding.UTF8);
                return await reader.ReadToEndAsync();
            }
            catch (Exception exception)
            {
                GameLog.Warning(GameLog.Category.Save, $"Read failed for '{path}': {exception.Message}");
                return null;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception exception)
            {
                GameLog.Warning(GameLog.Category.Save, $"Delete failed for '{path}': {exception.Message}");
            }
        }
    }
}
