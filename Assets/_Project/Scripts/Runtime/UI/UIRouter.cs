using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using WhereAreU.Core;
using WhereAreU.Core.Events;
using WhereAreU.Core.Game;
using WhereAreU.Core.Scenes;
using WhereAreU.UI.Screens;

namespace WhereAreU.UI
{
    /// <summary>
    /// Coordinates UI Toolkit screens in response to <see cref="GameStateChanged"/> events,
    /// maintains a modal overlay stack (such as Settings over MainMenu or Pause),
    /// and registers <see cref="ScreenFader"/> as <see cref="IScreenFader"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class UIRouter : MonoBehaviour
    {
        private const string MainMenuInstanceName = "main-menu-screen";
        private const string HudInstanceName = "hud-screen";
        private const string CutsceneInstanceName = "cutscene-screen";
        private const string PauseInstanceName = "pause-screen";
        private const string SettingsInstanceName = "settings-screen";
        private const string LoadingFadeInstanceName = "loading-fade";
        private const string LoadingFadeRootName = "loading-fade-root";

        [Header("Transitions")]
        [Tooltip("Duration in unscaled seconds for scene fade-out and fade-in.")]
        [SerializeField, Min(0f)] private float _fadeDurationSeconds = 0.2f;

        private UIDocument _document;
        private readonly Stack<UIScreen> _modalStack = new();
        private UIScreen _activeBaseScreen;

        private MainMenuScreen _mainMenu;
        private HudScreen _hud;
        private CutsceneScreen _cutscene;
        private PauseScreen _pause;
        private SettingsScreen _settings;
        private ScreenFader _fader;
        private IGameFlow _boundFlow;

        /// <summary>
        /// Main menu screen controller.
        /// </summary>
        public MainMenuScreen MainMenu => _mainMenu;

        /// <summary>
        /// Gameplay HUD screen controller.
        /// </summary>
        public HudScreen Hud => _hud;

        /// <summary>
        /// Cutscene subtitles, pictures and title screen controller.
        /// </summary>
        public CutsceneScreen Cutscene => _cutscene;

        /// <summary>
        /// Pause menu screen controller.
        /// </summary>
        public PauseScreen Pause => _pause;

        /// <summary>
        /// Settings modal screen controller.
        /// </summary>
        public SettingsScreen Settings => _settings;

        private void Awake()
        {
            _document = GetComponent<UIDocument>();
            Services.Register(this);
        }

        private void OnEnable()
        {
            BuildScreens();
            EventBus<GameStateChanged>.Subscribe(OnGameStateChanged);
            TryBindCancelInterceptor();

            if (Services.TryGet<IGameFlow>(out var flow))
            {
                ApplyGameState(flow.CurrentState);
            }
        }

        private void Start()
        {
            TryBindCancelInterceptor();
            if (Services.TryGet<IGameFlow>(out var flow))
            {
                ApplyGameState(flow.CurrentState);
            }
        }

        private void OnDisable()
        {
            EventBus<GameStateChanged>.Unsubscribe(OnGameStateChanged);

            if (_boundFlow != null && _boundFlow.CancelInterceptor == TryPopModalOnCancel)
            {
                _boundFlow.CancelInterceptor = null;
                _boundFlow = null;
            }

            if (_fader != null)
            {
                Services.Unregister<IScreenFader>(_fader);
                _fader = null;
            }

            DisposeScreens();
        }

        private void OnDestroy()
        {
            Services.Unregister(this);
        }

        private void OnValidate()
        {
            _fadeDurationSeconds = Mathf.Max(0f, _fadeDurationSeconds);
        }

        /// <summary>
        /// Opens the Settings modal on top of the current screen.
        /// </summary>
        public void OpenSettings()
        {
            if (_settings != null)
            {
                PushModal(_settings);
            }
        }

        /// <summary>
        /// Closes the top-most modal overlay and restores the underlying screen.
        /// </summary>
        public bool PopModal()
        {
            if (_modalStack.Count == 0)
            {
                return false;
            }

            var top = _modalStack.Pop();
            top.Hide();

            if (_modalStack.Count > 0)
            {
                _modalStack.Peek().Show();
            }
            else if (_activeBaseScreen != null)
            {
                _activeBaseScreen.Show();
            }

            return true;
        }

        private void BuildScreens()
        {
            var root = _document != null ? _document.rootVisualElement : null;
            if (root == null)
            {
                return;
            }

            var mainMenuRoot = root.Q<VisualElement>(MainMenuInstanceName);
            var hudRoot = root.Q<VisualElement>(HudInstanceName);
            var cutsceneRoot = root.Q<VisualElement>(CutsceneInstanceName);
            var pauseRoot = root.Q<VisualElement>(PauseInstanceName);
            var settingsRoot = root.Q<VisualElement>(SettingsInstanceName);
            var fadeSlot = root.Q<VisualElement>(LoadingFadeInstanceName);
            var fadeRoot = fadeSlot != null ? fadeSlot.Q<VisualElement>(LoadingFadeRootName) : null;

            if (mainMenuRoot != null)
            {
                _mainMenu = new MainMenuScreen(mainMenuRoot, OpenSettings);
                _mainMenu.Hide();
            }

            if (hudRoot != null)
            {
                _hud = new HudScreen(hudRoot);
                _hud.Hide();
            }

            if (cutsceneRoot != null)
            {
                _cutscene = new CutsceneScreen(cutsceneRoot);
                _cutscene.Hide();
            }

            if (pauseRoot != null)
            {
                _pause = new PauseScreen(pauseRoot, OpenSettings);
                _pause.Hide();
            }

            if (settingsRoot != null)
            {
                _settings = new SettingsScreen(settingsRoot, () => PopModal());
                _settings.Hide();
            }

            if (fadeRoot != null)
            {
                _fader = new ScreenFader(fadeRoot, _fadeDurationSeconds);
                Services.Register<IScreenFader>(_fader);
            }
        }

        private void DisposeScreens()
        {
            _modalStack.Clear();
            _activeBaseScreen = null;

            _mainMenu?.Dispose();
            _hud?.Dispose();
            _cutscene?.Dispose();
            _pause?.Dispose();
            _settings?.Dispose();

            _mainMenu = null;
            _hud = null;
            _cutscene = null;
            _pause = null;
            _settings = null;
        }

        private void TryBindCancelInterceptor()
        {
            if (_boundFlow != null)
            {
                return;
            }

            if (Services.TryGet<IGameFlow>(out var flow))
            {
                _boundFlow = flow;
                _boundFlow.CancelInterceptor = TryPopModalOnCancel;
            }
        }

        private bool TryPopModalOnCancel()
        {
            return PopModal();
        }

        private void OnGameStateChanged(GameStateChanged evt)
        {
            ApplyGameState(evt.To);
        }

        private void ApplyGameState(GameState state)
        {
            ClearModals();

            var nextBase = state switch
            {
                GameState.MainMenu => (UIScreen)_mainMenu,
                GameState.Playing => _hud,
                GameState.Paused => _pause,
                GameState.Cutscene => _cutscene,
                _ => null,
            };

            if (_activeBaseScreen != null && !ReferenceEquals(_activeBaseScreen, nextBase))
            {
                _activeBaseScreen.Hide();
            }

            _activeBaseScreen = nextBase;

            if (_activeBaseScreen != null)
            {
                _activeBaseScreen.Show();
            }
        }

        private void PushModal(UIScreen modal)
        {
            if (_modalStack.Count > 0)
            {
                _modalStack.Peek().Hide();
            }
            else if (_activeBaseScreen != null)
            {
                _activeBaseScreen.Hide();
            }

            _modalStack.Push(modal);
            modal.Show();
        }

        private void ClearModals()
        {
            while (_modalStack.Count > 0)
            {
                _modalStack.Pop().Hide();
            }
        }
    }
}
