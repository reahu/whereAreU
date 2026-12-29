using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using WhereAreU.Core.Audio;
using WhereAreU.Gameplay.Cutscene;

namespace WhereAreU.Editor.Story
{
    /// <summary>
    /// First version of the opening's step list, following <c>Docs/storyGame/chapter1_v2.txt</c>. Used only to create
    /// <c>Cutscene_Opening.asset</c>. After that, change the asset in the Inspector, not this file.
    /// </summary>
    internal sealed class OpeningCutsceneScript
    {
        internal const string PicturesFolder = "Assets/_Project/Art/Cutscenes/Opening";
        internal const int CrowdCount = 8;

        // Where things are. The library is centred on x = -60, the courtyard on x = 0, and both floors are at y = 0.
        internal const float CameraY = 3.625f;
        private const float CloseCameraY = 1.75f;
        private const float DeskX = -59.2f;
        internal const float LibraryX = -60f;
        internal const float LibraryDoorX = -51.5f;
        internal const float ProfessorX = -67.2f;
        internal const float FriendX = -60f;
        internal const float HeroSeatX = -58.4f;
        internal const float StudentAX = -62.3f;
        internal const float StudentBX = -56f;
        internal const float StudentCX = -54.4f;
        private const float CourtyardDoorX = -17f;
        private const float PartingX = -8.6f;
        private const float GuardRestX = 11.8f;
        private const float HeroEndX = 10.2f;
        private const float GateViewX = 10f;
        private const float OffscreenLeftX = -23f;
        private const float PlayerHeightAboveFloor = 0.5f;

        private const int Right = 1;
        private const int Left = -1;

        private const string Hero = "hero";
        private const string Friend = "friend";
        private const string Professor = "professor";
        private const string Captain = "captain";
        private const string Guard = "guard";
        private const string Messenger = "messenger";
        private const string Door = "door";

        private static readonly Color s_afternoon = new(1f, 0.9f, 0.7f);
        private static readonly Color s_lateAfternoon = new(1f, 0.66f, 0.42f);
        private static readonly Color s_sunset = new(0.86f, 0.4f, 0.34f);
        private static readonly Color s_fireNight = new(1f, 0.82f, 0.74f);

        private readonly List<CutsceneStep> _steps = new();

        internal static CutsceneStep[] Build()
        {
            var script = new OpeningCutsceneScript();
            script.LastAfternoon();
            script.BadSign();
            script.WarFire();
            script.WhereAreYou();
            return script._steps.ToArray();
        }

        /// <summary>Scene 1: the library, the wall and the crooked flower.</summary>
        private void LastAfternoon()
        {
            Overlay("Start on black", CutsceneStepType.Blackout, true, 0f);
            Overlay("Black bars", CutsceneStepType.Bars, true, 0f);
            Wide("Library", LibraryX);
            Light("Golden afternoon", s_afternoon, 0f);
            Place("Professor at the far desk", Professor, ProfessorX, CutsceneClip.Sit, Right);
            Place("Keo reading", Friend, FriendX, CutsceneClip.Sit, Right);
            Place("Student", "student_a", StudentAX, CutsceneClip.Sit, Left);
            Place("Student", "student_b", StudentBX, CutsceneClip.Sit, Right);
            Place("Student", "student_c", StudentCX, CutsceneClip.Sit, Left);
            Sound("Page turning", "PageTurn");
            Music("Calm old music", 2f);
            Line("Notice", null, "opening.notice", 3.5f);
            Overlay("Fade in", CutsceneStepType.Blackout, false, 2.5f);
            Wait(1.5f);

            Clip("Door opens", Door, CutsceneClip.Open);
            Place("Pich comes in", Hero, LibraryDoorX, CutsceneClip.Walk, Left);
            Move("Pich walks to Keo's desk", Hero, HeroSeatX, 4.4f, CutsceneClip.Walk, CutsceneClip.Idle, inBackground: true);
            Wait(1f);
            Clip("Door closes", Door, CutsceneClip.Idle);
            Wait(3.7f);
            Clip("Pich sits", Hero, CutsceneClip.Sit, Left);
            Wait(0.6f);

            Close("Pich and Keo at the desk", DeskX);
            Wait(0.4f);
            Line("Pich", "speaker.hero", "opening.01", 5.5f);
            Line("Keo", "speaker.friend", "opening.02", 3f);
            Wait(0.6f);
            Line("Keo", "speaker.friend", "opening.03", 5.6f);
            Line("Pich", "speaker.hero", "opening.04", 6f);
            Line("Keo", "speaker.friend", "opening.05", 5.2f);
            Wait(0.4f);

            Picture("Picture 1: the crooked flower", "Picture1_Flower");
            Wait(0.8f);
            Line("Keo", "speaker.friend", "opening.06", 4.6f);
            Line("Pich", "speaker.hero", "opening.07", 4.2f);
            Line("Pich", "speaker.hero", "opening.08", 4.2f);
            Picture("Picture off", null);
            Wait(0.8f);
        }

        /// <summary>Scene 2: the soldiers take the professor and bar the door.</summary>
        private void BadSign()
        {
            Music("Music stops", 0.3f);
            Sound("Marching", "Marching");
            Wait(2.2f);
            Wide("The whole library", LibraryX);
            Sound("Door pushed open", "DoorOpen");
            Clip("Door opens", Door, CutsceneClip.Open);
            Place("Captain comes in", Captain, LibraryDoorX, CutsceneClip.Walk, Left);
            Move("Captain walks to the professor", Captain, -65.4f, 4.6f, CutsceneClip.Walk, CutsceneClip.Idle, inBackground: true);
            Wait(0.7f);
            Place("Guard comes in", Guard, LibraryDoorX, CutsceneClip.Walk, Left);
            Move("Guard follows", Guard, -64f, 4.2f, CutsceneClip.Walk, CutsceneClip.Idle);
            Wait(0.3f);
            Close("Captain and professor", -65f);
            Line("Captain", "speaker.captain", "opening.09", 7f);

            Clip("Professor stands up", Professor, CutsceneClip.Idle, Right);
            Wait(1f);
            Close("Follow the professor", DeskX, 4.4f);
            Move("Professor walks to Pich", Professor, -57.6f, 4.4f, CutsceneClip.Walk, CutsceneClip.Idle);
            Clip("Professor stops", Professor, CutsceneClip.Idle, Left);
            Wait(0.6f);
            Picture("Picture 2: the bundle", "Picture2_Bundle");
            Wait(4f);
            Picture("Picture off", null);
            Wait(0.3f);

            Move("Professor leaves", Professor, LibraryDoorX, 3f, CutsceneClip.Walk, CutsceneClip.Idle, inBackground: true);
            Move("Captain leaves", Captain, LibraryDoorX, 5f, CutsceneClip.Walk, CutsceneClip.Idle, inBackground: true);
            Wait(0.8f);
            Clip("Keo stands up", Friend, CutsceneClip.Idle, Left);
            Move("Guard goes last", Guard, -61.4f, 1.6f, CutsceneClip.Walk, CutsceneClip.Idle);
            Hide("Professor is gone", Professor, LibraryDoorX);
            Line("Keo", "speaker.friend", "opening.10", 3.4f);
            Hide("Captain is gone", Captain, LibraryDoorX);
            Picture("Picture 3: the guard's grip", "Picture3_Grip");
            Wait(3f);
            Picture("Picture off", null);
            Wait(0.5f);

            Wide("The guard walks away", LibraryX);
            Move("Guard leaves without a word", Guard, LibraryDoorX, 4.6f, CutsceneClip.Walk, CutsceneClip.Idle);
            Hide("Guard is gone", Guard, LibraryDoorX);
            Clip("Door closes", Door, CutsceneClip.Idle);
            Sound("The bar drops", "DoorBar");
            Clip("Keo looks at the door", Friend, CutsceneClip.Idle, Right);
            Wait(1.8f);
            Close("Pich and Keo locked in", DeskX);
            Line("Keo", "speaker.friend", "opening.11", 4.8f);
        }

        /// <summary>Scene 3: the sun goes down and the news arrives.</summary>
        private void WarFire()
        {
            Clip("Pich stands up", Hero, CutsceneClip.Idle, Left);
            Wide("The light changes", LibraryX);
            Light("Late afternoon", s_lateAfternoon, 3.5f);
            Light("Red sunset", s_sunset, 3f);
            Close("Pich looks at the sunset", DeskX);
            Line("Pich", "speaker.hero", "opening.12", 3.4f);
            Sound("Emergency gong", "Gong");
            Sound("Panic outside", "CrowdPanic");
            Wait(2.6f);

            Close("The door", -55f);
            Sound("Door thrown open", "DoorOpen");
            Clip("Door opens", Door, CutsceneClip.Open);
            Place("Messenger runs in", Messenger, LibraryDoorX, CutsceneClip.Run, Left);
            Move("Messenger stops", Messenger, -57.2f, 1.2f, CutsceneClip.Run, CutsceneClip.Talk);
            Clip("Pich turns round", Hero, CutsceneClip.Idle, Right);
            Line("Messenger", "speaker.messenger", "opening.13", 6.2f);
            Music("War drums", 1.5f);
        }

        /// <summary>Scene 4: the courtyard, the lost friend, the fire and the sword.</summary>
        private void WhereAreYou()
        {
            Wide("Everyone runs", LibraryX);
            RunOut("Student runs", "student_c", 0.6f);
            RunOut("Student runs", "student_b", 0.9f);
            RunOut("Student runs", "student_a", 2f);
            RunOut("Messenger runs", Messenger, 1.2f);
            RunOut("Keo runs", Friend, 1.9f);
            RunOut("Pich runs", Hero, 1.7f);
            Wait(1.5f);
            Overlay("Cut to black", CutsceneStepType.Blackout, true, 0.4f);

            foreach (var actor in new[] { "student_a", "student_b", "student_c", Messenger })
            {
                Hide("Left the library", actor, LibraryDoorX);
            }

            Wide("Courtyard", -8f);
            Light("Fire in the sky", s_fireNight, 0f);
            Sound("Distant fire", "DistantFire");
            Place("Pich outside", Hero, CourtyardDoorX, CutsceneClip.Run, Right);
            Place("Keo outside", Friend, CourtyardDoorX + 1f, CutsceneClip.Run, Right);
            Crowd(firstX: -1f, spacing: 1.9f, speed: 5.5f);
            Overlay("Fade in", CutsceneStepType.Blackout, false, 0.5f);
            Move("Keo runs beside Pich", Friend, PartingX + 1.1f, 1.7f, CutsceneClip.Run, CutsceneClip.Idle, inBackground: true);
            Move("Pich runs out", Hero, PartingX, 1.7f, CutsceneClip.Run, CutsceneClip.Idle);
            Wait(0.3f);
            Move("The crowd carries Keo away", Friend, OffscreenLeftX, 3f, CutsceneClip.Run, CutsceneClip.Idle, inBackground: true);
            Wait(0.8f);
            Clip("Pich looks for Keo", Hero, CutsceneClip.Idle, Left);
            Wait(1f);
            Close("Pich calls", PartingX);
            Line("Pich calls", "speaker.hero", "opening.14", 3.4f);
            Hide("Keo is gone", Friend, OffscreenLeftX);
            Wide("Pich is alone", -8f);
            Wait(1.2f);
            Clip("Pich looks the other way", Hero, CutsceneClip.Idle, Right);
            Wait(1.4f);

            Picture("Picture 4: fire in the eye", "Picture4_Eye");
            Wait(1.8f);
            Line("Pich thinks", "speaker.hero_thinking", "opening.15", 3.6f);
            Place("Guard resting by the gate", Guard, GuardRestX, CutsceneClip.SitWounded, Left);
            Picture("Picture off", null);

            Crowd(firstX: 14f, spacing: 1.7f, speed: 6f);
            Wide("Follow Pich to the gate", GateViewX, 4.4f);
            Move("Pich runs against the crowd", Hero, HeroEndX, 4.4f, CutsceneClip.Run, CutsceneClip.Idle);
            Wait(1f);
            Close("Pich and the guard", 11f);
            Line("Guard", "speaker.guard", "opening.16", 4.4f);
            Wait(0.8f);
            Line("Guard", "speaker.guard", "opening.17", 5f);

            Picture("Picture 5: the sword", "Picture5_Sword");
            Add(new CutsceneStep
            {
                Note = "Behind the picture: Pich becomes the playable character, with the sword",
                Type = CutsceneStepType.SwapToPlayer,
                Actor = Hero,
                Position = new Vector2(HeroEndX, PlayerHeightAboveFloor),
                Facing = Right,
            });
            Wide("Behind the picture: the view the game starts with", GateViewX);
            Wait(1f);
            Line("Guard", "speaker.guard", "opening.18", 5.4f);
            Picture("Picture off", null);
            Wait(1.8f);

            Add(new CutsceneStep { Note = "Game title", Type = CutsceneStepType.Title, Seconds = 3.8f });
            Add(new CutsceneStep { Note = "First goal", Type = CutsceneStepType.Objective, TextKey = "objective.home" });
            Overlay("Black bars slide away", CutsceneStepType.Bars, false, 0.6f);
        }

        private void RunOut(string note, string actor, float seconds)
        {
            Move(note, actor, LibraryDoorX, seconds, CutsceneClip.Run, CutsceneClip.Idle, inBackground: true);
        }

        /// <summary>People running left, one behind the other.</summary>
        private void Crowd(float firstX, float spacing, float speed)
        {
            for (var i = 0; i < CrowdCount; i++)
            {
                var actor = CrowdId(i);
                var startX = firstX + i * spacing;
                Place("Crowd", actor, startX, CutsceneClip.Run, Left);
                Move("Crowd runs past", actor, OffscreenLeftX, (startX - OffscreenLeftX) / speed, CutsceneClip.Run, CutsceneClip.Run, inBackground: true);
            }
        }

        internal static string CrowdId(int index)
        {
            return $"crowd_{index + 1}";
        }

        private void Wait(float seconds)
        {
            Add(new CutsceneStep { Note = "Wait", Type = CutsceneStepType.Wait, Seconds = seconds });
        }

        private void Line(string note, string speakerKey, string textKey, float seconds)
        {
            Add(new CutsceneStep
            {
                Note = $"{note}: {textKey}",
                Type = CutsceneStepType.Line,
                SpeakerKey = speakerKey,
                TextKey = textKey,
                Seconds = seconds,
            });
        }

        private void Picture(string note, string pictureName)
        {
            Add(new CutsceneStep
            {
                Note = note,
                Type = CutsceneStepType.Picture,
                Picture = pictureName != null ? Load<Sprite>($"{PicturesFolder}/SPR_Opening_{pictureName}.png") : null,
            });
        }

        private void Place(string note, string actor, float x, CutsceneClip clip, int facing)
        {
            Add(new CutsceneStep
            {
                Note = note,
                Type = CutsceneStepType.Place,
                Actor = actor,
                Position = new Vector2(x, 0f),
                Clip = clip,
                Facing = facing,
                Visible = true,
            });
        }

        private void Hide(string note, string actor, float x)
        {
            Add(new CutsceneStep
            {
                Note = note,
                Type = CutsceneStepType.Place,
                Actor = actor,
                Position = new Vector2(x, 0f),
                Clip = CutsceneClip.Idle,
                Visible = false,
            });
        }

        private void Move(string note, string actor, float x, float seconds, CutsceneClip clip, CutsceneClip endClip, bool inBackground = false)
        {
            Add(new CutsceneStep
            {
                Note = note,
                Type = CutsceneStepType.Move,
                Actor = actor,
                Position = new Vector2(x, 0f),
                Seconds = seconds,
                Clip = clip,
                EndClip = endClip,
                InBackground = inBackground,
            });
        }

        private void Clip(string note, string actor, CutsceneClip clip, int facing = 0)
        {
            Add(new CutsceneStep { Note = note, Type = CutsceneStepType.Clip, Actor = actor, Clip = clip, Facing = facing });
        }

        /// <summary>The normal game view: 20 x 11.25 units.</summary>
        private void Wide(string note, float x, float slideSeconds = 0f)
        {
            Camera(note, new Vector2(x, CameraY), 1, slideSeconds);
        }

        /// <summary>Twice as close, for talking.</summary>
        private void Close(string note, float x, float slideSeconds = 0f)
        {
            Camera(note, new Vector2(x, CloseCameraY), 2, slideSeconds);
        }

        private void Camera(string note, Vector2 position, int zoom, float slideSeconds)
        {
            Add(new CutsceneStep
            {
                Note = $"{(zoom == 1 ? "Wide" : "Close")}: {note}",
                Type = CutsceneStepType.Camera,
                Position = position,
                Zoom = zoom,
                Seconds = slideSeconds,
                InBackground = true,
            });
        }

        private void Light(string note, Color color, float seconds)
        {
            Add(new CutsceneStep { Note = note, Type = CutsceneStepType.Light, Color = color, Seconds = seconds });
        }

        private void Overlay(string note, CutsceneStepType type, bool visible, float seconds)
        {
            Add(new CutsceneStep { Note = note, Type = type, Visible = visible, Seconds = seconds });
        }

        private void Sound(string note, string soundName)
        {
            Add(new CutsceneStep
            {
                Note = note,
                Type = CutsceneStepType.Sound,
                Sound = Load<SoundDefinition>(OpeningCutsceneSetup.SoundPath(soundName)),
            });
        }

        /// <summary>The music slot stays empty until M4, which also stops whatever was playing.</summary>
        private void Music(string note, float fadeSeconds)
        {
            Add(new CutsceneStep { Note = note, Type = CutsceneStepType.Music, Seconds = fadeSeconds, InBackground = true });
        }

        private void Add(CutsceneStep step)
        {
            _steps.Add(step);
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new System.IO.FileNotFoundException("Opening cutscene asset is missing.", path);
            }

            return asset;
        }
    }
}
