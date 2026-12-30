using UnityEngine;

namespace WhereAreU.Gameplay.Level
{
    /// <summary>
    /// Implemented by anything in a level that reacts when Pich uses the Call button.
    /// </summary>
    public interface ICallResponder
    {
        /// <summary>
        /// Whether this responder is a hiding person (12 u range) or an enemy (8 u range).
        /// </summary>
        CallResponderKind ResponderKind { get; }

        /// <summary>
        /// World position used for Call range and edge-marker direction.
        /// </summary>
        Vector2 CallPosition { get; }

        /// <summary>
        /// True when this responder can currently react to a call.
        /// </summary>
        bool CanRespondToCall { get; }

        /// <summary>
        /// Called when Pich calls within this responder's hearing range.
        /// </summary>
        void OnCallHeard(Vector2 callOrigin);
    }
}
