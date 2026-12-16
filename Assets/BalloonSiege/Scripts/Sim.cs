using System.Collections.Generic;
using UnityEngine;

namespace BalloonSiege
{
    public static class Kind { public const int Normal = 0, Hex = 1, Ice = 2, Bomb = 3, Gold = 4, Boss = 5; }
    public static class Weapon
    {
        public const int Wire = 0, Double = 1, Sticky = 2, Vulcan = 3, Triple = 4, Laser = 5;
        public static string Name(int w) => w switch { Double => "Double wire", Sticky => "Sticky wire", Vulcan => "Vulcan gun", Triple => "Triple wire", Laser => "Laser", _ => "Wire" };
    }

    /// <summary>What each place adds to its stages.</summary>
    public static class Hazard
    {
        public const int None = 0, Ice = 1, Sand = 2, Wind = 3, Moving = 4, Springs = 5, Bob = 6, Conveyor = 7;
        public static readonly int[] ByPlace = { None, Ice, None, Sand, Wind, Moving, Springs, Wind, Bob, Conveyor };
        public static string Hint(int h) => h switch
        {
            Ice => "Icy ground: you slide!",
            Sand => "Soft sand slows you down",
            Wind => "Watch the wind gusts",
            Moving => "Moving platforms",
            Springs => "Push up on a spring to jump",
            Bob => "Floating platforms",
            Conveyor => "Conveyor belts move you",
            _ => "",
        };
    }

    /// <summary>Things bought in the shop (bits), applied at the start of every stage.</summary>
    public static class Upgrade
    {
        public const int HeadStart = 1, LongPower = 2, ShieldStart = 4, SecondChance = 8, Lucky = 16;
    }

    public static class Item
    {
        public const int Double = 0, Sticky = 1, Vulcan = 2, Shield = 3, Freeze = 4, Dynamite = 5, Slow = 6, Life = 7, Fruit = 8, Coin = 9,
            Triple = 10, Laser = 11, Magnet = 12, Count = 13;
        public static int WeaponOf(int t) => t switch { Double => Weapon.Double, Sticky => Weapon.Sticky, Vulcan => Weapon.Vulcan, Triple => Weapon.Triple, Laser => Weapon.Laser, _ => -1 };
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
            Triple => "Triple wire",
            Laser => "Laser",
            Magnet => "Magnet",
            _ => "",
        };
    }

    public class Balloon
    {
        public Vector2 p, v;
        public int size, kind, hp, maxHp;
        public float hitFlash, age;
        public float br = Sim.BossR;       // boss radius (Count Inflato splits into two smaller ones)
        public float atkT = 5f, puff;      // boss attack timer and the puff-up before an attack (0..1)
        public int bossType;
        public bool split;                 // Count Inflato has split already
        public float R => kind == Kind.Boss ? br : Sim.Radius[size];
    }

    public class Player
    {
        public float x, y, vy;
        public int face = 1;
        public bool onLadder, active = true;
        public int weapon;
        public int weapon2;             // a second weapon for a few seconds (combo)
        public float comboT, magnetT;
        public float vx;                // speed (ice)
        public bool second;             // shop upgrade: one free hit per stage
        public int up;                  // shop upgrades (bits)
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
        public int owner, kind;         // kind 0 wire, 1 vulcan bullet, 2 laser beam
        public float x, y0, tip;
        public float stuck;             // sticky wire: seconds left stuck to the ceiling
        public float life;              // laser: seconds left
        public bool dead, hitAny;
    }

    public class Block
    {
        public Vector2 c, h;            // centre, half size
        public bool steel;
        public int hp;
        public float flash;
        public int moveAxis;            // 0 still, 1 sideways, 2 up and down
        public float amp, period, phase;
        public Vector2 home;
        public bool Alive => steel || hp > 0;
        public float Top => c.y + h.y;
        public float Bottom => c.y - h.y;
    }

    public class Ladder { public float x, y0, y1; }

    public class Drop
    {
        public Vector2 p;
        public float vy, life, landT;
        public int type, fruit;
        public bool landed;
    }

    public struct Ev
    {
        public int seq, type, a, o;
        public float x, y;
        public const int Shoot = 1, Pop = 2, BlockHit = 3, BlockBreak = 4, Steel = 5, ItemDrop = 6, Pickup = 7, Hurt = 8, Revive = 9,
            LifeLost = 10, ShieldBreak = 11, Freeze = 12, Bomb = 13, Ice = 14, GoldPop = 15, BossHit = 16, BossDown = 17, Clear = 18,
            Over = 19, TimeLow = 20, Chain = 21, Restart = 22, Wind = 23, BossAttack = 24, Bonus = 25, Spring = 26, Combo = 27, Second = 28, Split = 29;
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
        public int difficulty = 1;       // 0 easy, 1 normal, 2 arcade
        public readonly int[] up = new int[2];
        public int hazard;
        public float wind, windT = 4f;   // wind: -1..1 now; windT: time to the next change
        public int windDir = 1;
        public bool windOn;
        public float gustT;              // Baron Gust's blow (pushes players)
        public int gustDir;
        public int shotsFired, shotsMissed, popsSinceDrop;
        public StageDef Def => def;
        StageDef def;
        System.Random rng = new System.Random(1);

        public int Total => pl[0].score + pl[1].score;
        public float ChainMult => 1f + Mathf.Min(Mathf.Max(chain - 1, 0), 8) * 0.25f;

        // ------------------------------------------------------------------ start
        public void Start(int st, int keepLives = -1, int nPlayers = -1)
        {
            stage = Mathf.Clamp(st, 1, Stages.Count);
            if (nPlayers > 0) players = nPlayers;
            lives = keepLives > 0 ? keepLives : difficulty == 2 ? 1 : 3;
            over = false;
            lostLife = false;
            bestChain = 0;
            def = Stages.Get(stage);
            rng = new System.Random(stage * 7919 + 13);
            for (int i = 0; i < 2; i++) { pl[i].weapon = Weapon.Wire; pl[i].shield = false; pl[i].comboT = pl[i].magnetT = 0f; }
            Build();
        }

        public bool HasUp(int i, int bit) => (up[i] & bit) != 0;
        public static bool Has(Player p, int w) => p.weapon == w || (p.comboT > 0f && p.weapon2 == w);
        float PowerMul(int i) => HasUp(i, Upgrade.LongPower) ? 1.5f : 1f;

        /// <summary>Puts the stage back as it was at the start (after a lost life). Weapons are kept unless reset.</summary>
        void Build()
        {
            cleared = false;
            clearT = restartT = 0f;
            freezeT = slowT = 0f;
            chain = 0; chainT = 0f;
            speed = def.speed * (difficulty == 0 ? 0.85f : 1f);
            boss = def.boss;
            bossName = def.bossName;
            hazard = def.hazard;
            wind = 0f; windOn = false; windT = 4f; gustT = 0f;
            shotsFired = shotsMissed = 0;
            timeMax = timeLeft = def.time * (difficulty == 0 ? 1.35f : 1f);
            balloons.Clear(); shots.Clear(); drops.Clear(); blocks.Clear(); ladders.Clear();
            foreach (var b in def.blocks) blocks.Add(new Block { c = b.c, home = b.c, h = b.h, steel = b.steel, hp = b.steel ? 1 : b.hp, moveAxis = b.moveAxis, amp = b.amp, period = b.period, phase = b.phase });
            foreach (var bl in blocks) bl.c = BlockPos(bl, time);
            foreach (var l in def.ladders) ladders.Add(new Ladder { x = l.x, y0 = l.y0, y1 = l.y1 });
            foreach (var s in def.balloons)
            {
                var b = new Balloon { p = s.p, size = s.size, kind = s.kind };
                if (b.kind == Kind.Boss) { b.hp = b.maxHp = def.bossHp; b.size = 3; b.bossType = Mathf.Clamp(stage / 10 - 1, 0, 4); b.atkT = 4f; }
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
                p.vx = 0f;
                p.up = up[i];
                if (HasUp(i, Upgrade.HeadStart) && p.weapon == Weapon.Wire) p.weapon = Weapon.Double;
                if (HasUp(i, Upgrade.ShieldStart)) p.shield = true;
                p.second = HasUp(i, Upgrade.SecondChance);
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

            float bdt = freezeT > 0f ? 0f : dt * (slowT > 0f ? 0.5f : 1f) * speed;
            MoveBlocks(dt);
            StepWind(dt);
            for (int i = 0; i < 2; i++) if (pl[i].active) StepPlayer(i, dt);
            StepShots(dt);
            if (freezeT > 0f) freezeT -= dt;
            else { StepBalloons(bdt); StepBosses(bdt); }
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
                // perfect aim: no wire missed on the whole stage
                if (shotsMissed == 0 && shotsFired >= 3)
                {
                    for (int i = 0; i < players; i++) AddScore(i, 2000 / players);
                    Log(Ev.Bonus, 0, 5, 2, -1);
                }
                Log(Ev.Clear, 0, 5, bonus);
            }
        }

        // ------------------------------------------------------------------ places: moving platforms and wind
        public static Vector2 BlockPos(Block b, float t)
        {
            if (b.moveAxis == 0) return b.home;
            float s = Mathf.Sin((t / b.period + b.phase) * Mathf.PI * 2f) * b.amp;
            return b.home + (b.moveAxis == 1 ? new Vector2(s, 0f) : new Vector2(0f, s));
        }

        void MoveBlocks(float dt)
        {
            foreach (var b in blocks)
            {
                if (b.moveAxis == 0 || !b.Alive) continue;
                var nc = BlockPos(b, time);
                var d = nc - b.c;
                // carry whoever stands on it
                for (int i = 0; i < players; i++)
                {
                    var p = pl[i];
                    if (!p.active || p.onLadder) continue;
                    if (Mathf.Abs(p.x - b.c.x) < b.h.x + PW * 0.4f && Mathf.Abs(p.y - b.Top) < 0.08f)
                    {
                        p.x = Mathf.Clamp(p.x + d.x, -HalfW + PW, HalfW - PW);
                        p.y = nc.y + b.h.y;
                    }
                }
                foreach (var dr in drops)
                    if (dr.landed && Mathf.Abs(dr.p.x - b.c.x) < b.h.x && Mathf.Abs(dr.p.y - (b.Top + 0.3f)) < 0.08f) dr.p += d;
                b.c = nc;
            }
        }

        void StepWind(float dt)
        {
            if (gustT > 0f) gustT -= dt;
            if (hazard != Hazard.Wind) { wind = Mathf.MoveTowards(wind, 0f, dt * 2f); return; }
            windT -= dt;
            if (!windOn && windT <= 0.9f && windT + dt > 0.9f)
            {
                windDir = rng.Next(2) == 0 ? -1 : 1;
                Log(Ev.Wind, 0, 5, windDir, 0);          // a warning: leaves start to fly
            }
            if (windT <= 0f)
            {
                windOn = !windOn;
                windT = windOn ? 2.6f : 4.5f + (float)rng.NextDouble() * 2f;
                if (windOn) Log(Ev.Wind, 0, 5, windDir, 1);
            }
            wind = Mathf.MoveTowards(wind, windOn ? windDir : 0f, dt * 1.6f);
            if (Mathf.Abs(wind) > 0.01f)
                foreach (var b in balloons) if (b.kind != Kind.Boss) b.p.x = Mathf.Clamp(b.p.x + wind * 0.9f * dt, -HalfW + b.R, HalfW - b.R);
        }

        // ------------------------------------------------------------------ bosses: each one has its own trick
        void StepBosses(float dt)
        {
            if (dt <= 0f) return;
            for (int j = 0; j < balloons.Count; j++)
            {
                var b = balloons[j];
                if (b.kind != Kind.Boss) continue;
                float every = b.bossType switch { 0 => 7.5f, 1 => 5f, 2 => 6f, 3 => 7f, _ => 4.5f };
                b.atkT -= dt;
                b.puff = Mathf.Clamp01(1f - b.atkT / 0.9f);
                if (b.atkT > 0f) continue;
                b.atkT = every;
                b.puff = 0f;
                var target = NearestPlayer(b.p.x);
                float tx = target != null ? target.x : 0f;
                int kind = b.bossType;
                if (kind == 4) kind = (int)(time / 4.5f) % 2 == 0 ? 1 : 2;    // the emperor mixes both
                if (kind == 3) kind = 1;
                switch (kind)
                {
                    case 0: // belly flop: up high, then slams down
                        b.v.y = Mathf.Sqrt(2f * G * Mathf.Max(0.5f, Ceil - b.R - b.p.y - 0.2f));
                        Log(Ev.BossAttack, b.p.x, b.p.y, 0);
                        break;
                    case 1: // spits little balloons at you
                        if (balloons.Count < 12)
                        {
                            int n = b.bossType == 4 ? 2 : 1;
                            for (int k = 0; k < n; k++)
                            {
                                float dir = Mathf.Sign(tx - b.p.x + (k == 1 ? 2f : 0f));
                                if (dir == 0f) dir = 1f;
                                balloons.Add(new Balloon { p = b.p + new Vector2(dir * (b.R * 0.8f), -b.R * 0.3f), v = new Vector2(dir * VX * (1.2f + k * 0.4f), 3.5f), size = 0, age = 0f });
                            }
                        }
                        Log(Ev.BossAttack, b.p.x, b.p.y, 1);
                        break;
                    case 2: // a big blow that pushes the players away
                        gustT = 2.2f;
                        gustDir = tx >= b.p.x ? 1 : -1;
                        Log(Ev.BossAttack, b.p.x, b.p.y, 2, gustDir);
                        break;
                }
            }
        }

        Player NearestPlayer(float x)
        {
            Player best = null; float bd = 1e9f;
            for (int i = 0; i < players; i++)
            {
                var p = pl[i];
                if (!p.active || p.Down) continue;
                float d = Mathf.Abs(p.x - x);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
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
            if (p.comboT > 0f) p.comboT -= dt;
            if (p.magnetT > 0f) p.magnetT -= dt;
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
                bool onFloor = p.y <= 0.001f;
                float target = p.moveX * WalkSpeed;
                if (onFloor && hazard == Hazard.Sand && InSand(p.x)) target *= 0.7f;
                if (onFloor && hazard == Hazard.Ice) p.vx = Mathf.MoveTowards(p.vx, target, (p.moveX != 0 ? 16f : 10f) * dt);
                else p.vx = target;
                float push = 0f;
                if (onFloor && hazard == Hazard.Conveyor) push += BeltAt(p.x) * 1.8f;
                if (hazard == Hazard.Wind) push += wind * 1.7f;
                if (gustT > 0f) push += gustDir * 3.2f;
                if (p.moveX != 0) { p.face = p.moveX; p.walk += dt * 10f * Mathf.Max(0.5f, Mathf.Abs(p.vx) / WalkSpeed); }
                else if (Mathf.Abs(p.vx) > 0.5f) p.walk += dt * 4f;
                float dx = (p.vx + push) * dt;
                if (dx != 0f) MoveX(p, dx);
                // springs (Rio): bounce up
                if (onFloor && hazard == Hazard.Springs && p.vy <= 0f && p.moveY > 0 && SpringAt(p.x) >= 0 && LadderAt(p.x, p.y, 0f) == null)
                {
                    p.vy = 10.5f; p.y = 0.01f;
                    Log(Ev.Spring, def.springs[SpringAt(p.x)], 0f, i);
                }
                // gravity
                if (p.vy <= 0f && Standing(p, out float gy)) { p.y = gy; p.vy = 0f; }
                else
                {
                    p.vy -= G * 1.6f * dt;
                    float ny = p.y + p.vy * dt;
                    // land on a block or the floor; bump the head on a block from below
                    foreach (var b in blocks)
                    {
                        if (!b.Alive || Mathf.Abs(p.x - b.c.x) >= b.h.x + PW * 0.4f) continue;
                        if (p.vy <= 0f && p.y >= b.Top - 0.01f && ny <= b.Top) { ny = b.Top; p.vy = 0f; }
                        else if (p.vy > 0f && p.y + PH <= b.Bottom + 0.01f && ny + PH > b.Bottom) { ny = b.Bottom - PH; p.vy = 0f; }
                    }
                    if (ny > Ceil - PH) { ny = Ceil - PH; p.vy = Mathf.Min(p.vy, 0f); }
                    if (ny <= 0f) { ny = 0f; p.vy = 0f; }
                    p.y = ny;
                }
            }

            // firing
            if (p.fireCool > 0f) p.fireCool -= dt;
            bool tap = p.fireTaps != p.tapsUsed;
            p.tapsUsed = p.fireTaps;
            int many = Has(p, Weapon.Triple) ? 3 : Has(p, Weapon.Double) ? 2 : 1;
            bool laser = Has(p, Weapon.Laser);
            if (Has(p, Weapon.Vulcan))
            {
                if ((p.fireHeld || tap) && p.fireCool <= 0f)
                {
                    p.fireCool = laser ? 0.22f : 0.11f;
                    for (int k = 0; k < many; k++)
                    {
                        float ox = (k - (many - 1) * 0.5f) * 0.32f;
                        if (laser) Laser(i, p.x + ox, p.y + PH * 0.6f, false);
                        else shots.Add(new Shot { owner = i, kind = 1, x = p.x + p.face * 0.05f + ox, y0 = p.y + PH, tip = p.y + PH });
                    }
                    Log(Ev.Shoot, p.x, p.y + PH, i, laser ? 2 : 1);
                }
            }
            else if (tap || (p.fireHeld && p.ai))
            {
                int mine = 0;
                foreach (var s in shots) if (s.owner == i && s.kind != 1 && !s.dead) mine++;
                if (mine < many && p.fireCool <= 0f)
                {
                    p.fireCool = laser ? 0.25f : 0.12f;
                    shotsFired++;
                    if (laser) Laser(i, p.x, p.y + PH * 0.6f, true);
                    else shots.Add(new Shot { owner = i, kind = 0, x = p.x, y0 = p.y, tip = p.y + PH * 0.6f });
                    Log(Ev.Shoot, p.x, p.y, i, laser ? 2 : 0);
                }
            }
        }

        /// <summary>Moves a player sideways; blocks are walls.</summary>
        void MoveX(Player p, float dx)
        {
            float nx = Mathf.Clamp(p.x + dx, -HalfW + PW, HalfW - PW);
            foreach (var b in blocks)
            {
                if (!b.Alive) continue;
                if (p.y + PH > b.Bottom + 0.02f && p.y < b.Top - 0.04f && Mathf.Abs(nx - b.c.x) < b.h.x + PW)
                {
                    nx = p.x < b.c.x ? b.c.x - b.h.x - PW : b.c.x + b.h.x + PW;
                    p.vx = 0f;
                }
            }
            p.x = nx;
        }

        public bool InSand(float x)
        {
            for (int k = 0; k + 1 < def.sand.Count; k += 2) if (x > def.sand[k] && x < def.sand[k + 1]) return true;
            return false;
        }

        /// <summary>Conveyor direction under x (0 = none).</summary>
        public int BeltAt(float x)
        {
            for (int k = 0; k + 2 < def.belts.Count; k += 3)
                if (x > def.belts[k] && x < def.belts[k + 1]) return (int)def.belts[k + 2];
            return 0;
        }

        public int SpringAt(float x)
        {
            for (int k = 0; k < def.springs.Count; k++) if (Mathf.Abs(x - def.springs[k]) < SpringW) return k;
            return -1;
        }
        public const float SpringW = 0.6f;

        /// <summary>A laser beam: straight up to the first block or the ceiling, for a moment.</summary>
        void Laser(int owner, float x, float y0, bool counts)
        {
            float top = Ceil; Block hit = null;
            foreach (var b in blocks)
                if (b.Alive && Mathf.Abs(x - b.c.x) < b.h.x && b.Bottom >= y0 && b.Bottom < top) { top = b.Bottom; hit = b; }
            if (hit != null) HitBlock(hit, owner, x, top);
            bool sticky = Has(pl[owner], Weapon.Sticky);
            shots.Add(new Shot { owner = owner, kind = 2, x = x, y0 = y0, tip = top, life = sticky ? 1.0f : 0.14f, hitAny = !counts || hit != null });
        }

        // ------------------------------------------------------------------ shots
        void StepShots(float dt)
        {
            for (int k = shots.Count - 1; k >= 0; k--)
            {
                var s = shots[k];
                if (s.dead) { if (s.kind != 1 && !s.hitAny) shotsMissed++; shots.RemoveAt(k); continue; }
                if (s.kind == 2) { s.life -= dt; if (s.life <= 0f) s.dead = true; continue; }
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
                    if (!hit.steel) s.hitAny = true;
                    HitBlock(hit, s.owner, s.x, hy);
                    Stop(s);
                    continue;
                }
                if (nt >= Ceil) { s.tip = Ceil; Stop(s); continue; }
                s.tip = nt;
                if (s.kind == 1) s.y0 = s.tip - 0.45f;
            }
        }

        void HitBlock(Block hit, int owner, float x, float y)
        {
            if (hit.steel) { Log(Ev.Steel, x, y, 0); return; }
            hit.hp--; hit.flash = 0.15f;
            int idx = blocks.IndexOf(hit);
            if (hit.hp <= 0) { Log(Ev.BlockBreak, hit.c.x, hit.c.y, idx); AddScore(owner, 100); MaybeDrop(hit.c, 0.25f, owner); }
            else Log(Ev.BlockHit, x, y, idx);
        }

        void Stop(Shot s)
        {
            if (s.kind == 0 && Has(pl[s.owner], Weapon.Sticky) && s.stuck <= 0f) s.stuck = 2.6f * PowerMul(s.owner);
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
            if (b.p.y - r < 0f)
            {
                b.p.y = r;
                b.v.y = hex ? Mathf.Abs(b.v.y) : bounce;
                // springs throw balloons higher (never into the ceiling)
                if (hazard == Hazard.Springs && !hex && def != null && SpringAt(b.p.x) >= 0)
                    b.v.y = Mathf.Min(bounce * 1.22f, Mathf.Sqrt(2f * G * Mathf.Max(0.5f, Ceil - 2f * r - 0.25f)));
            }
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
                    s.hitAny = true;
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
                    // Count Inflato: at half health he splits into two smaller counts
                    if (b.bossType == 3 && !b.split && b.hp <= b.maxHp / 2)
                    {
                        b.split = true;
                        b.br = 1.6f;
                        int half = Mathf.Max(1, b.hp / 2);
                        var twin = new Balloon { p = b.p + new Vector2(0.6f, 0f), v = new Vector2(Mathf.Abs(b.v.x), 4f), kind = Kind.Boss, size = 3, hp = b.hp - half, maxHp = b.maxHp / 2, br = 1.6f, bossType = 3, split = true, atkT = 3.5f };
                        b.hp = half; b.maxHp = b.maxHp / 2;
                        b.p.x -= 0.6f; b.v = new Vector2(-Mathf.Abs(b.v.x), 4f);
                        balloons.Add(twin);
                        Log(Ev.Split, b.p.x, b.p.y, 0, who);
                        return;
                    }
                    // the boss throws out two little balloons
                    if (balloons.Count < 10)
                    {
                        balloons.Add(new Balloon { p = b.p + new Vector2(-0.8f, 0.4f), v = new Vector2(-VX, BounceV(1) * 0.7f), size = 1 });
                        balloons.Add(new Balloon { p = b.p + new Vector2(0.8f, 0.4f), v = new Vector2(VX, BounceV(1) * 0.7f), size = 1 });
                    }
                    if (b.hp % 4 == 0) MaybeDrop(b.p, 1f, who);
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
            chainT = ChainWindow;
            if (chain > bestChain) bestChain = chain;
            if (chain >= 3) Log(Ev.Chain, b.p.x, b.p.y, chain, who);
            int pts = Mathf.RoundToInt(PopScore[b.size] * ChainMult);
            // top pop: hit right at the top of its bounce
            if (b.kind != Kind.Hex && b.size > 0 && Mathf.Abs(b.v.y) < 1.5f && b.p.y > 2.2f)
            {
                pts = pts * 3 / 2;
                Log(Ev.Bonus, b.p.x, b.p.y, 1, who);
            }
            popsSinceDrop++;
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
            MaybeDrop(b.p, b.size == 0 ? 0.08f : 0.13f, who);
        }

        public const float ChainWindow = 1.4f;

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
        void MaybeDrop(Vector2 at, float chance, int who = -1)
        {
            if (who >= 0 && who < 2 && HasUp(who, Upgrade.Lucky)) chance *= 1.3f;
            bool luck = popsSinceDrop >= 12;           // bad-luck protection
            if ((!luck && rng.NextDouble() >= chance) || drops.Count >= 4) return;
            double r = rng.NextDouble();
            int t;
            if (r < 0.13) t = Item.Double;
            else if (r < 0.23) t = Item.Sticky;
            else if (r < 0.32) t = Item.Vulcan;
            else if (r < 0.38) t = Item.Triple;
            else if (r < 0.44) t = Item.Laser;
            else if (r < 0.54) t = Item.Shield;
            else if (r < 0.61) t = Item.Freeze;
            else if (r < 0.66) t = Item.Dynamite;
            else if (r < 0.72) t = Item.Slow;
            else if (r < 0.75) t = Item.Life;
            else if (r < 0.81) t = Item.Magnet;
            else if (r < 0.92) t = Item.Fruit;
            else t = Item.Coin;
            popsSinceDrop = 0;
            Spawn(t, at);
        }

        public const float DropLife = 10f;

        void Spawn(int t, Vector2 at)
        {
            drops.Add(new Drop { p = new Vector2(Mathf.Clamp(at.x, -HalfW + 0.4f, HalfW - 0.4f), Mathf.Min(at.y, Ceil - 0.5f)), type = t, life = DropLife, vy = 2f, fruit = rng.Next(6) });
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
                    if (ny <= floorY && d.vy < 0f) { ny = floorY; d.landed = true; d.vy = 0f; d.landT = 0f; }
                    d.p.y = ny;
                }
                else
                {
                    if (d.p.y <= 0.31f && hazard == Hazard.Conveyor) d.p.x = Mathf.Clamp(d.p.x + BeltAt(d.p.x) * 1.8f * dt, -HalfW + 0.4f, HalfW - 0.4f);
                    // the block under it may have broken
                    bool held = d.p.y <= 0.31f;
                    foreach (var b in blocks) if (b.Alive && Mathf.Abs(d.p.x - b.c.x) < b.h.x && Mathf.Abs(d.p.y - (b.Top + 0.3f)) < 0.05f) held = true;
                    if (!held) d.landed = false;
                    d.life -= dt;
                    d.landT += dt;
                }
                if (d.life <= 0f) { drops.RemoveAt(k); continue; }
                // magnet: drops slide to the player
                for (int i = 0; i < players; i++)
                {
                    var p = pl[i];
                    if (!p.active || p.Down || p.magnetT <= 0f) continue;
                    if (Mathf.Abs(d.p.x - p.x) < 9f) d.p.x = Mathf.MoveTowards(d.p.x, p.x, 6f * dt);
                    if (d.landed && d.p.y > p.y + 0.6f) d.landed = false;
                }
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
                case Item.Double: case Item.Sticky: case Item.Vulcan: case Item.Triple: case Item.Laser:
                    {
                        int w = Item.WeaponOf(d.type);
                        // a different weapon on top of one you have: both work together for a while
                        if (p.weapon != Weapon.Wire && p.weapon != w)
                        {
                            p.weapon2 = p.weapon; p.comboT = 8f * PowerMul(i);
                            Log(Ev.Combo, p.x, p.y + 1.5f, w, p.weapon2);
                        }
                        p.weapon = w;
                        break;
                    }
                case Item.Shield: p.shield = true; break;
                case Item.Freeze: freezeT = 5f * PowerMul(i); Log(Ev.Freeze, d.p.x, d.p.y, 0); break;
                case Item.Slow: slowT = 8f * PowerMul(i); break;
                case Item.Magnet: p.magnetT = 10f * PowerMul(i); break;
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
                    if (p.second)
                    {
                        p.second = false; p.inv = 2f;
                        Log(Ev.Second, p.x, p.y + 0.5f, i);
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
            p.comboT = 0f;
            p.onLadder = false;
            p.vy = 0f; p.vx = 0f;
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
                for (int k = 0; k < 2; k++) { pl[k].weapon = Weapon.Wire; pl[k].shield = false; pl[k].comboT = pl[k].magnetT = 0f; }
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
