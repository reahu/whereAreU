using UnityEngine;

namespace WhereAreU.Core.Input
{
    /// <summary>
    /// MonoBehaviour host on <c>[Systems]</c> that owns the <see cref="InputReader"/> lifetime
    /// and registers it in <see cref="Services"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InputHost : MonoBehaviour
    {
        private InputReader _reader;

        private void Awake()
        {
            _reader = new InputReader();
            Services.Register(_reader);
        }

        private void OnDestroy()
        {
            if (_reader != null)
            {
                Services.Unregister(_reader);
                _reader.Dispose();
                _reader = null;
            }
        }
    }
}
