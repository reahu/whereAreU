using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using WhereAreU.Core.Common;
using WhereAreU.Editor.Backdrop;
using WhereAreU.Gameplay.Backdrop;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Verifies <see cref="BackdropWalker"/> patrol bounds over 1000 simulated steps and enforces
    /// Angkor War backdrop Rule 3 (decorative-only), Rule 4 (foreground alpha), and Rule 8 (budget).
    /// </summary>
    public sealed class BackdropWalkerAndBudgetTests
    {
        [TestCase(-5f, -1f, 0.45f, 0.6f, 1)]
        [TestCase(1f, 5f, 0.45f, 0.6f, -1)]
        [TestCase(-2.5f, 2.5f, 1.2f, 0f, 1)]
        public void WalkerStep_StaysWithinBoundsAfter1000SimulatedSteps(
            float minX,
            float maxX,
            float speed,
            float pauseSeconds,
            int initialDirection)
        {
            var state = new BackdropWalker.StepState((minX + maxX) * 0.5f, initialDirection, 0f, 0f);
            var minObserved = state.X;
            var maxObserved = state.X;
            var turnedAround = false;

            for (var i = 0; i < 1000; i++)
            {
                var next = BackdropWalker.Step(state, 0.05f, minX, maxX, speed, pauseSeconds);
                Assert.That(next.X, Is.GreaterThanOrEqualTo(minX - 1e-5f), $"Step {i} went below minX.");
                Assert.That(next.X, Is.LessThanOrEqualTo(maxX + 1e-5f), $"Step {i} went above maxX.");

                if (next.Direction != state.Direction)
                {
                    turnedAround = true;
                }

                if (next.X < minObserved)
                {
                    minObserved = next.X;
                }

                if (next.X > maxObserved)
                {
                    maxObserved = next.X;
                }

                state = next;
            }

            Assert.That(turnedAround, Is.True, "Walker should turn around within 1000 steps.");
            Assert.That(maxObserved - minObserved, Is.GreaterThan(0.5f), "Walker should patrol meaningfully.");
        }

        [Test]
        public void BackdropPrefab_StaysWithinRule8BudgetAndDecorativeConstraints()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AngkorWarLayout.PrefabAssetPath);
            Assert.That(prefab != null, Is.True, $"Missing backdrop prefab at {AngkorWarLayout.PrefabAssetPath}.");

            var lights = prefab.GetComponentsInChildren<Light2D>(includeInactive: true);
            var particleSystems = prefab.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
            var spriteRenderers = prefab.GetComponentsInChildren<SpriteRenderer>(includeInactive: true);
            var colliders = prefab.GetComponentsInChildren<Collider2D>(includeInactive: true);
            var rigidbodies = prefab.GetComponentsInChildren<Rigidbody2D>(includeInactive: true);

            var totalMaxParticles = 0;
            for (var i = 0; i < particleSystems.Length; i++)
            {
                totalMaxParticles += particleSystems[i].main.maxParticles;
            }

            // Rule 8 budget checks.
            Assert.That(lights.Length, Is.LessThanOrEqualTo(8), $"Light2D count {lights.Length} exceeds budget of 8.");
            Assert.That(lights.Length, Is.GreaterThanOrEqualTo(5), "Expected backdrop Global Light + 4-6 fire point lights.");
            Assert.That(particleSystems.Length, Is.LessThanOrEqualTo(6), $"ParticleSystem count {particleSystems.Length} exceeds budget of 6.");
            Assert.That(particleSystems.Length, Is.GreaterThanOrEqualTo(3), "Expected smoke, arrows, and embers particle systems.");
            Assert.That(totalMaxParticles, Is.LessThanOrEqualTo(400), $"Sum of maxParticles {totalMaxParticles} exceeds budget of 400.");
            Assert.That(spriteRenderers.Length, Is.LessThanOrEqualTo(60), $"SpriteRenderer count {spriteRenderers.Length} exceeds budget of 60.");

            // Rule 3 decorative-only checks.
            Assert.That(colliders.Length, Is.EqualTo(0), "Backdrop prefab must not contain any Collider2D.");
            Assert.That(rigidbodies.Length, Is.EqualTo(0), "Backdrop prefab must not contain any Rigidbody2D.");

            var transforms = prefab.GetComponentsInChildren<Transform>(includeInactive: true);
            for (var i = 0; i < transforms.Length; i++)
            {
                var layer = transforms[i].gameObject.layer;
                Assert.That(
                    layer != Layers.Player && layer != Layers.World && layer != Layers.Interactable && layer != Layers.Trigger,
                    Is.True,
                    $"Backdrop object '{transforms[i].name}' must not be on gameplay layer {layer}.");
            }

            // Rule 4 foreground/effects readability checks.
            for (var i = 0; i < spriteRenderers.Length; i++)
            {
                var sr = spriteRenderers[i];
                if (sr.sortingLayerName == SortingLayers.Foreground || sr.sortingLayerName == SortingLayers.Effects)
                {
                    Assert.That(
                        sr.color.a,
                        Is.LessThanOrEqualTo(0.35f + 1e-4f),
                        $"Foreground/Effects renderer '{sr.name}' alpha ({sr.color.a}) exceeds 0.35 readability limit.");
                }
            }
        }

        [Test]
        public void BackdropPrefab_EnforcesRule9SingleDriverAndCompleteCombatWiring()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AngkorWarLayout.PrefabAssetPath);
            Assert.That(prefab != null, Is.True, $"Missing backdrop prefab at {AngkorWarLayout.PrefabAssetPath}.");

            var battleLine = prefab.transform.Find("BattleLine");
            Assert.That(battleLine != null, Is.True, "PF_Backdrop_AngkorWar must contain a BattleLine child.");
            Assert.That(
                battleLine.GetComponent<BattleLineDirector>() != null,
                Is.True,
                "BattleLine must have a BattleLineDirector component.");

            var soldiers = prefab.GetComponentsInChildren<BattleSoldier>(includeInactive: true);
            Assert.That(soldiers.Length, Is.EqualTo(8), "Expected 8 melee soldiers (4 per side) for K2 default.");
            for (var i = 0; i < soldiers.Length; i++)
            {
                var s = soldiers[i];
                Assert.That(s.GetComponent<SpriteFlipbook>() == null, Is.True, $"Rule 9: '{s.name}' has both BattleSoldier and SpriteFlipbook.");
                Assert.That(s.GetComponent<BackdropWalker>() == null, Is.True, $"Rule 9: '{s.name}' has both BattleSoldier and BackdropWalker.");
                AssertClipComplete(s.name, "Ready", s.ReadyFrames);
                AssertClipComplete(s.name, "Walk", s.WalkFrames);
                AssertClipComplete(s.name, "Attack", s.AttackFrames);
                AssertClipComplete(s.name, "Die", s.DieFrames);
            }

            var archers = prefab.GetComponentsInChildren<VolleyArcher>(includeInactive: true);
            Assert.That(archers.Length, Is.EqualTo(6), "Expected 6 VolleyArcher components (3 per side).");
            for (var i = 0; i < archers.Length; i++)
            {
                var a = archers[i];
                Assert.That(a.GetComponent<SpriteFlipbook>() == null, Is.True, $"Rule 9: '{a.name}' has both VolleyArcher and SpriteFlipbook.");
                Assert.That(a.GetComponent<BackdropWalker>() == null, Is.True, $"Rule 9: '{a.name}' has both VolleyArcher and BackdropWalker.");
                Assert.That(a.Volley != null, Is.True, $"VolleyArcher '{a.name}' is missing its arrow volley ParticleSystem.");
                AssertClipComplete(a.name, "Shoot", a.Frames);
            }
        }

        private static void AssertClipComplete(string objectName, string clipName, Sprite[] frames)
        {
            Assert.That(frames != null && frames.Length > 0, Is.True, $"'{objectName}' clip '{clipName}' is missing or empty.");
            for (var i = 0; i < frames.Length; i++)
            {
                Assert.That(frames[i] != null, Is.True, $"'{objectName}' clip '{clipName}' has a null sprite at index {i}.");
            }
        }
    }
}
