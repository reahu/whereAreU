using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using WhereAreU.Editor.Text;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Verifies Khmer word breaking, the Khmer fonts, and the text on the Khmer test screen.
    /// </summary>
    public sealed class KhmerTextTests
    {
        private const string TestScreenPath = "Assets/_Project/UI/Dev/KhmerTextTest.uxml";
        private const string RegularFontPath = "Assets/_Project/Art/Fonts/NotoSansKhmer-Regular.ttf";
        private const string BoldFontPath = "Assets/_Project/Art/Fonts/NotoSansKhmer-Bold.ttf";
        private const string RegularFontAssetPath = "Assets/_Project/Art/Fonts/FA_NotoSansKhmer_Regular.asset";
        private const string BoldFontAssetPath = "Assets/_Project/Art/Fonts/FA_NotoSansKhmer_Bold.asset";
        private const int BoldWeightIndex = 7;
        private const char Coeng = '\u17D2';

        [TestCase("ទៅផ្ទះឱ្យទាន់", "ទៅផ្ទះ|ឱ្យ|ទាន់")]
        [TestCase("កំពែងខ្ពស់ប៉ុណ្ណឹង នរណាចូលបាន?", "កំពែង|ខ្ពស់|ប៉ុណ្ណឹង នរណា|ចូល|បាន?")]
        [TestCase("លោកគ្រូសាស្ត្រាចារ្យ!", "លោកគ្រូ|សាស្ត្រាចារ្យ!")]
        [TestCase("មានព្រះរាជបញ្ជា", "មាន|ព្រះរាជបញ្ជា")]
        [TestCase("ស្ត្រា", "ស្ត្រា")]
        [TestCase("Where are u", "Where are u")]
        [TestCase("", "")]
        public void InsertBreaks_SplitsBetweenKhmerWords(string text, string expected)
        {
            var actual = KhmerWordBreaker.InsertBreaks(text).Replace(KhmerWordBreaker.ZeroWidthSpace, '|');
            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void InsertBreaks_NeverChangesTextOrSplitsASyllable()
        {
            foreach (var line in TestScreenLines())
            {
                var original = KhmerWordBreaker.RemoveBreaks(line);
                var broken = KhmerWordBreaker.InsertBreaks(original);

                Assert.That(KhmerWordBreaker.RemoveBreaks(broken), Is.EqualTo(original));
                Assert.That(KhmerWordBreaker.InsertBreaks(broken), Is.EqualTo(broken), "Running twice should change nothing.");

                for (var i = 1; i < broken.Length - 1; i++)
                {
                    if (broken[i] != KhmerWordBreaker.ZeroWidthSpace)
                    {
                        continue;
                    }

                    var next = CharUnicodeInfo.GetUnicodeCategory(broken[i + 1]);
                    Assert.That(broken[i - 1], Is.Not.EqualTo(Coeng), $"Break after a subscript sign in '{original}'.");
                    Assert.That(
                        next,
                        Is.Not.EqualTo(UnicodeCategory.NonSpacingMark).And.Not.EqualTo(UnicodeCategory.SpacingCombiningMark),
                        $"Break before a vowel or sign in '{original}'.");
                }
            }
        }

        [Test]
        public void TestScreen_KhmerTextHasUpToDateBreaks()
        {
            foreach (var line in TestScreenLines())
            {
                Assert.That(line, Is.EqualTo(KhmerWordBreaker.InsertBreaks(line)));
            }
        }

        [TestCase(RegularFontPath)]
        [TestCase(BoldFontPath)]
        public void KhmerFonts_ContainEveryCharacterOnTheTestScreen(string fontPath)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            Assert.That(font != null, Is.True, $"Missing font '{fontPath}'.");

            FontEngine.InitializeFontEngine();
            Assert.That(FontEngine.LoadFontFace(font, 90), Is.EqualTo(FontEngineError.Success));
            try
            {
                foreach (var character in TestScreenLines().SelectMany(line => line).Distinct())
                {
                    Assert.That(
                        FontEngine.TryGetGlyphIndex(character, out var glyph) && glyph != 0,
                        Is.True,
                        $"'{fontPath}' has no glyph for U+{(int)character:X4}.");
                }
            }
            finally
            {
                FontEngine.UnloadFontFace();
            }
        }

        [Test]
        public void KhmerFontAssets_AreDynamicAndBoldIsLinked()
        {
            var regular = AssetDatabase.LoadAssetAtPath<FontAsset>(RegularFontAssetPath);
            var bold = AssetDatabase.LoadAssetAtPath<FontAsset>(BoldFontAssetPath);

            Assert.That(regular != null && bold != null, Is.True, "Run Project Setup to create the Khmer font assets.");
            Assert.That(regular.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Dynamic));
            Assert.That(bold.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Dynamic));
            Assert.That(regular.fontWeightTable[BoldWeightIndex].regularTypeface == bold, Is.True);
        }

        private static List<string> TestScreenLines()
        {
            var lines = XDocument.Load(TestScreenPath)
                .Descendants()
                .Select(element => (string)element.Attribute("text"))
                .Where(text => !string.IsNullOrEmpty(text))
                .ToList();
            Assert.That(lines, Is.Not.Empty);
            return lines;
        }
    }
}
