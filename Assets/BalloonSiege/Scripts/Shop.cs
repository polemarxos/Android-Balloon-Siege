using System.Collections.Generic;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>Shop upgrades: bought once with gold, can be switched off again.</summary>
    public class Upg
    {
        public string id, name, desc;
        public int price, bit;

        public static readonly Upg[] All =
        {
            new Upg { id = "up_head", name = "Head Start", desc = "Start every stage with the Double wire", price = 600, bit = Upgrade.HeadStart },
            new Upg { id = "up_long", name = "Long Power", desc = "Power-ups last 50% longer", price = 500, bit = Upgrade.LongPower },
            new Upg { id = "up_lucky", name = "Lucky Pops", desc = "30% more power-ups drop", price = 700, bit = Upgrade.Lucky },
            new Upg { id = "up_shield", name = "Shield Start", desc = "Start every stage with a shield", price = 900, bit = Upgrade.ShieldStart },
            new Upg { id = "up_second", name = "Second Chance", desc = "Once per stage, a hit doesn't count", price = 1200, bit = Upgrade.SecondChance },
        };

        public bool Owned => Save.Owns(id);
        public bool On => Owned && Save.UpOn(id);

        /// <summary>The upgrades in use (bits).</summary>
        public static int Bits()
        {
            int b = 0;
            foreach (var u in All) if (u.On) b |= u.bit;
            return b;
        }
    }

    /// <summary>Things to buy with gold: outfits, harpoon wires and pop effects.</summary>
    public class Cos
    {
        public const int Outfit = 0, WireKind = 1, Effect = 2;
        public static readonly string[] KindNames = { "UPGRADES", "WIRES", "POPS" };

        public string id, name;
        public int kind, price;
        public string award;              // unlocked by this award instead of gold
        public Color c1, c2;

        static Color H(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        public static readonly Cos[] All =
        {
            new Cos { id = "of_red", name = "Red Rider", kind = Outfit, c1 = H("#e63946"), c2 = H("#264cc9") },
            new Cos { id = "of_blue", name = "Blue Jay", kind = Outfit, c1 = H("#3a7bd5"), c2 = H("#1b2a4a") },
            new Cos { id = "of_green", name = "Leaf", kind = Outfit, price = 200, c1 = H("#3fbf6f"), c2 = H("#1f5a35") },
            new Cos { id = "of_purple", name = "Grape", kind = Outfit, price = 300, c1 = H("#8f5cff"), c2 = H("#3a2a7a") },
            new Cos { id = "of_orange", name = "Tiger", kind = Outfit, price = 400, c1 = H("#ff8c1a"), c2 = H("#2a1a10") },
            new Cos { id = "of_pink", name = "Bubblegum", kind = Outfit, price = 500, c1 = H("#ff7fb6"), c2 = H("#ffffff") },
            new Cos { id = "of_astro", name = "Astronaut", kind = Outfit, price = 900, c1 = H("#f2f2f2"), c2 = H("#ff7a1a") },
            new Cos { id = "of_gold", name = "Golden Hero", kind = Outfit, award = "tour", c1 = H("#ffcf33"), c2 = H("#8a5a00") },

            new Cos { id = "wi_theme", name = "Classic", kind = WireKind },
            new Cos { id = "wi_rope", name = "Rope", kind = WireKind, price = 250, c1 = H("#c9a06a"), c2 = H("#7a5a2a") },
            new Cos { id = "wi_laser", name = "Laser", kind = WireKind, price = 450, c1 = H("#ff3d3d"), c2 = H("#ffffff") },
            new Cos { id = "wi_candy", name = "Candy cane", kind = WireKind, price = 450, c1 = H("#ffffff"), c2 = H("#ff3d5c") },
            new Cos { id = "wi_rainbow", name = "Rainbow", kind = WireKind, price = 800 },
            new Cos { id = "wi_gold", name = "Gold chain", kind = WireKind, award = "boss5", c1 = H("#ffd34d"), c2 = H("#a87a00") },

            new Cos { id = "fx_pieces", name = "Pieces", kind = Effect },
            new Cos { id = "fx_confetti", name = "Confetti", kind = Effect, price = 300 },
            new Cos { id = "fx_stars", name = "Stars", kind = Effect, price = 350 },
            new Cos { id = "fx_hearts", name = "Hearts", kind = Effect, price = 350 },
            new Cos { id = "fx_bubbles", name = "Bubbles", kind = Effect, price = 400 },
            new Cos { id = "fx_sparks", name = "Sparks", kind = Effect, price = 500 },
            new Cos { id = "fx_fireworks", name = "Fireworks", kind = Effect, award = "chain10" },
        };

        static readonly string[] Defaults = { "of_red", "wi_theme", "fx_pieces" };

        public static Cos Find(string id)
        {
            foreach (var c in All) if (c.id == id) return c;
            return null;
        }

        public bool Owned => price == 0 && award == null || Save.Owns(id) || (award != null && Achievements.Done(award));

        public static string Equipped(int kind)
        {
            string id = PlayerPrefs.GetString("cos_" + kind, Defaults[kind]);
            var c = Find(id);
            return c != null && c.Owned ? id : Defaults[kind];
        }

        public static void Equip(Cos c) { if (c != null) PlayerPrefs.SetString("cos_" + c.kind, c.id); }

        /// <summary>My look for the other phone: outfit,wire,effect.</summary>
        public static string Mine() => Equipped(Outfit) + "," + Equipped(WireKind) + "," + Equipped(Effect);
    }

    public class Achievement
    {
        public string id, name, desc;
        public int goal, gold;
    }

    /// <summary>Awards: counters kept on the phone; each pays gold once.</summary>
    public static class Achievements
    {
        public static readonly Achievement[] All =
        {
            new Achievement { id = "pops1", name = "First Pop", desc = "Pop a balloon", goal = 1, gold = 20 },
            new Achievement { id = "pops", name = "Popper", desc = "Pop 500 balloons", goal = 500, gold = 150 },
            new Achievement { id = "pops2", name = "Pop Star", desc = "Pop 5,000 balloons", goal = 5000, gold = 600 },
            new Achievement { id = "clears", name = "Tourist", desc = "Clear 10 stages", goal = 10, gold = 100 },
            new Achievement { id = "clears2", name = "Globetrotter", desc = "Clear 100 stages", goal = 100, gold = 500 },
            new Achievement { id = "places", name = "Postcards", desc = "Reach 5 places", goal = 5, gold = 200 },
            new Achievement { id = "tour", name = "World Tour", desc = "Clear stage 50", goal = 1, gold = 1000 },
            new Achievement { id = "boss1", name = "Bloat Buster", desc = "Beat King Bloat", goal = 1, gold = 150 },
            new Achievement { id = "boss5", name = "Boss Popper", desc = "Beat all 5 bosses (Gold chain wire)", goal = 5, gold = 600 },
            new Achievement { id = "chain5", name = "Combo", desc = "A x5 chain", goal = 5, gold = 80 },
            new Achievement { id = "chain10", name = "Combo King", desc = "A x10 chain (Fireworks pops)", goal = 10, gold = 300 },
            new Achievement { id = "perfect", name = "Three Stars", desc = "Get 3 stars on a stage", goal = 1, gold = 50 },
            new Achievement { id = "stars30", name = "Starry", desc = "Collect 30 stars", goal = 30, gold = 200 },
            new Achievement { id = "stars150", name = "All the Stars", desc = "Collect all 150 stars", goal = 150, gold = 1500 },
            new Achievement { id = "items", name = "Collector", desc = "Pick up 50 power-ups", goal = 50, gold = 150 },
            new Achievement { id = "dynamite", name = "Kaboom", desc = "Use dynamite 10 times", goal = 10, gold = 150 },
            new Achievement { id = "golds", name = "Gold Rush", desc = "Pop 25 gold balloons", goal = 25, gold = 200 },
            new Achievement { id = "bombs", name = "Chain Reaction", desc = "Pop 20 bomb balloons", goal = 20, gold = 150 },
            new Achievement { id = "online", name = "Better Together", desc = "Play an online game", goal = 1, gold = 100 },
            new Achievement { id = "onlineclears", name = "Dream Team", desc = "Clear 20 stages online", goal = 20, gold = 400 },
            new Achievement { id = "revives", name = "Lifesaver", desc = "Revive your mate 10 times", goal = 10, gold = 250 },
            new Achievement { id = "score100k", name = "Big Score", desc = "100,000 points in one tour", goal = 100000, gold = 300 },
            new Achievement { id = "events", name = "Party Time", desc = "Unlock an event theme", goal = 1, gold = 300 },
        };

        static int Get(string id) => PlayerPrefs.GetInt("ach_" + id, 0);
        public static int Progress(string id) => Get(id);
        public static bool Done(string id) => PlayerPrefs.GetInt("achdone_" + id, 0) == 1;
        public static int DoneCount() { int n = 0; foreach (var a in All) if (Done(a.id)) n++; return n; }

        static Achievement Find(string id) { foreach (var a in All) if (a.id == id) return a; return null; }

        static List<Achievement> Finish(Achievement a, int v)
        {
            if (a == null || Done(a.id) || v < a.goal) return null;
            PlayerPrefs.SetInt("achdone_" + a.id, 1);
            Save.Gold += a.gold;
            return new List<Achievement> { a };
        }

        /// <summary>Adds to every award counting this (id and id2, like pops + pops2).</summary>
        public static List<Achievement> Add(string id, int n = 1)
        {
            List<Achievement> got = null;
            foreach (var a in All)
            {
                if (a.id != id && !(a.id.StartsWith(id) && a.id.Length == id.Length + 1 && char.IsDigit(a.id[a.id.Length - 1]))) continue;
                int v = Get(a.id) + n;
                PlayerPrefs.SetInt("ach_" + a.id, v);
                var f = Finish(a, v);
                if (f != null) (got ??= new List<Achievement>()).AddRange(f);
            }
            return got;
        }

        /// <summary>Records a best value (chain, score, stars).</summary>
        public static List<Achievement> Max(string id, long value)
        {
            var a = Find(id);
            if (a == null) return null;
            int v = (int)System.Math.Min(int.MaxValue, value);
            if (v > Get(id)) PlayerPrefs.SetInt("ach_" + id, v);
            return Finish(a, Get(id));
        }
    }
}
