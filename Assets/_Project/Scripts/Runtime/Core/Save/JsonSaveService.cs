using System;
using System.IO;
using System.Text;
using UnityEngine;
using WhereAreU.Core.Common;

namespace WhereAreU.Core.Save
{
    /// <summary>
    /// Plain C# JSON file persistence service using atomic temp-file writes, <c>.bak</c> rollback,
    /// and automatic <see cref="IVersionedSaveData.Migrate"/> execution on load.
    /// </summary>
    public sealed class JsonSaveService : ISaveService
    {
        private readonly string _rootDirectory;

        /// <summary>
        /// Creates a JSON save service storing slot files directly under <paramref name="rootDirectory"/>.
        /// </summary>
        public JsonSaveService(string rootDirectory)
        {
            if (string.IsNullOrWhiteSpace(rootDirectory))
            {
                throw new ArgumentException("Save root directory must be non-empty.", nameof(rootDirectory));
            }

            _rootDirectory = rootDirectory;
        }

        /// <inheritdoc />
        public void Save<T>(string slot, T data) where T : class, IVersionedSaveData
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            var filePath = GetSlotPath(slot);
            var tmpPath = filePath + ".tmp";
            var bakPath = filePath + ".bak";

            try
            {
                Directory.CreateDirectory(_rootDirectory);
                var json = JsonUtility.ToJson(data, prettyPrint: true);
                File.WriteAllText(tmpPath, json, Encoding.UTF8);

                if (File.Exists(filePath))
                {
                    File.Replace(tmpPath, filePath, bakPath, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(tmpPath, filePath);
                }
            }
            catch (Exception ex)
            {
                Log.Error($"[Save] Failed to write slot '{slot}': {ex.Message}");
                TryDeleteFile(tmpPath);
            }
        }

        /// <inheritdoc />
        public bool TryLoad<T>(string slot, out T data) where T : class, IVersionedSaveData
        {
            var filePath = GetSlotPath(slot);
            var bakPath = filePath + ".bak";

            if (TryReadAndDeserialize(filePath, out data))
            {
                return true;
            }

            if (File.Exists(bakPath))
            {
                Log.Warn($"[Save] Primary save for slot '{slot}' missing or corrupt; attempting backup recovery.");
                if (TryReadAndDeserialize(bakPath, out data))
                {
                    return true;
                }
            }

            data = null;
            return false;
        }

        /// <inheritdoc />
        public bool Exists(string slot)
        {
            var filePath = GetSlotPath(slot);
            return File.Exists(filePath) || File.Exists(filePath + ".bak");
        }

        /// <inheritdoc />
        public void Delete(string slot)
        {
            var filePath = GetSlotPath(slot);
            TryDeleteFile(filePath);
            TryDeleteFile(filePath + ".bak");
            TryDeleteFile(filePath + ".tmp");
        }

        /// <summary>
        /// Returns the full primary file path for a slot name (for diagnostics and tests).
        /// </summary>
        public string GetSlotPath(string slot)
        {
            if (string.IsNullOrWhiteSpace(slot))
            {
                throw new ArgumentException("Slot name must be non-empty.", nameof(slot));
            }

            var sanitized = SanitizeSlotName(slot);
            return Path.Combine(_rootDirectory, sanitized + ".json");
        }

        private static bool TryReadAndDeserialize<T>(string path, out T data) where T : class, IVersionedSaveData
        {
            data = null;
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                var json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return false;
                }

                var trimmed = json.TrimStart();
                if (!trimmed.StartsWith("{", StringComparison.Ordinal))
                {
                    return false;
                }

                var parsed = JsonUtility.FromJson<T>(json);
                if (parsed == null)
                {
                    return false;
                }

                parsed.Migrate();
                data = parsed;
                return true;
            }
            catch (Exception ex)
            {
                Log.Warn($"[Save] Failed to parse '{path}': {ex.Message}");
                data = null;
                return false;
            }
        }

        private static string SanitizeSlotName(string slot)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var builder = new StringBuilder(slot.Length);
            for (var i = 0; i < slot.Length; i++)
            {
                var c = slot[i];
                var isInvalid = c == '.' || c == '/' || c == '\\';
                if (!isInvalid)
                {
                    for (var j = 0; j < invalid.Length; j++)
                    {
                        if (c == invalid[j])
                        {
                            isInvalid = true;
                            break;
                        }
                    }
                }

                builder.Append(isInvalid ? '_' : c);
            }

            return builder.ToString();
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"[Save] Could not delete '{path}': {ex.Message}");
            }
        }
    }
}
