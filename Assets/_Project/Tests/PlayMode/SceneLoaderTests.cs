using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using WhereAreU.Core;
using WhereAreU.Core.Common;
using WhereAreU.Core.Scenes;

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// PlayMode tests verifying <see cref="SceneLoader"/> concurrency rejection.
    /// </summary>
    public sealed class SceneLoaderTests
    {
        [UnityTest]
        public IEnumerator LoadAsync_RejectsConcurrentLoadWhileInProgress()
        {
            yield return null;

            var loader = Services.Get<SceneLoader>();
            Assert.That(loader.IsLoading, Is.False);

            var firstLoad = loader.LoadAsync(SceneNames.MainMenu);
            Assert.That(loader.IsLoading, Is.True);

            Assert.Throws<InvalidOperationException>(() => loader.LoadAsync(SceneNames.Level_01));

            while (!firstLoad.IsCompleted)
            {
                yield return null;
            }

            Assert.That(loader.IsLoading, Is.False);
        }
    }
}
