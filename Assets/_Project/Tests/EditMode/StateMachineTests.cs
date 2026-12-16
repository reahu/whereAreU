using System;
using System.Collections.Generic;
using NUnit.Framework;
using WhereAreU.Core.StateMachine;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Unit tests covering <see cref="StateMachine"/> transition ordering and re-entrancy queuing.
    /// </summary>
    public sealed class StateMachineTests
    {
        private sealed class RecordingState : IState
        {
            private readonly string _name;
            private readonly List<string> _log;
            private readonly Action _onEnter;

            public RecordingState(string name, List<string> log, Action onEnter = null)
            {
                _name = name;
                _log = log;
                _onEnter = onEnter;
            }

            public void Enter()
            {
                _log.Add($"{_name}:Enter");
                _onEnter?.Invoke();
            }

            public void Exit()
            {
                _log.Add($"{_name}:Exit");
            }

            public void Tick(float deltaTime)
            {
                _log.Add($"{_name}:Tick");
            }

            public void FixedTick(float fixedDeltaTime)
            {
                _log.Add($"{_name}:FixedTick");
            }
        }

        [Test]
        public void ChangeState_CallsExitBeforeEnterAndNotifiesSubscribers()
        {
            var log = new List<string>();
            var fsm = new StateMachine();
            var stateA = new RecordingState("A", log);
            var stateB = new RecordingState("B", log);
            var changes = new List<(IState From, IState To)>();

            fsm.StateChanged += (from, to) => changes.Add((from, to));

            fsm.ChangeState(stateA);
            fsm.Tick(0.016f);
            fsm.FixedTick(0.02f);
            fsm.ChangeState(stateB);

            Assert.That(log, Is.EqualTo(new[]
            {
                "A:Enter",
                "A:Tick",
                "A:FixedTick",
                "A:Exit",
                "B:Enter",
            }));
            Assert.That(fsm.CurrentState, Is.SameAs(stateB));
            Assert.That(changes.Count, Is.EqualTo(2));
            Assert.That(changes[0].From, Is.Null);
            Assert.That(changes[0].To, Is.SameAs(stateA));
            Assert.That(changes[1].From, Is.SameAs(stateA));
            Assert.That(changes[1].To, Is.SameAs(stateB));
        }

        [Test]
        public void ChangeStateInsideEnter_IsQueuedNotReentered()
        {
            var log = new List<string>();
            var fsm = new StateMachine();
            RecordingState stateB = null;
            var stateA = new RecordingState("A", log, () =>
            {
                fsm.ChangeState(stateB);
                log.Add("A:EnterDone");
            });
            stateB = new RecordingState("B", log);

            fsm.ChangeState(stateA);

            Assert.That(log, Is.EqualTo(new[]
            {
                "A:Enter",
                "A:EnterDone",
                "A:Exit",
                "B:Enter",
            }));
            Assert.That(fsm.CurrentState, Is.SameAs(stateB));
        }
    }
}
