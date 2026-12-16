using System;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;
using WhereAreU.Core.Scenes;

namespace WhereAreU.UI.Screens
{
    /// <summary>
    /// Full-screen black fade overlay implementing <see cref="IScreenFader"/> using unscaled time
    /// so transitions complete smoothly even while paused.
    /// </summary>
    public sealed class ScreenFader : IScreenFader
    {
        private readonly VisualElement _fadeElement;
        private readonly float _durationSeconds;

        public ScreenFader(VisualElement fadeElement, float durationSeconds = 0.2f)
        {
            _fadeElement = fadeElement ?? throw new ArgumentNullException(nameof(fadeElement));
            _durationSeconds = Mathf.Max(0f, durationSeconds);
            _fadeElement.style.opacity = 0f;
            _fadeElement.style.display = DisplayStyle.None;
        }

        /// <inheritdoc />
        public async Awaitable FadeOutAsync(CancellationToken cancellationToken = default)
        {
            _fadeElement.style.display = DisplayStyle.Flex;
            await AnimateOpacityAsync(0f, 1f, cancellationToken);
        }

        /// <inheritdoc />
        public async Awaitable FadeInAsync(CancellationToken cancellationToken = default)
        {
            await AnimateOpacityAsync(1f, 0f, cancellationToken);
            _fadeElement.style.display = DisplayStyle.None;
        }

        private async Awaitable AnimateOpacityAsync(float from, float to, CancellationToken cancellationToken)
        {
            if (_durationSeconds <= 0f)
            {
                _fadeElement.style.opacity = to;
                return;
            }

            var elapsed = 0f;
            _fadeElement.style.opacity = from;

            while (elapsed < _durationSeconds)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await Awaitable.NextFrameAsync(cancellationToken);
                elapsed += Time.unscaledDeltaTime;
                var t = Mathf.Clamp01(elapsed / _durationSeconds);
                _fadeElement.style.opacity = Mathf.Lerp(from, to, t);
            }

            _fadeElement.style.opacity = to;
        }
    }
}
