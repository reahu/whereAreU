using System.Threading;
using UnityEngine;

namespace WhereAreU.Core.Scenes
{
    /// <summary>
    /// Contract for full-screen fade transitions used by <see cref="SceneLoader"/>.
    /// </summary>
    public interface IScreenFader
    {
        /// <summary>
        /// Fades the screen to opaque before a scene transition.
        /// </summary>
        Awaitable FadeOutAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Fades the screen back to clear after a scene transition finishes.
        /// </summary>
        Awaitable FadeInAsync(CancellationToken cancellationToken = default);
    }
}
