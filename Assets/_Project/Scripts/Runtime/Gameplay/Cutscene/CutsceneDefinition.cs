using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhereAreU.Gameplay.Cutscene
{
    /// <summary>
    /// The ordered steps of one cutscene. Text comes from <c>Data/Text/Story.csv</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "Where Are U/Cutscene/Cutscene Definition", fileName = "Cutscene_New")]
    public sealed class CutsceneDefinition : ScriptableObject
    {
        [Tooltip("Steps run from top to bottom.")]
        [SerializeField] private CutsceneStep[] _steps = Array.Empty<CutsceneStep>();

        /// <summary>
        /// Steps in playback order.
        /// </summary>
        public IReadOnlyList<CutsceneStep> Steps => _steps;

#if UNITY_EDITOR
        /// <summary>
        /// Replaces every step. Called only when project setup first creates the asset.
        /// </summary>
        public void SetSteps(CutsceneStep[] steps)
        {
            _steps = steps ?? Array.Empty<CutsceneStep>();
        }
#endif

        private void OnValidate()
        {
            for (var i = 0; i < _steps.Length; i++)
            {
                _steps[i].Seconds = Mathf.Max(0f, _steps[i].Seconds);
            }
        }
    }
}
