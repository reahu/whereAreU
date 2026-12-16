using UnityEngine;

namespace WhereAreU.Core.Audio
{
    /// <summary>
    /// Contract for music crossfading, pooled sound effects, and mixer channel volume control.
    /// </summary>
    public interface IAudioService
    {
        /// <summary>
        /// Crossfades to <paramref name="clip"/> over <paramref name="fadeSeconds"/> using unscaled time.
        /// </summary>
        void PlayMusic(AudioClip clip, float fadeSeconds = 0.5f);

        /// <summary>
        /// Fades out the currently playing music over <paramref name="fadeSeconds"/> using unscaled time.
        /// </summary>
        void StopMusic(float fadeSeconds = 0.5f);

        /// <summary>
        /// Plays a pooled sound effect, optionally spatialized at <paramref name="position"/>.
        /// </summary>
        void PlaySfx(SoundDefinition sound, Vector3? position = null);

        /// <summary>
        /// Sets the volume for <paramref name="channel"/> from a normalized linear 0..1 value.
        /// </summary>
        void SetVolume(AudioChannel channel, float linear01);
    }
}
