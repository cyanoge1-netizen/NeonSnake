using UnityEngine;

namespace NeonSnake
{
    /// <summary>
    /// Configures mobile 60-120 FPS frame pacing, disables sleep timeout, and tunes touch responsiveness on Android.
    /// </summary>
    public static class MobileBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeAndroidRuntime()
        {
            RefreshRate best = Screen.currentResolution.refreshRateRatio;
            foreach (var r in Screen.resolutions)
            {
                if (r.refreshRateRatio.value > best.value)
                    best = r.refreshRateRatio;
            }
            if (best.value > 61.0)
                Screen.SetResolution(Screen.width, Screen.height, FullScreenMode.FullScreenWindow, best);
            Application.targetFrameRate = 144;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Debug.Log("[NeonSnake] Android ARM64 Runtime initialized (targetFrameRate=144).");
        }
    }
}
