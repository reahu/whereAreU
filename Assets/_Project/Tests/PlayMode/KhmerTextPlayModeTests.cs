using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using WhereAreU.Core;
using WhereAreU.UI;

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// Verifies that the real game UI uses the Khmer font and wraps Khmer text at its word breaks.
    /// </summary>
    public sealed class KhmerTextPlayModeTests
    {
        private const string Unbroken = "ខ្ញុំសន្យាថានឹងទៅដល់ផ្ទះមុនថ្ងៃលិច។";
        private const string WithBreaks = "ខ្ញុំ\u200Bសន្យា\u200Bថា\u200Bនឹង\u200Bទៅដល់\u200Bផ្ទះ\u200Bមុន\u200Bថ្ងៃលិច។";
        private const float FontSize = 36f;
        private const float BoxWidth = 260f;

        [UnityTest]
        public IEnumerator GameUI_ShapesAndWrapsKhmerText()
        {
            yield return null;

            var root = Services.Get<UIRouter>().GetComponent<UIDocument>().rootVisualElement;
            var label = new Label(WithBreaks);
            label.style.position = Position.Absolute;
            label.style.fontSize = FontSize;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.paddingLeft = 0f;
            label.style.paddingRight = 0f;
            root.Add(label);
            yield return null;
            yield return null;

            try
            {
                var fontAsset = label.resolvedStyle.unityFontDefinition.fontAsset;
                Assert.That(fontAsset != null && fontAsset.name == "FA_NotoSansKhmer_Regular", Is.True, "The game UI should use the Khmer font.");
                Assert.That(label.resolvedStyle.unityTextGenerator, Is.EqualTo(TextGeneratorType.Advanced));

                var oneLine = Measure(label, WithBreaks, float.NaN);
                var wrapped = Measure(label, WithBreaks, BoxWidth);

                Assert.That(oneLine.x, Is.GreaterThan(BoxWidth));
                Assert.That(wrapped.x, Is.LessThanOrEqualTo(BoxWidth), "Lines should fit the box.");
                Assert.That(wrapped.y, Is.GreaterThan(oneLine.y * 1.5f), "The text should wrap onto more lines.");
                Assert.That(
                    Measure(label, Unbroken, float.NaN).x,
                    Is.EqualTo(oneLine.x).Within(1f),
                    "Word breaks should be invisible.");
            }
            finally
            {
                label.RemoveFromHierarchy();
            }
        }

        private static Vector2 Measure(TextElement element, string text, float width)
        {
            var mode = float.IsNaN(width) ? VisualElement.MeasureMode.Undefined : VisualElement.MeasureMode.AtMost;
            return element.MeasureTextSize(text, width, mode, 0f, VisualElement.MeasureMode.Undefined);
        }
    }
}
