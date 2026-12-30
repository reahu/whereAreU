using System;
using UnityEngine;
using WhereAreU.Core.Audio;

namespace WhereAreU.Gameplay.Cutscene
{
    /// <summary>
    /// What a <see cref="CutsceneStep"/> does. Append new values at the end.
    /// </summary>
    public enum CutsceneStepType
    {
        /// <summary>Only waits.</summary>
        Wait = 0,

        /// <summary>Shows a subtitle for the step's duration.</summary>
        Line = 1,

        /// <summary>Shows a full-screen picture until the next Picture step. No picture hides it.</summary>
        Picture = 2,

        /// <summary>Puts an actor somewhere, shown or hidden.</summary>
        Place = 3,

        /// <summary>Moves an actor in a straight line.</summary>
        Move = 4,

        /// <summary>Changes an actor's animation and facing.</summary>
        Clip = 5,

        /// <summary>Moves the cutscene camera. A duration of 0 is a cut. The zoom changes at once.</summary>
        Camera = 6,

        /// <summary>Changes the light colour.</summary>
        Light = 7,

        /// <summary>Fades the black screen in or out.</summary>
        Blackout = 8,

        /// <summary>Slides the black bars in or out.</summary>
        Bars = 9,

        /// <summary>Plays a sound effect. Skipping never plays it.</summary>
        Sound = 10,

        /// <summary>Changes the music. No music stops it.</summary>
        Music = 11,

        /// <summary>Shows the game title for the step's duration.</summary>
        Title = 12,

        /// <summary>Replaces an actor with the playable character.</summary>
        SwapToPlayer = 13,

        /// <summary>Sets the goal shown on the HUD.</summary>
        Objective = 14,
    }

    /// <summary>
    /// One instruction in a <see cref="CutsceneDefinition"/>. Each type uses only some of the fields.
    /// </summary>
    [Serializable]
    public struct CutsceneStep
    {
        [Tooltip("Reminder for people. Shown as the name of the step in the list.")]
        public string Note;

        public CutsceneStepType Type;

        [Tooltip("How long the step takes, in seconds.")]
        [Min(0f)]
        public float Seconds;

        [Tooltip("Start the next step at once instead of waiting for this one to finish.")]
        public bool InBackground;

        [Header("Text (Line, Objective)")]
        [Tooltip("Key of the speaker's name in Story.csv. Leave empty for no name.")]
        public string SpeakerKey;

        [Tooltip("Key of the text in Story.csv.")]
        public string TextKey;

        [Header("Actor (Place, Move, Clip, Swap To Player)")]
        [Tooltip("Id of the CutsceneActor in the scene.")]
        public string Actor;

        [Tooltip("Animation during the step.")]
        public CutsceneClip Clip;

        [Tooltip("Animation after a Move ends.")]
        public CutsceneClip EndClip;

        [Tooltip("1 looks right, -1 looks left, 0 keeps the current direction. Move always looks where it goes.")]
        [Range(-1, 1)]
        public int Facing;

        [Header("Values")]
        [Tooltip("Position in the scene (Place, Move, Camera).")]
        public Vector2 Position;

        [Tooltip("How close the camera is (Camera). 1 is the normal view, 2 is twice as close. Always a cut, never a slide.")]
        [Range(1, 3)]
        public int Zoom;

        [Tooltip("Visible or not (Place, Blackout, Bars).")]
        public bool Visible;

        [Tooltip("Light colour (Light).")]
        public Color Color;

        [Header("Assets")]
        public Sprite Picture;
        public SoundDefinition Sound;
        public AudioClip Music;

        /// <summary>
        /// True when both steps control the same thing, so they cannot run at the same time.
        /// </summary>
        public readonly bool SharesTargetWith(in CutsceneStep other)
        {
            if (UsesActor(Type) || UsesActor(other.Type))
            {
                return UsesActor(Type) && UsesActor(other.Type) && string.Equals(Actor, other.Actor, StringComparison.Ordinal);
            }

            return Type == other.Type && Type != CutsceneStepType.Wait;
        }

        private static bool UsesActor(CutsceneStepType type)
        {
            return type is CutsceneStepType.Place
                or CutsceneStepType.Move
                or CutsceneStepType.Clip
                or CutsceneStepType.SwapToPlayer;
        }
    }
}
