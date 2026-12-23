using System.Collections;
using System.IO;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>
    /// Screenshots taken by the build server: the desktop build is started with "-shots &lt;folder&gt;",
    /// plays itself (computer-controlled players that can't be hurt) in every theme, saves JPGs and quits.
    /// Nothing goes online.
    /// </summary>
    public partial class Game
    {
        bool shots, shotKeep;

        static string ShotsDir()
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-shots") return a[i + 1];
            return null;
        }

        void Start()
        {
            if (VideoStart()) return;   // "-video <folder>": trailer footage (Game.Video.cs)
            string dir = ShotsDir();
            if (dir == null) return;
            shots = true;
            StartCoroutine(ShotsRun(dir));
        }

        IEnumerator Capture(string dir, string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name), tex.EncodeToJPG(88));
            Destroy(tex);
            Debug.Log("[BalloonSiege] Screenshot " + name + " " + Screen.width + "x" + Screen.height);
        }

        IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                if (screen == Scr.Play)
                {
                    for (int k = 0; k < sim.players; k++) sim.pl[k].ai = true;
                    sim.god = true;
                    if ((sim.cleared && !shotKeep) || sim.over) { int st = sim.stage; sim.Start(st, -1, sim.players); sim.god = true; banner = 0f; }
                }
                yield return null;
            }
        }

        IEnumerator Play(string dir, string name, int themeIndex, int stage, int frames = 150, int players = 1)
        {
            Save.Theme = themeIndex;
            var t = Theme.Get(themeIndex);
            if (!t.Usable) Festival.Force = t.fest;
            th = Theme.Current;
            StartSolo(stage);
            if (players > 1) { sim.Start(stage, -1, 2); BeginPlay(); }
            banner = 0f;
            yield return Frames(frames);
            yield return Capture(dir, name);
            Festival.Force = null;
        }

        static readonly int[] ShotStages = { 8, 13, 22, 17, 24, 27, 33, 38, 44 };

        IEnumerator ShotsRun(string dir)
        {
            Time.captureFramerate = 30;
            Save.SeenHelp = true;
            Save.Sound = false;
            Save.MaxStage = 23;
            Save.LastStage = 7;
            for (int i = 1; i < 23; i++) Save.SetStars(i, 1 + (i * 7) % 3);
            Save.Theme = 0;
            Save.Gold = 1240;
            yield return Frames(90);
            yield return Capture(dir, "1.jpg");

            for (int i = 0; i < Theme.All.Length; i++)
            {
                string name = "t_" + Theme.All[i].id + ".jpg";
                yield return Play(dir, name, i, ShotStages[i % ShotStages.Length]);
                if (i < 3) File.Copy(Path.Combine(dir, name), Path.Combine(dir, (i + 2) + ".jpg"), true);
            }

            // every place once (their tricks, landmarks and the time of day)
            for (int p = 0; p < Stages.Places.Length; p++)
                yield return Play(dir, "place" + p + ".jpg", 0, p * 5 + 1 + p % 4, 80);

            // the five bosses
            for (int b = 1; b <= 5; b++) yield return Play(dir, "boss" + b + ".jpg", b == 3 ? 1 : 0, b * 10, b == 1 ? 100 : 130);
            File.Copy(Path.Combine(dir, "boss1.jpg"), Path.Combine(dir, "boss.jpg"), true);

            // weapons: a laser with a triple wire combo
            yield return Play(dir, "weapons_pre.jpg", 0, 14, 20);
            sim.pl[0].weapon = Weapon.Laser; sim.pl[0].weapon2 = Weapon.Triple; sim.pl[0].comboT = 8f; sim.pl[0].magnetT = 6f; sim.pl[0].second = true;
            yield return Frames(24);
            yield return Capture(dir, "weapons.jpg");
            File.Delete(Path.Combine(dir, "weapons_pre.jpg"));

            // the last ten seconds
            yield return Play(dir, "hurry_pre.jpg", 0, 16, 30);
            sim.timeLeft = 8.4f;
            yield return Frames(20);
            yield return Capture(dir, "hurry.jpg");
            File.Delete(Path.Combine(dir, "hurry_pre.jpg"));

            // co-op: two players, one of them knocked down waiting for help
            net.partner = "Maria";
            yield return Play(dir, "coop.jpg", 0, 12, 120, 2);
            sim.pl[1].downT = 6f;
            yield return Frames(30);
            yield return Capture(dir, "coop_down.jpg");
            net.partner = "";

            // cosmetics: rainbow wire, fireworks
            foreach (var id in new[] { "wi_rainbow", "fx_fireworks" }) { Save.Own(id); Cos.Equip(Cos.Find(id)); }
            yield return Play(dir, "cosmetics.jpg", 1, 19, 140);
            foreach (var id in new[] { "wi_theme", "fx_pieces" }) Cos.Equip(Cos.Find(id));

            Save.Theme = 0; th = Theme.Current;
            screen = Scr.Map; scroll = 0f; pickForRoom = false;
            mapWalkFrom = 6; mapWalkT = 0f; Save.LastStage = 7;
            yield return Frames(26);
            yield return Capture(dir, "5.jpg");

            screen = Scr.Themes; scroll = 0f;
            yield return Frames(20);
            yield return Capture(dir, "6.jpg");

            screen = Scr.Shop; shopKind = 1; scroll = 0f;
            yield return Frames(20);
            yield return Capture(dir, "7.jpg");
            Save.Own("up_head"); Save.Own("up_lucky"); Save.SetUpOn("up_lucky", false);
            shopKind = 3;
            yield return Frames(20);
            yield return Capture(dir, "upgrades.jpg");
            shopKind = 0; scroll = 0f; Save.Own("he_robot"); Cos.Equip(Cos.Find("he_robot"));
            yield return Frames(40);
            yield return Capture(dir, "heroes.jpg");
            yield return Play(dir, "hero_robot.jpg", 0, 9, 90);
            Cos.Equip(Cos.Find("he_male-e"));
            screen = Scr.Settings;
            yield return Frames(20);
            yield return Capture(dir, "settings.jpg");

            screen = Scr.Awards; scroll = 0f;
            yield return Frames(20);
            yield return Capture(dir, "8.jpg");

            screen = Scr.Online; onlineStep = 0;
            yield return Frames(20);
            yield return Capture(dir, "9.jpg");
            net.offline = true; net.Create(true, 7); hostStage = 7; onlineStep = 1;
            yield return Frames(20);
            yield return Capture(dir, "10.jpg");
            net.Stop(); onlineStep = 0;

            screen = Scr.Help;
            yield return Frames(10);
            yield return Capture(dir, "help.jpg");

            // the stage intro: the camera sweeps from the landmark, the hero runs in
            Save.Theme = 0; th = Theme.Current;
            StartSolo(3);
            yield return Frames(14);
            yield return Capture(dir, "intro.jpg");
            yield return Frames(22);
            yield return Capture(dir, "intro2.jpg");

            // the balloon wipe between stages
            screen = Scr.Title;
            yield return Frames(4);
            shots = false; Wipe(() => StartSolo(5)); shots = true;
            yield return Frames(7);
            yield return Capture(dir, "wipe.jpg");
            yield return Frames(14);

            // stage clear: the hero cheers, then the panel counts up
            StartSolo(4); banner = 0f;
            shotKeep = true;
            sim.balloons.Clear();
            yield return Frames(40);
            yield return Capture(dir, "victory.jpg");
            yield return Frames(100);
            yield return Capture(dir, "clear.jpg");
            shotKeep = false;

            // the title while a seasonal event is on
            Festival.Force = Fest.Christmas;
            Save.Theme = Theme.IndexOf(Fest.Christmas);
            screen = Scr.Title;
            yield return Frames(60);
            yield return Capture(dir, "festtitle.jpg");
            screen = Scr.Shop; shopKind = 3; scroll = 0f;
            yield return Frames(20);
            yield return Capture(dir, "festshop.jpg");
            screen = Scr.Map; scroll = 0f;
            yield return Frames(20);
            yield return Capture(dir, "festmap.jpg");
            Festival.Force = null;

            Debug.Log("[BalloonSiege] Screenshots done");
            Application.Quit();
        }
    }
}
