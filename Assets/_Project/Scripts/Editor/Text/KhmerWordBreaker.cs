using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace WhereAreU.Editor.Text
{
    /// <summary>
    /// Adds invisible zero-width spaces between Khmer words so UI Toolkit can wrap Khmer text.
    /// Khmer is written without spaces, and the ICU data that ships with Unity has no Khmer
    /// dictionary, so an unprepared line can only wrap at its few visible spaces.
    /// Word boundaries come from the ICU library built into Windows 10 and 11, which has one.
    /// </summary>
    public static class KhmerWordBreaker
    {
        /// <summary>
        /// The invisible character that allows a line break without showing a gap.
        /// </summary>
        public const char ZeroWidthSpace = '\u200B';

        private const char KhmerBlockStart = '\u1780';
        private const char KhmerBlockEnd = '\u17FF';
        private const char SubscriptSign = '\u17D2';

        /// <summary>
        /// Words the dictionary wrongly splits. Add a word here when a line breaks inside it.
        /// </summary>
        private static readonly string[] s_keepTogether =
        {
            "សាស្ត្រាចារ្យ",
            "ព្រះរាជបញ្ជា",
        };

        /// <summary>
        /// Returns <paramref name="text"/> with a zero-width space at every Khmer word boundary that
        /// has no visible space. Running it again on its own output changes nothing.
        /// </summary>
        public static string InsertBreaks(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            var source = RemoveBreaks(text);
            var allowed = FindLineBreaks(source);
            BlockBreaksInsideKeptWords(source, allowed);

            var builder = new StringBuilder(source.Length + source.Length / 4);
            for (var i = 0; i < source.Length; i++)
            {
                if (i > 0 && allowed[i] && IsKhmer(source[i - 1]) && IsKhmer(source[i]) && !IsInsideSyllable(source, i))
                {
                    builder.Append(ZeroWidthSpace);
                }

                builder.Append(source[i]);
            }

            return builder.ToString();
        }

        /// <summary>
        /// Returns <paramref name="text"/> without zero-width spaces.
        /// </summary>
        public static string RemoveBreaks(string text)
        {
            return string.IsNullOrEmpty(text) ? text : text.Replace(ZeroWidthSpace.ToString(), string.Empty);
        }

        private static bool IsKhmer(char c)
        {
            return c >= KhmerBlockStart && c <= KhmerBlockEnd;
        }

        /// <summary>
        /// The dictionary can split a fragment it does not know between a letter and its subscript or vowel.
        /// </summary>
        private static bool IsInsideSyllable(string source, int index)
        {
            if (source[index - 1] == SubscriptSign)
            {
                return true;
            }

            var category = CharUnicodeInfo.GetUnicodeCategory(source[index]);
            return category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark;
        }

        private static void BlockBreaksInsideKeptWords(string source, bool[] allowed)
        {
            for (var w = 0; w < s_keepTogether.Length; w++)
            {
                var word = s_keepTogether[w];
                var start = source.IndexOf(word, StringComparison.Ordinal);
                while (start >= 0)
                {
                    for (var i = start + 1; i < start + word.Length; i++)
                    {
                        allowed[i] = false;
                    }

                    start = source.IndexOf(word, start + word.Length, StringComparison.Ordinal);
                }
            }
        }

#if UNITY_EDITOR_WIN
        private const int LineBreakIterator = 2;
        private const int IteratorDone = -1;

        private static bool[] FindLineBreaks(string source)
        {
            var allowed = new bool[source.Length + 1];

            // ICU keeps reading this buffer while iterating, so it must stay pinned until the iterator closes.
            var pinned = GCHandle.Alloc(source, GCHandleType.Pinned);
            var iterator = IntPtr.Zero;
            try
            {
                iterator = ubrk_open(LineBreakIterator, "km", pinned.AddrOfPinnedObject(), source.Length, out var status);
                if (status > 0 || iterator == IntPtr.Zero)
                {
                    throw new InvalidOperationException($"Windows ICU could not open a Khmer line-break iterator (status {status}).");
                }

                ubrk_first(iterator);
                for (var position = ubrk_next(iterator); position != IteratorDone; position = ubrk_next(iterator))
                {
                    allowed[position] = true;
                }
            }
            finally
            {
                if (iterator != IntPtr.Zero)
                {
                    ubrk_close(iterator);
                }

                pinned.Free();
            }

            return allowed;
        }

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        private static extern IntPtr ubrk_open(int type, string locale, IntPtr text, int textLength, out int status);

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int ubrk_first(IntPtr iterator);

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int ubrk_next(IntPtr iterator);

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void ubrk_close(IntPtr iterator);
#else
        private static bool[] FindLineBreaks(string source)
        {
            throw new PlatformNotSupportedException("Khmer word breaking uses the ICU library built into Windows.");
        }
#endif
    }
}
