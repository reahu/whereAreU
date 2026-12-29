using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhereAreU.Gameplay.Cutscene
{
    /// <summary>
    /// Runs a list of <see cref="CutsceneStep"/>s in order. Steps marked as background run beside the ones after them.
    /// Timing does not depend on the frame rate, and skipping ends in the same state as watching. Allocates nothing per tick.
    /// </summary>
    public sealed class CutsceneSequencer
    {
        private const int None = -1;

        private readonly CutsceneStep[] _steps;
        private readonly ICutsceneStage _stage;
        private readonly List<BackgroundStep> _background;

        private int _nextIndex;
        private int _currentIndex = None;
        private float _currentElapsed;

        /// <summary>
        /// Index of the step being waited for, or the next one to start.
        /// </summary>
        public int CurrentIndex => _currentIndex != None ? _currentIndex : _nextIndex;

        /// <summary>
        /// True once every step has finished.
        /// </summary>
        public bool IsFinished { get; private set; }

        public CutsceneSequencer(IReadOnlyList<CutsceneStep> steps, ICutsceneStage stage)
        {
            if (steps == null)
            {
                throw new ArgumentNullException(nameof(steps));
            }

            _stage = stage ?? throw new ArgumentNullException(nameof(stage));
            _steps = new CutsceneStep[steps.Count];
            for (var i = 0; i < _steps.Length; i++)
            {
                _steps[i] = steps[i];
            }

            _background = new List<BackgroundStep>(_steps.Length);
        }

        /// <summary>
        /// Advances time. One large tick gives the same result as many small ones.
        /// </summary>
        public void Tick(float deltaTime)
        {
            var remaining = Mathf.Max(0f, deltaTime);
            while (!IsFinished)
            {
                if (_currentIndex == None)
                {
                    if (_nextIndex < _steps.Length)
                    {
                        StartStep(_nextIndex++);
                        continue;
                    }

                    AdvanceBackground(remaining);
                    IsFinished = _background.Count == 0;
                    return;
                }

                ref readonly var step = ref _steps[_currentIndex];
                var left = step.Seconds - _currentElapsed;
                if (remaining < left)
                {
                    _currentElapsed += remaining;
                    AdvanceBackground(remaining);
                    _stage.Progress(step, _currentElapsed / step.Seconds);
                    return;
                }

                remaining -= left;
                AdvanceBackground(left);
                _currentIndex = None;
                _stage.Finish(step);
            }
        }

        /// <summary>
        /// Jumps to the end, giving every remaining step its end state.
        /// </summary>
        public void Skip()
        {
            if (IsFinished)
            {
                return;
            }

            for (var i = 0; i < _background.Count; i++)
            {
                _stage.Finish(_steps[_background[i].Index]);
            }

            _background.Clear();

            if (_currentIndex != None)
            {
                _stage.Finish(_steps[_currentIndex]);
                _currentIndex = None;
            }

            while (_nextIndex < _steps.Length)
            {
                _stage.Finish(_steps[_nextIndex++]);
            }

            IsFinished = true;
        }

        private void StartStep(int index)
        {
            ref readonly var step = ref _steps[index];
            FinishBackgroundStepsSharingTarget(step);
            _stage.Begin(step);

            if (step.Seconds <= 0f)
            {
                _stage.Finish(step);
            }
            else if (step.InBackground)
            {
                _background.Add(new BackgroundStep(index, 0f));
            }
            else
            {
                _currentIndex = index;
                _currentElapsed = 0f;
            }
        }

        private void AdvanceBackground(float deltaTime)
        {
            for (var i = 0; i < _background.Count; i++)
            {
                var index = _background[i].Index;
                var elapsed = _background[i].Elapsed + deltaTime;
                ref readonly var step = ref _steps[index];
                if (elapsed < step.Seconds)
                {
                    _background[i] = new BackgroundStep(index, elapsed);
                    _stage.Progress(step, elapsed / step.Seconds);
                }
                else
                {
                    _background.RemoveAt(i--);
                    _stage.Finish(step);
                }
            }
        }

        private void FinishBackgroundStepsSharingTarget(in CutsceneStep step)
        {
            for (var i = 0; i < _background.Count; i++)
            {
                ref readonly var running = ref _steps[_background[i].Index];
                if (running.SharesTargetWith(step))
                {
                    _background.RemoveAt(i--);
                    _stage.Finish(running);
                }
            }
        }

        private readonly struct BackgroundStep
        {
            public int Index { get; }
            public float Elapsed { get; }

            public BackgroundStep(int index, float elapsed)
            {
                Index = index;
                Elapsed = elapsed;
            }
        }
    }
}
