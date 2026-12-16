using NUnit.Framework;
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
    }
}
