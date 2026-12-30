using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using WhereAreU.Core;
using WhereAreU.Core.Common;
using WhereAreU.Core.Events;
using WhereAreU.Core.Save;
using WhereAreU.Gameplay.Combat;
using WhereAreU.Gameplay.Enemies;
using WhereAreU.Gameplay.Player;
using WhereAreU.UI;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// Real fights in <c>Sandbox_Combat</c>, played by simple bots. They check that a careful player wins unhurt
    /// and that a careless one pays for it. Also checks stakes, lamps, dying and the hearts on the HUD.
    /// </summary>
    public sealed class SpearmanFightPlayModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_Combat.unity";
        private const float StandingHeight = 0.5f;

        private PlayerMotor2D _motor;
        private PlayerActions _actions;
        private PlayerVitals _vitals;
        private Spearman _spearman;
        private float _post;
        private ISaveService _realSaves;
        private SaveSpy _saves;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;

            // Bots must not write into the player's real save folder.
            _realSaves = Services.Get<ISaveService>();
            _saves = new SaveSpy();
            Services.Unregister(_realSaves);
            Services.Register<ISaveService>(_saves);

            _motor = Object.FindAnyObjectByType<PlayerMotor2D>();
            _actions = _motor.GetComponent<PlayerActions>();
            _vitals = _motor.GetComponent<PlayerVitals>();
            _spearman = Object.FindAnyObjectByType<Spearman>();
            _post = _spearman.transform.position.x;
            _motor.GetComponent<PlayerController>().enabled = false;

            // One physics step per frame, as fast as the computer allows, so every run is the same.
            Time.captureDeltaTime = Time.fixedDeltaTime;
            yield return Wait(0.2f);
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            Time.captureDeltaTime = 0f;
            Services.Unregister<ISaveService>(_saves);
            Services.Register(_realSaves);
            yield return SceneManager.LoadSceneAsync(SceneNames.MainMenu, LoadSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator Fairness_DodgingThenOneCombo_WinsUnhurt(
            [Values(2.5f, 6f)] float startDistance,
            [Values(0.1f, 0.3f, 0.45f)] float secondsIntoWarning)
        {
            yield return PlaceBesideSpearman(-startDistance);
            yield return WaitForState(SpearmanState.Windup);
            yield return Wait(secondsIntoWarning);

            _motor.SetFacing(1);
            _actions.RequestDodge();
            yield return WaitForState(SpearmanState.Recover);
            Assert.That(_vitals.Health.Current, Is.EqualTo(5), "Dashing through him must be safe.");

            var seconds = 0f;
            while (!_spearman.Health.IsDepleted && seconds < 1.5f)
            {
                _motor.SetMoveInput(new Vector2(Math.Sign(DistanceToSpearman), 0f));
                PressAttackWhenUseful();
                yield return new WaitForFixedUpdate();
                seconds += Time.fixedDeltaTime;
            }

            Assert.That(_spearman.Health.IsDepleted, Is.True, $"One combo should beat him; he has {_spearman.Health.Current} left.");
            Assert.That(_vitals.Health.Current, Is.EqualTo(5));
        }

        [UnityTest]
        public IEnumerator Fairness_RunningInAndOnlyAttacking_CostsAHeart([Values(3f, 4.5f, 6f, 8f)] float startDistance)
        {
            yield return PlaceBesideSpearman(-startDistance);
            var seconds = 0f;
            while (!_spearman.Health.IsDepleted && _vitals.Health.Current == 5 && seconds < 10f)
            {
                var distance = DistanceToSpearman;
                _motor.SetMoveInput(new Vector2(Mathf.Abs(distance) > 1.2f ? Math.Sign(distance) : 0f, 0f));
                if (Mathf.Abs(distance) <= 1.4f)
                {
                    PressAttackWhenUseful();
                }

                yield return new WaitForFixedUpdate();
                seconds += Time.fixedDeltaTime;
            }

            Assert.That(_vitals.Health.Current, Is.LessThan(5), $"Attacking without looking beat him unhurt after {seconds:F2} s.");
        }

        [UnityTest]
        public IEnumerator StandingStill_LosesOneHeartPerThrustThenComesBackAtTheLamp()
        {
            var deaths = 0;
            var respawns = 0;
            void OnDied(PlayerDied _) => deaths++;
            void OnRespawned(PlayerRespawned _) => respawns++;
            EventBus<PlayerDied>.Subscribe(OnDied);
            EventBus<PlayerRespawned>.Subscribe(OnRespawned);
            try
            {
                var lamp = GameObject.Find("Checkpoint_02").GetComponent<Checkpoint>();
                _motor.Teleport(new Vector2(lamp.transform.position.x, StandingHeight));
                yield return Wait(0.1f);
                Assert.That(lamp.IsLit, Is.True);
                Assert.That(_saves.Saved, Is.EqualTo(new[] { "progress: Sandbox_Combat/Checkpoint_02" }));

                yield return PlaceBesideSpearman(-4f);

                for (var hearts = 4; hearts >= 0; hearts--)
                {
                    yield return WaitForState(SpearmanState.Thrust);
                    var x = _motor.transform.position.x;
                    yield return WaitForState(SpearmanState.Recover);
                    Assert.That(_motor.GetComponent<PlayerAnimator>().CurrentClip, Is.EqualTo(hearts > 0 ? PlayerClip.Hurt : PlayerClip.Down));
                    Assert.That(_vitals.Health.Current, Is.EqualTo(hearts));
                    Assert.That(CountFullHeartsOnHud(), Is.EqualTo(hearts));
                    yield return Wait(0.3f);
                    Assert.That(_motor.transform.position.x, Is.LessThan(x - 0.5f), "A hit pushes the player away.");
                }

                Assert.That(deaths, Is.EqualTo(1));
                Assert.That(_vitals.IsDead, Is.True);
                Assert.That(_motor.GetComponent<PlayerAnimator>().CurrentClip, Is.EqualTo(PlayerClip.Down));
                yield return WaitUntil(() => respawns > 0, 2f, "never came back");

                Assert.That(respawns, Is.EqualTo(1));
                Assert.That(_vitals.Health.Current, Is.EqualTo(5));
                Assert.That(CountFullHeartsOnHud(), Is.EqualTo(5));
                Assert.That(_motor.transform.position.x, Is.EqualTo(lamp.transform.position.x).Within(0.1f));
                Assert.That(_spearman.transform.position.x, Is.EqualTo(_post).Within(0.1f));
                Assert.That(_spearman.Brain.State, Is.EqualTo(SpearmanState.Patrol));

                // Control is back.
                yield return Wait(0.1f);
                _motor.SetMoveInput(Vector2.left);
                yield return Wait(0.3f);
                Assert.That(_motor.transform.position.x, Is.LessThan(lamp.transform.position.x - 0.5f));
            }
            finally
            {
                EventBus<PlayerDied>.Unsubscribe(OnDied);
                EventBus<PlayerRespawned>.Unsubscribe(OnRespawned);
            }
        }

        [UnityTest]
        public IEnumerator RunningThroughHim_IsNotBlockedAndDoesNotHurt()
        {
            yield return PlaceBesideSpearman(-1.2f);
            _motor.SetMoveInput(Vector2.right);
            yield return WaitUntil(() => DistanceToSpearman < -0.8f, 1f, "was blocked");
            Assert.That(_vitals.Health.Current, Is.EqualTo(5));
        }

        [UnityTest]
        public IEnumerator BeatenSpearman_StaysBeatenAfterThePlayerDies()
        {
            _spearman.Health.ReceiveHit(new HitInfo(4, Vector2.right, 0f, 0));
            yield return Wait(Spearman.GoneSeconds + 0.1f);
            Assert.That(_spearman.gameObject.activeSelf, Is.False);

            _vitals.Health.ReceiveHit(new HitInfo(5, Vector2.left, 0f, 0));
            yield return WaitUntil(() => !_vitals.IsDead, 2f, "never came back");
            Assert.That(_spearman.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator Stakes_HurtOnceAndPushOut_ButCanBeDashedOver()
        {
            var stakes = Object.FindAnyObjectByType<Hazard>().transform.position.x;
            _motor.Teleport(new Vector2(stakes - 1.2f, StandingHeight));
            _motor.SetFacing(1);
            yield return Wait(0.1f);
            _actions.RequestDodge();
            yield return Wait(0.4f);
            Assert.That(_motor.transform.position.x, Is.GreaterThan(stakes + 0.8f));
            Assert.That(_vitals.Health.Current, Is.EqualTo(5), "Dashing over the stakes must be safe.");

            _motor.Teleport(new Vector2(stakes - 0.2f, StandingHeight));
            _motor.SetFacing(-1);
            yield return Wait(0.8f);
            Assert.That(_motor.FacingDirection, Is.EqualTo(1), "Turns towards what hurt, to fly backwards.");
            Assert.That(_vitals.Health.Current, Is.EqualTo(4));
            Assert.That(_motor.transform.position.x, Is.LessThan(stakes - 0.8f));
        }

        private float DistanceToSpearman => _spearman.transform.position.x - _motor.transform.position.x;

        private IEnumerator PlaceBesideSpearman(float offsetX)
        {
            _motor.Teleport(new Vector2(_spearman.transform.position.x + offsetX, StandingHeight));
            _motor.SetFacing(offsetX < 0f ? 1 : -1);
            yield return new WaitForFixedUpdate();
        }

        // Presses as a player would: the first blow, then once more during each blow to continue the combo.
        private void PressAttackWhenUseful()
        {
            if (_actions.CurrentAction == PlayerAction.None || _actions.Phase != ActionPhase.Startup)
            {
                _actions.RequestAttack();
            }
        }

        private IEnumerator WaitForState(SpearmanState state)
        {
            return WaitUntil(() => _spearman.Brain.State == state, 6f, $"the spearman never reached {state}");
        }

        private static IEnumerator Wait(float seconds)
        {
            for (var elapsed = 0f; elapsed < seconds; elapsed += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float maxSeconds, string failure)
        {
            for (var elapsed = 0f; !condition(); elapsed += Time.fixedDeltaTime)
            {
                Assert.That(elapsed, Is.LessThan(maxSeconds), failure);
                yield return new WaitForFixedUpdate();
            }
        }

        private static int CountFullHeartsOnHud()
        {
            var root = Services.Get<UIRouter>().GetComponent<UIDocument>().rootVisualElement;
            return root.Q("hearts").Query(className: "hud-heart").Where(heart => !heart.ClassListContains("hud-heart--empty")).ToList().Count;
        }

        private sealed class SaveSpy : ISaveService
        {
            public List<string> Saved { get; } = new();

            public void Save<T>(string slot, T data) where T : class, IVersionedSaveData
            {
                Saved.Add(data is GameProgress progress ? $"{slot}: {progress.Scene}/{progress.CheckpointId}" : slot);
            }

            public bool TryLoad<T>(string slot, out T data) where T : class, IVersionedSaveData
            {
                data = null;
                return false;
            }

            public bool Exists(string slot) => false;

            public void Delete(string slot)
            {
            }
        }
    }
}
