using System;

namespace BalloonSiege
{
    public enum Fest { None, Christmas, Easter, Valentine, Halloween, LunarNewYear, Summer }

    /// <summary>
    /// Seasonal events, on the same dates as Highway Dodge: Christmas, Orthodox Easter, Valentine's Day,
    /// Halloween, Chinese New Year and summer. While one is on, its theme can be played, and scoring
    /// <see cref="Goal"/> points during the event unlocks that theme for good.
    /// </summary>
    public static class Festival
    {
        public const int Goal = 20000;
        public static Fest? Force;   // screenshots

        static readonly DateTime[] LunarNewYear =
        {
            new DateTime(2026, 2, 17), new DateTime(2027, 2, 6), new DateTime(2028, 1, 26), new DateTime(2029, 2, 13), new DateTime(2030, 2, 3),
            new DateTime(2031, 1, 23), new DateTime(2032, 2, 11), new DateTime(2033, 1, 31), new DateTime(2034, 2, 19), new DateTime(2035, 2, 8),
        };

        /// <summary>Orthodox Easter Sunday (Meeus' Julian algorithm, moved to the Gregorian calendar).</summary>
        public static DateTime OrthodoxEaster(int y)
        {
            int a = y % 4, b = y % 7, c = y % 19;
            int d = (19 * c + 15) % 30, e = (2 * a + 4 * b - d + 34) % 7;
            int month = (d + e + 114) / 31, day = (d + e + 114) % 31 + 1;
            return new DateTime(y, month, day).AddDays(13);
        }

        public static Fest On(DateTime t)
        {
            var d = t.Date;
            int y = d.Year;
            if ((d.Month == 12 && d.Day >= 15) || (d.Month == 1 && d.Day <= 8)) return Fest.Christmas;
            var e = OrthodoxEaster(y);
            if (d >= e.AddDays(-7) && d <= e.AddDays(7)) return Fest.Easter;
            if (d.Month == 2 && d.Day >= 7 && d.Day <= 15) return Fest.Valentine;
            if ((d.Month == 10 && d.Day >= 24) || (d.Month == 11 && d.Day == 1)) return Fest.Halloween;
            foreach (var n in LunarNewYear)
                if (d >= n.AddDays(-2) && d <= n.AddDays(12)) return Fest.LunarNewYear;
            if ((d.Month == 6 && d.Day >= 21) || d.Month == 7 || d.Month == 8) return Fest.Summer;
            return Fest.None;
        }

        public static Fest Current => Force ?? On(DateTime.Now);

        /// <summary>Last day of the event that is on today.</summary>
        public static DateTime EndOf(Fest f, DateTime now)
        {
            var d = now.Date;
            for (int i = 0; i < 90; i++) if (On(d.AddDays(i + 1)) != f) return d.AddDays(i);
            return d;
        }

        public static string Name(Fest f) => f switch
        {
            Fest.Christmas => "Christmas",
            Fest.Easter => "Easter",
            Fest.Valentine => "Valentine's Day",
            Fest.Halloween => "Halloween",
            Fest.LunarNewYear => "Chinese New Year",
            Fest.Summer => "Summer",
            _ => "",
        };

        /// <summary>When the event is, for the themes list.</summary>
        public static string Dates(Fest f) => f switch
        {
            Fest.Christmas => "15 Dec – 8 Jan",
            Fest.Easter => "Orthodox Easter ± 7 days",
            Fest.Valentine => "7 – 15 Feb",
            Fest.Halloween => "24 Oct – 1 Nov",
            Fest.LunarNewYear => "Chinese New Year, 2 days before to 12 after",
            Fest.Summer => "21 Jun – 31 Aug",
            _ => "",
        };

        /// <summary>This year's points key, so the count starts again next year.</summary>
        static string Key(Fest f)
        {
            var n = DateTime.Now;
            int y = f == Fest.Christmas && n.Month == 1 ? n.Year - 1 : n.Year;
            return "fest_" + (int)f + "_" + y;
        }

        public static int Points(Fest f) => UnityEngine.PlayerPrefs.GetInt(Key(f), 0);

        /// <summary>Adds points scored while an event is on. Returns true when its theme was just unlocked.</summary>
        public static bool AddPoints(int pts)
        {
            var f = Current;
            if (f == Fest.None || Force.HasValue || pts <= 0) return false;
            int before = Points(f), now = before + pts;
            UnityEngine.PlayerPrefs.SetInt(Key(f), now);
            if (before < Goal && now >= Goal && !Save.EventThemeOwned(f)) { Save.OwnEventTheme(f); Save.Flush(); return true; }
            return false;
        }
    }
}
