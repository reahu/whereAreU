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
using WhereAreU.Core.Game;
using WhereAreU.Core.Save;
using WhereAreU.Core.Scenes;
using WhereAreU.Core.Text;
using WhereAreU.Gameplay.Combat;
using WhereAreU.Gameplay.Cutscene;
using WhereAreU.Gameplay.Enemies;
using WhereAreU.Gameplay.Level;
using WhereAreU.Gameplay.Player;
using WhereAreU.Gameplay.Player.Skills;
using WhereAreU.UI;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// End-to-end M3 PlayMode checks for <c>Level_01</c>: locked throwing knife in levels vs sandboxes,
    /// full traversal from x = 10 to the exit, climbing out of both the dry canal and the pond on either side,
    /// and the R2 exit sequence returning to the main menu.
    /// </summary>
    public sealed class Level01PlayModeTests
    {
        private const string SandboxCombatPath = "Assets/_Project/Scenes/Sandbox/Sandbox_Combat.unity";
        private const float StandingHeight = 0.5f;

        private ISaveService _realSaves;
        private SaveSpy _saves;
        private bool _swappedSaves;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SwapSaveService();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;

            // Never leave an async scene fade transition running into the next test.
            if (Services.TryGet<SceneLoader>(out var loader))
            {
                var start = Time.realtimeSinceStartup;
                while (loader.IsLoading && Time.realtimeSinceStartup - start < 5f)
                {
                    yield return null;
                }
            }

            if (Services.TryGet<IGameFlow>(out var flow) && flow.CurrentState == GameState.Cutscene)
            {
                flow.EndCutscene();
            }

            RestoreSaveService();
            yield return SceneManager.LoadSceneAsync(SceneNames.MainMenu, LoadSceneMode.Single);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ThrowingKnife_IsLockedAndHiddenInLevel01_AndUnlockedInSandbox()
        {
            yield return LoadLevel01AndSkipOpening();

            var motor = Object.FindAnyObjectByType<PlayerMotor2D>();
            Assert.That(motor != null, Is.True, "Player must be active after skipping the opening cutscene.");
            var actions = motor.GetComponent<PlayerActions>();
            var skills = motor.GetComponent<PlayerSkills>();

            Assert.That(skills.IsSlotUnlocked(0), Is.True, "Lunge Strike should stay unlocked in Level_01.");
            Assert.That(skills.IsSlotUnlocked(1), Is.False, "Throwing Knife must be locked in Level_01.");
            Assert.That(actions.IsSkillLocked(1), Is.True);

            // Pressing slot 1 does nothing and spawns no knife.
            actions.RequestSkill(1);
            yield return Wait(0.15f);
            Assert.That(actions.CurrentAction, Is.EqualTo(PlayerAction.None));
            for (var i = 0; i < skills.KnifePool.Length; i++)
            {
                Assert.That(skills.KnifePool[i].IsActive, Is.False);
            }

            // HUD hides slot 1 while keeping slot 0 visible.
            yield return new WaitForSecondsRealtime(0.1f);
            var uiRoot = Services.Get<UIRouter>().GetComponent<UIDocument>().rootVisualElement;
            var slot0 = uiRoot.Q<VisualElement>("skill-slot-0");
            var slot1 = uiRoot.Q<VisualElement>("skill-slot-1");
            Assert.That(slot0.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(slot1.style.display.value, Is.EqualTo(DisplayStyle.None));

            // In Sandbox_Combat, slot 1 is unlocked, visible, and fires a knife.
            Time.captureDeltaTime = 0f;
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(SandboxCombatPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return new WaitForSecondsRealtime(0.15f);

            var sandboxMotor = Object.FindAnyObjectByType<PlayerMotor2D>();
            Assert.That(sandboxMotor != null, Is.True);
            sandboxMotor.GetComponent<PlayerController>().enabled = false;
            var sandboxActions = sandboxMotor.GetComponent<PlayerActions>();
            var sandboxSkills = sandboxMotor.GetComponent<PlayerSkills>();

            Assert.That(sandboxSkills.IsSlotUnlocked(1), Is.True, "Throwing Knife must stay unlocked in sandboxes.");
            Assert.That(slot1.style.display.value, Is.EqualTo(DisplayStyle.Flex));

            sandboxActions.RequestSkill(1);
            yield return new WaitForFixedUpdate();
            Assert.That(sandboxActions.CurrentAction, Is.EqualTo(PlayerAction.Skill));
            Assert.That(sandboxActions.ActiveSkillSlot, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Bot_RunsFromX10ToExitWithSpearmenOff()
        {
            yield return LoadLevel01AndSkipOpening();

            foreach (var spearman in Object.FindObjectsByType<Spearman>(FindObjectsInactive.Include))
            {
                spearman.gameObject.SetActive(false);
            }

            var motor = Object.FindAnyObjectByType<PlayerMotor2D>();
            var actions = motor.GetComponent<PlayerActions>();
            var vitals = motor.GetComponent<PlayerVitals>();
            var exit = Object.FindAnyObjectByType<LevelExit>();
            Assert.That(exit != null, Is.True);

            motor.Teleport(new Vector2(10f, StandingHeight));
            yield return Wait(0.1f);

            var worldMask = Layers.Mask(Layers.World);
            var triggerMask = Layers.Mask(Layers.Trigger);
            var wideGapPendingDash = false;
            var seconds = 0f;

            while (!exit.IsTriggered && seconds < 45f)
            {
                motor.SetMoveInput(Vector2.right);
                var pos = (Vector2)motor.transform.position;

                if (motor.IsGrounded)
                {
                    wideGapPendingDash = false;

                    var wallAhead = Physics2D.Raycast(new Vector2(pos.x, pos.y - 0.1f), Vector2.right, 1.05f, worldMask);
                    var hazardHit = Physics2D.Raycast(new Vector2(pos.x, pos.y - 0.2f), Vector2.right, 1.7f, triggerMask);
                    var hazardAhead = hazardHit.collider != null && hazardHit.collider.GetComponent<Hazard>() != null;
                    var floorAhead = Physics2D.Raycast(new Vector2(pos.x + 0.55f, pos.y - 0.35f), Vector2.down, 0.45f, worldMask);

                    if (wallAhead.collider != null || hazardAhead)
                    {
                        motor.RequestJump();
                    }
                    else if (floorAhead.collider == null)
                    {
                        var farBank = Physics2D.Raycast(new Vector2(pos.x + 4.6f, pos.y), Vector2.down, 1.0f, worldMask);
                        wideGapPendingDash = farBank.collider == null;
                        motor.RequestJump();
                    }
                }
                else if (wideGapPendingDash && motor.VerticalSpeed < 3.5f && actions.CurrentAction == PlayerAction.None)
                {
                    actions.RequestDodge();
                    wideGapPendingDash = false;
                }

                yield return new WaitForFixedUpdate();
                seconds += Time.fixedDeltaTime;
            }

            Assert.That(exit.IsTriggered, Is.True, $"Bot stalled near x = {motor.transform.position.x:F2}, y = {motor.transform.position.y:F2} after {seconds:F1} s.");
            Assert.That(vitals.Health.Current, Is.EqualTo(5), "Bot should reach the exit without taking damage from stakes.");
        }

        [UnityTest]
        public IEnumerator Bot_FallsIntoCanalAndPond_AndClimbsOutBothSidesUnhurt()
        {
            yield return LoadLevel01AndSkipOpening();

            foreach (var spearman in Object.FindObjectsByType<Spearman>(FindObjectsInactive.Include))
            {
                spearman.gameObject.SetActive(false);
            }

            var motor = Object.FindAnyObjectByType<PlayerMotor2D>();
            var vitals = motor.GetComponent<PlayerVitals>();

            // Dry canal (x = 48..51.5, bed y = -1.5): climb out right and left.
            yield return ClimbOutCheck(motor, vitals, startX: 49.75f, direction: 1f, targetX: 52.2f, "canal right");
            yield return ClimbOutCheck(motor, vitals, startX: 49.75f, direction: -1f, targetX: 47.2f, "canal left");

            // Pond (x = 71..77, bed y = -1.5): climb out right and left.
            yield return ClimbOutCheck(motor, vitals, startX: 74f, direction: 1f, targetX: 77.8f, "pond right");
            yield return ClimbOutCheck(motor, vitals, startX: 74f, direction: -1f, targetX: 70.2f, "pond left");
        }

        [UnityTest]
        public IEnumerator LevelExit_ShowsEndTextAndReturnsToMainMenu()
        {
            yield return LoadLevel01AndSkipOpening();

            var motor = Object.FindAnyObjectByType<PlayerMotor2D>();
            var exit = Object.FindAnyObjectByType<LevelExit>();
            var flow = Services.Get<IGameFlow>();
            var loader = Services.Get<SceneLoader>();
            var router = Services.Get<UIRouter>();
            var expectedText = Services.Get<ITextTable>().Get(exit.EndTextKey);

            motor.Teleport(new Vector2(exit.transform.position.x - 2f, StandingHeight));
            yield return Wait(0.1f);

            // Walk into the exit trigger.
            var elapsed = 0f;
            while (!exit.IsTriggered && elapsed < 3f)
            {
                motor.SetMoveInput(Vector2.right);
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            Assert.That(exit.IsTriggered, Is.True, "Player never triggered LevelExit.");
            yield return null;

            Assert.That(flow.CurrentState, Is.EqualTo(GameState.Cutscene));
            Assert.That(router.Cutscene.IsOverlayVisible(CutsceneOverlay.Blackout), Is.True);
            Assert.That(router.Cutscene.LineText, Is.EqualTo(expectedText));

            // Advance the 3 s scaled end-card timer quickly, then switch back to real time for the unscaled ScreenFader.
            yield return Wait(3.2f);
            Time.captureDeltaTime = 0f;

            var realStart = Time.realtimeSinceStartup;
            while ((loader.IsLoading
                || !string.Equals(SceneManager.GetActiveScene().name, SceneNames.MainMenu, StringComparison.Ordinal)
                || flow.CurrentState != GameState.MainMenu)
                && Time.realtimeSinceStartup - realStart < 8f)
            {
                yield return null;
            }

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SceneNames.MainMenu));
            Assert.That(flow.CurrentState, Is.EqualTo(GameState.MainMenu));
        }

        [UnityTest]
        public IEnumerator HidingStudent_DropsOffRoofOntoGroundInsteadOfWalkingOnSky()
        {
            yield return LoadLevel01AndSkipOpening();

            foreach (var spearman in Object.FindObjectsByType<Spearman>(FindObjectsInactive.Include))
            {
                spearman.gameObject.SetActive(false);
            }

            var motor = Object.FindAnyObjectByType<PlayerMotor2D>();
            var student = Object.FindAnyObjectByType<HidingStudent>();
            Assert.That(student != null, Is.True, "Level_01 must contain a HidingStudent.");

            var startPos = student.transform.position;
            motor.Teleport(new Vector2(startPos.x - 1.2f, startPos.y + StandingHeight));
            yield return Wait(0.15f);

            Assert.That(student.IsFleeing, Is.True, "Approaching the hiding student should startle them into fleeing.");

            var touchedGroundFloor = false;
            var landedOnLowerStep = false;
            var walkedOnSkyPastStep = false;
            var seconds = 0f;

            while (student.gameObject.activeInHierarchy && seconds < 10f)
            {
                var pos = student.transform.position;
                if (student.IsGrounded && pos.y > 2.4f && pos.y < 3.1f)
                {
                    landedOnLowerStep = true;
                }

                if (student.IsGrounded && Mathf.Abs(pos.y) < 0.15f)
                {
                    touchedGroundFloor = true;
                }

                // Past the left edge of RoofStep_01 (x < 120) the student must have descended to ground level, never hovering at roof height.
                if (pos.x < 120f && pos.y > 0.5f)
                {
                    walkedOnSkyPastStep = true;
                }

                yield return null;
                seconds += Time.fixedDeltaTime;
            }

            Assert.That(walkedOnSkyPastStep, Is.False, "HidingStudent stayed floating in the sky after leaving the roof.");
            Assert.That(landedOnLowerStep, Is.True, "HidingStudent should drop onto the lower roof step along the way down.");
            Assert.That(touchedGroundFloor, Is.True, "HidingStudent should land on the ground floor and run off along it.");
            Assert.That(student.gameObject.activeInHierarchy, Is.False, "HidingStudent should disable cleanly once off-screen left.");
        }

        private IEnumerator ClimbOutCheck(
            PlayerMotor2D motor,
            PlayerVitals vitals,
            float startX,
            float direction,
            float targetX,
            string label)
        {
            var worldMask = Layers.Mask(Layers.World);
            motor.Teleport(new Vector2(startX, -0.8f));
            yield return Wait(0.25f);
            Assert.That(motor.transform.position.y, Is.LessThan(-0.5f), $"Should have fallen into {label}.");

            var seconds = 0f;
            while (seconds < 6f)
            {
                var pos = (Vector2)motor.transform.position;
                var reached = direction > 0f ? pos.x >= targetX : pos.x <= targetX;
                if (reached && pos.y >= 0.2f && motor.IsGrounded)
                {
                    break;
                }

                motor.SetMoveInput(new Vector2(direction, 0f));
                if (motor.IsGrounded)
                {
                    var wall = Physics2D.Raycast(new Vector2(pos.x, pos.y - 0.1f), new Vector2(direction, 0f), 1.0f, worldMask);
                    if (wall.collider != null)
                    {
                        motor.RequestJump();
                    }
                }

                yield return new WaitForFixedUpdate();
                seconds += Time.fixedDeltaTime;
            }

            var finalPos = (Vector2)motor.transform.position;
            var climbedOut = (direction > 0f ? finalPos.x >= targetX : finalPos.x <= targetX) && finalPos.y >= 0.2f;
            Assert.That(climbedOut, Is.True, $"Failed to climb out ({label}); ended at {finalPos}.");
            Assert.That(vitals.Health.Current, Is.EqualTo(5), $"Falling into {label} must not cost hearts.");
        }

        private IEnumerator LoadLevel01AndSkipOpening()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Level_01, LoadSceneMode.Single);
            yield return null;

            Time.captureDeltaTime = Time.fixedDeltaTime;

            var flow = Services.Get<IGameFlow>();
            var director = Object.FindAnyObjectByType<CutsceneDirector>();
            if (director != null && director.IsRunning)
            {
                EventBus<CutsceneSkipRequested>.Raise(new CutsceneSkipRequested());
                var safety = 0f;
                while ((director.IsRunning || flow.CurrentState == GameState.Cutscene) && safety < 2f)
                {
                    yield return null;
                    safety += Time.fixedDeltaTime;
                }
            }

            var controller = Object.FindAnyObjectByType<PlayerController>();
            if (controller != null)
            {
                controller.enabled = false;
            }

            yield return Wait(0.1f);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (var elapsed = 0f; elapsed < seconds; elapsed += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        private void SwapSaveService()
        {
            if (_swappedSaves || !Services.TryGet<ISaveService>(out _realSaves))
            {
                return;
            }

            _saves = new SaveSpy();
            Services.Unregister(_realSaves);
            Services.Register<ISaveService>(_saves);
            _swappedSaves = true;
        }

        private void RestoreSaveService()
        {
            if (!_swappedSaves)
            {
                return;
            }

            Services.Unregister<ISaveService>(_saves);
            Services.Register(_realSaves);
            _swappedSaves = false;
        }

        private sealed class SaveSpy : ISaveService
        {
            public List<string> Saved { get; } = new();

            public void Save<T>(string slot, T data) where T : class, IVersionedSaveData
            {
                Saved.Add(slot);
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
