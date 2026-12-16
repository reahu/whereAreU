using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using WhereAreU.Core;
using WhereAreU.Core.Events;
using WhereAreU.Core.Game;
using WhereAreU.Core.Input;

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// PlayMode tests verifying <see cref="GameFlow"/> pause/resume time-scale and input-map switching.
    /// </summary>
    public sealed class GameFlowTests
    {
        [UnityTest]
        public IEnumerator TogglePause_SwitchesTimeScaleInputMapsAndRaisesEvents()
        {
            yield return null;

            var flow = Services.Get<IGameFlow>();
            var input = Services.Get<InputReader>();

            Assert.That(flow.CurrentState, Is.EqualTo(GameState.Playing));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(input.IsGameplayEnabled, Is.True);
            Assert.That(input.IsUIEnabled, Is.False);

            var transitions = new List<GameStateChanged>();
            void OnStateChanged(GameStateChanged evt) => transitions.Add(evt);
            EventBus<GameStateChanged>.Subscribe(OnStateChanged);

            try
            {
                flow.TogglePause();
                Assert.That(flow.CurrentState, Is.EqualTo(GameState.Paused));
                Assert.That(Time.timeScale, Is.EqualTo(0f));
                Assert.That(input.IsGameplayEnabled, Is.False);
                Assert.That(input.IsUIEnabled, Is.True);

                flow.TogglePause();
                Assert.That(flow.CurrentState, Is.EqualTo(GameState.Playing));
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                Assert.That(input.IsGameplayEnabled, Is.True);
                Assert.That(input.IsUIEnabled, Is.False);

                Assert.That(transitions.Count, Is.EqualTo(2));
                Assert.That(transitions[0].From, Is.EqualTo(GameState.Playing));
                Assert.That(transitions[0].To, Is.EqualTo(GameState.Paused));
                Assert.That(transitions[1].From, Is.EqualTo(GameState.Paused));
                Assert.That(transitions[1].To, Is.EqualTo(GameState.Playing));
            }
            finally
            {
                EventBus<GameStateChanged>.Unsubscribe(OnStateChanged);
                if (flow.CurrentState == GameState.Paused)
                {
                    flow.TogglePause();
                }
            }
        }
    }
}
