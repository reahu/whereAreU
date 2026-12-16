using UnityEngine.UIElements;
using WhereAreU.Core.Events;

namespace WhereAreU.UI.Screens
{
    /// <summary>
    /// Gameplay HUD displaying contextual interaction prompts from <see cref="InteractionTargetChanged"/>.
    /// </summary>
    public sealed class HudScreen : UIScreen
    {
        private const string PromptContainerName = "interaction-prompt-container";
        private const string PromptLabelName = "interaction-prompt-label";

        private readonly VisualElement _promptContainer;
        private readonly Label _promptLabel;
        private bool _isSubscribed;

        public HudScreen(VisualElement root) : base(root)
        {
            _promptContainer = root.Q<VisualElement>(PromptContainerName);
            _promptLabel = root.Q<Label>(PromptLabelName);
            SetPrompt(false, string.Empty);
        }

        /// <inheritdoc />
        public override void Dispose()
        {
            Unsubscribe();
        }

        protected override void OnShow()
        {
            if (!_isSubscribed)
            {
                EventBus<InteractionTargetChanged>.Subscribe(OnInteractionTargetChanged);
                _isSubscribed = true;
            }
        }

        protected override void OnHide()
        {
            Unsubscribe();
            SetPrompt(false, string.Empty);
        }

        private void Unsubscribe()
        {
            if (_isSubscribed)
            {
                EventBus<InteractionTargetChanged>.Unsubscribe(OnInteractionTargetChanged);
                _isSubscribed = false;
            }
        }

        private void OnInteractionTargetChanged(InteractionTargetChanged evt)
        {
            SetPrompt(evt.HasTarget, evt.Prompt);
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
    }
}
