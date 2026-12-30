using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using WhereAreU.Core.Input;
using WhereAreU.Core.Text;
using WhereAreU.Editor.Story;
using WhereAreU.Gameplay.Combat;
using WhereAreU.Gameplay.Crowd;
using WhereAreU.Gameplay.Level;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// EditMode checks for M3 systems: Call rules, fleeing crowd simulation, control hint text keys,
    /// locked skills logic, and <c>Level_01</c> scene integrity.
    /// </summary>
    public sealed class Level01SystemsTests
    {
        private const string Level01Path = "Assets/_Project/Scenes/Levels/Level_01.unity";

        [Test]
        public void Call_EnforcesCooldownDistancesAndBusyGuards()
        {
            var call = new PlayerCallLogic();

            Assert.That(call.TryCall(isHurt: true, isDead: false, isBusy: false), Is.False);
            Assert.That(call.TryCall(isHurt: false, isDead: true, isBusy: false), Is.False);
            Assert.That(call.TryCall(isHurt: false, isDead: false, isBusy: true), Is.False);
            Assert.That(call.CooldownRemaining, Is.EqualTo(0f));

            Assert.That(call.TryCall(isHurt: false, isDead: false, isBusy: false), Is.True);
            Assert.That(call.CooldownRemaining, Is.EqualTo(PlayerCallLogic.DefaultCooldownSeconds).Within(0.001f));
            Assert.That(call.TryCall(isHurt: false, isDead: false, isBusy: false), Is.False);

            call.Tick(1.0f);
            Assert.That(call.TryCall(isHurt: false, isDead: false, isBusy: false), Is.False);
            call.Tick(1.01f);
            Assert.That(call.TryCall(isHurt: false, isDead: false, isBusy: false), Is.True);

            var origin = Vector2.zero;
            Assert.That(call.IsHidingPersonInRange(origin, new Vector2(12f, 0f)), Is.True);
            Assert.That(call.IsHidingPersonInRange(origin, new Vector2(12.1f, 0f)), Is.False);
            Assert.That(call.IsEnemyInRange(origin, new Vector2(8f, 0f)), Is.True);
            Assert.That(call.IsEnemyInRange(origin, new Vector2(8.1f, 0f)), Is.False);
        }

        [Test]
        public void Crowd_IsDeterministicCappedAtTenAndNeverSpawnsInsideView()
        {
            var config = CrowdSim.Config.CreateDefault(minX: -20f, maxX: 60f, floorY: 0f, seed: 1431);
            config.MaxRunners = 99;

            var simA = new CrowdSim(config);
            var simB = new CrowdSim(config);

            Assert.That(simA.Capacity, Is.EqualTo(CrowdSim.MaxRunnersCap));

            const float viewLeft = 0f;
            const float viewRight = 20f;
            const float dt = 1f / 30f;

            var prevActive = new bool[simA.Capacity];
            var spawnedAny = false;

            for (var step = 0; step < 600; step++)
            {
                simA.Step(dt, viewLeft, viewRight);
                simB.Step(dt, viewLeft, viewRight);

                Assert.That(simA.ActiveCount, Is.LessThanOrEqualTo(CrowdSim.MaxRunnersCap));

                for (var i = 0; i < simA.Capacity; i++)
                {
                    ref readonly var a = ref simA.Get(i);
                    ref readonly var b = ref simB.Get(i);

                    Assert.That(a.Active, Is.EqualTo(b.Active));
                    Assert.That(a.X, Is.EqualTo(b.X).Within(1e-5f));
                    Assert.That(a.Speed, Is.EqualTo(b.Speed).Within(1e-5f));
                    Assert.That(a.Variant, Is.EqualTo(b.Variant));

                    if (a.Active && !prevActive[i])
                    {
                        spawnedAny = true;
                        Assert.That(a.X, Is.GreaterThan(viewRight), "A runner appeared inside the view.");
                    }

                    prevActive[i] = a.Active;
                }
            }

            Assert.That(spawnedAny, Is.True, "The crowd never spawned any runners.");
        }

        [Test]
        public void Hints_EveryKeyHasKhmerAndEnglishAndValidActionTokens()
        {
            var table = AssetDatabase.LoadAssetAtPath<TextTable>(StoryTextImporter.TablePath);
            Assert.That(table != null, Is.True, "Missing TextTable_Story.asset.");

            var hints = table.Entries.Where(entry => entry.Key.StartsWith("hint.", StringComparison.Ordinal)).ToArray();
            Assert.That(hints, Is.Not.Empty, "Story.csv must contain hint.* keys.");

            using var reader = new InputReader();
            foreach (var entry in hints)
            {
                Assert.That(string.IsNullOrWhiteSpace(entry.Khmer), Is.False, $"{entry.Key} has empty Khmer.");
                Assert.That(string.IsNullOrWhiteSpace(entry.English), Is.False, $"{entry.Key} has empty English.");

                var kmTokens = ControlHintFormatter.ExtractTokens(entry.Khmer);
                var enTokens = ControlHintFormatter.ExtractTokens(entry.English);
                Assert.That(kmTokens, Is.Not.Empty, $"{entry.Key} Khmer has no {{action}} placeholder.");
                Assert.That(enTokens, Is.EqualTo(kmTokens), $"{entry.Key} Khmer and English placeholders differ.");

                foreach (var token in enTokens)
                {
                    Assert.That(reader.HasPlayerAction(token), Is.True, $"{entry.Key} references unknown Player action '{{{token}}}'.");
                    Assert.That(string.IsNullOrEmpty(reader.GetActionDisplayName(token, useGamepadOverride: false)), Is.False);
                    Assert.That(string.IsNullOrEmpty(reader.GetActionDisplayName(token, useGamepadOverride: true)), Is.False);
                }
            }

            Assert.That(reader.FormatActionTokens("{jump} Jump"), Is.EqualTo("Space Jump"));
        }

        [Test]
        public void LockedSkillSlot_DoesNothingInPlayerActionLogic()
        {
            var logic = new PlayerActionLogic(PlayerActionLogic.Config.CreateDefault());
            logic.SetSkillLocked(1, true);

            logic.Step(new PlayerActionLogic.StepInput { Skill1Pressed = true, Grounded = true, Dt = 0.02f });
            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.None));
            Assert.That(logic.GetSkillCooldownRemaining(1), Is.EqualTo(0f));

            logic.SetSkillLocked(1, false);
            logic.Step(new PlayerActionLogic.StepInput { Skill1Pressed = true, Grounded = true, Dt = 0.02f });
            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Skill));
            Assert.That(logic.ActiveSkillSlot, Is.EqualTo(1));
        }

        [Test]
        public void Level01_HasOneExitUniqueLampsFullLightingAndDecorativeCrowd()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Level01Path);
            try
            {
                var roots = scene.GetRootGameObjects();

                var exits = roots.SelectMany(root => root.GetComponentsInChildren<LevelExit>(includeInactive: true)).ToArray();
                Assert.That(exits, Has.Length.EqualTo(1), "Level_01 must have exactly one LevelExit.");

                var lamps = roots.SelectMany(root => root.GetComponentsInChildren<Checkpoint>(includeInactive: true))
                    .Select(lamp => lamp.name)
                    .ToArray();
                Assert.That(lamps.Length, Is.GreaterThanOrEqualTo(3), "Level_01 should have at least 3 lamps.");
                Assert.That(lamps, Is.Unique, "Every lamp name in Level_01 must be unique.");

                var light = roots.SelectMany(root => root.GetComponentsInChildren<Light2D>(includeInactive: true))
                    .Single(found => found.lightType == Light2D.LightType.Global);
                Assert.That(light.targetSortingLayers, Is.EquivalentTo(SortingLayer.layers.Select(layer => layer.id)));

                var crowdZones = roots.SelectMany(root => root.GetComponentsInChildren<CrowdZone>(includeInactive: true)).ToArray();
                Assert.That(crowdZones, Is.Not.Empty, "Level_01 must have fleeing crowd zones.");
                var hasRaisedWalkwayCrowd = false;
                foreach (var zone in crowdZones)
                {
                    Assert.That(zone.GetComponentsInChildren<Collider2D>(includeInactive: true), Is.Empty, $"{zone.name} must have no colliders.");
                    Assert.That(zone.GetComponentsInChildren<Rigidbody2D>(includeInactive: true), Is.Empty, $"{zone.name} must have no Rigidbody2D.");
                    Assert.That(zone.gameObject.layer, Is.EqualTo(0), $"{zone.name} must stay on the default layer.");
                    Assert.That(zone.MaxX, Is.LessThanOrEqualTo(85f), $"{zone.name} must stop before Area D (x = 85) so Area D stays quiet.");

                    if (zone.FloorY > 2.75f)
                    {
                        hasRaisedWalkwayCrowd = true;
                        Assert.That(zone.MinX, Is.LessThanOrEqualTo(-20f), "Walkway crowd must start in Area A.");
                        Assert.That(zone.MaxX, Is.EqualTo(85f).Within(0.5f), "Walkway crowd must run to the end of Area C.");
                        Assert.That(zone.SortingLayerName, Is.EqualTo(Core.Common.SortingLayers.Background), "Walkway crowd must render behind World steps/blocks.");
                    }
                }

                Assert.That(hasRaisedWalkwayCrowd, Is.True, "Level_01 must include a background raised-walkway crowd from Area A to Area C.");

                var student = roots.SelectMany(root => root.GetComponentsInChildren<HidingStudent>(includeInactive: true)).Single();
                var callHint = roots.SelectMany(root => root.GetComponentsInChildren<HintZone>(includeInactive: true))
                    .Single(zone => string.Equals(zone.TextKey, "hint.call", StringComparison.Ordinal));
                var box = callHint.GetComponent<BoxCollider2D>();
                var centerX = callHint.transform.position.x + box.offset.x * callHint.transform.lossyScale.x;
                var halfW = box.size.x * 0.5f * Mathf.Abs(callHint.transform.lossyScale.x);
                var callLogic = new PlayerCallLogic();
                Assert.That(
                    callLogic.IsHidingPersonInRange(new Vector2(centerX - halfW, 0.5f), student.transform.position),
                    Is.True,
                    "HidingStudent must hear Call from the left edge of Hint_Call.");
                Assert.That(
                    callLogic.IsHidingPersonInRange(new Vector2(centerX + halfW, 0.5f), student.transform.position),
                    Is.True,
                    "HidingStudent must hear Call from the right edge of Hint_Call.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
