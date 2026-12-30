namespace WhereAreU.Gameplay.Cutscene
{
    /// <summary>
    /// Carries out the steps chosen by <see cref="CutsceneSequencer"/>.
    /// </summary>
    public interface ICutsceneStage
    {
        /// <summary>
        /// Starts a step during normal playback.
        /// </summary>
        void Begin(in CutsceneStep step);

        /// <summary>
        /// Updates a running step. <paramref name="progress"/> goes from 0 to 1.
        /// </summary>
        void Progress(in CutsceneStep step, float progress);

        /// <summary>
        /// Puts everything the step controls into its exact end state. When skipping, this is called without
        /// <see cref="Begin"/>, so it must not depend on it.
        /// </summary>
        void Finish(in CutsceneStep step);
    }
}
