using UnityEngine;

namespace WhereAreU.Core.Settings
{
    /// <summary>
    /// MonoBehaviour host on <c>[Systems]</c> that owns <see cref="SettingsService"/>
    /// and applies persisted settings on boot.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SettingsHost : MonoBehaviour
    {
        private SettingsService _settingsService;

        private void Awake()
        {
            _settingsService = new SettingsService();
            Services.Register(_settingsService);
        }

        private void Start()
        {
            _settingsService.LoadAndApply();
        }

        private void OnDestroy()
        {
            if (_settingsService != null)
            {
                Services.Unregister(_settingsService);
                _settingsService = null;
            }
        }
    }
}
