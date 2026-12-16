namespace WhereAreU.Core.Save
{
    /// <summary>
    /// Contract for versioned save payloads supporting forward schema migration on load.
    /// </summary>
    public interface IVersionedSaveData
    {
        /// <summary>
        /// Schema version persisted in the save file.
        /// </summary>
        int Version { get; set; }

        /// <summary>
        /// Upgrades fields from older schema versions to the current version in place.
        /// </summary>
        void Migrate();
    }
}
