using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using WhereAreU.Core.Common;
using WhereAreU.Core.Events;
using WhereAreU.Core.Input;
using WhereAreU.Core.Scenes;
using WhereAreU.Core.StateMachine;

namespace WhereAreU.Core.Game
{
    /// <summary>
    /// Owns the application-level game state machine (Boot → MainMenu → Cutscene → Playing ⇄ Paused),
    /// synchronizes <see cref="Time.timeScale"/> and active <see cref="InputReader"/> maps,
    /// and broadcasts <see cref="GameStateChanged"/> events.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameFlow : MonoBehaviour, IGameFlow
    {
        private readonly StateMachine.StateMachine _stateMachine = new();
        private BootState _bootState;
        private MainMenuState _mainMenuState;
        private PlayingState _playingState;
        private PausedState _pausedState;
        private CutsceneState _cutsceneState;

        private InputReader _inputReader;
        private bool _isSubscribedToInput;
        private bool _isTransitioningScene;
        private bool _isCutsceneActive;

        /// <inheritdoc />
        public GameState CurrentState { get; private set; } = GameState.Boot;

        /// <summary>
        /// Allows UI layers (such as a stacked Settings modal) to temporarily intercept UI Cancel before GameFlow resumes.
        /// </summary>
        public Func<bool> CancelInterceptor { get; set; }

        /// <summary>
        /// The state a level runs in: Cutscene while one is active, otherwise Playing.
        /// </summary>
        private IState LevelState => _isCutsceneActive ? _cutsceneState : _playingState;

        private void Awake()
        {
            _bootState = new BootState(this);
            _mainMenuState = new MainMenuState(this);
            _playingState = new PlayingState(this);
            _pausedState = new PausedState(this);
            _cutsceneState = new CutsceneState(this);

            Services.Register<IGameFlow>(this);
        }

        private void Start()
        {
            TryBindInput();
            _stateMachine.ChangeState(_bootState);
        }

        private void OnEnable()
        {
            TryBindInput();
        }

        private void OnDisable()
        {
            UnbindInput();
        }

        private void OnDestroy()
        {
            UnbindInput();
            Time.timeScale = 1f;
            Services.Unregister<IGameFlow>(this);
        }

        private void Update()
        {
            _stateMachine.Tick(Time.unscaledDeltaTime);
        }

        private void FixedUpdate()
        {
            _stateMachine.FixedTick(Time.fixedDeltaTime);
        }

        /// <inheritdoc />
        public void StartNewGame()
        {
            LoadLevel(SceneNames.Level_01);
        }

        /// <inheritdoc />
        public void LoadLevel(string sceneName)
        {
            if (_isTransitioningScene || string.IsNullOrEmpty(sceneName))
            {
                return;
            }

            _isCutsceneActive = false;
            _ = TransitionToSceneAsync(sceneName, null);
        }

        /// <inheritdoc />
        public void ReturnToMainMenu()
        {
            if (_isTransitioningScene)
            {
                return;
            }

            _isCutsceneActive = false;
            Time.timeScale = 1f;
            _ = TransitionToSceneAsync(SceneNames.MainMenu, _mainMenuState);
        }

        /// <inheritdoc />
        public void TogglePause()
        {
            if (_isTransitioningScene)
            {
                return;
            }

            if (CurrentState is GameState.Playing or GameState.Cutscene)
            {
                _stateMachine.ChangeState(_pausedState);
            }
            else if (CurrentState == GameState.Paused)
            {
                _stateMachine.ChangeState(LevelState);
            }
        }

        /// <inheritdoc />
        public void BeginCutscene()
        {
            _isCutsceneActive = true;

            // Before the first Start, BootState picks the level state itself.
            if (CurrentState != GameState.Boot)
            {
                _stateMachine.ChangeState(_cutsceneState);
            }
        }

        /// <inheritdoc />
        public void EndCutscene()
        {
            _isCutsceneActive = false;
            if (CurrentState == GameState.Cutscene)
            {
                _stateMachine.ChangeState(_playingState);
            }
        }

        /// <inheritdoc />
        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>
        /// Loads a scene, then enters <paramref name="targetState"/>, or <see cref="LevelState"/> when it is null.
        /// </summary>
        private async Awaitable TransitionToSceneAsync(string sceneName, IState targetState)
        {
            if (!Services.TryGet<SceneLoader>(out var loader))
            {
                Log.Error("[GameFlow] SceneLoader service is missing.");
                return;
            }

            if (loader.IsLoading)
            {
                return;
            }

            _isTransitioningScene = true;
            try
            {
                if (_inputReader != null)
                {
                    _inputReader.DisableAll();
                }

                await loader.LoadAsync(sceneName);
                destroyCancellationToken.ThrowIfCancellationRequested();
                _stateMachine.ChangeState(targetState ?? LevelState);
            }
            catch (OperationCanceledException)
            {
                // Object was destroyed during transition; ignore cleanly.
            }
            catch (Exception ex)
            {
                Log.Exception(ex, this);
            }
            finally
            {
                _isTransitioningScene = false;
            }
        }

        private void TryBindInput()
        {
            if (_isSubscribedToInput)
            {
                return;
            }

            if (!Services.TryGet<InputReader>(out var reader))
            {
                return;
            }

            _inputReader = reader;
            _inputReader.PausePressed += OnPausePressed;
            _inputReader.CancelPressed += OnCancelPressed;
            _isSubscribedToInput = true;
        }

        private void UnbindInput()
        {
            if (!_isSubscribedToInput || _inputReader == null)
            {
                return;
            }

            _inputReader.PausePressed -= OnPausePressed;
            _inputReader.CancelPressed -= OnCancelPressed;
            _isSubscribedToInput = false;
        }

        private void OnPausePressed()
        {
            if (CurrentState == GameState.Playing)
            {
                TogglePause();
            }
        }

        private void OnCancelPressed()
        {
            if (CancelInterceptor != null && CancelInterceptor())
            {
                return;
            }

            if (CurrentState is GameState.Paused or GameState.Cutscene)
            {
                TogglePause();
            }
        }

        private void SetState(GameState next)
        {
            var previous = CurrentState;
            if (previous == next)
            {
                return;
            }

            CurrentState = next;
            EventBus<GameStateChanged>.Raise(new GameStateChanged(previous, next));
        }

        private void ApplyGameplayMode()
        {
            Time.timeScale = 1f;
            if (_inputReader != null)
            {
                _inputReader.EnableGameplayInput();
            }
        }

        private void ApplyUIMode(float timeScale)
        {
            Time.timeScale = timeScale;
            if (_inputReader != null)
            {
                _inputReader.EnableUIInput();
            }
        }

        private sealed class BootState : IState
        {
            private readonly GameFlow _owner;

            public BootState(GameFlow owner)
            {
                _owner = owner;
            }

            public void Enter()
            {
                var activeScene = SceneManager.GetActiveScene().name;
                if (string.Equals(activeScene, SceneNames.MainMenu, StringComparison.Ordinal))
                {
                    _owner._stateMachine.ChangeState(_owner._mainMenuState);
                }
                else
                {
                    _owner._stateMachine.ChangeState(_owner.LevelState);
                }
            }

            public void Exit()
            {
            }

            public void Tick(float deltaTime)
            {
            }

            public void FixedTick(float fixedDeltaTime)
            {
            }
        }

        private sealed class MainMenuState : IState
        {
            private readonly GameFlow _owner;

            public MainMenuState(GameFlow owner)
            {
                _owner = owner;
            }

            public void Enter()
            {
                _owner.ApplyUIMode(1f);
                _owner.SetState(GameState.MainMenu);
            }

            public void Exit()
            {
            }

            public void Tick(float deltaTime)
            {
            }

            public void FixedTick(float fixedDeltaTime)
            {
            }
        }

        private sealed class PlayingState : IState
        {
            private readonly GameFlow _owner;

            public PlayingState(GameFlow owner)
            {
                _owner = owner;
            }

            public void Enter()
            {
                _owner.ApplyGameplayMode();
                _owner.SetState(GameState.Playing);
            }

            public void Exit()
            {
            }

            public void Tick(float deltaTime)
            {
            }

            public void FixedTick(float fixedDeltaTime)
            {
            }
        }

        private sealed class CutsceneState : IState
        {
            private readonly GameFlow _owner;

            public CutsceneState(GameFlow owner)
            {
                _owner = owner;
            }

            public void Enter()
            {
                _owner.ApplyUIMode(1f);
                _owner.SetState(GameState.Cutscene);
            }

            public void Exit()
            {
            }

            public void Tick(float deltaTime)
            {
            }

            public void FixedTick(float fixedDeltaTime)
            {
            }
        }

        private sealed class PausedState : IState
        {
            private readonly GameFlow _owner;

            public PausedState(GameFlow owner)
            {
                _owner = owner;
            }

            public void Enter()
            {
                _owner.ApplyUIMode(0f);
                _owner.SetState(GameState.Paused);
            }

            public void Exit()
            {
            }

            public void Tick(float deltaTime)
            {
            }

            public void FixedTick(float fixedDeltaTime)
            {
            }
        }
    }
}
