using UnityEngine;
using WhereAreU.Core.Events;

namespace WhereAreU.Core.Save
{
    /// <summary>
    /// Saves <see cref="GameProgress"/> each time the player reaches a new checkpoint.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProgressHost : MonoBehaviour
    {
        private void OnEnable()
        {
            EventBus<CheckpointReached>.Subscribe(OnCheckpointReached);
        }

        private void OnDisable()
        {
            EventBus<CheckpointReached>.Unsubscribe(OnCheckpointReached);
        }

        private static void OnCheckpointReached(CheckpointReached evt)
        {
            if (Services.TryGet<ISaveService>(out var saves))
            {
                saves.Save(GameProgress.SlotName, new GameProgress(evt.Scene, evt.CheckpointId));
            }
        }
    }
}
