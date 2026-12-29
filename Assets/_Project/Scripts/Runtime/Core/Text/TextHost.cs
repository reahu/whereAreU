using UnityEngine;

namespace WhereAreU.Core.Text
{
    /// <summary>
    /// MonoBehaviour host on <c>[Systems]</c> that owns the <see cref="TextService"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TextHost : MonoBehaviour
    {
        [Tooltip("Story text imported from Data/Text/Story.csv.")]
        [SerializeField] private TextTable _table;

        private TextService _service;

        private void Awake()
        {
            _service = new TextService(_table);
            Services.Register<ITextTable>(_service);
        }

        private void OnDestroy()
        {
            if (_service != null)
            {
                Services.Unregister<ITextTable>(_service);
                _service = null;
            }
        }
    }
}
