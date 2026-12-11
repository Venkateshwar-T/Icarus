using UnityEngine;

namespace Icarus.Core
{
    /// <summary>
    /// Configures mobile-friendly frame pacing and Physics2D allocation reuse once before scene startup.
    /// </summary>
    public static class MobileRuntimeSetup
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ConfigureRuntimeDefaults()
        {
            Physics2D.reuseCollisionCallbacks = true;

            if (!Application.isMobilePlatform)
            {
                return;
            }

            QualitySettings.vSyncCount = 0;

            double refreshHz = Screen.currentResolution.refreshRateRatio.value;
            int targetFps = refreshHz >= 89.5 && refreshHz <= 125.0
                ? Mathf.RoundToInt((float)refreshHz)
                : 60;

            Application.targetFrameRate = Mathf.Clamp(targetFps, 60, 120);
        }
    }
}
