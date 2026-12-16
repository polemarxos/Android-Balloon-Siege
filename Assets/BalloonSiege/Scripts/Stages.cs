using System.Collections.Generic;
using UnityEngine;

namespace BalloonSiege
{
    public class StageDef
    {
        public struct BlockDef { public Vector2 c, h; public bool steel; public int hp; }
        public struct BalloonDef { public Vector2 p; public int size, kind, dir; }
        public readonly List<BlockDef> blocks = new List<BlockDef>();
        public readonly List<Ladder> ladders = new List<Ladder>();
        public readonly List<BalloonDef> balloons = new List<BalloonDef>();
        public float time = 90f, speed = 1f;
        public bool boss;
        public int bossHp;
        public string bossName = "";
        public int loc;
    }

    /// <summary>
    /// The World Tour: 50 stages, 5 at each of 10 places. Every 10th stage is a boss balloon.
    /// Stages are made from a few layouts and a growing balloon budget, the same on every phone.
    /// </summary>
    public static class Stages
    {
        public const int Count = 50;

        public static readonly string[] Places = { "Athens", "Mt Fuji", "Paris", "Giza", "London", "New York", "Rio", "Sydney", "Venice", "Great Wall" };
        public static readonly string[] Countries = { "Greece", "Japan", "France", "Egypt", "UK", "USA", "Brazil", "Australia", "Italy", "China" };
        static readonly string[] Bosses = { "King Bloat", "Madame Puff", "Baron Gust", "Count Inflato", "Emperor Pop" };

        public static int Place(int stage) => Mathf.Clamp((stage - 1) / 5, 0, Places.Length - 1);
        public static bool IsBoss(int stage) => stage % 10 == 0;
        public static string BossName(int stage) => Bosses[Mathf.Clamp(stage / 10 - 1, 0, Bosses.Length - 1)];
        public static string Title(int stage) => Places[Place(stage)] + " " + ((stage - 1) % 5 + 1);

        static readonly Dictionary<int, StageDef> cache = new Dictionary<int, StageDef>();

        public static StageDef Get(int stage)
        {
            stage = Mathf.Clamp(stage, 1, Count);
            if (cache.TryGetValue(stage, out var d)) return d;
            d = Make(stage);
            cache[stage] = d;
            return d;
        }

        static void AddBlock(StageDef d, float x, float y, float hw, float hh, bool steel, int hp = 1)
            => d.blocks.Add(new StageDef.BlockDef { c = new Vector2(x, y), h = new Vector2(hw, hh), steel = steel, hp = hp });

        static void AddLadder(StageDef d, float x, float top) => d.ladders.Add(new Ladder { x = x, y0 = 0f, y1 = top });

        static StageDef Make(int n)
        {
            var d = new StageDef { loc = Place(n) };
            var r = new System.Random(n * 1013 + 7);
            d.speed = 1f + (n - 1) * 0.006f;
            d.boss = IsBoss(n);

            int layout;
            if (n <= 2) layout = 0;
            else if (d.boss) layout = (n / 10) % 2 == 0 ? 0 : 2;
            else layout = 1 + (n * 3 + r.Next(3)) % 7;

            const float BH = 0.32f;           // block half height
            switch (layout)
            {
                case 1: // one platform in the middle with a ladder
                    AddBlock(d, 0f, 3.3f, 3.2f, BH, true);
                    AddLadder(d, 2.4f, 3.3f + BH);
                    break;
                case 2: // two side platforms
                    AddBlock(d, -6.6f, 3.05f, 2.6f, BH, true);
                    AddBlock(d, 6.6f, 3.05f, 2.6f, BH, true);
                    AddLadder(d, -5.0f, 3.05f + BH);
                    AddLadder(d, 5.0f, 3.05f + BH);
                    break;
                case 3: // a row of breakable blocks
                    for (int i = -3; i <= 3; i++) if (i != 0) AddBlock(d, i * 2.3f, 4.75f, 0.75f, BH, false, n > 20 ? 2 : 1);
                    break;
                case 4: // floating breakables here and there
                    for (int i = 0; i < 5; i++)
                    {
                        float x = -7.5f + i * 3.75f + (float)(r.NextDouble() - 0.5) * 0.8f;
                        float y = 3.75f + (i % 2) * 1.55f;
                        AddBlock(d, x, y, 0.65f, BH, i % 3 == 1 && n > 15, 1);
                    }
                    break;
                case 5: // a steel bar up high and two breakable ledges
                    AddBlock(d, 0f, 5.35f, 2.4f, BH, true);
                    AddBlock(d, -6.2f, 2.75f, 1.1f, BH, false, 2);
                    AddBlock(d, 6.2f, 2.75f, 1.1f, BH, false, 2);
                    break;
                case 6: // steps going up
                    for (int i = 0; i < 4; i++) AddBlock(d, -7.6f + i * 2.0f, 1.65f + i * 1.0f, 0.8f, BH, i % 2 == 0, 2);
                    AddBlock(d, 6.8f, 3.9f, 2.2f, BH, true);
                    AddLadder(d, 5.4f, 3.9f + BH);
                    break;
                case 7: // two pillars of breakables
                    for (int i = 0; i < 3; i++) { AddBlock(d, -4.2f, 2.9f + i * 0.66f, 0.5f, BH, false); AddBlock(d, 4.2f, 2.9f + i * 0.66f, 0.5f, BH, false); }
                    break;
            }

            // balloons: a budget of pops that grows along the tour (a balloon of size s takes 2^(s+1)-1 pops)
            int budget = Mathf.RoundToInt(7 + (n - 1) * 1.35f);
            if (n == 2) budget = 15;
            bool hexOk = n >= 6, iceOk = n >= 12, bombOk = n >= 16;
            if (d.boss)
            {
                d.bossHp = 12 + 3 * (n / 10);
                d.bossName = BossName(n);
                d.balloons.Add(new StageDef.BalloonDef { p = new Vector2(-6f, 6.3f), size = 3, kind = Kind.Boss, dir = -1 });
                budget = Mathf.Min(budget / 3, 14);
            }
            int count = 0, side = r.Next(2) == 0 ? -1 : 1;
            while (budget > 0 && count < 5)
            {
                int s = 3;
                while (s > 0 && (1 << (s + 1)) - 1 > budget) s--;
                if (n <= 3 && s > 2 && n != 2) s = 2;
                budget -= (1 << (s + 1)) - 1;
                int kind = Kind.Normal;
                double k = r.NextDouble();
                if (hexOk && k < 0.22 && s <= 2) kind = Kind.Hex;
                else if (iceOk && k < 0.38) kind = Kind.Ice;
                // start away from the middle (where the player stands) and drift outwards first
                float x = side * (3.6f + (count / 2) * 2.6f) + (float)(r.NextDouble() - 0.5) * 0.8f;
                x = Mathf.Clamp(x, -8.4f, 8.4f);
                float y = 6.4f - (3 - s) * 0.35f;
                d.balloons.Add(new StageDef.BalloonDef { p = new Vector2(x, y), size = s, kind = kind, dir = side });
                side = -side;
                count++;
            }
            if (bombOk && r.NextDouble() < 0.6) { float bx = (r.Next(2) == 0 ? -1f : 1f) * (4f + (float)r.NextDouble() * 4f); d.balloons.Add(new StageDef.BalloonDef { p = new Vector2(bx, 7.3f), size = 1, kind = Kind.Bomb, dir = bx > 0 ? 1 : -1 }); }
            if (n >= 3 && r.NextDouble() < 0.45) d.balloons.Add(new StageDef.BalloonDef { p = new Vector2((float)(r.NextDouble() - 0.5) * 14f, 7.9f), size = 0, kind = Kind.Gold, dir = -1 });

            int pops = 0;
            foreach (var b in d.balloons) pops += b.kind == Kind.Boss ? d.bossHp * 3 : (1 << (b.size + 1)) - 1;
            d.time = Mathf.Clamp(55f + pops * 2.4f, 60f, 170f);
            return d;
        }
    }
}
