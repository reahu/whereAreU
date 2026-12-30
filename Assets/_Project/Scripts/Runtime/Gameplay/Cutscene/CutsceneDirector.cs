using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using WhereAreU.Core;
using WhereAreU.Core.Audio;
using WhereAreU.Core.Common;
using WhereAreU.Core.Events;
using WhereAreU.Core.Game;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Gameplay.Cutscene
{
    /// <summary>
    /// Plays one <see cref="CutsceneDefinition"/> when the scene starts, then gives control to the player.
    /// Runs before other scripts so the playable character is off before its own <c>Awake</c>.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public sealed class CutsceneDirector : MonoBehaviour, ICutsceneStage
    {
        private const float TitleFadeSeconds = 0.6f;

        [Header("Script")]
        [Tooltip("Steps to play when the scene starts.")]
        [SerializeField] private CutsceneDefinition _definition;

        [Header("Stage")]
        [Tooltip("Every actor the steps can use.")]
        [SerializeField] private CutsceneActor[] _actors = Array.Empty<CutsceneActor>();

        [Tooltip("The playable character. Switched off until a Swap To Player step.")]
        [SerializeField] private PlayerMotor2D _player;

        [Tooltip("Camera used during the cutscene. Needs a higher priority than the gameplay camera.")]
        [SerializeField] private CinemachineCamera _camera;

        [Tooltip("Global light tinted by Light steps.")]
        [SerializeField] private Light2D _light;

        private readonly Dictionary<string, CutsceneActor> _actorsById = new(StringComparer.Ordinal);
        private CutsceneSequencer _sequencer;
        private IGameFlow _flow;
        private bool _isRunning;
        private bool _wasSkipped;

        private Vector2 _cameraStart;
        private float _normalCameraSize;
        private Color _lightStart;
        private Sprite _picture;
        private bool _isLineVisible;
        private bool _isMusicPending;
        private CutsceneStep _pendingMusic;

        /// <summary>
        /// The steps being played.
        /// </summary>
        public CutsceneDefinition Definition => _definition;

        /// <summary>
        /// Every actor the steps can use.
        /// </summary>
        public IReadOnlyList<CutsceneActor> Actors => _actors;

        /// <summary>
        /// True until the player has control.
        /// </summary>
        public bool IsRunning => _isRunning;

        /// <summary>
        /// Index of the step now playing.
        /// </summary>
        public int CurrentStepIndex => _sequencer != null ? _sequencer.CurrentIndex : 0;

        /// <summary>
        /// Moves the cutscene forward. Called every frame, and by tests to play faster than real time.
        /// </summary>
        public void Advance(float deltaTime)
        {
            if (_isRunning)
            {
                _sequencer.Tick(deltaTime);
            }
        }

        private void Awake()
        {
            for (var i = 0; i < _actors.Length; i++)
            {
                if (_actors[i] != null)
                {
                    _actorsById[_actors[i].Id] = _actors[i];
                }
            }

            if (_player != null)
            {
                _player.gameObject.SetActive(false);
            }

            if (_camera != null)
            {
                _normalCameraSize = _camera.Lens.OrthographicSize;
            }
        }

        private void OnEnable()
        {
            EventBus<CutsceneSkipRequested>.Subscribe(OnSkipRequested);
        }

        private void Start()
        {
            if (_definition == null || _player == null || _camera == null || _light == null)
            {
                Log.Error("[CutsceneDirector] Definition, player, camera and light must all be assigned.", this);
                if (_player != null)
                {
                    _player.gameObject.SetActive(true);
                }

                return;
            }

            EventBus<ObjectiveChanged>.Raise(new ObjectiveChanged(string.Empty));
            _sequencer = new CutsceneSequencer(_definition.Steps, this);
            _isRunning = true;
            _flow = Services.Get<IGameFlow>();
            _flow.BeginCutscene();
        }

        private void Update()
        {
            if (!_isRunning || _flow.CurrentState != GameState.Cutscene)
            {
                return;
            }

            // Ending one frame late lets the player's Start run first, so the gameplay camera already has a target.
            if (_sequencer.IsFinished)
            {
                End();
                return;
            }

            Advance(Time.deltaTime);
        }

        private void OnDisable()
        {
            EventBus<CutsceneSkipRequested>.Unsubscribe(OnSkipRequested);
        }

        private void OnDestroy()
        {
            if (_isRunning && Services.TryGet<IGameFlow>(out var flow))
            {
                _isRunning = false;
                flow.EndCutscene();
            }
        }

        private void OnSkipRequested(CutsceneSkipRequested evt)
        {
            if (!_isRunning || _flow.CurrentState != GameState.Cutscene || _sequencer.IsFinished)
            {
                return;
            }

            _wasSkipped = true;
            _sequencer.Skip();

            if (_isMusicPending)
            {
                _isMusicPending = false;
                PlayMusic(_pendingMusic);
            }
        }

        private void End()
        {
            _isRunning = false;
            _camera.gameObject.SetActive(false);
            _flow.EndCutscene();
            EventBus<CutsceneEnded>.Raise(new CutsceneEnded(_wasSkipped));
        }

        /// <inheritdoc />
        void ICutsceneStage.Begin(in CutsceneStep step)
        {
            switch (step.Type)
            {
                case CutsceneStepType.Line:
                    _isLineVisible = true;
                    EventBus<CutsceneLineChanged>.Raise(new CutsceneLineChanged(step.SpeakerKey, step.TextKey));
                    break;
                case CutsceneStepType.Move:
                    if (TryGetActor(step, out var actor))
                    {
                        actor.Play(step.Clip);
                        actor.BeginMove(step.Position);
                    }

                    break;
                case CutsceneStepType.Camera:
                    _cameraStart = _camera.transform.position;
                    SetCameraZoom(step.Zoom);
                    break;
                case CutsceneStepType.Light:
                    _lightStart = _light.color;
                    break;
                case CutsceneStepType.Blackout:
                    RaiseOverlay(CutsceneOverlay.Blackout, step.Visible, step.Seconds);
                    break;
                case CutsceneStepType.Bars:
                    RaiseOverlay(CutsceneOverlay.Bars, step.Visible, step.Seconds);
                    break;
                case CutsceneStepType.Title:
                    RaiseOverlay(CutsceneOverlay.Title, true, TitleFadeSeconds);
                    break;
                case CutsceneStepType.Sound:
                    if (step.Sound != null && Services.TryGet<IAudioService>(out var audioService))
                    {
                        audioService.PlaySfx(step.Sound);
                    }

                    break;
                case CutsceneStepType.Music:
                    PlayMusic(step);
                    break;
                case CutsceneStepType.Picture:
                case CutsceneStepType.Place:
                case CutsceneStepType.Clip:
                case CutsceneStepType.SwapToPlayer:
                case CutsceneStepType.Objective:
                    ApplyEndState(step);
                    break;
            }
        }

        /// <inheritdoc />
        void ICutsceneStage.Progress(in CutsceneStep step, float progress)
        {
            switch (step.Type)
            {
                case CutsceneStepType.Move:
                    if (TryGetActor(step, out var actor))
                    {
                        actor.MoveTo(step.Position, progress);
                    }

                    break;
                case CutsceneStepType.Camera:
                    SetCameraPosition(Vector2.Lerp(_cameraStart, step.Position, Mathf.SmoothStep(0f, 1f, progress)));
                    break;
                case CutsceneStepType.Light:
                    _light.color = Color.Lerp(_lightStart, step.Color, progress);
                    break;
            }
        }

        /// <inheritdoc />
        void ICutsceneStage.Finish(in CutsceneStep step)
        {
            ApplyEndState(step);
        }

        /// <summary>
        /// The one place that decides how each step ends, for watching and for skipping.
        /// </summary>
        private void ApplyEndState(in CutsceneStep step)
        {
            CutsceneActor actor;
            switch (step.Type)
            {
                case CutsceneStepType.Line:
                    if (_isLineVisible)
                    {
                        _isLineVisible = false;
                        EventBus<CutsceneLineChanged>.Raise(new CutsceneLineChanged(string.Empty, string.Empty));
                    }

                    break;
                case CutsceneStepType.Picture:
                    if (_picture != step.Picture)
                    {
                        _picture = step.Picture;
                        EventBus<CutscenePictureChanged>.Raise(new CutscenePictureChanged(_picture));
                    }

                    break;
                case CutsceneStepType.Place:
                    if (TryGetActor(step, out actor))
                    {
                        actor.SetPosition(step.Position);
                        actor.Face(step.Facing);
                        actor.Play(step.Clip);
                        actor.SetVisible(step.Visible);
                    }

                    break;
                case CutsceneStepType.Move:
                    if (TryGetActor(step, out actor))
                    {
                        actor.Face(step.Position.x - actor.transform.position.x);
                        actor.SetPosition(step.Position);
                        actor.Play(step.EndClip);
                    }

                    break;
                case CutsceneStepType.Clip:
                    if (TryGetActor(step, out actor))
                    {
                        actor.Face(step.Facing);
                        actor.Play(step.Clip);
                    }

                    break;
                case CutsceneStepType.Camera:
                    SetCameraPosition(step.Position);
                    SetCameraZoom(step.Zoom);
                    break;
                case CutsceneStepType.Light:
                    _light.color = step.Color;
                    break;
                case CutsceneStepType.Blackout:
                    RaiseOverlay(CutsceneOverlay.Blackout, step.Visible, 0f);
                    break;
                case CutsceneStepType.Bars:
                    RaiseOverlay(CutsceneOverlay.Bars, step.Visible, 0f);
                    break;
                case CutsceneStepType.Title:
                    RaiseOverlay(CutsceneOverlay.Title, false, _wasSkipped ? 0f : TitleFadeSeconds);
                    break;
                case CutsceneStepType.Music:
                    // Skipping can pass several music changes. Only the last one should be heard.
                    if (_wasSkipped)
                    {
                        _isMusicPending = true;
                        _pendingMusic = step;
                    }

                    break;
                case CutsceneStepType.SwapToPlayer:
                    SwapToPlayer(step);
                    break;
                case CutsceneStepType.Objective:
                    EventBus<ObjectiveChanged>.Raise(new ObjectiveChanged(step.TextKey));
                    break;
            }
        }

        private void SwapToPlayer(in CutsceneStep step)
        {
            if (_player.gameObject.activeSelf)
            {
                return;
            }

            if (TryGetActor(step, out var actor))
            {
                actor.SetVisible(false);
            }

            _player.transform.position = step.Position;
            _player.SetFacing(step.Facing);
            _player.gameObject.SetActive(true);
        }

        private bool TryGetActor(in CutsceneStep step, out CutsceneActor actor)
        {
            if (_actorsById.TryGetValue(step.Actor ?? string.Empty, out actor))
            {
                return true;
            }

            Log.Warn($"[CutsceneDirector] No actor '{step.Actor}' for step '{step.Note}'.", this);
            return false;
        }

        private void SetCameraPosition(Vector2 position)
        {
            var cameraTransform = _camera.transform;
            cameraTransform.position = new Vector3(position.x, position.y, cameraTransform.position.z);
        }

        /// <summary>
        /// Only whole zooms, so one art pixel always covers the same number of screen pixels.
        /// </summary>
        private void SetCameraZoom(int zoom)
        {
            _camera.Lens.OrthographicSize = _normalCameraSize / Mathf.Max(1, zoom);
        }

        private static void PlayMusic(in CutsceneStep step)
        {
            if (Services.TryGet<IAudioService>(out var audioService))
            {
                audioService.PlayMusic(step.Music, step.Seconds);
            }
        }

        private static void RaiseOverlay(CutsceneOverlay overlay, bool visible, float seconds)
        {
            EventBus<CutsceneOverlayChanged>.Raise(new CutsceneOverlayChanged(overlay, visible, seconds));
        }
    }
}
