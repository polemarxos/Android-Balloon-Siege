#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;

namespace BalloonSiege.EditorTools
{
    /// <summary>
    /// Adds what the in-game updater needs to the generated Android manifest: the permission to ask
    /// Android to install an update, and the small provider that hands the downloaded APK to the installer.
    /// </summary>
    public class UpdaterManifest : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 10;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(file)) return;
            string s = File.ReadAllText(file);
            if (s.Contains("com.polemarxos.balloonsiege.apk")) return;
            const string perm = "<uses-permission android:name=\"android.permission.REQUEST_INSTALL_PACKAGES\" />";
            const string prov = "<provider android:name=\"com.polemarxos.balloonsiege.BalloonUpdater\" android:authorities=\"com.polemarxos.balloonsiege.apk\" android:exported=\"false\" android:grantUriPermissions=\"true\" />";
            int app = s.IndexOf("<application");
            if (app < 0) return;
            s = s.Insert(app, perm + "\n  ");
            int end = s.IndexOf("</application>");
            if (end >= 0) s = s.Insert(end, prov + "\n  ");
            else
            {
                // <application ... /> without a body
                int close = s.IndexOf("/>", s.IndexOf("<application"));
                s = s.Remove(close, 2).Insert(close, ">\n    " + prov + "\n  </application>");
            }
            File.WriteAllText(file, s);
        }
    }
}
#endif
