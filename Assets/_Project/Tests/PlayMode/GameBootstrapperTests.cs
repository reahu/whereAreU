using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// Verifies that <c>GameBootstrapper</c> instantiates the persistent <c>[Systems]</c> root on Play Mode start.
    /// </summary>
    public sealed class GameBootstrapperTests
    {
        [UnityTest]
        public IEnumerator Boot_InstantiatesSystemsPrefabBeforeFirstScene()
        {
            yield return null;

            var systems = GameObject.Find("[Systems]");
            Assert.That(systems != null, Is.True, "Expected [Systems] to be instantiated by GameBootstrapper.");
        }
    }
}
