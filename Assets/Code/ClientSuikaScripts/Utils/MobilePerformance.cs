using UnityEngine;

namespace SuikaScripts
{
    static class MobilePerformance
    {
        // Mobile players default to 30 fps and ignore vSync, so ask for 60.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply() {
            if (Application.isMobilePlatform) Application.targetFrameRate = 60;
        }
    }
}
