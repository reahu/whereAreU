namespace WhereAreU.Core.Save
{
    /// <summary>
    /// Slot-based persistence service for versioned game and settings data.
    /// </summary>
    public interface ISaveService
    {
        /// <summary>
        /// Persists <paramref name="data"/> atomically into <paramref name="slot"/>.
        /// </summary>
        void Save<T>(string slot, T data) where T : class, IVersionedSaveData;

        /// <summary>
        /// Attempts to load and migrate <typeparamref name="T"/> from <paramref name="slot"/>.
        /// Falls back to backup on corruption and never throws into gameplay.
        /// </summary>
        bool TryLoad<T>(string slot, out T data) where T : class, IVersionedSaveData;

        /// <summary>
        /// Returns true if a primary or backup save file exists for <paramref name="slot"/>.
        /// </summary>
        bool Exists(string slot);

        /// <summary>
        /// Deletes the primary, backup, and temporary files for <paramref name="slot"/> if present.
        /// </summary>
        void Delete(string slot);
    }
}
