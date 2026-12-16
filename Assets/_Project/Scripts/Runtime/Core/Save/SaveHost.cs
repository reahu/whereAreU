using System.IO;
using UnityEngine;

namespace WhereAreU.Core.Save
{
    /// <summary>
    /// MonoBehaviour host on <c>[Systems]</c> that creates and registers <see cref="JsonSaveService"/>
    /// rooted at <c>&lt;persistentDataPath&gt;/saves</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SaveHost : MonoBehaviour
    {
        private const string SavesFolderName = "saves";
        private ISaveService _saveService;

        private void Awake()
        {
            var savesDirectory = Path.Combine(Application.persistentDataPath, SavesFolderName);
            _saveService = new JsonSaveService(savesDirectory);
            Services.Register(_saveService);
        }

        private void OnDestroy()
        {
            if (_saveService != null)
            {
                Services.Unregister(_saveService);
                _saveService = null;
            }
        }
    }
}
