using System;
using UnityEngine.UIElements;

namespace WhereAreU.UI
{
    /// <summary>
    /// Base controller for a UI Toolkit screen section. Handles visibility toggling,
    /// transition classes, lifecycle hooks, and initial gamepad focus.
    /// </summary>
    public abstract class UIScreen : IDisposable
    {
        private const string HiddenClass = "screen--hidden";

        /// <summary>
        /// Root visual element belonging to this screen.
        /// </summary>
        protected VisualElement Root { get; }

        /// <summary>
        /// True while this screen is currently shown.
        /// </summary>
        public bool IsVisible { get; private set; }

        protected UIScreen(VisualElement root)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
        }

        /// <summary>
        /// Displays this screen, triggers <see cref="OnShow"/>, and focuses the first focusable child element.
        /// </summary>
        public void Show()
        {
            Root.style.display = DisplayStyle.Flex;
            Root.RemoveFromClassList(HiddenClass);
            IsVisible = true;
            OnShow();
            FocusFirstFocusable();
        }

        /// <summary>
        /// Hides this screen and triggers <see cref="OnHide"/>.
        /// </summary>
        public void Hide()
        {
            Root.AddToClassList(HiddenClass);
            Root.style.display = DisplayStyle.None;
            IsVisible = false;
            OnHide();
        }

        /// <summary>
        /// Releases event subscriptions and UI callbacks owned by this screen.
        /// </summary>
        public virtual void Dispose()
        {
        }

        protected virtual void OnShow()
        {
        }

        protected virtual void OnHide()
        {
        }

        protected void FocusFirstFocusable()
        {
            var focusTarget = Root
                .Query<VisualElement>()
                .Where(element => element.focusable && element.enabledSelf && element.style.display != DisplayStyle.None)
                .First();

            if (focusTarget != null)
            {
                focusTarget.Focus();
            }
        }
    }
}
