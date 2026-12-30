using System;
using UnityEngine;

namespace WhereAreU.Core.Save
{
    /// <summary>
    /// How far the player has come: the last checkpoint reached. Kept in the <see cref="SlotName"/> save slot.
    /// </summary>
    [Serializable]
    public sealed class GameProgress : IVersionedSaveData
    {
        public const string SlotName = "progress";
        public const int CurrentVersion = 1;

        [SerializeField] private int _version = CurrentVersion;
        [SerializeField] private string _scene = string.Empty;
        [SerializeField] private string _checkpointId = string.Empty;

        /// <summary>
        /// Needed by <see cref="ISaveService"/> to load a file.
        /// </summary>
        public GameProgress()
        {
        }

        public GameProgress(string scene, string checkpointId)
        {
            _scene = scene;
            _checkpointId = checkpointId;
        }

        public int Version
        {
            get => _version;
            set => _version = value;
        }

        public string Scene => _scene;
        public string CheckpointId => _checkpointId;

        /// <inheritdoc />
        public void Migrate()
        {
            _version = CurrentVersion;
        }
    }
}
