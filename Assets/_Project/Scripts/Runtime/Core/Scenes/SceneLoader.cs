using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using WhereAreU.Core.Events;

namespace WhereAreU.Core.Scenes
{
    /// <summary>
    /// Coordinates asynchronous scene loads with optional <see cref="IScreenFader"/> transitions
    /// and <see cref="SceneLoadStarted"/> / <see cref="SceneLoadCompleted"/> events.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SceneLoader : MonoBehaviour
    {
        /// <summary>
        /// True while a scene load is currently executing.
        /// </summary>
        public bool IsLoading { get; private set; }

        private void Awake()
        {
            Services.Register(this);
        }

        private void OnDestroy()
        {
            Services.Unregister(this);
        }

        /// <summary>
        /// Loads <paramref name="sceneName"/> asynchronously. Rejects concurrent calls while a load is in progress.
        /// </summary>
        public Awaitable LoadAsync(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                throw new ArgumentException("Scene name must be non-empty.", nameof(sceneName));
            }

            if (IsLoading)
            {
                throw new InvalidOperationException(
                    $"Cannot load scene '{sceneName}' while another scene load is already in progress.");
            }

            return LoadInternalAsync(sceneName);
        }

        private async Awaitable LoadInternalAsync(string sceneName)
        {
            var ct = destroyCancellationToken;
            IsLoading = true;
            try
            {
                EventBus<SceneLoadStarted>.Raise(new SceneLoadStarted(sceneName));

                if (Services.TryGet<IScreenFader>(out var fader))
                {
                    await fader.FadeOutAsync(ct);
                }

                ct.ThrowIfCancellationRequested();

                var loadOperation = SceneManager.LoadSceneAsync(sceneName);
                if (loadOperation == null)
                {
                    throw new InvalidOperationException(
                        $"SceneManager.LoadSceneAsync returned null for scene '{sceneName}'. Check Build Settings.");
                }

                await loadOperation;
                ct.ThrowIfCancellationRequested();

                EventBus<SceneLoadCompleted>.Raise(new SceneLoadCompleted(sceneName));

                if (Services.TryGet<IScreenFader>(out var faderAfterLoad))
                {
                    await faderAfterLoad.FadeInAsync(ct);
                }
            }
            finally
            {
                IsLoading = false;
            }
        }
    }
}
