using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhereAreU.Core.Text
{
    /// <summary>
    /// Story text imported from a CSV file. Edit the CSV, not this asset: importing the CSV replaces the entries
    /// and adds the invisible word breaks Khmer needs to wrap correctly.
    /// </summary>
    public sealed class TextTable : ScriptableObject
    {
        /// <summary>
        /// One line of text in every language.
        /// </summary>
        [Serializable]
        public struct Entry
        {
            [Tooltip("Name used by cutscenes and UI to find this line.")]
            public string Key;

            [Tooltip("Khmer text with invisible word breaks.")]
            [TextArea]
            public string Khmer;

            [Tooltip("English text.")]
            [TextArea]
            public string English;
        }

        [Tooltip("Lines imported from the CSV file.")]
        [SerializeField] private Entry[] _entries = Array.Empty<Entry>();

        /// <summary>
        /// All lines, in CSV order.
        /// </summary>
        public IReadOnlyList<Entry> Entries => _entries;

#if UNITY_EDITOR
        /// <summary>
        /// Replaces every line. Called only by the CSV importer.
        /// </summary>
        public void SetEntries(Entry[] entries)
        {
            _entries = entries ?? Array.Empty<Entry>();
        }
#endif
    }
}
