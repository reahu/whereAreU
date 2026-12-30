using UnityEngine;
using UnityEngine.UIElements;
using WhereAreU.Core;
using WhereAreU.Core.Events;
using WhereAreU.Core.Input;
using WhereAreU.Core.Player;
using WhereAreU.Core.Text;

namespace WhereAreU.UI.Screens
{
    /// <summary>
    /// Gameplay HUD displaying the player's hearts from <see cref="PlayerHealthChanged"/>, the current goal from
    /// <see cref="ObjectiveChanged"/>, contextual interaction prompts
    /// from <see cref="InteractionTargetChanged"/> and the bottom-left skill cooldown bar polled from <see cref="IPlayerSkillReadout"/>.
    /// </summary>
    public sealed class HudScreen : UIScreen
    {
        private const string PromptContainerName = "interaction-prompt-container";
        private const string PromptLabelName = "interaction-prompt-label";
        private const string HintContainerName = "hint-container";
        private const string HintLabelName = "hint-label";
        private const string HintVisibleClass = "hud-hint--visible";
        private const string CallBubbleName = "call-bubble";
        private const string CallBubbleVisibleClass = "hud-call-bubble--visible";
        private const string CallMarkerName = "call-marker";
        private const string CallMarkerVisibleClass = "hud-call-marker--visible";
        private const string CallTextKey = "title.main";
        private const float CallEdgeMarginPercent = 6f;
        private const string ObjectiveLabelName = "objective-label";
        private const string SkillBarName = "skill-bar";
        private const string HeartsName = "hearts";
        private const string HeartClass = "hud-heart";
        private const string EmptyHeartClass = "hud-heart--empty";
        private const int SkillSlotCount = 2;
        private const long SkillPollIntervalMs = 50;
        private const float CooldownEpsilon = 0.01f;

        private readonly VisualElement _promptContainer;
        private readonly Label _promptLabel;
        private readonly VisualElement _hintContainer;
        private readonly Label _hintLabel;
        private readonly Label _callBubble;
        private readonly VisualElement _callMarker;
        private readonly Label _objectiveLabel;
        private readonly VisualElement _skillBar;
        private readonly VisualElement _hearts;
        private readonly VisualElement[] _skillSlots = new VisualElement[SkillSlotCount];
        private readonly Label[] _skillNameLabels = new Label[SkillSlotCount];
        private readonly VisualElement[] _skillOverlays = new VisualElement[SkillSlotCount];
        private readonly float[] _lastCooldown01 = { -1f, -1f };
        private readonly bool[] _lastSlotVisible = new bool[SkillSlotCount];
        private readonly IVisualElementScheduledItem _skillPollItem;

        private IPlayerSkillReadout _boundReadout;
        private InputReader _boundInput;
        private string _objectiveKey = string.Empty;
        private string _hintKey = string.Empty;
        private bool _isHintVisible;
        private float _callBubbleRemaining;
        private float _callMarkerRemaining;
        private bool _isSubscribed;

        /// <summary>
        /// Formatted control hint currently visible on screen, or empty when hidden.
        /// </summary>
        public string HintText => _isHintVisible && _hintLabel != null ? _hintLabel.text : string.Empty;

        public HudScreen(VisualElement root) : base(root)
        {
            _promptContainer = root.Q<VisualElement>(PromptContainerName);
            _promptLabel = root.Q<Label>(PromptLabelName);
            _hintContainer = root.Q<VisualElement>(HintContainerName);
            _hintLabel = root.Q<Label>(HintLabelName);
            _callBubble = root.Q<Label>(CallBubbleName);
            _callMarker = root.Q<VisualElement>(CallMarkerName);
            _objectiveLabel = root.Q<Label>(ObjectiveLabelName);
            _skillBar = root.Q<VisualElement>(SkillBarName);
            _hearts = root.Q<VisualElement>(HeartsName);

            for (var i = 0; i < SkillSlotCount; i++)
            {
                _skillSlots[i] = root.Q<VisualElement>($"skill-slot-{i}");
                _skillNameLabels[i] = root.Q<Label>($"skill-slot-{i}-name");
                _skillOverlays[i] = root.Q<VisualElement>($"skill-slot-{i}-overlay");
                _lastSlotVisible[i] = true;
            }

            SetPrompt(false, string.Empty);
            SetSkillBarVisible(false);
            ApplyObjective();
            ApplyHint();

            // Goals, hints and hearts can arrive during transitions while the HUD is hidden, so these stay subscribed.
            EventBus<ObjectiveChanged>.Subscribe(OnObjectiveChanged);
            EventBus<HintChanged>.Subscribe(OnHintChanged);
            EventBus<PlayerHealthChanged>.Subscribe(OnPlayerHealthChanged);
            EventBus<PlayerDespawned>.Subscribe(OnPlayerDespawned);

            _skillPollItem = root.schedule.Execute(PollSkills).Every(SkillPollIntervalMs);
            _skillPollItem.Pause();
        }

        /// <inheritdoc />
        public override void Dispose()
        {
            _skillPollItem?.Pause();
            EventBus<ObjectiveChanged>.Unsubscribe(OnObjectiveChanged);
            EventBus<HintChanged>.Unsubscribe(OnHintChanged);
            EventBus<PlayerHealthChanged>.Unsubscribe(OnPlayerHealthChanged);
            EventBus<PlayerDespawned>.Unsubscribe(OnPlayerDespawned);
            Unsubscribe();
        }

        protected override void OnShow()
        {
            if (!_isSubscribed)
            {
                EventBus<InteractionTargetChanged>.Subscribe(OnInteractionTargetChanged);
                EventBus<PlayerCalled>.Subscribe(OnPlayerCalled);
                EventBus<CallAnswerMarkerRaised>.Subscribe(OnCallAnswerMarkerRaised);
                if (Services.TryGet<InputReader>(out _boundInput))
                {
                    _boundInput.InputDeviceChanged += OnInputDeviceChanged;
                }

                _isSubscribed = true;
            }

            ApplyObjective();
            ApplyHint();
            PollSkills();
            _skillPollItem?.Resume();
        }

        protected override void OnHide()
        {
            _skillPollItem?.Pause();
            Unsubscribe();
            SetPrompt(false, string.Empty);
            HideCallVisuals();
        }

        private void Unsubscribe()
        {
            if (_isSubscribed)
            {
                EventBus<InteractionTargetChanged>.Unsubscribe(OnInteractionTargetChanged);
                EventBus<PlayerCalled>.Unsubscribe(OnPlayerCalled);
                EventBus<CallAnswerMarkerRaised>.Unsubscribe(OnCallAnswerMarkerRaised);
                if (_boundInput != null)
                {
                    _boundInput.InputDeviceChanged -= OnInputDeviceChanged;
                    _boundInput = null;
                }

                _isSubscribed = false;
            }
        }

        private void OnInteractionTargetChanged(InteractionTargetChanged evt)
        {
            SetPrompt(evt.HasTarget, evt.Prompt);
        }

        private void OnObjectiveChanged(ObjectiveChanged evt)
        {
            _objectiveKey = evt.TextKey;
            ApplyObjective();
        }

        private void OnHintChanged(HintChanged evt)
        {
            _hintKey = evt.TextKey ?? string.Empty;
            ApplyHint();
        }

        private void OnInputDeviceChanged(bool _)
        {
            if (_isHintVisible)
            {
                ApplyHint();
            }
        }

        private void OnPlayerHealthChanged(PlayerHealthChanged evt)
        {
            SetHearts(evt.Current, evt.Max);
        }

        private void OnPlayerDespawned(PlayerDespawned _)
        {
            SetHearts(0, 0);
            _hintKey = string.Empty;
            ApplyHint();
            HideCallVisuals();
        }

        private void OnPlayerCalled(PlayerCalled evt)
        {
            if (_callBubble == null)
            {
                return;
            }

            var text = Services.TryGet<ITextTable>(out var table) ? table.Get(CallTextKey) : string.Empty;
            _callBubble.text = text;
            var leftPct = Mathf.Clamp(evt.ViewportPosition.x * 100f, 10f, 90f);
            var topPct = Mathf.Clamp((1f - evt.ViewportPosition.y) * 100f, 12f, 88f);
            _callBubble.style.left = Length.Percent(leftPct);
            _callBubble.style.top = Length.Percent(topPct);
            _callBubble.EnableInClassList(CallBubbleVisibleClass, !string.IsNullOrEmpty(text));
            _callBubbleRemaining = evt.DurationSeconds;
        }

        private void OnCallAnswerMarkerRaised(CallAnswerMarkerRaised evt)
        {
            if (_callMarker == null)
            {
                return;
            }

            var dir = evt.Direction.sqrMagnitude > 1e-4f ? evt.Direction.normalized : Vector2.right;
            var maxAxis = Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y));
            var edge = dir / Mathf.Max(maxAxis, 1e-4f);
            var halfSpan = 50f - CallEdgeMarginPercent;
            var leftPct = 50f + edge.x * halfSpan;
            var topPct = 50f - edge.y * halfSpan;

            _callMarker.style.left = Length.Percent(leftPct);
            _callMarker.style.top = Length.Percent(topPct);
            _callMarker.EnableInClassList(CallMarkerVisibleClass, true);
            _callMarkerRemaining = evt.DurationSeconds;
        }

        private void HideCallVisuals()
        {
            _callBubbleRemaining = 0f;
            _callMarkerRemaining = 0f;
            if (_callBubble != null)
            {
                _callBubble.EnableInClassList(CallBubbleVisibleClass, false);
            }

            if (_callMarker != null)
            {
                _callMarker.EnableInClassList(CallMarkerVisibleClass, false);
            }
        }

        private void SetHearts(int current, int max)
        {
            if (_hearts == null)
            {
                return;
            }

            while (_hearts.childCount > max)
            {
                _hearts.RemoveAt(_hearts.childCount - 1);
            }

            while (_hearts.childCount < max)
            {
                var heart = new VisualElement { pickingMode = PickingMode.Ignore };
                heart.AddToClassList(HeartClass);
                _hearts.Add(heart);
            }

            for (var i = 0; i < max; i++)
            {
                _hearts[i].EnableInClassList(EmptyHeartClass, i >= current);
            }
        }

        private void ApplyObjective()
        {
            if (_objectiveLabel == null)
            {
                return;
            }

            var text = Services.TryGet<ITextTable>(out var table) ? table.Get(_objectiveKey) : string.Empty;
            _objectiveLabel.text = text;
            _objectiveLabel.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void ApplyHint()
        {
            if (_hintContainer == null || _hintLabel == null)
            {
                return;
            }

            var raw = !string.IsNullOrEmpty(_hintKey) && Services.TryGet<ITextTable>(out var table)
                ? table.Get(_hintKey)
                : string.Empty;
            var hasText = !string.IsNullOrEmpty(raw);
            if (hasText)
            {
                var formatted = Services.TryGet<InputReader>(out var input)
                    ? input.FormatActionTokens(raw)
                    : raw;
                _hintLabel.text = formatted;
            }

            _isHintVisible = hasText;
            _hintContainer.EnableInClassList(HintVisibleClass, hasText);
        }

        private void SetPrompt(bool hasTarget, string prompt)
        {
            if (_promptContainer != null)
            {
                _promptContainer.style.display = hasTarget ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (_promptLabel != null)
            {
                _promptLabel.text = hasTarget ? prompt : string.Empty;
            }
        }

        private void SetSkillBarVisible(bool visible)
        {
            if (_skillBar != null)
            {
                var desired = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (_skillBar.style.display != desired)
                {
                    _skillBar.style.display = desired;
                }
            }
        }

        private void PollSkills()
        {
            TickCallTimers(SkillPollIntervalMs * 0.001f);

            if (!Services.TryGet<IPlayerSkillReadout>(out var readout) || readout == null)
            {
                if (_boundReadout != null)
                {
                    _boundReadout = null;
                }

                SetSkillBarVisible(false);
                return;
            }

            var readoutChanged = !ReferenceEquals(_boundReadout, readout);
            if (readoutChanged)
            {
                _boundReadout = readout;
                for (var i = 0; i < SkillSlotCount; i++)
                {
                    if (_skillNameLabels[i] != null)
                    {
                        _skillNameLabels[i].text = i < readout.SlotCount ? readout.GetSlotName(i) : string.Empty;
                    }

                    _lastCooldown01[i] = -1f;
                }
            }

            var anySlotVisible = false;
            for (var i = 0; i < SkillSlotCount; i++)
            {
                var unlocked = i < readout.SlotCount && readout.IsSlotUnlocked(i);
                if (unlocked)
                {
                    anySlotVisible = true;
                }

                if (_skillSlots[i] != null && (readoutChanged || _lastSlotVisible[i] != unlocked))
                {
                    _lastSlotVisible[i] = unlocked;
                    _skillSlots[i].style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
                }

                var overlay = _skillOverlays[i];
                if (overlay == null || !unlocked)
                {
                    continue;
                }

                var cd = Mathf.Clamp01(readout.GetCooldown01(i));
                var changedEnough = Mathf.Abs(cd - _lastCooldown01[i]) > CooldownEpsilon ||
                                    (cd == 0f && _lastCooldown01[i] != 0f);
                if (changedEnough)
                {
                    _lastCooldown01[i] = cd;
                    overlay.style.height = Length.Percent(cd * 100f);
                }
            }

            SetSkillBarVisible(anySlotVisible);
        }

        private void TickCallTimers(float dt)
        {
            if (_callBubbleRemaining > 0f)
            {
                _callBubbleRemaining -= dt;
                if (_callBubbleRemaining <= 0f && _callBubble != null)
                {
                    _callBubble.EnableInClassList(CallBubbleVisibleClass, false);
                }
            }

            if (_callMarkerRemaining > 0f)
            {
                _callMarkerRemaining -= dt;
                if (_callMarkerRemaining <= 0f && _callMarker != null)
                {
                    _callMarker.EnableInClassList(CallMarkerVisibleClass, false);
                }
            }
        }
    }
}
