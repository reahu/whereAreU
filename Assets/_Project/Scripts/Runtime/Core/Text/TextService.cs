using System;
using System.Collections.Generic;
using WhereAreU.Core.Common;

namespace WhereAreU.Core.Text
{
    /// <summary>
    /// Plain C# <see cref="ITextTable"/> over one <see cref="TextTable"/> asset.
    /// </summary>
    public sealed class TextService : ITextTable
    {
        private readonly Dictionary<string, TextTable.Entry> _entries = new(StringComparer.Ordinal);

        /// <inheritdoc />
        public GameLanguage Language { get; set; } = GameLanguage.Khmer;

        public TextService(TextTable table)
        {
            if (table == null)
            {
                Log.Warn("[TextService] No text table assigned. Story text will show its keys.");
                return;
            }

            for (var i = 0; i < table.Entries.Count; i++)
            {
                _entries[table.Entries[i].Key] = table.Entries[i];
            }
        }

        /// <inheritdoc />
        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            if (!_entries.TryGetValue(key, out var entry))
            {
                Log.Warn($"[TextService] No text for key '{key}'.");
                return $"[{key}]";
            }

            return Language == GameLanguage.English ? entry.English : entry.Khmer;
        }
    }
}
