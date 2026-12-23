using System.Collections;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>
    /// Trailer footage, build server only (branch "video"): "-video &lt;folder&gt;" plays a staged tour with the
    /// computer playing (can't be hurt, offline) while VideoRecorder saves every frame and its sound.
    /// </summary>
    public partial class Game
    {
        VideoRecorder rec;

        bool VideoStart()
        {
            string dir = VideoRecorder.Arg();
            if (dir == null) return false;
            shots = true;
            rec = VideoRecorder.Begin(dir);
            StartCoroutine(VideoTour());
            return true;
        }

        IEnumerator VideoPlay(string mark, int themeIndex, int stage, float secs, int players = 1)
        {
            Save.Theme = themeIndex;
            var t = Theme.Get(themeIndex);
            Festival.Force = t.Usable ? (Fest?)null : t.fest;
            th = Theme.Current;
            StartSolo(stage);
            if (players > 1) { sim.Start(stage, -1, 2); BeginPlay(); }
            banner = 0f;
            yield return Frames(12);
            rec.Mark(mark);
            yield return Frames(Mathf.RoundToInt(secs * 30f));
        }

        IEnumerator VideoTour()
        {
            Save.SeenHelp = true;
            Save.Sound = true; Save.Music = 1;
            if (Sfx.I != null) Sfx.I.ApplySettings();
            Save.MaxStage = 23;
            Save.LastStage = 7;
            for (int i = 1; i < 23; i++) Save.SetStars(i, 1 + (i * 7) % 3);
            Save.Theme = 0;
            Save.Gold = 1240;
            th = Theme.Current;
            yield return Frames(30);
            rec.Mark("title");
            yield return Frames(75);

            yield return VideoPlay("play", 0, 8, 7f);
            yield return VideoPlay("place1", 0, 12, 3.5f);   // Paris
            yield return VideoPlay("place2", 0, 27, 3.5f);   // New York
            yield return VideoPlay("place3", 0, 42, 3.5f);   // Venice

            // weapons: a laser with a triple wire combo
            yield return VideoPlay("weapons", 0, 14, 0.5f);
            rec.Mark("weapons_on");
            for (int f = 0; f < 135; f++)
            {
                sim.pl[0].weapon = Weapon.Laser; sim.pl[0].weapon2 = Weapon.Triple; sim.pl[0].comboT = 8f; sim.pl[0].magnetT = 6f; sim.pl[0].second = true;
                yield return Frames(1);
            }

            yield return VideoPlay("boss", 0, 10, 6f);

            net.partner = "Maria";
            yield return VideoPlay("coop", 0, 22, 5f, 2);
            net.partner = "";

            yield return VideoPlay("hurry", 1, 17, 0.5f);
            sim.timeLeft = 8.4f;
            rec.Mark("hurry_on");
            yield return Frames(90);

            Festival.Force = null;
            Save.Theme = 0; th = Theme.Current;
            screen = Scr.Map; scroll = 0f; pickForRoom = false;
            mapWalkFrom = 6; mapWalkT = 0f; Save.LastStage = 7;
            rec.Mark("map");
            yield return Frames(90);
            screen = Scr.Title;
            yield return Frames(30);
            yield return rec.Finish();
        }
    }
}
