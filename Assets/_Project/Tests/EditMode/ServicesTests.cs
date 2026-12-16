using System;
using NUnit.Framework;
using WhereAreU.Core;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Unit tests covering the static <see cref="Services"/> registry.
    /// </summary>
    public sealed class ServicesTests
    {
        private interface IDummyService
        {
        }

        private sealed class DummyService : IDummyService
        {
        }

        [SetUp]
        public void SetUp()
        {
            Services.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            Services.Reset();
        }

        [Test]
        public void RegisterAndGet_ReturnsRegisteredInstance()
        {
            var instance = new DummyService();
            Services.Register<IDummyService>(instance);

            Assert.That(Services.Get<IDummyService>(), Is.SameAs(instance));
            Assert.That(Services.TryGet<IDummyService>(out var found), Is.True);
            Assert.That(found, Is.SameAs(instance));
        }

        [Test]
        public void GetMissingService_ThrowsInvalidOperationExceptionWithName()
        {
            var ex = Assert.Throws<InvalidOperationException>(() => Services.Get<IDummyService>());
            Assert.That(ex.Message, Does.Contain(nameof(IDummyService)));
        }

        [Test]
        public void RegisterDuplicate_ThrowsInvalidOperationException()
        {
            Services.Register<IDummyService>(new DummyService());
            Assert.Throws<InvalidOperationException>(() => Services.Register<IDummyService>(new DummyService()));
        }

        [Test]
        public void UnregisterAndReset_RemovesServices()
        {
            var instance = new DummyService();
            Services.Register<IDummyService>(instance);
            Services.Unregister<IDummyService>(instance);

            Assert.That(Services.TryGet<IDummyService>(out _), Is.False);

            Services.Register<IDummyService>(instance);
            Services.Reset();

            Assert.That(Services.TryGet<IDummyService>(out _), Is.False);
        }
    }
}
