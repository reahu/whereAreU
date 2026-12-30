using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using WhereAreU.Core.Common;
using WhereAreU.Core.Text;
using WhereAreU.Editor.Text;

namespace WhereAreU.Editor.Story
{
    /// <summary>
    /// Turns <c>Data/Text/Story.csv</c> into the text table the game reads, adding Khmer word breaks.
    /// Runs by itself whenever the CSV changes.
    /// </summary>
    public sealed class StoryTextImporter : AssetPostprocessor
    {
        public const string CsvPath = "Assets/_Project/Data/Text/Story.csv";
        public const string TablePath = "Assets/_Project/Data/Text/TextTable_Story.asset";

        private const string Header = "key,km,en";
        private const int ColumnCount = 3;
        private const char ByteOrderMark = '\uFEFF';

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (Array.IndexOf(importedAssets, CsvPath) < 0)
            {
                return;
            }

            try
            {
                EnsureTable();
            }
            catch (FormatException ex)
            {
                Log.Error($"[StoryTextImporter] {CsvPath} was not imported, so the old text is still used. {ex.Message}");
            }
        }

        /// <summary>
        /// Creates or updates the text table from the CSV. Returns true when something changed.
        /// </summary>
        public static bool EnsureTable()
        {
            var csv = AssetDatabase.LoadAssetAtPath<TextAsset>(CsvPath);
            if (csv == null)
            {
                throw new FormatException("The file is missing.");
            }

            var entries = BuildEntries(csv.text);
            var table = AssetDatabase.LoadAssetAtPath<TextTable>(TablePath);
            if (table != null && HasSameEntries(table, entries))
            {
                return false;
            }

            if (table == null)
            {
                table = ScriptableObject.CreateInstance<TextTable>();
                table.SetEntries(entries);
                AssetDatabase.CreateAsset(table, TablePath);
            }
            else
            {
                table.SetEntries(entries);
                EditorUtility.SetDirty(table);
                AssetDatabase.SaveAssetIfDirty(table);
            }

            return true;
        }

        /// <summary>
        /// Reads CSV text into entries. Throws <see cref="FormatException"/> with the row number when a row is wrong.
        /// </summary>
        public static TextTable.Entry[] BuildEntries(string csvText)
        {
            var rows = ParseCsv(csvText);
            if (rows.Count == 0 || string.Join(",", rows[0]) != Header)
            {
                throw new FormatException($"The first row must be '{Header}'.");
            }

            var entries = new List<TextTable.Entry>(rows.Count);
            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 1; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row.TrueForAll(string.IsNullOrWhiteSpace))
                {
                    continue;
                }

                var rowName = $"Row {i + 1}";
                if (row.Count != ColumnCount || row.Exists(string.IsNullOrWhiteSpace))
                {
                    throw new FormatException($"{rowName} needs exactly three filled cells: key, Khmer, English.");
                }

                if (!keys.Add(row[0]))
                {
                    throw new FormatException($"{rowName} repeats the key '{row[0]}'.");
                }

                // Excel's plain "CSV" format replaces every Khmer letter with a question mark.
                if (row[1].Contains("??"))
                {
                    throw new FormatException($"{rowName} has lost its Khmer letters. Save the file as 'CSV UTF-8'.");
                }

                entries.Add(new TextTable.Entry
                {
                    Key = row[0],
                    Khmer = KhmerWordBreaker.InsertBreaks(row[1]),
                    English = row[2],
                });
            }

            return entries.ToArray();
        }

        private static bool HasSameEntries(TextTable table, TextTable.Entry[] entries)
        {
            if (table.Entries.Count != entries.Length)
            {
                return false;
            }

            for (var i = 0; i < entries.Length; i++)
            {
                var current = table.Entries[i];
                if (current.Key != entries[i].Key || current.Khmer != entries[i].Khmer || current.English != entries[i].English)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Splits CSV text into rows and cells. Cells in double quotes may contain commas, line breaks and doubled quotes.
        /// </summary>
        private static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            var isQuoted = false;

            text = text.TrimStart(ByteOrderMark).Replace("\r\n", "\n");
            for (var i = 0; i < text.Length; i++)
            {
                var character = text[i];
                if (isQuoted)
                {
                    if (character != '"')
                    {
                        cell.Append(character);
                    }
                    else if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        cell.Append('"');
                        i++;
                    }
                    else
                    {
                        isQuoted = false;
                    }
                }
                else if (character == '"')
                {
                    isQuoted = true;
                }
                else if (character == ',')
                {
                    EndCell(row, cell);
                }
                else if (character == '\n')
                {
                    EndCell(row, cell);
                    rows.Add(row);
                    row = new List<string>();
                }
                else
                {
                    cell.Append(character);
                }
            }

            if (isQuoted)
            {
                throw new FormatException("A cell starts with a double quote but never closes it.");
            }

            if (cell.Length > 0 || row.Count > 0)
            {
                EndCell(row, cell);
                rows.Add(row);
            }

            return rows;
        }

        private static void EndCell(List<string> row, StringBuilder cell)
        {
            row.Add(cell.ToString().Trim());
            cell.Clear();
        }
    }
}
