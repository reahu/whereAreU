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
    /// Raised when the player's health changes, and once when the player spawns.
    /// </summary>
    public readonly struct PlayerHealthChanged : IEvent
    {
        public int Current { get; }
        public int Max { get; }

        public PlayerHealthChanged(int current, int max)
        {
            Current = current;
            Max = max;
        }
    }

    /// <summary>
    /// Raised when the player has no health left.
    /// </summary>
    public readonly struct PlayerDied : IEvent
    {
    }

    /// <summary>
    /// Raised when the player is back at the last checkpoint after dying.
    /// </summary>
    public readonly struct PlayerRespawned : IEvent
    {
    }

    /// <summary>
    /// Raised when the player reaches a checkpoint that was not the current one.
    /// </summary>
    public readonly struct CheckpointReached : IEvent
    {
        public string Scene { get; }
        public string CheckpointId { get; }

        public CheckpointReached(string scene, string checkpointId)
        {
            Scene = scene;
            CheckpointId = checkpointId;
        }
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

    /// <summary>
    /// Raised when a cutscene shows a line of text. An empty <see cref="TextKey"/> clears the subtitles.
    /// </summary>
    public readonly struct CutsceneLineChanged : IEvent
    {
        public string SpeakerKey { get; }
        public string TextKey { get; }

        public CutsceneLineChanged(string speakerKey, string textKey)
        {
            SpeakerKey = speakerKey;
            TextKey = textKey;
        }
    }

    /// <summary>
    /// Raised when a cutscene shows a full-screen picture. A null <see cref="Picture"/> hides it.
    /// </summary>
    public readonly struct CutscenePictureChanged : IEvent
    {
        public Sprite Picture { get; }

        public CutscenePictureChanged(Sprite picture)
        {
            Picture = picture;
        }
    }

    /// <summary>
    /// Raised when a cutscene fades one of its screen overlays in or out.
    /// </summary>
    public readonly struct CutsceneOverlayChanged : IEvent
    {
        public CutsceneOverlay Overlay { get; }
        public bool Visible { get; }
        public float Seconds { get; }

        public CutsceneOverlayChanged(CutsceneOverlay overlay, bool visible, float seconds)
        {
            Overlay = overlay;
            Visible = visible;
            Seconds = seconds;
        }
    }

    /// <summary>
    /// Screen overlays a cutscene can fade.
    /// </summary>
    public enum CutsceneOverlay
    {
        Blackout,
        Bars,
        Title,
    }

    /// <summary>
    /// Raised by the UI when the player has held the skip button long enough.
    /// </summary>
    public readonly struct CutsceneSkipRequested : IEvent
    {
    }

    /// <summary>
    /// Raised once when a cutscene has finished and the player has control.
    /// </summary>
    public readonly struct CutsceneEnded : IEvent
    {
        public bool WasSkipped { get; }

        public CutsceneEnded(bool wasSkipped)
        {
            WasSkipped = wasSkipped;
        }
    }

    /// <summary>
    /// Raised when the player's current goal changes. An empty <see cref="TextKey"/> clears it.
    /// </summary>
    public readonly struct ObjectiveChanged : IEvent
    {
        public string TextKey { get; }

        public ObjectiveChanged(string textKey)
        {
            TextKey = textKey;
        }
    }

    /// <summary>
    /// Raised when a control hint should be shown or hidden on the HUD.
    /// An empty <see cref="TextKey"/> clears the hint.
    /// </summary>
    public readonly struct HintChanged : IEvent
    {
        public string TextKey { get; }

        public HintChanged(string textKey)
        {
            TextKey = textKey;
        }
    }

    /// <summary>
    /// Raised when Pich calls out ("Where are you?"), carrying normalized viewport coordinates above Pich.
    /// </summary>
    public readonly struct PlayerCalled : IEvent
    {
        public Vector2 ViewportPosition { get; }
        public float DurationSeconds { get; }

        public PlayerCalled(Vector2 viewportPosition, float durationSeconds)
        {
            ViewportPosition = viewportPosition;
            DurationSeconds = durationSeconds;
        }
    }

    /// <summary>
    /// Raised when someone in hiding answers Pich's call, so the HUD can point toward them at the screen edge.
    /// </summary>
    public readonly struct CallAnswerMarkerRaised : IEvent
    {
        public Vector2 Direction { get; }
        public float DurationSeconds { get; }

        public CallAnswerMarkerRaised(Vector2 direction, float durationSeconds)
        {
            Direction = direction;
            DurationSeconds = durationSeconds;
        }
    }
}
