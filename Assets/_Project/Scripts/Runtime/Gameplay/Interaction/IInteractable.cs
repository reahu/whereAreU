namespace WhereAreU.Gameplay.Interaction
{
    /// <summary>
    /// Contract for world objects that the player can interact with via <see cref="Interactor2D"/>.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>
        /// Short UI prompt text displayed while this interactable is focused.
        /// </summary>
        string Prompt { get; }

        /// <summary>
        /// Returns true if <paramref name="by"/> is currently allowed to interact with this object.
        /// </summary>
        bool CanInteract(Interactor2D by);

        /// <summary>
        /// Executes the interaction initiated by <paramref name="by"/>.
        /// </summary>
        void Interact(Interactor2D by);
    }
}
