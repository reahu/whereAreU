using UnityEngine;
using WhereAreU.Core;
using WhereAreU.Core.Events;
using WhereAreU.Core.Game;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Gameplay.Level
{
    /// <summary>
    /// End-of-level trigger box. Takes control away from the player and loads <see cref="_nextScene"/>;
    /// when no next level is assigned (R2), fades to black, displays <see cref="_endTextKey"/> for
    /// <see cref="_endHoldSeconds"/>, clears the screen, and returns to the main menu.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public sealed class LevelExit : MonoBehaviour
    {
        [Tooltip("Next scene to load. Leave empty to show the end text on a black screen and return to MainMenu.")]
        [SerializeField] private string _nextScene = string.Empty;

        [Tooltip("Story.csv key shown on the black screen when no next scene is assigned.")]
        [SerializeField] private string _endTextKey = "level01.end";

        [Tooltip("Seconds the end text remains visible before returning to the main menu.")]
        [SerializeField, Min(0.1f)] private float _endHoldSeconds = 3f;

        [Tooltip("Fade-in duration for the end blackout overlay.")]
        [SerializeField, Min(0f)] private float _fadeSeconds = 0.5f;

        private bool _isTriggered;
        private bool _isShowingEnd;
        private float _endElapsed;
        private IGameFlow _flow;

        /// <summary>
        /// Scene loaded on exit, or empty when returning to the main menu.
        /// </summary>
        public string NextScene => _nextScene;

        /// <summary>
        /// Text key shown on the black screen when there is no next scene.
        /// </summary>
        public string EndTextKey => _endTextKey;

        /// <summary>
        /// True once the player has entered the exit trigger.
        /// </summary>
        public bool IsTriggered => _isTriggered;

        private void OnValidate()
        {
            _endHoldSeconds = Mathf.Max(0.1f, _endHoldSeconds);
            _fadeSeconds = Mathf.Max(0f, _fadeSeconds);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_isTriggered)
            {
                return;
            }

            if (other.TryGetComponent<PlayerVitals>(out var vitals))
            {
                if (vitals.IsDead)
                {
                    return;
                }
            }
            else if (!other.TryGetComponent<PlayerMotor2D>(out _))
            {
                return;
            }

            _isTriggered = true;

            if (other.TryGetComponent<PlayerActions>(out var actions))
            {
                actions.Block(new MotorConstraints(
                    inputScale: 0f,
                    hasOverrideVelocity: true,
                    overrideVelocity: Vector2.zero,
                    ignoreGravity: false,
                    lockFacing: true,
                    blockJump: true));
            }

            if (!Services.TryGet<IGameFlow>(out _flow))
            {
                return;
            }

            if (!string.IsNullOrEmpty(_nextScene))
            {
                _flow.LoadLevel(_nextScene);
                return;
            }

            // R2: reuse the cutscene blackout and subtitle channel for the "to be continued" card.
            _flow.BeginCutscene();
            EventBus<CutsceneOverlayChanged>.Raise(new CutsceneOverlayChanged(CutsceneOverlay.Blackout, true, _fadeSeconds));
            EventBus<CutsceneLineChanged>.Raise(new CutsceneLineChanged(string.Empty, _endTextKey));
            _isShowingEnd = true;
            _endElapsed = 0f;
        }

        private void Update()
        {
            if (!_isShowingEnd)
            {
                return;
            }

            if (_flow != null && _flow.CurrentState != GameState.Cutscene)
            {
                return;
            }

            _endElapsed += Time.deltaTime;
            if (_endElapsed < _endHoldSeconds)
            {
                return;
            }

            ClearEndOverlay();
            if (_flow != null)
            {
                _flow.ReturnToMainMenu();
            }
        }

        private void OnDestroy()
        {
            ClearEndOverlay();
        }

        private void ClearEndOverlay()
        {
            if (!_isShowingEnd)
            {
                return;
            }

            _isShowingEnd = false;
            EventBus<CutsceneLineChanged>.Raise(new CutsceneLineChanged(string.Empty, string.Empty));
            EventBus<CutsceneOverlayChanged>.Raise(new CutsceneOverlayChanged(CutsceneOverlay.Blackout, false, 0f));
        }
    }
}
