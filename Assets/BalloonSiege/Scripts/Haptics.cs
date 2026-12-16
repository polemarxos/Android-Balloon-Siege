using UnityEngine;

namespace BalloonSiege
{
    /// <summary>Short vibrations (Android vibrator service); does nothing elsewhere or when vibration is off.</summary>
    public static class Haptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vib;
        static bool tried;
#endif
        public static void Pulse(int ms)
        {
            if (!Save.Vibrate) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!tried)
                {
                    tried = true;
                    using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                        vib = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                if (vib == null) return;
                using (var ver = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    if (ver.GetStatic<int>("SDK_INT") >= 26)
                    {
                        using (var eff = new AndroidJavaClass("android.os.VibrationEffect"))
                        using (var e = eff.CallStatic<AndroidJavaObject>("createOneShot", (long)ms, 180))
                            vib.Call("vibrate", e);
                    }
                    else vib.Call("vibrate", (long)ms);
                }
            }
            catch { }
#endif
        }
    }
}
