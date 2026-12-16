using UnityEngine;

namespace BalloonSiege
{
    /// <summary>
    /// A look for the whole game. Three main looks (Pixel World Tour, Neon Arcade, Candy Toon) and six
    /// seasonal event themes that can be played while their event is on, or for good after 20,000 event points.
    /// </summary>
    public class Theme
    {
        public const int Pixel = 0, Neon = 1, Toon = 2;
        // balloon shapes
        public const int BRound = 0, BEgg = 1, BHeart = 2, BPumpkin = 3, BLantern = 4, BBeach = 5, BOrnament = 6;
        // extra scenery
        public const int DNone = 0, DSnow = 1, DHearts = 2, DBats = 3, DLanterns = 4, DSun = 5, DPetals = 6;

        public string id, name, font;
        public Fest fest = Fest.None;
        public int style, shape, deco;
        public Color bg, skyTop, skyBot, far, farEdge, sun, cloud, ground, groundTop, groundLine;
        public Color block, blockEdge, steel, steelEdge, ladder, wire, text, dim, accent, panel, outline;
        public Color[] balloons;           // by size: 0 small … 3 big
        public bool night;

        static Color H(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        public static readonly Theme[] All =
        {
            new Theme
            {
                id = "pixel", name = "Pixel World Tour", font = "PressStart2P", style = Pixel,
                bg = H("#1d1a3a"), skyTop = H("#6ec3e6"), skyBot = H("#d6eff6"), far = H("#c9b994"), farEdge = H("#efe6cf"), sun = H("#fff3a8"), cloud = H("#ffffff"),
                ground = H("#c4743d"), groundTop = H("#6fbf4a"), groundLine = H("#8a4f1c"),
                block = H("#d98a3d"), blockEdge = H("#8a4f1c"), steel = H("#9e9e9e"), steelEdge = H("#555555"), ladder = H("#6b3e1a"),
                wire = H("#ffffff"), text = H("#ffffff"), dim = H("#b9b4e0"), accent = H("#ffe066"), panel = H("#2b2752"), outline = H("#1d1a3a"),
                balloons = new[] { H("#5aa9ff"), H("#3fd17a"), H("#ffb020"), H("#ff5d5d") },
            },
            new Theme
            {
                id = "neon", name = "Neon Arcade", font = "Orbitron", style = Neon, night = true,
                bg = H("#07061a"), skyTop = H("#07061a"), skyBot = H("#1a0f3d"), far = H("#c04cff"), farEdge = H("#ff3df0"), sun = H("#ff3df0"), cloud = H("#3b2b7a"),
                ground = H("#0d0a24"), groundTop = H("#ff3df0"), groundLine = H("#3a2a7a"),
                block = H("#00f0ff"), blockEdge = H("#00f0ff"), steel = H("#c9b8ff"), steelEdge = H("#c9b8ff"), ladder = H("#7dff9a"),
                wire = H("#00f0ff"), text = H("#ffffff"), dim = H("#a99be0"), accent = H("#00f0ff"), panel = H("#151034"), outline = H("#ffffff"),
                balloons = new[] { H("#7dff9a"), H("#ffe600"), H("#00f0ff"), H("#ff3df0") },
            },
            new Theme
            {
                id = "toon", name = "Candy Toon", font = "Fredoka", style = Toon,
                bg = H("#ffe3ef"), skyTop = H("#ffd0e4"), skyBot = H("#fff1f7"), far = H("#bde4ff"), farEdge = H("#5a3b6e"), sun = H("#ffd166"), cloud = H("#ffffff"),
                ground = H("#ffb4cf"), groundTop = H("#ffffff"), groundLine = H("#5a3b6e"),
                block = H("#ffd166"), blockEdge = H("#5a3b6e"), steel = H("#c3b5d6"), steelEdge = H("#5a3b6e"), ladder = H("#a06cd5"),
                wire = H("#5a3b6e"), text = H("#5a3b6e"), dim = H("#8f72a3"), accent = H("#ff5c8a"), panel = H("#ffffff"), outline = H("#5a3b6e"),
                balloons = new[] { H("#a9c8ff"), H("#9be7a3"), H("#ffd166"), H("#ff8fb1") },
            },
            new Theme
            {
                id = "christmas", name = "Christmas", font = "MountainsOfChristmas", style = Toon, fest = Fest.Christmas, shape = BOrnament, deco = DSnow, night = true,
                bg = H("#0f2a3d"), skyTop = H("#0b2236"), skyBot = H("#2a5a78"), far = H("#e8f4ff"), farEdge = H("#0b2236"), sun = H("#fff6d8"), cloud = H("#d8e8f4"),
                ground = H("#f4f8ff"), groundTop = H("#ffffff"), groundLine = H("#9fbfd8"),
                block = H("#c0392b"), blockEdge = H("#5c1a14"), steel = H("#2e7d4f"), steelEdge = H("#153d27"), ladder = H("#8b5a2b"),
                wire = H("#ffd34d"), text = H("#ffffff"), dim = H("#b8d4e8"), accent = H("#ffd34d"), panel = H("#163a52"), outline = H("#0b2236"),
                balloons = new[] { H("#ffd34d"), H("#3fbf6f"), H("#4fa3ff"), H("#e8453c") },
            },
            new Theme
            {
                id = "easter", name = "Easter", font = "Chewy", style = Toon, fest = Fest.Easter, shape = BEgg, deco = DPetals,
                bg = H("#f3fbe9"), skyTop = H("#bfe6ff"), skyBot = H("#f2fbff"), far = H("#a8dc8a"), farEdge = H("#4f7a3a"), sun = H("#fff1a8"), cloud = H("#ffffff"),
                ground = H("#8fcf6a"), groundTop = H("#b9ea8f"), groundLine = H("#4f7a3a"),
                block = H("#ffcf8a"), blockEdge = H("#8a5a2b"), steel = H("#c9a6e8"), steelEdge = H("#5e3d7a"), ladder = H("#b07a45"),
                wire = H("#7a4fa0"), text = H("#4b3566"), dim = H("#7f6d96"), accent = H("#ff7fae"), panel = H("#ffffff"), outline = H("#4b3566"),
                balloons = new[] { H("#ffe27a"), H("#9be7c4"), H("#c9a6ff"), H("#ff9ec4") },
            },
            new Theme
            {
                id = "valentine", name = "Valentine's", font = "Pacifico", style = Toon, fest = Fest.Valentine, shape = BHeart, deco = DHearts,
                bg = H("#fff0f4"), skyTop = H("#ffc2d4"), skyBot = H("#fff0f4"), far = H("#ff9ab8"), farEdge = H("#7a1f3d"), sun = H("#ffffff"), cloud = H("#ffffff"),
                ground = H("#ff8fb0"), groundTop = H("#ffd6e2"), groundLine = H("#7a1f3d"),
                block = H("#ffffff"), blockEdge = H("#c2185b"), steel = H("#d48aa6"), steelEdge = H("#7a1f3d"), ladder = H("#c2185b"),
                wire = H("#c2185b"), text = H("#7a1f3d"), dim = H("#b0607e"), accent = H("#ff2e63"), panel = H("#ffffff"), outline = H("#7a1f3d"),
                balloons = new[] { H("#ffb3c6"), H("#ff7aa2"), H("#ff4d7d"), H("#e0174f") },
            },
            new Theme
            {
                id = "halloween", name = "Halloween", font = "Creepster", style = Toon, fest = Fest.Halloween, shape = BPumpkin, deco = DBats, night = true,
                bg = H("#1a1026"), skyTop = H("#120a1f"), skyBot = H("#3d2352"), far = H("#2a1a3a"), farEdge = H("#ff8c1a"), sun = H("#fff2c2"), cloud = H("#4a3366"),
                ground = H("#2b1d18"), groundTop = H("#4a3a2a"), groundLine = H("#120a1f"),
                block = H("#6b4f3a"), blockEdge = H("#120a1f"), steel = H("#4a4a5a"), steelEdge = H("#120a1f"), ladder = H("#8a6a4a"),
                wire = H("#b6ff5c"), text = H("#ffb347"), dim = H("#b39ac9"), accent = H("#b6ff5c"), panel = H("#2a1a3a"), outline = H("#120a1f"),
                balloons = new[] { H("#ffc04d"), H("#ffa53d"), H("#ff8c1a"), H("#f26a0c") },
            },
            new Theme
            {
                id = "lunar", name = "Chinese New Year", font = "LilitaOne", style = Toon, fest = Fest.LunarNewYear, shape = BLantern, deco = DLanterns, night = true,
                bg = H("#3a0a0a"), skyTop = H("#2a0505"), skyBot = H("#7a1a12"), far = H("#5a0f0a"), farEdge = H("#ffcc33"), sun = H("#ffe08a"), cloud = H("#8a2a1a"),
                ground = H("#5a1a10"), groundTop = H("#ffcc33"), groundLine = H("#2a0505"),
                block = H("#ffcc33"), blockEdge = H("#7a3a00"), steel = H("#8a5a3a"), steelEdge = H("#2a0505"), ladder = H("#ffcc33"),
                wire = H("#ffcc33"), text = H("#ffe08a"), dim = H("#e0a080"), accent = H("#ffcc33"), panel = H("#5a0f0a"), outline = H("#2a0505"),
                balloons = new[] { H("#ffcc33"), H("#ff7a3d"), H("#ff3d3d"), H("#e01b24") },
            },
            new Theme
            {
                id = "summer", name = "Summer", font = "Bungee", style = Toon, fest = Fest.Summer, shape = BBeach, deco = DSun,
                bg = H("#e6f8ff"), skyTop = H("#3ec2f0"), skyBot = H("#bff0ff"), far = H("#2a9fd0"), farEdge = H("#0a4a6a"), sun = H("#ffe14d"), cloud = H("#ffffff"),
                ground = H("#f6dc9a"), groundTop = H("#fff0c2"), groundLine = H("#c9a25a"),
                block = H("#ff8a5c"), blockEdge = H("#8a3a1a"), steel = H("#3ab0a0"), steelEdge = H("#0a4a4a"), ladder = H("#c97a3a"),
                wire = H("#0a4a6a"), text = H("#0a4a6a"), dim = H("#4f8aa6"), accent = H("#ff5c3d"), panel = H("#ffffff"), outline = H("#0a4a6a"),
                balloons = new[] { H("#ff5c3d"), H("#3d8cff"), H("#ffd23d"), H("#ff3d8c") },
            },
        };

        public static int IndexOf(Fest f)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].fest == f && f != Fest.None) return i;
            return -1;
        }

        public static Theme Get(int i) => All[Mathf.Clamp(i, 0, All.Length - 1)];

        /// <summary>Main looks always; event themes while their event is on or once unlocked.</summary>
        public bool Usable => fest == Fest.None || Festival.Current == fest || Save.EventThemeOwned(fest);

        public static Theme Current
        {
            get
            {
                var t = Get(Save.Theme);
                return t.Usable ? t : All[0];
            }
        }

        public static Theme ById(string id)
        {
            foreach (var t in All) if (t.id == id) return t;
            return null;
        }

        public Color Balloon(int size, int kind)
        {
            switch (kind)
            {
                case Kind.Ice: return style == Neon ? new Color(0.6f, 0.95f, 1f) : new Color(0.78f, 0.94f, 1f);
                case Kind.Bomb: return style == Neon ? new Color(1f, 0.55f, 0.1f) : new Color(0.16f, 0.14f, 0.2f);
                case Kind.Gold: return new Color(1f, 0.8f, 0.2f);
                case Kind.Boss: return balloons[3];
                case Kind.Hex: return Color.Lerp(balloons[Mathf.Clamp(size, 0, 3)], style == Neon ? Color.white : new Color(0.4f, 0.9f, 0.5f), 0.35f);
            }
            return balloons[Mathf.Clamp(size, 0, 3)];
        }

        /// <summary>Hours of the day by place, so the tour changes from morning to night.</summary>
        public Color Sky(bool top, int place)
        {
            var c = top ? skyTop : skyBot;
            if (style == Neon || fest != Fest.None) return c;
            float k = (place % 5) / 4f;   // 0 morning … 1 sunset
            var sunset = top ? new Color(0.98f, 0.55f, 0.45f) : new Color(1f, 0.85f, 0.6f);
            return Color.Lerp(c, sunset, k * k * 0.6f);
        }
    }
}
