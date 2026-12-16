using UnityEngine;
using UnityEngine.UI;

namespace MobileTacticalFPS.UI
{
    /// <summary>
    /// Legacy compatibility component: older scene files (built before settings were
    /// consolidated into <see cref="SettingsPanelController"/>) carry this component
    /// next to the settings panel. It mirrors the panel's open state onto a full-screen
    /// dimmer image so the dialog stays modal. New scenes assign the dimmer
    /// directly on SettingsPanelController and do not need this component.
    /// </summary>
    [DisallowMultipleComponent]
    public class SettingsDimmerBinder : MonoBehaviour
    {
        public GameObject Panel;
        public Image Dimmer;

        private void Update()
        {
            if (!Panel || !Dimmer)
                return;

            bool panelOpen = Panel.activeSelf;
            if (Dimmer.enabled != panelOpen)
                Dimmer.enabled = panelOpen;
            if (Dimmer.raycastTarget != panelOpen)
                Dimmer.raycastTarget = panelOpen;
        }
    }
}
