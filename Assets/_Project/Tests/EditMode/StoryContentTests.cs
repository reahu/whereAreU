using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using WhereAreU.Core.Text;
using WhereAreU.Editor.Story;
using WhereAreU.Editor.Text;
using WhereAreU.Gameplay.Cutscene;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Checks the story text and the opening cutscene for mistakes an edit could introduce.
    /// </summary>
    public sealed class StoryContentTests
    {
        private const string OpeningPath = "Assets/_Project/Data/Cutscenes/Cutscene_Opening.asset";
        private const string LevelPath = "Assets/_Project/Scenes/Levels/Level_01.unity";
        private const string RegularFontPath = "Assets/_Project/Art/Fonts/NotoSansKhmer-Regular.ttf";
        private const string BoldFontPath = "Assets/_Project/Art/Fonts/NotoSansKhmer-Bold.ttf";

        // Comfortable subtitle speeds, counted in letters as a reader sees them (a Khmer stack is one letter).
        private const float KhmerLettersPerSecond = 13f;
        private const float EnglishLettersPerSecond = 17f;
        private const float SecondsToNoticeALine = 0.5f;

        private static readonly string[] s_uiKeys = { "title.main", "title.sub", "cutscene.skip" };

        [Test]
        public void TextTable_MatchesTheCsv()
        {
            var csv = AssetDatabase.LoadAssetAtPath<TextAsset>(StoryTextImporter.CsvPath);
            Assert.That(LoadTable().Entries, Is.EqualTo(StoryTextImporter.BuildEntries(csv.text)));
        }

        [Test]
        public void BuildEntries_ReadsQuotedCellsAndAddsKhmerBreaks()
        {
            var entries = StoryTextImporter.BuildEntries("\uFEFFkey,km,en\r\na,ទៅផ្ទះឱ្យទាន់,\"Go, \"\"now\"\"\"\r\n\r\n");

            Assert.That(entries.Length, Is.EqualTo(1));
            Assert.That(entries[0].English, Is.EqualTo("Go, \"now\""));
            Assert.That(entries[0].Khmer.Replace(KhmerWordBreaker.ZeroWidthSpace, '|'), Is.EqualTo("ទៅផ្ទះ|ឱ្យ|ទាន់"));
        }

        [TestCase("km,en\na,b", "first row")]
        [TestCase("key,km,en\na,ខ្ញុំ", "Row 2")]
        [TestCase("key,km,en\na,ខ្ញុំ,me\na,ខ្ញុំ,me", "repeats")]
        [TestCase("key,km,en\na,?????,me", "UTF-8")]
        [TestCase("key,km,en\na,ខ្ញុំ,\"me", "quote")]
        public void BuildEntries_ExplainsMistakes(string csv, string expected)
        {
            var error = Assert.Throws<FormatException>(() => StoryTextImporter.BuildEntries(csv));
            Assert.That(error.Message, Does.Contain(expected));
        }

        [Test]
        public void Opening_EveryKeyHasText()
        {
            var keys = LoadTable().Entries.Select(entry => entry.Key).ToHashSet();
            var used = LoadOpening()
                .Where(step => step.Type is CutsceneStepType.Line or CutsceneStepType.Objective)
                .SelectMany(step => new[] { step.SpeakerKey, step.TextKey })
                .Where(key => !string.IsNullOrEmpty(key))
                .Concat(s_uiKeys);

            Assert.That(used.Where(key => !keys.Contains(key)), Is.Empty, "These keys are missing from Story.csv.");
        }

        [Test]
        public void Opening_UsesEveryLineInOrder()
        {
            var spoken = LoadOpening().Where(step => step.Type == CutsceneStepType.Line).Select(step => step.TextKey);
            var written = LoadTable().Entries.Select(entry => entry.Key).Where(key => key.StartsWith("opening."));
            Assert.That(spoken, Is.EqualTo(written));
        }

        [Test]
        public void Opening_LinesStayLongEnoughToReadAndTheLengthIsRight()
        {
            var table = LoadTable().Entries.ToDictionary(entry => entry.Key);
            foreach (var step in LoadOpening().Where(step => step.Type == CutsceneStepType.Line))
            {
                var text = table[step.TextKey];
                var khmer = CountLetters(KhmerWordBreaker.RemoveBreaks(text.Khmer)) / KhmerLettersPerSecond;
                var english = CountLetters(text.English) / EnglishLettersPerSecond;
                var needed = SecondsToNoticeALine + Mathf.Max(khmer, english);
                Assert.That(step.Seconds, Is.GreaterThanOrEqualTo(needed), $"'{step.TextKey}' is too short to read.");
            }

            var total = LoadOpening().Where(step => !step.InBackground).Sum(step => step.Seconds);
            TestContext.WriteLine($"Opening length: {total:0.0} s");
            Assert.That(total, Is.InRange(135f, 195f));
        }

        [TestCase(RegularFontPath)]
        [TestCase(BoldFontPath)]
        public void Fonts_ContainEveryStoryCharacter(string fontPath)
        {
            FontEngine.InitializeFontEngine();
            Assert.That(FontEngine.LoadFontFace(AssetDatabase.LoadAssetAtPath<Font>(fontPath), 90), Is.EqualTo(FontEngineError.Success));
            try
            {
                var missing = LoadTable().Entries
                    .SelectMany(entry => entry.Khmer + entry.English)
                    .Distinct()
                    .Where(character => !FontEngine.TryGetGlyphIndex(character, out var glyph) || glyph == 0)
                    .Select(character => $"U+{(int)character:X4}");
                Assert.That(missing, Is.Empty);
            }
            finally
            {
                FontEngine.UnloadFontFace();
            }
        }

        [Test]
        public void Level01_HasEveryActorAndClipTheOpeningUses()
        {
            var scene = EditorSceneManager.OpenPreviewScene(LevelPath);
            try
            {
                var director = FindDirector(scene);
                Assert.That(director.Definition != null, Is.True);
                var actors = director.Actors.ToDictionary(actor => actor.Id);

                foreach (var step in director.Definition.Steps)
                {
                    if (step.Type is not (CutsceneStepType.Place or CutsceneStepType.Move or CutsceneStepType.Clip or CutsceneStepType.SwapToPlayer))
                    {
                        continue;
                    }

                    Assert.That(actors.ContainsKey(step.Actor), Is.True, $"No actor '{step.Actor}' for '{step.Note}'.");
                    Assert.That(actors[step.Actor].HasClip(step.Clip), Is.True, $"'{step.Actor}' has no {step.Clip} art for '{step.Note}'.");
                    if (step.Type == CutsceneStepType.Move)
                    {
                        Assert.That(actors[step.Actor].HasClip(step.EndClip), Is.True, $"'{step.Actor}' has no {step.EndClip} art for '{step.Note}'.");
                    }
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Opening_EndsWithTheNormalGameView()
        {
            var definition = AssetDatabase.LoadAssetAtPath<CutsceneDefinition>(OpeningPath);
            var lastCamera = definition.Steps.Last(step => step.Type == CutsceneStepType.Camera);
            Assert.That(lastCamera.Zoom, Is.EqualTo(1), "The view would jump when the player gets control.");
        }

        [Test]
        public void Level01_LightReachesEverySortingLayer()
        {
            var scene = EditorSceneManager.OpenPreviewScene(LevelPath);
            try
            {
                var light = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<Light2D>())
                    .Single(found => found.lightType == Light2D.LightType.Global);
                Assert.That(light.targetSortingLayers, Is.EquivalentTo(SortingLayer.layers.Select(layer => layer.id)));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static int CountLetters(string text)
        {
            const char coeng = '\u17D2';
            var count = 0;
            for (var i = 0; i < text.Length; i++)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(text[i]);
                var isStacked = i > 0 && text[i - 1] == coeng;
                if (!isStacked && category is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark))
                {
                    count++;
                }
            }

            return count;
        }

        private static CutsceneDirector FindDirector(Scene scene)
        {
            var director = scene.GetRootGameObjects()
                .Select(root => root.GetComponentInChildren<CutsceneDirector>(includeInactive: true))
                .FirstOrDefault(found => found != null);
            Assert.That(director != null, Is.True, "Level_01 has no CutsceneDirector.");
            return director;
        }

        private static TextTable LoadTable()
        {
            var table = AssetDatabase.LoadAssetAtPath<TextTable>(StoryTextImporter.TablePath);
            Assert.That(table != null, Is.True, "Run Project Setup to import Story.csv.");
            return table;
        }

        private static IReadOnlyList<CutsceneStep> LoadOpening()
        {
            var definition = AssetDatabase.LoadAssetAtPath<CutsceneDefinition>(OpeningPath);
            Assert.That(definition != null, Is.True, "Run Project Setup to create the opening cutscene.");
            return definition.Steps;
        }
    }
}
