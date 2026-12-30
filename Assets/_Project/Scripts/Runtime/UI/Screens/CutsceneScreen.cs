using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using WhereAreU.Core;
using WhereAreU.Core.Events;
using WhereAreU.Core.Input;
using WhereAreU.Core.Text;

namespace WhereAreU.UI.Screens
{
    /// <summary>
    /// Shows what a cutscene asks for through events: subtitles, full-screen pictures, black bars, blackout and title.
    /// Also watches the skip button and raises <see cref="CutsceneSkipRequested"/>.
    /// </summary>
    public sealed class CutsceneScreen : UIScreen
    {
        private const string PictureName = "cutscene-picture";
        private const string BlackoutName = "cutscene-blackout";
        private const string BarTopName = "cutscene-bar-top";
        private const string BarBottomName = "cutscene-bar-bottom";
        private const string TitleName = "cutscene-title";
        private const string TitleMainName = "cutscene-title-main";
        private const string TitleSubName = "cutscene-title-sub";
        private const string SubtitleName = "cutscene-subtitle";
        private const string SpeakerName = "cutscene-speaker";
        private const string LineName = "cutscene-line";
        private const string SkipLabelName = "cutscene-skip-label";
        private const string SkipFillName = "cutscene-skip-fill";

        private const string FadeVisibleClass = "cutscene-fade--visible";
        private const string BarVisibleClass = "cutscene-bar--visible";

        private const string TitleMainKey = "title.main";
        private const string TitleSubKey = "title.sub";
        private const string SkipKey = "cutscene.skip";

        private const float SkipHoldSeconds = 1f;
        private const long SkipPollIntervalMs = 16;
        private const float MillisecondsToSeconds = 0.001f;

        private readonly VisualElement _picture;
        private readonly VisualElement _blackout;
        private readonly VisualElement _barTop;
        private readonly VisualElement _barBottom;
        private readonly VisualElement _title;
        private readonly Label _titleMain;
        private readonly Label _titleSub;
        private readonly VisualElement _subtitle;
        private readonly Label _speaker;
        private readonly Label _line;
        private readonly Label _skipLabel;
        private readonly VisualElement _skipFill;
        private readonly IVisualElementScheduledItem _skipPollItem;
        private readonly HoldTimer _skipHold = new(SkipHoldSeconds);

        private float _shownSkipProgress = -1f;

        /// <summary>
        /// The subtitle now on screen, or an empty string.
        /// </summary>
        public string LineText => _subtitle.ClassListContains(FadeVisibleClass) ? _line.text : string.Empty;

        /// <summary>
        /// The speaker's name now on screen, or an empty string.
        /// </summary>
        public string SpeakerText => _subtitle.ClassListContains(FadeVisibleClass) ? _speaker.text : string.Empty;

        /// <summary>
        /// True while a picture covers the scene.
        /// </summary>
        public bool IsPictureVisible => _picture.style.display == DisplayStyle.Flex;

        /// <summary>
        /// True while <paramref name="overlay"/> is shown or fading in.
        /// </summary>
        public bool IsOverlayVisible(CutsceneOverlay overlay)
        {
            return overlay switch
            {
                CutsceneOverlay.Blackout => _blackout.ClassListContains(FadeVisibleClass),
                CutsceneOverlay.Bars => _barTop.ClassListContains(BarVisibleClass),
                _ => _title.ClassListContains(FadeVisibleClass),
            };
        }

        public CutsceneScreen(VisualElement root) : base(root)
        {
            _picture = root.Q<VisualElement>(PictureName);
            _blackout = root.Q<VisualElement>(BlackoutName);
            _barTop = root.Q<VisualElement>(BarTopName);
            _barBottom = root.Q<VisualElement>(BarBottomName);
            _title = root.Q<VisualElement>(TitleName);
            _titleMain = root.Q<Label>(TitleMainName);
            _titleSub = root.Q<Label>(TitleSubName);
            _subtitle = root.Q<VisualElement>(SubtitleName);
            _speaker = root.Q<Label>(SpeakerName);
            _line = root.Q<Label>(LineName);
            _skipLabel = root.Q<Label>(SkipLabelName);
            _skipFill = root.Q<VisualElement>(SkipFillName);

            _picture.style.display = DisplayStyle.None;

            // The first steps can arrive before the screen is shown, so these stay subscribed until Dispose.
            EventBus<CutsceneLineChanged>.Subscribe(OnLineChanged);
            EventBus<CutscenePictureChanged>.Subscribe(OnPictureChanged);
            EventBus<CutsceneOverlayChanged>.Subscribe(OnOverlayChanged);

            _skipPollItem = root.schedule.Execute(PollSkip).Every(SkipPollIntervalMs);
            _skipPollItem.Pause();
        }

        /// <inheritdoc />
        public override void Dispose()
        {
            _skipPollItem.Pause();
            EventBus<CutsceneLineChanged>.Unsubscribe(OnLineChanged);
            EventBus<CutscenePictureChanged>.Unsubscribe(OnPictureChanged);
            EventBus<CutsceneOverlayChanged>.Unsubscribe(OnOverlayChanged);
        }

        protected override void OnShow()
        {
            // The Start button keeps the focus when the menu hides. Enter would press it again.
            if (Root.focusController?.focusedElement is VisualElement focused)
            {
                focused.Blur();
            }

            _titleMain.text = GetText(TitleMainKey);
            _titleSub.text = GetText(TitleSubKey);
            _skipLabel.text = GetText(SkipKey);

            _skipHold.Reset();
            ShowSkipProgress(0f);
            _skipPollItem.Resume();
        }

        protected override void OnHide()
        {
            _skipPollItem.Pause();
        }

        private void OnLineChanged(CutsceneLineChanged evt)
        {
            var isVisible = !string.IsNullOrEmpty(evt.TextKey);
            if (isVisible)
            {
                _speaker.text = GetText(evt.SpeakerKey);
                _speaker.style.display = string.IsNullOrEmpty(evt.SpeakerKey) ? DisplayStyle.None : DisplayStyle.Flex;
                _line.text = GetText(evt.TextKey);
            }

            _subtitle.EnableInClassList(FadeVisibleClass, isVisible);
        }

        private void OnPictureChanged(CutscenePictureChanged evt)
        {
            var hasPicture = evt.Picture != null;
            _picture.style.backgroundImage = hasPicture ? new StyleBackground(evt.Picture) : new StyleBackground(StyleKeyword.None);
            _picture.style.display = hasPicture ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnOverlayChanged(CutsceneOverlayChanged evt)
        {
            switch (evt.Overlay)
            {
                case CutsceneOverlay.Blackout:
                    SetTransition(_blackout, FadeVisibleClass, evt.Visible, evt.Seconds);
                    break;
                case CutsceneOverlay.Bars:
                    SetTransition(_barTop, BarVisibleClass, evt.Visible, evt.Seconds);
                    SetTransition(_barBottom, BarVisibleClass, evt.Visible, evt.Seconds);
                    break;
                case CutsceneOverlay.Title:
                    SetTransition(_title, FadeVisibleClass, evt.Visible, evt.Seconds);
                    break;
            }
        }

        private void PollSkip(TimerState timer)
        {
            var isHeld = Services.TryGet<InputReader>(out var input) && input.IsSubmitHeld;
            if (_skipHold.Tick(isHeld, timer.deltaTime * MillisecondsToSeconds))
            {
                EventBus<CutsceneSkipRequested>.Raise(new CutsceneSkipRequested());
            }

            ShowSkipProgress(_skipHold.Progress01);
        }

        private void ShowSkipProgress(float progress01)
        {
            if (!Mathf.Approximately(progress01, _shownSkipProgress))
            {
                _shownSkipProgress = progress01;
                _skipFill.style.width = Length.Percent(progress01 * 100f);
            }
        }

        private static void SetTransition(VisualElement element, string visibleClass, bool isVisible, float seconds)
        {
            element.style.transitionDuration = new List<TimeValue> { new(seconds, TimeUnit.Second) };
            element.EnableInClassList(visibleClass, isVisible);
        }

        private static string GetText(string key)
        {
            return Services.TryGet<ITextTable>(out var table) ? table.Get(key) : string.Empty;
        }
    }
}
