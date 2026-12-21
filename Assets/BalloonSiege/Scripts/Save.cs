using UnityEngine;

namespace BalloonSiege
{
    /// <summary>Everything the game keeps on the phone (PlayerPrefs).</summary>
    public static class Save
    {
        public static bool Sound { get => PlayerPrefs.GetInt("sound", 1) == 1; set => PlayerPrefs.SetInt("sound", value ? 1 : 0); }
        public static bool Vibrate { get => PlayerPrefs.GetInt("vibrate", 1) == 1; set => PlayerPrefs.SetInt("vibrate", value ? 1 : 0); }
        /// <summary>Size of the on-screen buttons: 0 small, 1 normal, 2 big.</summary>
        public static int PadSize { get => PlayerPrefs.GetInt("padsize", 1); set => PlayerPrefs.SetInt("padsize", Mathf.Clamp(value, 0, 2)); }

        /// <summary>The theme in use (index into Theme.All).</summary>
        public static int Theme { get => PlayerPrefs.GetInt("theme", 0); set => PlayerPrefs.SetInt("theme", value); }

        /// <summary>Highest stage you can play (1–50).</summary>
        public static int MaxStage { get => Mathf.Clamp(PlayerPrefs.GetInt("maxstage", 1), 1, Stages.Count); set => PlayerPrefs.SetInt("maxstage", Mathf.Clamp(value, 1, Stages.Count)); }
        public static int LastStage { get => Mathf.Clamp(PlayerPrefs.GetInt("laststage", 1), 1, Stages.Count); set => PlayerPrefs.SetInt("laststage", Mathf.Clamp(value, 1, Stages.Count)); }

        /// <summary>Stars per stage (0–3), for the World Tour map.</summary>
        public static int Stars(int stage) => PlayerPrefs.GetInt("stars_" + stage, 0);
        public static void SetStars(int stage, int s) { if (s > Stars(stage)) PlayerPrefs.SetInt("stars_" + stage, Mathf.Clamp(s, 0, 3)); }
        public static int TotalStars()
        {
            int n = 0;
            for (int i = 1; i <= Stages.Count; i++) n += Stars(i);
            return n;
        }

        public static long Points { get => long.Parse(PlayerPrefs.GetString("points", "0")); set => PlayerPrefs.SetString("points", value.ToString()); }
        public static int Best { get => PlayerPrefs.GetInt("best", 0); set => PlayerPrefs.SetInt("best", value); }
        public static bool SeenHelp { get => PlayerPrefs.GetInt("seenhelp", 0) == 1; set => PlayerPrefs.SetInt("seenhelp", value ? 1 : 0); }

        public static string Id
        {
            get
            {
                string id = PlayerPrefs.GetString("pid", "");
                if (id.Length < 8)
                {
                    const string abc = "abcdefghijkmnpqrstuvwxyz23456789";
                    var sb = new System.Text.StringBuilder();
                    var r = new System.Random();
                    for (int i = 0; i < 10; i++) sb.Append(abc[r.Next(abc.Length)]);
                    id = sb.ToString();
                    PlayerPrefs.SetString("pid", id);
                    PlayerPrefs.Save();
                }
                return id;
            }
        }

        public static string Name
        {
            get
            {
                string n = PlayerPrefs.GetString("name", "");
                if (n.Length == 0) { n = "Player " + Random.Range(1000, 9999); PlayerPrefs.SetString("name", n); }
                return n;
            }
            set
            {
                string n = (value ?? "").Replace("|", "").Replace(";", "").Replace(",", "").Trim();
                if (n.Length > 14) n = n.Substring(0, 14);
                if (n.Length > 0) PlayerPrefs.SetString("name", n);
            }
        }

        /// <summary>Event themes you have unlocked for good.</summary>
        public static bool EventThemeOwned(Fest f) => PlayerPrefs.GetInt("evtheme_" + (int)f, 0) == 1;
        public static void OwnEventTheme(Fest f) => PlayerPrefs.SetInt("evtheme_" + (int)f, 1);

        public static int Gold { get => PlayerPrefs.GetInt("gold", 0); set => PlayerPrefs.SetInt("gold", Mathf.Max(0, value)); }
        public static bool Owns(string id) => PlayerPrefs.GetInt("own_" + id, 0) == 1;
        public static void Own(string id) => PlayerPrefs.SetInt("own_" + id, 1);

        /// <summary>Make new rooms public (listed) or private (code only).</summary>
        public static bool PublicRooms { get => PlayerPrefs.GetInt("pubrooms", 1) == 1; set => PlayerPrefs.SetInt("pubrooms", value ? 1 : 0); }

        /// <summary>0 easy, 1 normal, 2 arcade (one life, double gold).</summary>
        public static int Difficulty { get => Mathf.Clamp(PlayerPrefs.GetInt("difficulty", 1), 0, 2); set => PlayerPrefs.SetInt("difficulty", Mathf.Clamp(value, 0, 2)); }
        public static readonly string[] DifficultyNames = { "EASY", "NORMAL", "ARCADE" };
        public static bool UpOn(string id) => PlayerPrefs.GetInt("upon_" + id, 1) == 1;
        public static void SetUpOn(string id, bool on) => PlayerPrefs.SetInt("upon_" + id, on ? 1 : 0);
        /// <summary>Graphics quality: 0 low, 1 medium, 2 high.</summary>
        public static int Quality { get => Mathf.Clamp(PlayerPrefs.GetInt("quality", 2), 0, 2); set => PlayerPrefs.SetInt("quality", Mathf.Clamp(value, 0, 2)); }
        /// <summary>Download updates by itself (true) or ask first (false).</summary>
        public static bool AutoUpdate { get => PlayerPrefs.GetInt("autoupdate", 1) == 1; set => PlayerPrefs.SetInt("autoupdate", value ? 1 : 0); }
        public static int Music { get => PlayerPrefs.GetInt("music", 1); set => PlayerPrefs.SetInt("music", value); }

        public static void Flush() => PlayerPrefs.Save();
    }
}
