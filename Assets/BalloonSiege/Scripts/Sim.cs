using System.Collections.Generic;
using UnityEngine;

namespace BalloonSiege
{
    public static class Kind { public const int Normal = 0, Hex = 1, Ice = 2, Bomb = 3, Gold = 4, Boss = 5; }
    public static class Weapon { public const int Wire = 0, Double = 1, Sticky = 2, Vulcan = 3; }

    public static class Item
    {
        public const int Double = 0, Sticky = 1, Vulcan = 2, Shield = 3, Freeze = 4, Dynamite = 5, Slow = 6, Life = 7, Fruit = 8, Coin = 9, Count = 10;
        public static string Name(int t) => t switch
        {
            Double => "Double wire",
            Sticky => "Sticky wire",
            Vulcan => "Vulcan gun",
            Shield => "Shield",
            Freeze => "Freeze clock",
            Dynamite => "Dynamite!",
            Slow => "Slow-mo",
            Life => "+1 life",
            Fruit => "Fruit",
            Coin => "Gold",
            _ => "",
        };
    }

    public class Balloon
    {
        public Vector2 p, v;
        public int size, kind, hp, maxHp;
        public float hitFlash, age;
        public float R => kind == Kind.Boss ? Sim.BossR : Sim.Radius[size];
    }

    public class Player
    {
        public float x, y, vy;
        public int face = 1;
        public bool onLadder, active = true;
        public int weapon;
        public bool shield;
        public float inv;               // can't be hurt (after a revive or a shield break)
        public float downT;             // > 0: knocked down, waiting for a revive (co-op)
        public float dyingT;            // > 0: the hit animation (solo), then the stage restarts
        public float walk;              // walk animation phase
        public int score;
        // input
        public int moveX, moveY;
        public bool fireHeld;
        public int fireTaps, tapsUsed;
        public float fireCool;
        public bool ai;
        public bool Down => downT > 0f || dyingT > 0f;
    }

    public class Shot
    {
        public int owner, kind;         // kind 0 wire, 1 vulcan bullet
        public float x, y0, tip;
        public float stuck;             // sticky wire: seconds left stuck to the ceiling
        public bool dead;
    }

    public class Block
    {
        public Vector2 c, h;            // centre, half size
        public bool steel;
        public int hp;
        public float flash;
        public bool Alive => steel || hp > 0;
        public float Top => c.y + h.y;
        public float Bottom => c.y - h.y;
    }

    public class Ladder { public float x, y0, y1; }

    public class Drop
    {
        public Vector2 p;
        public float vy, life;
        public int type, fruit;
        public bool landed;
    }

    public struct Ev
    {
        public int seq, type, a, o;
        public float x, y;
        public const int Shoot = 1, Pop = 2, BlockHit = 3, BlockBreak = 4, Steel = 5, ItemDrop = 6, Pickup = 7, Hurt = 8, Revive = 9,
            LifeLost = 10, ShieldBreak = 11, Freeze = 12, Bomb = 13, Ice = 14, GoldPop = 15, BossHit = 16, BossDown = 17, Clear = 18,
            Over = 19, TimeLow = 20, Chain = 21, Restart = 22;
    }

    /// <summary>
    /// The game itself (no drawing): one or two players with harpoons, bouncing balloons that split,
    /// blocks, ladders, power-ups and boss balloons. The online host runs this; the joined phone shows snapshots.
    /// </summary>
    public class Sim
    {
        public const float HalfW = 10f, Ceil = 9.0f, G = 14f;
        public const float PW = 0.4f, PH = 1.15f, WalkSpeed = 5.2f, ClimbSpeed = 4.4f;
        public const float BossR = 2.2f;
        public static readonly float[] Radius = { 0.3f, 0.57f, 0.99f, 1.52f };
        static readonly float[] Apex = { 2.35f, 3.65f, 5.25f, 6.5f };
        static readonly int[] PopScore = { 200, 150, 100, 50 };
        public const float VX = 2.15f;

        public readonly Player[] pl = { new Player(), new Player() };
        public readonly List<Balloon> balloons = new List<Balloon>();
        public readonly List<Shot> shots = new List<Shot>();
        public readonly List<Block> blocks = new List<Block>();
        public readonly List<Ladder> ladders = new List<Ladder>();
        public readonly List<Drop> drops = new List<Drop>();
        public readonly List<Ev> events = new List<Ev>();

        public int stage = 1, lives = 3, players = 1;
        public float time, timeLeft, timeMax, freezeT, slowT, clearT, restartT;
        public bool cleared, over, god;
        public int chain, bestChain;
        public float chainT;
        public bool lostLife;            // lost a life on this stage (for stars)
        public int evSeq, pointsGained, goldGained;
        public float speed = 1f;
        public string bossName = "";
        public bool boss;
        StageDef def;
        System.Random rng = new System.Random(1);

        public int Total => pl[0].score + pl[1].score;
        public float ChainMult => 1f + Mathf.Min(Mathf.Max(chain - 1, 0), 8) * 0.25f;

        // ------------------------------------------------------------------ start
        public void Start(int st, int keepLives = -1, int nPlayers = -1)
        {
            stage = Mathf.Clamp(st, 1, Stages.Count);
            if (nPlayers > 0) players = nPlayers;
            lives = keepLives > 0 ? keepLives : 3;
            over = false;
            lostLife = false;
            bestChain = 0;
            def = Stages.Get(stage);
            rng = new System.Random(stage * 7919 + 13);
            Build();
            for (int i = 0; i < 2; i++) { pl[i].weapon = Weapon.Wire; pl[i].shield = false; }
        }

        /// <summary>Puts the stage back as it was at the start (after a lost life). Weapons are kept unless reset.</summary>
        void Build()
        {
            cleared = false;
            clearT = restartT = 0f;
            freezeT = slowT = 0f;
            chain = 0; chainT = 0f;
            speed = def.speed;
            boss = def.boss;
            bossName = def.bossName;
            timeMax = timeLeft = def.time;
            balloons.Clear(); shots.Clear(); drops.Clear(); blocks.Clear(); ladders.Clear();
            foreach (var b in def.blocks) blocks.Add(new Block { c = b.c, h = b.h, steel = b.steel, hp = b.steel ? 1 : b.hp });
            foreach (var l in def.ladders) ladders.Add(new Ladder { x = l.x, y0 = l.y0, y1 = l.y1 });
            foreach (var s in def.balloons)
            {
                var b = new Balloon { p = s.p, size = s.size, kind = s.kind };
                if (b.kind == Kind.Boss) { b.hp = b.maxHp = def.bossHp; b.size = 3; }
                if (b.kind == Kind.Hex) b.v = new Vector2(s.dir * 2.6f, 2.6f);
                else b.v = new Vector2(s.dir * VX, 0f);
                balloons.Add(b);
            }
            for (int i = 0; i < 2; i++)
            {
                var p = pl[i];
                p.active = i < players;
                p.x = players == 1 ? 0f : (i == 0 ? -2.2f : 2.2f);
                foreach (var b in blocks)
                    if (b.Alive && b.Bottom < PH && Mathf.Abs(p.x - b.c.x) < b.h.x + PW)
                        p.x = i == 0 || players == 1 ? b.c.x - b.h.x - PW - 0.8f : b.c.x + b.h.x + PW + 0.8f;
                p.y = 0f; p.vy = 0f; p.onLadder = false;
                p.downT = p.dyingT = 0f;
                p.inv = 2f;
                p.fireCool = 0f;
                p.tapsUsed = p.fireTaps;
                p.face = i == 0 ? 1 : -1;
            }
            Log(Ev.Restart, 0, 5, 0);
        }

        void Log(int type, float x, float y, int a, int o = -1)
        {
            events.Add(new Ev { seq = ++evSeq, type = type, x = x, y = y, a = a, o = o });
            if (events.Count > 80) events.RemoveRange(0, events.Count - 80);
        }

        // ------------------------------------------------------------------ main step
        public void Step(float dt)
        {
            time += dt;
            if (over) return;
            if (cleared) { clearT += dt; return; }

            if (restartT > 0f)
            {
                restartT -= dt;
                if (restartT <= 0f)
                {
                    if (lives <= 0) { over = true; Log(Ev.Over, 0, 5, 0); }
                    else { Build(); }
                }
                return;
            }

            for (int i = 0; i < 2; i++) if (pl[i].active) StepPlayer(i, dt);
            StepShots(dt);
            if (freezeT > 0f) freezeT -= dt;
            else StepBalloons(dt * (slowT > 0f ? 0.5f : 1f) * speed);
            if (slowT > 0f) slowT -= dt;
            foreach (var b in balloons) { b.age += dt; if (b.hitFlash > 0f) b.hitFlash -= dt; }
            foreach (var bl in blocks) if (bl.flash > 0f) bl.flash -= dt;
            StepDrops(dt);
            Collide();
            ShotHits();
            if (chainT > 0f) { chainT -= dt; if (chainT <= 0f) chain = 0; }

            // time
            float before = timeLeft;
            if (freezeT <= 0f) timeLeft -= dt;
            if (before > 15f && timeLeft <= 15f) Log(Ev.TimeLow, 0, 5, 0);
            if (timeLeft <= 0f) { timeLeft = 0f; LoseLife(-1, true); }

            if (balloons.Count == 0 && restartT <= 0f && !cleared)
            {
                cleared = true;
                int bonus = Mathf.CeilToInt(timeLeft) * 20;
                for (int i = 0; i < players; i++) AddScore(i, bonus / players);
                Log(Ev.Clear, 0, 5, bonus);
            }
        }

        public int Stars => lostLife ? 1 : timeLeft >= timeMax * 0.4f ? 3 : 2;

        void AddScore(int who, int pts)
        {
            if (who < 0 || who > 1) who = 0;
            pl[who].score += pts;
            pointsGained += pts;
        }

        // ------------------------------------------------------------------ players
        bool Standing(Player p, out float groundY)
        {
            groundY = 0f;
            if (p.y <= 0.001f) return true;
            foreach (var b in blocks)
            {
                if (!b.Alive) continue;
                if (Mathf.Abs(p.x - b.c.x) < b.h.x + PW * 0.4f && Mathf.Abs(p.y - b.Top) < 0.06f) { groundY = b.Top; return true; }
            }
            return false;
        }

        Ladder LadderAt(float x, float y, float reachDown)
        {
            foreach (var l in ladders)
                if (Mathf.Abs(x - l.x) < 0.42f && y >= l.y0 - 0.05f - reachDown && y <= l.y1 + 0.05f) return l;
            return null;
        }

        void StepPlayer(int i, float dt)
        {
            var p = pl[i];
            if (p.inv > 0f) p.inv -= dt;
            if (p.dyingT > 0f) { p.dyingT -= dt; return; }
            if (p.downT > 0f)
            {
                p.downT -= dt;
                if (p.downT <= 0f)
                {
                    // nobody came: the team loses a life, the player gets up again
                    p.downT = 0f; p.inv = 2.5f;
                    LoseLife(i, false);
                }
                return;
            }
            if (p.ai) Think(i);

            // ladders
            var lad = LadderAt(p.x, p.y, p.moveY < 0 ? 0.1f : 0f);
            if (!p.onLadder && lad != null && p.moveY != 0)
            {
                bool canUp = p.moveY > 0 && p.y < lad.y1 - 0.05f;
                bool canDown = p.moveY < 0 && p.y > lad.y0 + 0.05f;
                if (canUp || canDown) { p.onLadder = true; p.x = lad.x; p.vy = 0f; }
            }
            if (p.onLadder)
            {
                lad = LadderAt(p.x, p.y, 0.1f);
                if (lad == null) p.onLadder = false;
                else
                {
                    p.y += p.moveY * ClimbSpeed * dt;
                    if (p.y >= lad.y1) { p.y = lad.y1; if (p.moveY >= 0) p.onLadder = false; }
                    if (p.y <= lad.y0) { p.y = lad.y0; p.onLadder = false; }
                    if (p.moveX != 0 && (Mathf.Abs(p.y - lad.y1) < 0.08f || Mathf.Abs(p.y - lad.y0) < 0.08f)) p.onLadder = false;
                    if (p.moveY != 0) p.walk += dt * 8f;
                }
            }
            if (!p.onLadder)
            {
                if (p.moveX != 0)
                {
                    p.face = p.moveX;
                    float nx = Mathf.Clamp(p.x + p.moveX * WalkSpeed * dt, -HalfW + PW, HalfW - PW);
                    // blocks are walls for a walking player
                    foreach (var b in blocks)
                    {
                        if (!b.Alive) continue;
                        if (p.y + PH > b.Bottom + 0.02f && p.y < b.Top - 0.04f && Mathf.Abs(nx - b.c.x) < b.h.x + PW)
                        {
                            nx = p.x < b.c.x ? b.c.x - b.h.x - PW : b.c.x + b.h.x + PW;
                        }
                    }
                    p.x = nx;
                    p.walk += dt * 10f;
                }
                // gravity
                if (Standing(p, out float gy)) { p.y = gy; p.vy = 0f; }
                else
                {
                    p.vy -= G * 1.6f * dt;
                    float ny = p.y + p.vy * dt;
                    // land on a block or the floor
                    foreach (var b in blocks)
                        if (b.Alive && Mathf.Abs(p.x - b.c.x) < b.h.x + PW * 0.4f && p.y >= b.Top - 0.01f && ny <= b.Top) { ny = b.Top; p.vy = 0f; }
                    if (ny <= 0f) { ny = 0f; p.vy = 0f; }
                    p.y = ny;
                }
            }

            // firing
            if (p.fireCool > 0f) p.fireCool -= dt;
            bool tap = p.fireTaps != p.tapsUsed;
            p.tapsUsed = p.fireTaps;
            if (p.weapon == Weapon.Vulcan)
            {
                if ((p.fireHeld || tap) && p.fireCool <= 0f)
                {
                    p.fireCool = 0.11f;
                    shots.Add(new Shot { owner = i, kind = 1, x = p.x + p.face * 0.05f, y0 = p.y + PH, tip = p.y + PH });
                    Log(Ev.Shoot, p.x, p.y + PH, i, 1);
                }
            }
            else if (tap || (p.fireHeld && p.ai))
            {
                int max = p.weapon == Weapon.Double ? 2 : 1;
                int mine = 0;
                foreach (var s in shots) if (s.owner == i && s.kind == 0 && !s.dead) mine++;
                if (mine < max && p.fireCool <= 0f)
                {
                    p.fireCool = 0.12f;
                    shots.Add(new Shot { owner = i, kind = 0, x = p.x, y0 = p.y, tip = p.y + PH * 0.6f });
                    Log(Ev.Shoot, p.x, p.y, i, 0);
                }
            }
        }

        // ------------------------------------------------------------------ shots
        void StepShots(float dt)
        {
            for (int k = shots.Count - 1; k >= 0; k--)
            {
                var s = shots[k];
                if (s.dead) { shots.RemoveAt(k); continue; }
                if (s.stuck > 0f) { s.stuck -= dt; if (s.stuck <= 0f) s.dead = true; continue; }
                float speed = s.kind == 1 ? 19f : 13.5f;
                float nt = s.tip + speed * dt;
                // blocks stop shots
                Block hit = null; float hy = Ceil;
                foreach (var b in blocks)
                {
                    if (!b.Alive) continue;
                    if (Mathf.Abs(s.x - b.c.x) < b.h.x && s.tip <= b.Bottom + 0.01f && nt >= b.Bottom && b.Bottom < hy) { hit = b; hy = b.Bottom; }
                }
                if (hit != null)
                {
                    s.tip = hy;
                    if (hit.steel) { Log(Ev.Steel, s.x, hy, 0); }
                    else
                    {
                        hit.hp--; hit.flash = 0.15f;
                        int idx = blocks.IndexOf(hit);
                        if (hit.hp <= 0) { Log(Ev.BlockBreak, hit.c.x, hit.c.y, idx); AddScore(s.owner, 100); MaybeDrop(hit.c, 0.25f); }
                        else Log(Ev.BlockHit, s.x, hy, idx);
                    }
                    Stop(s);
                    continue;
                }
                if (nt >= Ceil) { s.tip = Ceil; Stop(s); continue; }
                s.tip = nt;
                if (s.kind == 1) s.y0 = s.tip - 0.45f;
            }
        }

        void Stop(Shot s)
        {
            if (s.kind == 0 && pl[s.owner].weapon == Weapon.Sticky && s.stuck <= 0f) s.stuck = 2.6f;
            else s.dead = true;
        }

        // ------------------------------------------------------------------ balloons
        /// <summary>Moves the balloons (also used by the joined phone between snapshots).</summary>
        public void StepBalloons(float dt)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(dt / 0.012f));
            float h = dt / n;
            for (int s = 0; s < n; s++)
                foreach (var b in balloons) MoveBalloon(b, h);
        }

        public static float BounceV(int size) => Mathf.Sqrt(2f * G * Apex[Mathf.Clamp(size, 0, 3)]);

        void MoveBalloon(Balloon b, float dt)
        {
            float r = b.R;
            bool hex = b.kind == Kind.Hex;
            if (!hex) b.v.y -= G * dt;
            b.p += b.v * dt;
            float bounce = b.kind == Kind.Boss ? Mathf.Sqrt(2f * G * 6.1f) : BounceV(b.size);
            if (b.p.x - r < -HalfW) { b.p.x = -HalfW + r; b.v.x = Mathf.Abs(b.v.x); }
            if (b.p.x + r > HalfW) { b.p.x = HalfW - r; b.v.x = -Mathf.Abs(b.v.x); }
            if (b.p.y - r < 0f) { b.p.y = r; b.v.y = hex ? Mathf.Abs(b.v.y) : bounce; }
            if (b.p.y + r > Ceil) { b.p.y = Ceil - r; b.v.y = -Mathf.Abs(b.v.y); }
            foreach (var bl in blocks)
            {
                if (!bl.Alive) continue;
                float cx = Mathf.Clamp(b.p.x, bl.c.x - bl.h.x, bl.c.x + bl.h.x);
                float cy = Mathf.Clamp(b.p.y, bl.c.y - bl.h.y, bl.c.y + bl.h.y);
                var d = b.p - new Vector2(cx, cy);
                float dd = d.sqrMagnitude;
                if (dd >= r * r) continue;
                float len = Mathf.Sqrt(dd);
                Vector2 nrm;
                if (len < 1e-4f)
                {
                    // centre inside the block: push out the short way
                    float ox = bl.h.x - Mathf.Abs(b.p.x - bl.c.x), oy = bl.h.y - Mathf.Abs(b.p.y - bl.c.y);
                    nrm = ox < oy ? new Vector2(Mathf.Sign(b.p.x - bl.c.x), 0f) : new Vector2(0f, Mathf.Sign(b.p.y - bl.c.y));
                    len = 0f;
                }
                else nrm = d / len;
                b.p += nrm * (r - len + 0.001f);
                if (Mathf.Abs(nrm.y) > Mathf.Abs(nrm.x))
                {
                    if (nrm.y > 0f) b.v.y = hex ? Mathf.Abs(b.v.y) : bounce;   // landed on top
                    else b.v.y = -Mathf.Abs(b.v.y);
                }
                else b.v.x = Mathf.Abs(b.v.x) * Mathf.Sign(nrm.x);
            }
        }

        // ------------------------------------------------------------------ shots against balloons
        void ShotHits()
        {
            for (int k = 0; k < shots.Count; k++)
            {
                var s = shots[k];
                if (s.dead) continue;
                for (int j = balloons.Count - 1; j >= 0; j--)
                {
                    var b = balloons[j];
                    float r = b.R;
                    // a wire is a line from its foot to its tip; a vulcan bullet is a short line
                    float lo = s.y0, hi = s.tip;
                    float cy = Mathf.Clamp(b.p.y, lo, hi);
                    float dx = b.p.x - s.x, dy = b.p.y - cy;
                    if (dx * dx + dy * dy > r * r) continue;
                    s.dead = true;
                    Hit(j, s.owner);
                    break;
                }
            }
        }

        /// <summary>A balloon was hit by player 'who' (or -1: dynamite, bomb).</summary>
        void Hit(int j, int who)
        {
            var b = balloons[j];
            if (b.kind == Kind.Boss)
            {
                b.hp--; b.hitFlash = 0.2f;
                AddScore(who, 300);
                if (b.hp > 0)
                {
                    Log(Ev.BossHit, b.p.x, b.p.y, b.hp, who);
                    // the boss throws out two little balloons
                    if (balloons.Count < 10)
                    {
                        balloons.Add(new Balloon { p = b.p + new Vector2(-0.8f, 0.4f), v = new Vector2(-VX, BounceV(1) * 0.7f), size = 1 });
                        balloons.Add(new Balloon { p = b.p + new Vector2(0.8f, 0.4f), v = new Vector2(VX, BounceV(1) * 0.7f), size = 1 });
                    }
                    if (b.hp % 4 == 0) MaybeDrop(b.p, 1f);
                }
                else
                {
                    balloons.RemoveAt(j);
                    Log(Ev.BossDown, b.p.x, b.p.y, 0, who);
                    AddScore(who, 5000);
                    for (int i = 0; i < 3; i++) Spawn(Item.Coin, b.p + new Vector2(i - 1, 0f));
                }
                return;
            }
            balloons.RemoveAt(j);
            // chain combo: pops in quick succession
            chain = chainT > 0f ? chain + 1 : 1;
            chainT = 1.1f;
            if (chain > bestChain) bestChain = chain;
            if (chain >= 3) Log(Ev.Chain, b.p.x, b.p.y, chain, who);
            int pts = Mathf.RoundToInt(PopScore[b.size] * ChainMult);
            AddScore(who, pts);
            Log(Ev.Pop, b.p.x, b.p.y, b.size + 8 * b.kind, who);

            switch (b.kind)
            {
                case Kind.Gold:
                    Log(Ev.GoldPop, b.p.x, b.p.y, 5, who);
                    goldGained += 5;
                    return;
                case Kind.Ice:
                    Log(Ev.Ice, b.p.x, b.p.y, b.size, who);
                    if (b.size > 0)
                        for (int i = -1; i <= 1; i++)
                            balloons.Add(new Balloon { p = b.p, v = new Vector2(i * VX * 1.2f + (i == 0 ? VX * 0.3f : 0f), BounceV(0) * (0.9f + 0.1f * i * i)), size = 0 });
                    break;
                case Kind.Bomb:
                    Log(Ev.Bomb, b.p.x, b.p.y, 0, who);
                    Split(b);
                    Blast(b.p, 2.8f, who);
                    break;
                default:
                    Split(b);
                    break;
            }
            MaybeDrop(b.p, b.size == 0 ? 0.08f : 0.13f);
        }

        void Split(Balloon b)
        {
            if (b.size <= 0) return;
            float up = BounceV(b.size - 1) * 0.62f;
            bool hex = b.kind == Kind.Hex;
            for (int d = -1; d <= 1; d += 2)
            {
                var c = new Balloon { p = b.p + new Vector2(d * 0.15f, 0f), size = b.size - 1, kind = hex ? Kind.Hex : Kind.Normal };
                c.v = hex ? new Vector2(d * Mathf.Abs(b.v.x), 2.8f) : new Vector2(d * VX, up);
                balloons.Add(c);
            }
        }

        void Blast(Vector2 at, float radius, int who)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                bool any = false;
                for (int j = balloons.Count - 1; j >= 0; j--)
                {
                    var o = balloons[j];
                    if (o.age < 0.05f) continue;    // not the pieces it just made
                    if ((o.p - at).magnitude - o.R < radius) { Hit(j, who); any = true; break; }
                }
                if (!any) break;
            }
        }

        // ------------------------------------------------------------------ items
        void MaybeDrop(Vector2 at, float chance)
        {
            if (rng.NextDouble() >= chance || drops.Count >= 4) return;
            double r = rng.NextDouble();
            int t;
            if (r < 0.17) t = Item.Double;
            else if (r < 0.30) t = Item.Sticky;
            else if (r < 0.42) t = Item.Vulcan;
            else if (r < 0.54) t = Item.Shield;
            else if (r < 0.63) t = Item.Freeze;
            else if (r < 0.69) t = Item.Dynamite;
            else if (r < 0.77) t = Item.Slow;
            else if (r < 0.80) t = Item.Life;
            else if (r < 0.92) t = Item.Fruit;
            else t = Item.Coin;
            Spawn(t, at);
        }

        void Spawn(int t, Vector2 at)
        {
            drops.Add(new Drop { p = new Vector2(Mathf.Clamp(at.x, -HalfW + 0.4f, HalfW - 0.4f), Mathf.Min(at.y, Ceil - 0.5f)), type = t, life = 8f, vy = 2f, fruit = rng.Next(6) });
            Log(Ev.ItemDrop, at.x, at.y, t);
        }

        void StepDrops(float dt)
        {
            for (int k = drops.Count - 1; k >= 0; k--)
            {
                var d = drops[k];
                if (!d.landed)
                {
                    d.vy -= G * 0.7f * dt;
                    float ny = d.p.y + d.vy * dt;
                    float floorY = 0.3f;
                    foreach (var b in blocks)
                        if (b.Alive && Mathf.Abs(d.p.x - b.c.x) < b.h.x && d.p.y >= b.Top + 0.29f && ny < b.Top + 0.3f) floorY = Mathf.Max(floorY, b.Top + 0.3f);
                    if (ny <= floorY && d.vy < 0f) { ny = floorY; d.landed = true; d.vy = 0f; }
                    d.p.y = ny;
                }
                else
                {
                    // the block under it may have broken
                    bool held = d.p.y <= 0.31f;
                    foreach (var b in blocks) if (b.Alive && Mathf.Abs(d.p.x - b.c.x) < b.h.x && Mathf.Abs(d.p.y - (b.Top + 0.3f)) < 0.05f) held = true;
                    if (!held) d.landed = false;
                    d.life -= dt;
                }
                if (d.life <= 0f) { drops.RemoveAt(k); continue; }
                for (int i = 0; i < players; i++)
                {
                    var p = pl[i];
                    if (!p.active || p.Down) continue;
                    if (Mathf.Abs(d.p.x - p.x) < PW + 0.3f && d.p.y > p.y - 0.3f && d.p.y < p.y + PH + 0.3f)
                    {
                        Take(i, d);
                        drops.RemoveAt(k);
                        break;
                    }
                }
            }
        }

        void Take(int i, Drop d)
        {
            var p = pl[i];
            switch (d.type)
            {
                case Item.Double: p.weapon = Weapon.Double; break;
                case Item.Sticky: p.weapon = Weapon.Sticky; break;
                case Item.Vulcan: p.weapon = Weapon.Vulcan; break;
                case Item.Shield: p.shield = true; break;
                case Item.Freeze: freezeT = 5f; Log(Ev.Freeze, d.p.x, d.p.y, 0); break;
                case Item.Slow: slowT = 8f; break;
                case Item.Life: lives = Mathf.Min(5, lives + 1); break;
                case Item.Fruit: AddScore(i, 500 + 250 * d.fruit); break;
                case Item.Coin: goldGained += 10; break;
                case Item.Dynamite:
                    // every balloon breaks down to the smallest size
                    for (int pass = 0; pass < 40; pass++)
                    {
                        int j = balloons.FindIndex(b => b.kind != Kind.Boss && b.size > 0 && b.kind != Kind.Gold);
                        if (j < 0) break;
                        var b = balloons[j];
                        balloons.RemoveAt(j);
                        AddScore(i, PopScore[b.size]);
                        Log(Ev.Pop, b.p.x, b.p.y, b.size + 8 * b.kind, i);
                        Split(b);
                    }
                    foreach (var b in balloons) if (b.kind == Kind.Boss) { b.hp = Mathf.Max(1, b.hp - 3); b.hitFlash = 0.3f; }
                    break;
            }
            Log(Ev.Pickup, d.p.x, d.p.y, d.type, i);
        }

        // ------------------------------------------------------------------ getting hit
        void Collide()
        {
            for (int i = 0; i < players; i++)
            {
                var p = pl[i];
                if (!p.active) continue;
                if (p.Down)
                {
                    // a downed mate is revived by touching them
                    if (p.downT > 0f)
                    {
                        var o = pl[1 - i];
                        if (o.active && !o.Down && Mathf.Abs(o.x - p.x) < 0.9f && Mathf.Abs(o.y - p.y) < 1.2f)
                        {
                            p.downT = 0f; p.inv = 2.5f;
                            Log(Ev.Revive, p.x, p.y + 0.5f, i, 1 - i);
                        }
                    }
                    continue;
                }
                if (p.inv > 0f || god) continue;
                foreach (var b in balloons)
                {
                    // the body is a slightly smaller box than the sprite: fair hits only
                    float cx = Mathf.Clamp(b.p.x, p.x - PW * 0.8f, p.x + PW * 0.8f);
                    float cy = Mathf.Clamp(b.p.y, p.y, p.y + PH * 0.85f);
                    float r = b.R * 0.92f;
                    if ((b.p - new Vector2(cx, cy)).sqrMagnitude > r * r) continue;
                    if (p.shield)
                    {
                        p.shield = false; p.inv = 1.6f;
                        Log(Ev.ShieldBreak, p.x, p.y + 0.5f, i);
                        break;
                    }
                    Hurt(i);
                    break;
                }
            }
        }

        void Hurt(int i)
        {
            var p = pl[i];
            p.weapon = Weapon.Wire;
            p.onLadder = false;
            Log(Ev.Hurt, p.x, p.y + 0.5f, i);
            int others = 0;
            for (int k = 0; k < players; k++) if (k != i && pl[k].active && !pl[k].Down) others++;
            if (players > 1 && others > 0)
            {
                p.downT = 8f;           // the mate has 8 seconds to come and help
                return;
            }
            p.dyingT = 1.4f;
            LoseLife(i, true);
        }

        /// <summary>The team loses a life. restart: the stage starts again (solo hit, time up, everyone down).</summary>
        void LoseLife(int who, bool restart)
        {
            lives = Mathf.Max(0, lives - 1);
            lostLife = true;
            Log(Ev.LifeLost, who >= 0 ? pl[who].x : 0f, 5f, who, restart ? 1 : 0);
            if (restart || lives <= 0)
            {
                restartT = 1.6f;
                for (int k = 0; k < 2; k++) { pl[k].weapon = Weapon.Wire; pl[k].shield = false; }
            }
        }

        // ------------------------------------------------------------------ computer control (screenshots, demo)
        void Think(int i)
        {
            var p = pl[i];
            p.moveX = 0; p.moveY = 0; p.fireHeld = false;
            Balloon target = null; float best = 1e9f;
            foreach (var b in balloons)
            {
                float d = Mathf.Abs(b.p.x - p.x) + Mathf.Max(0f, b.p.y - p.y) * 0.15f;
                if (d < best) { best = d; target = b; }
            }
            // danger: a balloon about to land on us
            foreach (var b in balloons)
            {
                float dx = b.p.x - p.x;
                if (Mathf.Abs(dx) < b.R + 1.1f && b.p.y - b.R < p.y + PH + 1.2f && b.v.y < 0f && !god)
                {
                    p.moveX = dx > 0 ? -1 : 1;
                    if (p.x < -HalfW + 1f) p.moveX = 1;
                    if (p.x > HalfW - 1f) p.moveX = -1;
                    p.fireHeld = true;
                    p.fireTaps++;
                    return;
                }
            }
            if (target == null) return;
            float lead = target.v.x * 0.35f;
            float want = Mathf.Clamp(target.p.x + lead, -HalfW + 0.6f, HalfW - 0.6f);
            float off = want - p.x;
            if (Mathf.Abs(off) > 0.25f) p.moveX = off > 0 ? 1 : -1;
            if (Mathf.Abs(off) < 0.9f && target.p.y > p.y + 0.5f)
            {
                p.fireHeld = true;
                if (Random.value < 0.25f) p.fireTaps++;
            }
        }
    }
}
