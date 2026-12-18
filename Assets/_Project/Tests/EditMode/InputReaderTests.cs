using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;
using WhereAreU.Core.Input;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Unit tests covering <see cref="InputReader"/> action-map switching and disposal.
    /// </summary>
    public sealed class InputReaderTests
    {
        private InputReader _reader;

        [SetUp]
        public void SetUp()
        {
            _reader = new InputReader();
        }

        [TearDown]
        public void TearDown()
        {
            _reader?.Dispose();
            _reader = null;
        }

        [Test]
        public void MapSwitching_TogglesGameplayAndUIExclusively()
        {
            Assert.That(_reader.IsGameplayEnabled, Is.False);
            Assert.That(_reader.IsUIEnabled, Is.False);

            _reader.EnableGameplayInput();
            Assert.That(_reader.IsGameplayEnabled, Is.True);
            Assert.That(_reader.IsUIEnabled, Is.False);

            _reader.EnableUIInput();
            Assert.That(_reader.IsGameplayEnabled, Is.False);
            Assert.That(_reader.IsUIEnabled, Is.True);

            _reader.DisableAll();
            Assert.That(_reader.IsGameplayEnabled, Is.False);
            Assert.That(_reader.IsUIEnabled, Is.False);
        }

        [Test]
        public void Dispose_DisablesAllActionMapsAndIsIdempotent()
        {
            _reader.EnableGameplayInput();
            Assert.That(_reader.IsGameplayEnabled, Is.True);

            _reader.Dispose();

            Assert.That(_reader.IsGameplayEnabled, Is.False);
            Assert.That(_reader.IsUIEnabled, Is.False);
            Assert.DoesNotThrow(() => _reader.Dispose());
        }

        [Test]
        public void GameInputAsset_PlayerMapHasCombatActionsAndExpectedBindings()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Project/Settings/Input/GameInput.inputactions");
            Assert.That(asset != null, Is.True, "GameInput.inputactions must exist.");

            var playerMap = asset.FindActionMap("Player", throwIfNotFound: true);

            var attack = playerMap.FindAction("Attack", throwIfNotFound: true);
            Assert.That(attack.bindings.Any(b => b.path == "<Keyboard>/j"), Is.True, "Attack must bind <Keyboard>/j.");

            var dodge = playerMap.FindAction("Dodge", throwIfNotFound: true);
            Assert.That(dodge.bindings.Any(b => b.path == "<Keyboard>/k"), Is.True, "Dodge must bind <Keyboard>/k.");
            Assert.That(dodge.bindings.Any(b => b.path == "<Gamepad>/rightShoulder"), Is.True, "Dodge must bind <Gamepad>/rightShoulder.");

            var skill1 = playerMap.FindAction("Skill1", throwIfNotFound: true);
            Assert.That(skill1.bindings.Any(b => b.path == "<Keyboard>/u"), Is.True, "Skill1 must bind <Keyboard>/u.");
            Assert.That(skill1.bindings.Any(b => b.path == "<Mouse>/rightButton"), Is.True, "Skill1 must bind <Mouse>/rightButton.");
            Assert.That(skill1.bindings.Any(b => b.path == "<Gamepad>/rightTrigger"), Is.True, "Skill1 must bind <Gamepad>/rightTrigger.");

            var skill2 = playerMap.FindAction("Skill2", throwIfNotFound: true);
            Assert.That(skill2.bindings.Any(b => b.path == "<Keyboard>/i"), Is.True, "Skill2 must bind <Keyboard>/i.");
            Assert.That(skill2.bindings.Any(b => b.path == "<Gamepad>/leftTrigger"), Is.True, "Skill2 must bind <Gamepad>/leftTrigger.");
        }
    }
}
