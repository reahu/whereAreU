using System;

namespace WhereAreU.UI
{
    /// <summary>
    /// Fires once after a button has been held long enough. The button must be seen released first,
    /// so a press that began on another screen never counts.
    /// </summary>
    public sealed class HoldTimer
    {
        private readonly float _requiredSeconds;
        private bool _isArmed;
        private bool _hasFired;
        private float _heldSeconds;

        /// <summary>
        /// How much of the hold is done, from 0 to 1.
        /// </summary>
        public float Progress01 => Math.Min(1f, _heldSeconds / _requiredSeconds);

        public HoldTimer(float requiredSeconds)
        {
            if (requiredSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(requiredSeconds));
            }

            _requiredSeconds = requiredSeconds;
        }

        /// <summary>
        /// Forgets the current hold and waits for the button to be released again.
        /// </summary>
        public void Reset()
        {
            _isArmed = false;
            _hasFired = false;
            _heldSeconds = 0f;
        }

        /// <summary>
        /// Adds time. Returns true once, on the tick the hold completes.
        /// </summary>
        public bool Tick(bool isHeld, float deltaSeconds)
        {
            if (!isHeld)
            {
                _isArmed = true;
                _hasFired = false;
                _heldSeconds = 0f;
                return false;
            }

            if (!_isArmed || _hasFired)
            {
                return false;
            }

            _heldSeconds += deltaSeconds;
            _hasFired = _heldSeconds >= _requiredSeconds;
            return _hasFired;
        }
    }
}
