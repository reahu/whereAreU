using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WhereAreU.Gameplay.Cutscene;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Unit tests for <see cref="CutsceneSequencer"/>: order, background steps, frame-rate independence and skipping.
    /// </summary>
    public sealed class CutsceneSequencerTests
    {
        private const string OpeningPath = "Assets/_Project/Data/Cutscenes/Cutscene_Opening.asset";
        private const float FrameTime = 1f / 60f;

        [Test]
        public void Tick_RunsStepsInOrderAndWaitsForEach()
        {
            var stage = new FakeStage();
            var sequencer = new CutsceneSequencer(new[] { Line("a", 1f), Instant("b"), Line("c", 1f) }, stage);

            sequencer.Tick(0f);
            Assert.That(stage.Log, Is.EqualTo(new[] { "begin a" }));

            sequencer.Tick(0.9f);
            Assert.That(stage.Log.Count, Is.EqualTo(1));

            sequencer.Tick(0.2f);
            Assert.That(stage.Log, Is.EqualTo(new[] { "begin a", "finish a", "begin b", "finish b", "begin c" }));
            Assert.That(sequencer.IsFinished, Is.False);

            sequencer.Tick(1f);
            Assert.That(sequencer.IsFinished, Is.True);
        }

        [Test]
        public void Tick_BackgroundStepRunsBesideTheNextOnesAndIsWaitedForAtTheEnd()
        {
            var stage = new FakeStage();
            var sequencer = new CutsceneSequencer(new[] { Move("walk", "hero", 5f, 2f, true), Line("talk", 1f) }, stage);

            sequencer.Tick(1.5f);
            Assert.That(stage.Log, Is.EqualTo(new[] { "begin walk", "begin talk", "finish talk" }));
            Assert.That(sequencer.IsFinished, Is.False);

            sequencer.Tick(0.5f);
            Assert.That(stage.Log.Last(), Is.EqualTo("finish walk"));
            Assert.That(sequencer.IsFinished, Is.True);
        }

        [Test]
        public void Tick_NewStepOnTheSameActorFinishesTheOldOneFirst()
        {
            var stage = new FakeStage();
            var steps = new[]
            {
                Move("first", "hero", 5f, 10f, true),
                Move("other actor", "friend", 5f, 10f, true),
                Move("second", "hero", 9f, 1f, false),
            };
            new CutsceneSequencer(steps, stage).Tick(0f);

            Assert.That(stage.Log, Is.EqualTo(new[] { "begin first", "begin other actor", "finish first", "begin second" }));
        }

        [Test]
        public void Tick_FrameRateDoesNotChangeTheOrder()
        {
            var steps = LoadOpening();
            var smooth = new FakeStage();
            var choppy = new FakeStage();
            Play(new CutsceneSequencer(steps, smooth), FrameTime);
            Play(new CutsceneSequencer(steps, choppy), 0.33f);

            Assert.That(choppy.Log.Where(entry => entry.StartsWith("begin")), Is.EqualTo(smooth.Log.Where(entry => entry.StartsWith("begin"))));
            Assert.That(choppy.Describe(), Is.EqualTo(smooth.Describe()));
        }

        [Test]
        public void Skip_AtEveryStepOfTheOpening_EndsInTheSameStateAsWatching()
        {
            var steps = LoadOpening();
            var watched = new FakeStage();
            Play(new CutsceneSequencer(steps, watched), FrameTime);

            for (var index = 0; index < steps.Count; index++)
            {
                // Skip both as the step starts and part of the way through it.
                foreach (var extraTime in new[] { 0f, steps[index].Seconds * 0.5f })
                {
                    var skipped = new FakeStage();
                    var sequencer = new CutsceneSequencer(steps, skipped);
                    while (sequencer.CurrentIndex < index)
                    {
                        sequencer.Tick(FrameTime);
                    }

                    sequencer.Tick(extraTime);
                    sequencer.Skip();

                    Assert.That(sequencer.IsFinished, Is.True);
                    Assert.That(skipped.Describe(), Is.EqualTo(watched.Describe()), $"Skipping at step {index}: '{steps[index].Note}'.");
                }
            }
        }

        [Test]
        public void Skip_IsHarmlessTwiceAndStopsTheClock()
        {
            var stage = new FakeStage();
            var sequencer = new CutsceneSequencer(new[] { Line("a", 1f), Line("b", 1f) }, stage);
            sequencer.Tick(0.5f);
            sequencer.Skip();
            var count = stage.Log.Count;

            sequencer.Skip();
            sequencer.Tick(5f);
            Assert.That(stage.Log.Count, Is.EqualTo(count));
            Assert.That(stage.Log, Has.No.Member("begin b"), "A skipped step must never start.");
        }

        private static IReadOnlyList<CutsceneStep> LoadOpening()
        {
            var definition = AssetDatabase.LoadAssetAtPath<CutsceneDefinition>(OpeningPath);
            Assert.That(definition != null, Is.True, "Run Project Setup to create the opening cutscene.");
            return definition.Steps;
        }

        private static void Play(CutsceneSequencer sequencer, float deltaTime)
        {
            for (var elapsed = 0f; !sequencer.IsFinished; elapsed += deltaTime)
            {
                Assert.That(elapsed, Is.LessThan(600f), "The cutscene never ends.");
                sequencer.Tick(deltaTime);
            }
        }

        private static CutsceneStep Line(string note, float seconds)
        {
            return new CutsceneStep { Note = note, Type = CutsceneStepType.Line, TextKey = note, Seconds = seconds };
        }

        private static CutsceneStep Instant(string note)
        {
            return new CutsceneStep { Note = note, Type = CutsceneStepType.Objective, TextKey = note };
        }

        private static CutsceneStep Move(string note, string actor, float x, float seconds, bool inBackground)
        {
            return new CutsceneStep
            {
                Note = note,
                Type = CutsceneStepType.Move,
                Actor = actor,
                Position = new Vector2(x, 0f),
                Seconds = seconds,
                InBackground = inBackground,
            };
        }

        /// <summary>
        /// Remembers the state every step leaves behind. A step that began but never finished leaves a mark.
        /// </summary>
        private sealed class FakeStage : ICutsceneStage
        {
            private readonly SortedDictionary<string, string> _state = new();
            private readonly Dictionary<string, float> _actorX = new();

            public List<string> Log { get; } = new();

            public string Describe()
            {
                return string.Join("\n", _state.Select(pair => $"{pair.Key}: {pair.Value}"));
            }

            public void Begin(in CutsceneStep step)
            {
                Log.Add($"begin {step.Note}");
                if (step.Type is CutsceneStepType.Line or CutsceneStepType.Title)
                {
                    _state[step.Type.ToString()] = "still on screen";
                }
            }

            public void Progress(in CutsceneStep step, float progress)
            {
                Assert.That(progress, Is.InRange(0f, 1f));
                if (step.Type is CutsceneStepType.Camera or CutsceneStepType.Light)
                {
                    _state[step.Type.ToString()] = "half way";
                }
                else if (step.Type == CutsceneStepType.Move)
                {
                    _state[$"{step.Actor} x"] = "half way";
                }
            }

            public void Finish(in CutsceneStep step)
            {
                Log.Add($"finish {step.Note}");
                switch (step.Type)
                {
                    case CutsceneStepType.Line:
                    case CutsceneStepType.Title:
                        _state[step.Type.ToString()] = "gone";
                        break;
                    case CutsceneStepType.Picture:
                        _state["Picture"] = step.Picture != null ? step.Picture.name : "none";
                        break;
                    case CutsceneStepType.Place:
                        SetFacing(step.Actor, step.Facing);
                        SetActor(step.Actor, step.Position.x, step.Clip);
                        _state[$"{step.Actor} visible"] = step.Visible.ToString();
                        break;
                    case CutsceneStepType.Move:
                        SetFacing(step.Actor, step.Position.x - _actorX.GetValueOrDefault(step.Actor));
                        SetActor(step.Actor, step.Position.x, step.EndClip);
                        break;
                    case CutsceneStepType.Clip:
                        SetFacing(step.Actor, step.Facing);
                        _state[$"{step.Actor} clip"] = step.Clip.ToString();
                        break;
                    case CutsceneStepType.SwapToPlayer:
                        _state[$"{step.Actor} visible"] = "False";
                        _state["player"] = $"{step.Position} {step.Facing}";
                        break;
                    case CutsceneStepType.Camera:
                        _state["Camera"] = step.Position.ToString();
                        break;
                    case CutsceneStepType.Light:
                        _state["Light"] = step.Color.ToString();
                        break;
                    case CutsceneStepType.Blackout:
                    case CutsceneStepType.Bars:
                        _state[step.Type.ToString()] = step.Visible.ToString();
                        break;
                    case CutsceneStepType.Objective:
                        _state["Objective"] = step.TextKey;
                        break;
                }
            }

            private void SetActor(string actor, float x, CutsceneClip clip)
            {
                _actorX[actor] = x;
                _state[$"{actor} x"] = x.ToString("0.00");
                _state[$"{actor} clip"] = clip.ToString();
            }

            private void SetFacing(string actor, float direction)
            {
                if (!Mathf.Approximately(direction, 0f))
                {
                    _state[$"{actor} facing"] = direction > 0f ? "right" : "left";
                }
            }
        }
    }
}
