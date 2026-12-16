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
                id = "day", name = "Day Tour", font = "Fredoka", style = Toon,
                bg = H("#263445"), skyTop = H("#8ec5e8"), skyBot = H("#f1e8d8"), far = H("#cdbb9c"), farEdge = H("#8a7a66"), sun = H("#fff1c4"), cloud = H("#ffffff"),
                ground = H("#7d6a52"), groundTop = H("#9cc472"), groundLine = H("#6f8f52"),
                block = H("#d9a066"), blockEdge = H("#8a5a3a"), steel = H("#a7b0ba"), steelEdge = H("#5c6570"), ladder = H("#9a6b45"),
                wire = H("#eef0f6"), text = H("#ffffff"), dim = H("#c9d6e3"), accent = H("#ffc857"), panel = H("#2f3e52"), outline = H("#2f3e52"),
                balloons = new[] { H("#6fb3e0"), H("#74c69d"), H("#f2c14e"), H("#e5735e") },
            },
            new Theme
            {
                id = "night", name = "Calm Night", font = "Fredoka", style = Toon, night = true,
                bg = H("#141c2e"), skyTop = H("#18253f"), skyBot = H("#3a4c70"), far = H("#4b5b7c"), farEdge = H("#f3d9a4"), sun = H("#f3ecd2"), cloud = H("#4d5e80"),
                ground = H("#3a3a40"), groundTop = H("#4a6b55"), groundLine = H("#33503e"),
                block = H("#9a7652"), blockEdge = H("#5a4030"), steel = H("#717f92"), steelEdge = H("#3c4655"), ladder = H("#a07a55"),
                wire = H("#f3ecd2"), text = H("#ffffff"), dim = H("#aebbd0"), accent = H("#ffcf70"), panel = H("#1f2a40"), outline = H("#141c2e"),
                balloons = new[] { H("#7fb6e8"), H("#8fd1a8"), H("#f5cd6a"), H("#ef8a7a") },
            },
            new Theme
            {
                id = "neon", name = "Soft Neon", font = "Orbitron", style = Neon, night = true,
                bg = H("#120f24"), skyTop = H("#130f2c"), skyBot = H("#2a1d4f"), far = H("#5b3f9e"), farEdge = H("#b48cff"), sun = H("#ff9fd2"), cloud = H("#3b2b7a"),
                ground = H("#120f24"), groundTop = H("#6d5ad8"), groundLine = H("#2a2350"),
                block = H("#6fe3ff"), blockEdge = H("#6fe3ff"), steel = H("#b9a8ff"), steelEdge = H("#b9a8ff"), ladder = H("#7dffb0"),
                wire = H("#9ae8ff"), text = H("#ffffff"), dim = H("#a99be0"), accent = H("#8fe9ff"), panel = H("#1a1538"), outline = H("#ffffff"),
                balloons = new[] { H("#7dffb0"), H("#ffe27a"), H("#7fd8ff"), H("#ff8fd0") },
            },
            new Theme
            {
                id = "christmas", name = "Christmas", font = "MountainsOfChristmas", style = Toon, fest = Fest.Christmas, shape = BOrnament, deco = DSnow, night = true,
                bg = H("#0f2a3d"), skyTop = H("#14304a"), skyBot = H("#3d6683"), far = H("#dfeaf3"), farEdge = H("#0b2236"), sun = H("#fff6d8"), cloud = H("#c9d9e6"),
                ground = H("#9fb4c6"), groundTop = H("#f2f6fb"), groundLine = H("#9fbfd8"),
                block = H("#b8483c"), blockEdge = H("#5c1a14"), steel = H("#4f8a66"), steelEdge = H("#1f4a33"), ladder = H("#8b5a2b"),
                wire = H("#ffd34d"), text = H("#ffffff"), dim = H("#b8d4e8"), accent = H("#ffd34d"), panel = H("#163a52"), outline = H("#0b2236"),
                balloons = new[] { H("#f0c95a"), H("#5fb37f"), H("#5f9fd9"), H("#d9564a") },
            },
            new Theme
            {
                id = "easter", name = "Easter", font = "Chewy", style = Toon, fest = Fest.Easter, shape = BEgg, deco = DPetals,
                bg = H("#2f3d2a"), skyTop = H("#a9d6f0"), skyBot = H("#eef6ee"), far = H("#a8cf92"), farEdge = H("#4f7a3a"), sun = H("#fff1a8"), cloud = H("#ffffff"),
                ground = H("#7d6a52"), groundTop = H("#a5d17f"), groundLine = H("#4f7a3a"),
                block = H("#e8bd84"), blockEdge = H("#8a5a2b"), steel = H("#b9a0d6"), steelEdge = H("#5e3d7a"), ladder = H("#b07a45"),
                wire = H("#7a4fa0"), text = H("#ffffff"), dim = H("#d5e6c8"), accent = H("#ff9fc0"), panel = H("#3f5236"), outline = H("#2f3d2a"),
                balloons = new[] { H("#f3d77a"), H("#93d8bd"), H("#bda4f0"), H("#f29cbd") },
            },
            new Theme
            {
                id = "valentine", name = "Valentine's", font = "Pacifico", style = Toon, fest = Fest.Valentine, shape = BHeart, deco = DHearts,
                bg = H("#3a2230"), skyTop = H("#e8b9c9"), skyBot = H("#f7e9ee"), far = H("#d99cb0"), farEdge = H("#7a1f3d"), sun = H("#ffffff"), cloud = H("#ffffff"),
                ground = H("#8a6470"), groundTop = H("#e7bfcb"), groundLine = H("#b0607e"),
                block = H("#f2e3e8"), blockEdge = H("#a8435f"), steel = H("#c891a6"), steelEdge = H("#7a1f3d"), ladder = H("#a8435f"),
                wire = H("#a8435f"), text = H("#ffffff"), dim = H("#e8cbd5"), accent = H("#ff7a9c"), panel = H("#5a2f42"), outline = H("#3a2230"),
                balloons = new[] { H("#f4a9bd"), H("#ea7f9c"), H("#d9587b"), H("#bd3b5f") },
            },
            new Theme
            {
                id = "halloween", name = "Halloween", font = "Creepster", style = Toon, fest = Fest.Halloween, shape = BPumpkin, deco = DBats, night = true,
                bg = H("#1a1026"), skyTop = H("#1a1030"), skyBot = H("#43305c"), far = H("#2f2442"), farEdge = H("#ff8c1a"), sun = H("#fff2c2"), cloud = H("#4a3a66"),
                ground = H("#2b1d18"), groundTop = H("#4a3e33"), groundLine = H("#120a1f"),
                block = H("#6b4f3a"), blockEdge = H("#120a1f"), steel = H("#4f4f5e"), steelEdge = H("#120a1f"), ladder = H("#8a6a4a"),
                wire = H("#c7f07c"), text = H("#ffb347"), dim = H("#b39ac9"), accent = H("#c7f07c"), panel = H("#2a1a3a"), outline = H("#120a1f"),
                balloons = new[] { H("#ffc04d"), H("#ffa53d"), H("#ff8c1a"), H("#f26a0c") },
            },
            new Theme
            {
                id = "lunar", name = "Chinese New Year", font = "LilitaOne", style = Toon, fest = Fest.LunarNewYear, shape = BLantern, deco = DLanterns, night = true,
                bg = H("#2a0d0d"), skyTop = H("#25101a"), skyBot = H("#5a2a2a"), far = H("#5a2420"), farEdge = H("#f0c45a"), sun = H("#ffe08a"), cloud = H("#6a3a2a"),
                ground = H("#4a2a20"), groundTop = H("#7a4a32"), groundLine = H("#2a0505"),
                block = H("#e0b04a"), blockEdge = H("#7a3a00"), steel = H("#8a5a3a"), steelEdge = H("#2a0505"), ladder = H("#e0b04a"),
                wire = H("#f0c45a"), text = H("#ffe08a"), dim = H("#e0a080"), accent = H("#f0c45a"), panel = H("#4a1612"), outline = H("#2a0505"),
                balloons = new[] { H("#f0c45a"), H("#f08a4a"), H("#e0503c"), H("#c42a2a") },
            },
            new Theme
            {
                id = "summer", name = "Summer", font = "Bungee", style = Toon, fest = Fest.Summer, shape = BBeach, deco = DSun,
                bg = H("#1d3b4a"), skyTop = H("#6cc3e6"), skyBot = H("#e6f4f2"), far = H("#5aa9c8"), farEdge = H("#0a4a6a"), sun = H("#ffe680"), cloud = H("#ffffff"),
                ground = H("#c9a86a"), groundTop = H("#efd9a5"), groundLine = H("#c9a25a"),
                block = H("#e8946a"), blockEdge = H("#8a3a1a"), steel = H("#5ab3a6"), steelEdge = H("#0a4a4a"), ladder = H("#c97a3a"),
                wire = H("#0a4a6a"), text = H("#ffffff"), dim = H("#cfe7ef"), accent = H("#ffb347"), panel = H("#235068"), outline = H("#1d3b4a"),
                balloons = new[] { H("#f07a5a"), H("#5a9cf0"), H("#f2cf4a"), H("#ea6a9a") },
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
            if (style == Neon || fest != Fest.None || night) return c;
            float k = (place % 5) / 4f;   // 0 morning … 1 sunset
            var sunset = top ? new Color(0.98f, 0.55f, 0.45f) : new Color(1f, 0.85f, 0.6f);
            return Color.Lerp(c, sunset, k * k * 0.6f);
        }
    }
}
