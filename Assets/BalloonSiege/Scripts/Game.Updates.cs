using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace BalloonSiege
{
    /// <summary>
    /// Auto update: on start the game reads the release feed (hub/feed.json, written by the build on every
    /// release). If there is a newer build it downloads the APK in the background (or asks first, if the
    /// player chose that) and offers to install it from the title screen. Android shows its own install
    /// screen; the game is never interrupted during a stage.
    /// </summary>
    public partial class Game
    {
        const string FeedUrl = "https://raw.githubusercontent.com/polemarxos/Android-Balloon-Siege/main/hub/feed.json";

        [System.Serializable] class Feed { public long versionCode; public string versionName; public string apk; }

        enum Upd { Idle, Checking, Found, Downloading, Ready, Failed, UpToDate }
        Upd upd = Upd.Idle;
        Feed newer;
        float updProgress;
        bool updHidden;
        string updError = "";

        static AndroidJavaObject Activity()
        {
            using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            return up.GetStatic<AndroidJavaObject>("currentActivity");
        }

        static long MyVersionCode()
        {
            if (Application.platform != RuntimePlatform.Android) return 0;
            try
            {
                using var u = new AndroidJavaClass("com.polemarxos.balloonsiege.BalloonUpdater");
                using var a = Activity();
                return u.CallStatic<long>("versionCode", a);
            }
            catch { return 0; }
        }

        static string ApkPath()
        {
            using var u = new AndroidJavaClass("com.polemarxos.balloonsiege.BalloonUpdater");
            using var a = Activity();
            return u.CallStatic<string>("apkPath", a);
        }

        void StartUpdateCheckAuto() { lastCheck = Time.realtimeSinceStartup; StartUpdateCheck(false); }
        float lastCheck;

        // back in the game after a while: look again (at most once an hour)
        void ResumedCheck(bool paused)
        {
            if (!paused && Time.realtimeSinceStartup - lastCheck > 3600f && (upd == Upd.UpToDate || upd == Upd.Failed || upd == Upd.Idle)) StartUpdateCheckAuto();
        }

        void StartUpdateCheck(bool manual = false)
        {
            if (shots || Application.platform != RuntimePlatform.Android) return;
            if (upd == Upd.Checking || upd == Upd.Downloading || upd == Upd.Ready) return;
            StartCoroutine(CheckUpdate(manual));
        }

        IEnumerator CheckUpdate(bool manual)
        {
            upd = Upd.Checking;
            using (var r = UnityWebRequest.Get(FeedUrl + "?t=" + System.DateTime.UtcNow.Ticks / 600000000L))
            {
                r.timeout = 15;
                yield return r.SendWebRequest();
                if (r.result != UnityWebRequest.Result.Success)
                {
                    upd = Upd.Failed; updError = "No connection";
                    if (manual) Note("Couldn't check for updates (no connection?)");
                    yield break;
                }
                Feed f = null;
                try { f = JsonUtility.FromJson<Feed>(r.downloadHandler.text); } catch { }
                long mine = MyVersionCode();
                if (f == null || mine <= 0 || f.versionCode <= mine || string.IsNullOrEmpty(f.apk))
                {
                    upd = Upd.UpToDate;
                    if (manual) Note("You have the latest version (" + Application.version + ")");
                    yield break;
                }
                newer = f;
                upd = Upd.Found;
                updHidden = false;
            }
            if (Save.AutoUpdate) StartCoroutine(DownloadUpdate());
        }

        IEnumerator DownloadUpdate()
        {
            if (newer == null) yield break;
            upd = Upd.Downloading; updProgress = 0f;
            string path = ApkPath();
            using (var r = new UnityWebRequest(newer.apk, UnityWebRequest.kHttpVerbGET))
            {
                r.downloadHandler = new DownloadHandlerFile(path) { removeFileOnAbort = true };
                r.timeout = 600;
                var op = r.SendWebRequest();
                while (!op.isDone) { updProgress = r.downloadProgress; yield return null; }
                if (r.result != UnityWebRequest.Result.Success)
                {
                    upd = Upd.Failed; updError = "Download failed";
                    yield break;
                }
            }
            upd = Upd.Ready;
            updHidden = false;
        }

        void InstallUpdate()
        {
            try
            {
                using var u = new AndroidJavaClass("com.polemarxos.balloonsiege.BalloonUpdater");
                using var a = Activity();
                Save.Flush();
                if (!u.CallStatic<bool>("install", a)) Note("Couldn't open the installer. Get the update from Agora.");
            }
            catch { Note("Couldn't open the installer. Get the update from Agora."); }
        }

        /// <summary>The update card on the title screen (only when there is something to say).</summary>
        void UpdateCard(Rect r)
        {
            if (updHidden || newer == null) return;
            if (upd != Upd.Found && upd != Upd.Downloading && upd != Upd.Ready && !(upd == Upd.Failed && newer != null)) return;
            Card(r, A(Ink, 0.85f), Rad(r.height), 4);
            Frame(r, Main, 4f, Rad(r.height));
            string title = "Update " + newer.versionName + (upd == Upd.Ready ? " is ready" : " is out");
            Txt(new Rect(r.x + 24, r.y + 8, r.width - 48, 48), title, Fit(title, Head, 32, r.width - 48), Color.white, TextAnchor.MiddleLeft, Head);
            var b = new Rect(r.xMax - 240, r.y + 58, 216, 64);
            switch (upd)
            {
                case Upd.Found:
                    Txt(new Rect(r.x + 24, r.y + 58, r.width - 290, 64), "New stages, fixes and more", 26, A(Color.white, 0.85f), TextAnchor.MiddleLeft);
                    if (Btn(b, "DOWNLOAD", 0, 28)) StartCoroutine(DownloadUpdate());
                    break;
                case Upd.Downloading:
                {
                    var bar = new Rect(r.x + 24, r.y + 76, r.width - 48, 26);
                    Box(bar, A(Color.white, 0.15f), 13);
                    Box(new Rect(bar.x, bar.y, Mathf.Max(26f, bar.width * updProgress), bar.height), Main, 13);
                    Txt(bar, "Downloading " + Mathf.RoundToInt(updProgress * 100f) + "%", 22, Color.white, TextAnchor.MiddleCenter, Head);
                    break;
                }
                case Upd.Ready:
                    if (Btn(new Rect(r.x + 24, r.y + 58, 150, 64), "LATER", 2, 26)) updHidden = true;
                    if (Btn(b, "INSTALL", 0, 30)) InstallUpdate();
                    break;
                case Upd.Failed:
                    Txt(new Rect(r.x + 24, r.y + 58, r.width - 290, 64), updError, 26, A(Color.white, 0.85f), TextAnchor.MiddleLeft);
                    if (Btn(b, "TRY AGAIN", 1, 26)) StartCoroutine(DownloadUpdate());
                    break;
            }
        }
    }
}
