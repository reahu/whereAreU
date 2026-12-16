using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using WhereAreU.Core.Events;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Unit tests covering <see cref="EventBus{T}"/> and <see cref="EventBusRegistry"/>.
    /// </summary>
    public sealed class EventBusTests
    {
        private readonly struct TestEvent : IEvent
        {
            public int Value { get; }

            public TestEvent(int value)
            {
                Value = value;
            }
        }

        private readonly struct OtherEvent : IEvent
        {
        }

        [SetUp]
        public void SetUp()
        {
            EventBusRegistry.ClearAll();
        }

        [TearDown]
        public void TearDown()
        {
            EventBusRegistry.ClearAll();
        }

        [Test]
        public void SubscribeRaiseUnsubscribe_DeliversOnlyWhileSubscribed()
        {
            var received = new List<int>();
            void Handler(TestEvent evt) => received.Add(evt.Value);

            EventBus<TestEvent>.Subscribe(Handler);
            EventBus<TestEvent>.Raise(new TestEvent(42));
            EventBus<TestEvent>.Unsubscribe(Handler);
            EventBus<TestEvent>.Raise(new TestEvent(99));

            Assert.That(received, Is.EqualTo(new[] { 42 }));
        }

        [Test]
        public void UnsubscribeDuringRaise_DoesNotBreakRemainingHandlers()
        {
            var calls = new List<string>();
            Action<TestEvent> first = null;
            first = _ =>
            {
                calls.Add("first");
                EventBus<TestEvent>.Unsubscribe(first);
            };
            void Second(TestEvent _) => calls.Add("second");

            EventBus<TestEvent>.Subscribe(first);
            EventBus<TestEvent>.Subscribe(Second);

            EventBus<TestEvent>.Raise(new TestEvent(1));
            EventBus<TestEvent>.Raise(new TestEvent(2));

            Assert.That(calls, Is.EqualTo(new[] { "first", "second", "second" }));
        }

        [Test]
        public void ThrowingHandler_DoesNotStopSubsequentHandlers()
        {
            var secondCalled = false;

            void Throwing(TestEvent _) => throw new InvalidOperationException("Boom");
            void Healthy(TestEvent _) => secondCalled = true;

            EventBus<TestEvent>.Subscribe(Throwing);
            EventBus<TestEvent>.Subscribe(Healthy);

            LogAssert.Expect(LogType.Exception, "InvalidOperationException: Boom");
            EventBus<TestEvent>.Raise(new TestEvent(7));

            Assert.That(secondCalled, Is.True);
        }

        [Test]
        public void ClearAll_EmptiesEveryRegisteredBus()
        {
            var called = 0;
            EventBus<TestEvent>.Subscribe(_ => called++);
            EventBus<OtherEvent>.Subscribe(_ => called++);

            EventBusRegistry.ClearAll();

            EventBus<TestEvent>.Raise(new TestEvent(1));
            EventBus<OtherEvent>.Raise(new OtherEvent());

            Assert.That(called, Is.EqualTo(0));
        }
    }
}
