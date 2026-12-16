using NUnit.Framework;
using UnityEngine;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Unit tests covering derived side-view jump kinematics on <see cref="PlayerConfig"/>.
    /// </summary>
    public sealed class PlayerConfigTests
    {
        [Test]
        public void DerivedJumpPhysics_SatisfiesKinematicApexEquations()
        {
            var config = ScriptableObject.CreateInstance<PlayerConfig>();
            try
            {
                // Kinematics check: h = v0 * t + 0.5 * g * t^2 and v(t) = v0 + g * t = 0
                var t = config.TimeToApex;
                var v0 = config.JumpVelocity;
                var g = config.Gravity;

                var velocityAtApex = v0 + (g * t);
                var heightAtApex = (v0 * t) + (0.5f * g * t * t);

                Assert.That(g, Is.LessThan(0f));
                Assert.That(v0, Is.GreaterThan(0f));
                Assert.That(velocityAtApex, Is.EqualTo(0f).Within(0.001f));
                Assert.That(heightAtApex, Is.EqualTo(config.JumpHeight).Within(0.001f));
                Assert.That(config.GravityScale, Is.GreaterThan(0f));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
