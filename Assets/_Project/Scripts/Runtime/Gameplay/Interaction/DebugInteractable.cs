using UnityEngine;
using WhereAreU.Core.Common;

namespace WhereAreU.Gameplay.Interaction
{
    /// <summary>
    /// Simple sandbox interactable that logs when triggered. For development scenes only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DebugInteractable : MonoBehaviour, IInteractable
    {
        [Header("Debug Interaction")]
        [Tooltip("Prompt text displayed when the player approaches this interactable.")]
        [SerializeField] private string _prompt = "Inspect";

        /// <inheritdoc />
        public string Prompt => _prompt;

        /// <inheritdoc />
        public bool CanInteract(Interactor2D by)
        {
            return isActiveAndEnabled && by != null;
        }

        /// <inheritdoc />
        public void Interact(Interactor2D by)
        {
            Log.Info($"[DebugInteractable] '{name}' interacted by '{by.name}'.", this);
        }
    }
}
