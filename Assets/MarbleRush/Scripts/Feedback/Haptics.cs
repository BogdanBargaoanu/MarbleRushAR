using UnityEngine;

namespace MarbleRush
{
    /// <summary>Short vibration pulses through the Android vibrator service.</summary>
    public static class Haptics
    {
        public static bool Enabled
        {
            get => PlayerPrefs.GetInt("mr_haptics", 1) == 1;
            set => PlayerPrefs.SetInt("mr_haptics", value ? 1 : 0);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject s_Vibrator;
        static int s_Sdk = -1;
        static bool s_Failed;

        static bool Init()
        {
            if (s_Vibrator != null) return true;
            if (s_Failed) return false;
            try
            {
                var activity = UnityEngine.Android.AndroidApplication.currentActivity;
                s_Vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    s_Sdk = version.GetStatic<int>("SDK_INT");
                return s_Vibrator != null;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Haptics unavailable: " + e.Message);
                s_Failed = true;
                return false;
            }
        }
#endif

        /// <param name="ms">Pulse length in milliseconds.</param>
        /// <param name="amplitude">1..255 (ignored on devices before Android 8).</param>
        public static void Pulse(long ms, int amplitude = 160)
        {
            if (!Enabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Init()) { Handheld.Vibrate(); return; }
            try
            {
                if (s_Sdk >= 26)
                {
                    using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                    using (var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", ms, Mathf.Clamp(amplitude, 1, 255)))
                        s_Vibrator.Call("vibrate", effect);
                }
                else
                {
                    s_Vibrator.Call("vibrate", ms);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Vibrate failed: " + e.Message);
            }
#endif
        }

        public static void Light() => Pulse(15, 90);
        public static void Medium() => Pulse(30, 170);
        public static void Strong() => Pulse(60, 255);
    }
}
