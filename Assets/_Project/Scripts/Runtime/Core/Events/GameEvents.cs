using UnityEngine;
using WhereAreU.Core.Game;

namespace WhereAreU.Core.Events
{
    /// <summary>
    /// Raised when the game flow transitions between lifecycle states.
    /// </summary>
    public readonly struct GameStateChanged : IEvent
    {
        public GameState From { get; }
        public GameState To { get; }

        public GameStateChanged(GameState from, GameState to)
        {
            From = from;
            To = to;
        }
    }

    /// <summary>
    /// Raised before an asynchronous scene load begins.
    /// </summary>
    public readonly struct SceneLoadStarted : IEvent
    {
        public string Scene { get; }

        public SceneLoadStarted(string scene)
        {
            Scene = scene;
        }
    }

    /// <summary>
    /// Raised after an asynchronous scene load completes.
    /// </summary>
    public readonly struct SceneLoadCompleted : IEvent
    {
        public string Scene { get; }

        public SceneLoadCompleted(string scene)
        {
            Scene = scene;
        }
    }

    /// <summary>
    /// Raised when a player instance finishes spawning into a scene.
    /// </summary>
    public readonly struct PlayerSpawned : IEvent
    {
        public Transform Player { get; }

        public PlayerSpawned(Transform player)
        {
            Player = player;
        }
    }

    /// <summary>
    /// Raised when the active player instance is despawned or destroyed.
    /// </summary>
    public readonly struct PlayerDespawned : IEvent
    {
    }

    /// <summary>
    /// Raised when the player's currently focused interactable target changes.
    /// </summary>
    public readonly struct InteractionTargetChanged : IEvent
    {
        public bool HasTarget { get; }
        public string Prompt { get; }

        public InteractionTargetChanged(bool hasTarget, string prompt)
        {
            HasTarget = hasTarget;
            Prompt = prompt;
        }
    }

    /// <summary>
    /// Raised after player settings are applied or updated.
    /// </summary>
    public readonly struct SettingsChanged : IEvent
    {
    }
}
