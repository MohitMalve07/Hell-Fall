using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Lightweight, zero-allocation mobile haptic feedback helper respecting SaveSystem.Data.hapticsEnabled.
    /// Uses Android VibrationEffect API (cached service, safe fallback) on Android and light fallback on iOS.
    /// Complete no-op on Editor and desktop platforms.
    /// </summary>
    public static class MobileHaptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool _androidInitAttempted;
        private static AndroidJavaObject _vibrator;
        private static AndroidJavaClass _vibrationEffectClass;
        private static int _sdkInt;
#endif

        public static void LightTap() => Trigger(14, 70);
        public static void MediumImpact() => Trigger(26, 145);
        public static void HeavyImpact() => Trigger(48, 220);

        private static void Trigger(long milliseconds, int amplitude)
        {
            if (!SaveSystem.Data.hapticsEnabled) return;

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!_androidInitAttempted)
                {
                    _androidInitAttempted = true;
                    using var versionClass = new AndroidJavaClass("android.os.Build$VERSION");
                    _sdkInt = versionClass.GetStatic<int>("SDK_INT");
                    using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                    if (activity != null)
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    if (_sdkInt >= 26)
                        _vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
                }

                if (_vibrator == null) return;
                if (_sdkInt >= 26 && _vibrationEffectClass != null)
                {
                    using var effect = _vibrationEffectClass.CallStatic<AndroidJavaObject>(
                        "createOneShot", milliseconds, Mathf.Clamp(amplitude, 1, 255));
                    _vibrator.Call("vibrate", effect);
                }
                else
                {
                    _vibrator.Call("vibrate", milliseconds);
                }
            }
            catch
            {
                // Ignore missing VIBRATE permission or unsupported hardware silently
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if (milliseconds >= 36) Handheld.Vibrate();
#endif
        }
    }
}
