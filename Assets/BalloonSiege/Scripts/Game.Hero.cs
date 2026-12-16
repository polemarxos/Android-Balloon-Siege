using System.Collections.Generic;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>
    /// The heroes (Kenney mini characters, CC0) with their animations, the living balloon faces and the
    /// scenery made of Kenney kit models.
    /// </summary>
    public partial class Game
    {
        static readonly string[] HeroModels = { "character-male-e", "character-female-b" };
        const float HeroHeight = 1.62f;

        class HeroAnim
        {
            public string clip = "idle";
            public float t, speed = 1f, blend = 1f;
            public bool loop = true;
            public Matrix4x4[] pose, from;
            public float yaw = 180f, lastX, armR, armL, shootT, cheer;
            public float hit, pick, hi5, land, dustT, headYaw, headPitch, lastY;
            public bool init, air;
        }

        readonly HeroAnim[] heroes = { new HeroAnim(), new HeroAnim() };

        /// <summary>The hero shoots: raise the arm with the harpoon gun for a moment.</summary>
        void HeroShot(int who) { if (who >= 0 && who < 2) heroes[who].shootT = 0.35f; }
        void HeroHit(int who) { if (who >= 0 && who < 2) heroes[who].hit = 0.7f; }
        void HeroPick(int who) { if (who >= 0 && who < 2) heroes[who].pick = 0.5f; }
        void HeroHighFive(int a, int b) { if (a >= 0 && a < 2) heroes[a].hi5 = 0.9f; if (b >= 0 && b < 2) heroes[b].hi5 = 0.9f; }

        void Play(HeroAnim h, string clip, bool loop, float speed = 1f)
        {
            h.speed = speed;
            if (h.clip == clip) return;
            if (h.pose != null)
            {
                h.from ??= new Matrix4x4[h.pose.Length];
                System.Array.Copy(h.pose, h.from, h.pose.Length);
                h.blend = 0f;
            }
            h.clip = clip; h.t = 0f; h.loop = loop;
        }

        /// <summary>The character a player plays as (their HEROES pick; the mate's comes over the network).</summary>
        Cos HeroOf(int i) => Cos.Find(CosOf(i, Cos.Outfit));

        void DrawHero(int i, Player p, Sim s)
        {
            var hc = screen == Scr.Play ? HeroOf(i) : null;
            var model = Model3D.Get(hc?.model ?? HeroModels[i]);
            if (model == null) return;
            var h = heroes[i];
            float dt = Mathf.Min(Time.deltaTime, 0.05f) * TimeScale;
            if (h.pose == null || h.pose.Length != model.bones) { h.pose = new Matrix4x4[model.bones]; h.init = false; }

            // where the hero is drawn: during the stage intro the hero runs in from the side
            float x = p.x, y = p.y;
            bool intro = screen == Scr.Play && banner > 0.6f && !s.cleared && !s.over && p.active && s.restartT <= 0f;
            float introK = intro ? Mathf.Clamp01((banner - 0.6f) / 1.6f) : 0f;
            float fromX = x + (i == 0 ? -1f : 1f) * 7f;
            if (intro) x = Mathf.Lerp(x, fromX, introK * introK);
            if (!h.init) { h.lastX = x; h.init = true; }
            float vx = (x - h.lastX) / Mathf.Max(dt, 1e-4f);
            h.lastX = x;
            bool moving = Mathf.Abs(vx) > 0.6f;
            if (h.hit > 0f) h.hit -= dt;
            if (h.pick > 0f) h.pick -= dt;
            if (h.hi5 > 0f) h.hi5 -= dt;
            if (h.land > 0f) h.land -= dt;

            // landing: a squash and a puff of dust
            bool grounded = !p.onLadder && Mathf.Abs(p.vy) < 0.01f;
            if (grounded && h.air && !p.Down) { h.land = 0.22f; Dust(new Vector2(x, y), 5); }
            h.air = !grounded && !p.onLadder && (p.y > 0.05f || p.vy != 0f) && Mathf.Abs(p.y - h.lastY) > 0.0001f;
            h.lastY = p.y;
            // running dust on the ground
            if (moving && grounded && !p.Down && screen == Scr.Play)
            {
                h.dustT -= dt;
                if (h.dustT <= 0f) { h.dustT = 0.13f; Dust(new Vector2(x - Mathf.Sign(vx) * 0.25f, y), 1); }
            }

            // pick the animation
            float targetYaw;
            bool nervous = screen == Scr.Play && s.timeLeft <= 10f && s.timeLeft > 0f && !s.cleared && s.freezeT <= 0f;
            if (p.Down || p.dyingT > 0f) { Play(h, "die", false); targetYaw = 180f; }
            else if (s.cleared)
            {
                // a few different ways to celebrate
                int v = (s.stage + i) % 3;
                if (v == 0) { Play(h, "emote-yes", true); targetYaw = 180f; }
                else if (v == 1) { Play(h, "jump", true, 1.3f); targetYaw = 180f + Mathf.Sin(T * 3f) * 20f; }
                else { Play(h, "interact-right", true, 1.4f); targetYaw = 160f; }
            }
            else if (s.over) { Play(h, "emote-no", true); targetYaw = 180f; }
            else if (h.hi5 > 0f) { Play(h, i == 0 ? "interact-right" : "interact-left", false, 1.5f); targetYaw = s.pl[1 - i].x > x ? 110f : 250f; }
            else if (h.pick > 0f && !p.onLadder) { Play(h, "pick-up", false, 1.6f); targetYaw = 180f; }
            else if (!p.onLadder && p.vy > 0.5f) { Play(h, "jump", false); targetYaw = 180f - Mathf.Sign(vx + 0.001f) * 40f; }
            else if (p.onLadder)
            {
                Play(h, "walk", true, Mathf.Abs(p.moveY) > 0 || i != me ? 1.2f : 0f);
                targetYaw = 0f;
            }
            else if (p.vy < -0.5f && p.y > 0.05f) { Play(h, "fall", true); targetYaw = 180f - Mathf.Sign(vx + 0.001f) * 55f; }
            else if (moving) { Play(h, "sprint", true, Mathf.Clamp(Mathf.Abs(vx) / 5.2f, 0.5f, 1.3f)); targetYaw = vx > 0 ? 112f : 248f; }
            else if (nervous) { Play(h, "idle", true, 2.2f); targetYaw = 180f - p.face * 25f + Mathf.Sin(T * 9f) * 8f; }
            else { Play(h, "idle", true); targetYaw = 180f - p.face * 25f; }
            // hit: spin around once
            if (h.hit > 0f) targetYaw = h.yaw + 720f * dt / 0.7f;
            h.yaw = h.hit > 0f ? targetYaw : Mathf.MoveTowardsAngle(h.yaw, targetYaw, dt * 720f);

            h.t += dt * h.speed;
            model.Sample(h.clip, h.t, h.loop, h.pose);
            if (h.blend < 1f && h.from != null)
            {
                h.blend = Mathf.Min(1f, h.blend + dt / 0.14f);
                float k = h.blend * h.blend * (3f - 2f * h.blend);
                for (int b = 0; b < model.bones; b++) h.pose[b] = Model3D.Lerp(h.from[b], h.pose[b], k);
            }

            // arms: the gun arm goes up to shoot (and stays up while firing); both reach up on a ladder
            if (h.shootT > 0f) h.shootT -= dt;
            bool aim = !p.Down && p.dyingT <= 0f && !s.cleared && !s.over && !p.onLadder && (h.shootT > 0f || (p.fireHeld && i == me));
            float wantR = p.onLadder ? 100f + Mathf.Sin(h.t * 9f) * 25f : aim ? 115f : 0f;
            float wantL = p.onLadder ? 100f - Mathf.Sin(h.t * 9f) * 25f : 0f;
            h.armR = Mathf.MoveTowards(h.armR, wantR, dt * (wantR > h.armR ? 900f : 400f));
            h.armL = Mathf.MoveTowards(h.armL, wantL, dt * 500f);
            int ar = model.Bone("arm-right"), al = model.Bone("arm-left");
            if (ar >= 0 && h.armR > 0.5f) RaiseArm(model, h.pose, ar, h.armR);
            if (al >= 0 && h.armL > 0.5f) RaiseArm(model, h.pose, al, -h.armL);

            // the head follows the nearest balloon a little
            int hb = model.Bone("head");
            if (hb >= 0 && !p.Down && !s.cleared && !p.onLadder)
            {
                Balloon nb = null; float bd = 1e9f;
                foreach (var b in s.balloons) { float dd = (b.p - new Vector2(x, y + 1f)).sqrMagnitude; if (dd < bd) { bd = dd; nb = b; } }
                float wy = 0f, wp = 0f;
                if (nb != null)
                {
                    var dv = nb.p - new Vector2(x, y + 1.2f);
                    wp = Mathf.Clamp(Mathf.Atan2(dv.y, Mathf.Abs(dv.x) + 1.5f) * Mathf.Rad2Deg * 0.5f, -10f, 22f);
                    float side = Mathf.Sign(dv.x) * Mathf.Clamp01(Mathf.Abs(dv.x) / 4f);
                    wy = -side * 28f * (Mathf.Abs(Mathf.DeltaAngle(h.yaw, 180f)) < 60f ? 1f : 0.3f);
                }
                h.headYaw = Mathf.Lerp(h.headYaw, wy, dt * 6f);
                h.headPitch = Mathf.Lerp(h.headPitch, wp, dt * 6f);
                var pv = h.pose[hb].MultiplyPoint3x4(model.pivots[hb]);
                h.pose[hb] = Matrix4x4.Translate(pv) * Matrix4x4.Rotate(Quaternion.Euler(-h.headPitch, h.headYaw, 0f)) * Matrix4x4.Translate(-pv) * h.pose[hb];
            }

            float sc = HeroHeight / Mathf.Max(0.1f, model.Height);
            float bob = 0f;
            if (p.Down) bob = 0.35f + Mathf.Sin(T * 3f) * 0.06f;
            if (h.hit > 0f) bob += Mathf.Sin((0.7f - h.hit) / 0.7f * Mathf.PI) * 0.5f;
            var scale = V3(sc, sc, sc);
            if (h.land > 0f) { float k = Mathf.Sin(h.land / 0.22f * Mathf.PI); scale = V3(sc * (1f + 0.1f * k), sc * (1f - 0.14f * k), sc * (1f + 0.1f * k)); }
            var root = Matrix4x4.TRS(V3(x, y + bob, 0f), E(0, h.yaw, 0), scale);
            bool blink = p.inv > 0f && !p.Down && Mathf.Repeat(T * 12f, 1f) < 0.3f;
            var tint = blink ? new Color(1.6f, 1.6f, 1.6f) : Color.white;
            if (hc != null && hc.id == "he_gold") tint *= new Color(1.25f, 1.05f, 0.55f);
            // a soft rim light so the hero always stands out from the scenery
            var mat = Neon ? new Mat(0.4f, 0.4f, 1.8f, 0f, 0.35f, 1f) : new Mat(0.25f, 0.25f, 0.6f, 0.25f, 0f, 0.15f);
            model.AddTo(dyn, root, h.pose, tint, mat);
            if (screen == Scr.Play && !p.onLadder) HeroRing(i, x, y, p, s);
            if (nervous && !p.Down && Mathf.Repeat(T * 1.2f + i, 1f) < 0.6f)
            {
                float k = Mathf.Repeat(T * 1.2f + i, 1f) / 0.6f;
                dyn.Add(Bead, M(V3(x + 0.32f, y + HeroHeight * 0.9f - k * 0.3f, -0.25f), V3(0.05f, 0.08f, 0.04f)), new Color(0.6f, 0.85f, 1f), MatGlow(0.3f));
            }

            // the harpoon gun in the raised hand
            if (ar >= 0 && h.armR > 60f)
            {
                var hand = root.MultiplyPoint3x4(h.pose[ar].MultiplyPoint3x4(model.pivots[ar] + new Vector3(0.24f, 0f, 0f)));
                dyn.Add(Prims.Cyl, M(hand + V3(0, 0.14f, 0), V3(0.05f, 0.16f, 0.05f)), new Color(0.55f, 0.6f, 0.7f), MatMetal);
                dyn.Add(Prims.Cone, M(hand + V3(0, 0.36f, 0), V3(0.06f, 0.08f, 0.06f)), new Color(0.9f, 0.92f, 0.97f), MatMetal);
                if (h.shootT > 0.25f) { draw.z = -0.6f; draw.Soft(V(hand.x, hand.y + 0.4f), V(0.5f, 0.5f), new Color(1f, 0.95f, 0.7f, 0.6f)); }
            }

            if (p.Down)
            {
                dynGlass.Add(Prims.Sphere, M(V3(p.x, p.y + 0.6f + Mathf.Sin(T * 3f) * 0.06f, 0f), V3(0.95f, 0.95f, 0.95f)), new Color(0.7f, 0.9f, 1f, 0.16f), MatGlass);
                for (int k = 0; k < 3; k++)
                {
                    float a = T * 4f + k * 2.1f;
                    dyn.Add(Prims.Cone, M(V3(p.x + Mathf.Cos(a) * 0.4f, p.y + 1.25f + Mathf.Sin(a * 2f) * 0.05f, Mathf.Sin(a) * 0.4f), E(0, a * 60f, 0), V3(0.07f, 0.09f, 0.07f)), new Color(1f, 0.9f, 0.3f), MatGlow(0.8f));
                }
            }
            if (p.shield)
            {
                float pulse = 1f + 0.04f * Mathf.Sin(T * 6f);
                dynGlass.Add(Prims.Sphere, M(V3(x, y + 0.62f, 0f), V3(0.85f, 0.85f, 0.85f) * pulse), new Color(0.5f, 0.9f, 1f, 0.12f), MatGlass.Glow(0.3f));
            }
            if (s.players > 1 && screen == Scr.Play && !p.Down)
                dyn.Add(Prims.Cone, M(V3(x, y + HeroHeight + 0.35f + Mathf.Sin(T * 4f) * 0.05f, 0f), E(180f, T * 120f, 0), V3(0.12f, 0.1f, 0.12f)), i == me ? th.accent : Color.white, MatGlow(0.6f));
        }

        /// <summary>A soft ring on the floor under the hero (each player's own colour) with a contact shadow.</summary>
        void HeroRing(int i, float x, float y, Player p, Sim s)
        {
            float ground = 0f;
            foreach (var b in s.blocks)
                if (b.Alive && Mathf.Abs(x - b.c.x) < b.h.x + 0.1f && b.Top <= y + 0.05f && b.Top > ground) ground = b.Top;
            float h = Mathf.Max(0f, y - ground);
            float k = Mathf.Clamp01(1f - h / 4f);
            var c = s.players > 1 ? PlayerColour(i) : th.accent;
            dynGlass.Add(Prims.Cyl, M(V3(x, ground + 0.025f, 0f), V3(0.62f * k + 0.2f, 0.004f, 0.42f * k + 0.15f)), new Color(0f, 0f, 0f, 0.3f * k), new Mat(0f, 0f, 0f, 0f));
            if (Save.Quality == 0) return;
            float pulse = 1f + Mathf.Sin(T * 4f) * 0.05f;
            for (int q = 0; q < 20; q++)
            {
                float a = q / 20f * Mathf.PI * 2f;
                dyn.Add(Prims.Cube, M(V3(x + Mathf.Cos(a) * 0.62f * pulse, ground + 0.03f, Mathf.Sin(a) * 0.42f * pulse), E(0, -a * Mathf.Rad2Deg, 0), V3(0.025f, 0.006f, 0.1f)), A(c, 1f), MatGlow(0.9f * k));
            }
        }

        /// <summary>Turns an arm up around its shoulder (in the posed model's space).</summary>
        static void RaiseArm(Model3D m, Matrix4x4[] pose, int bone, float deg)
        {
            var pv = pose[bone].MultiplyPoint3x4(m.pivots[bone]);
            pose[bone] = Matrix4x4.Translate(pv) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, deg)) * Matrix4x4.Translate(-pv) * pose[bone];
        }

        // ------------------------------------------------------------------ living balloons: faces that watch the hero
        static readonly Prim Bead = MakeBead();
        static Prim MakeBead()
        {
            // a small smooth sphere for eyes (fewer triangles than the balloon sphere)
            var v = new List<Vector3>(); var t = new List<int>();
            int seg = 10, rings = 7;
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= seg; s++)
                {
                    float th = Mathf.PI * r / rings, ph = 2f * Mathf.PI * s / seg;
                    v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)));
                }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = r * (seg + 1) + s, b = a + seg + 1;
                    t.Add(a); t.Add(a + 1); t.Add(b); t.Add(a + 1); t.Add(b + 1); t.Add(b);
                }
            var p = new Prim { v = v.ToArray(), n = v.ToArray(), t = t.ToArray() };
            for (int i = 0; i < p.t.Length; i += 3)
            {
                Vector3 a = p.v[p.t[i]], b = p.v[p.t[i + 1]], c = p.v[p.t[i + 2]];
                var cr = Vector3.Cross(b - a, c - a);
                if (cr.sqrMagnitude > 1e-12f && Vector3.Dot(cr, a + b + c) < 0f) { int tmp2 = p.t[i + 1]; p.t[i + 1] = p.t[i + 2]; p.t[i + 2] = tmp2; }
            }
            return p;
        }

        bool HasFace(Balloon b)
        {
            if (b.kind == Kind.Boss || b.kind == Kind.Hex || b.kind == Kind.Ice || b.kind == Kind.Gold) return false;
            if (b.kind == Kind.Bomb) return true;
            return th.shape != Theme.BPumpkin && th.shape != Theme.BLantern;
        }

        void BalloonFace(Balloon b, Vector3 pos, Sim s, float sx, float sy, float fear = 0f)
        {
            float r = b.R;
            if (r < 0.3f) return;
            // look at the nearest hero
            Vector2 look = Vector2.zero; float best = 1e9f;
            for (int i = 0; i < 2; i++)
            {
                if (!s.pl[i].active) continue;
                var d = new Vector2(s.pl[i].x, s.pl[i].y + 0.6f) - b.p;
                if (d.sqrMagnitude < best) { best = d.sqrMagnitude; look = d.normalized; }
            }
            int id = Mathf.Abs((int)(b.p.x * 13.7f + b.size * 7f + b.kind * 3f));
            bool blink = Mathf.Repeat(T + id * 0.37f, 3.7f) < 0.12f;
            bool scared = (b.v.y < -3f && best < 9f) || fear > 0.6f;
            bool angry = b.kind == Kind.Bomb;
            float z = -r * 0.86f;
            var ink = Neon ? Color.white : new Color(0.13f, 0.1f, 0.16f);
            var eyeM = new Mat(0.9f, 1.4f, 0f, 0f, Neon ? 0.6f : 0.05f);
            for (int k = -1; k <= 1; k += 2)
            {
                var e = pos + V3(k * r * 0.3f * sx, r * 0.16f * sy, z);
                float ew = r * 0.17f, eh = blink ? r * 0.02f : fear > 0.8f ? r * 0.07f : r * (scared ? 0.22f : 0.19f);
                dyn.Add(Bead, M(e, V3(ew, eh, r * 0.08f)), Color.white, eyeM);
                if (!blink)
                {
                    var pupil = e + V3(look.x * ew * 0.4f, look.y * eh * 0.4f, -r * 0.06f);
                    dyn.Add(Bead, M(pupil, V3(ew * 0.52f, ew * 0.58f, r * 0.05f)), ink, new Mat(0.95f, 2f, 0f, 0f));
                }
                if (angry) dyn.Add(Prims.Cube, M(e + V3(-k * r * 0.02f, r * 0.24f, -0.02f), E(0, 0, k * 20f), V3(r * 0.16f, r * 0.035f, 0.02f)), ink, eyeM);
            }
            // mouth: a smile, or an "o" when it falls on you
            var mouth = pos + V3(0, -r * 0.2f * sy, z + 0.01f);
            if (scared) dyn.Add(Bead, M(mouth, V3(r * 0.08f, r * 0.1f, r * 0.05f)), ink, eyeM);
            else dyn.Add(Bead, M(mouth, V3(r * 0.16f, r * 0.05f, r * 0.05f)), ink, eyeM);
            // rosy cheeks
            if (!Neon && !angry)
                for (int k = -1; k <= 1; k += 2)
                    dyn.Add(Bead, M(pos + V3(k * r * 0.5f, -r * 0.08f, z + r * 0.12f), V3(r * 0.1f, r * 0.06f, r * 0.04f)), Color.Lerp(th.Balloon(b.size, b.kind), new Color(1f, 0.45f, 0.5f), 0.6f), new Mat(0.3f, 0.2f, 0f, 0f));
        }

        // ------------------------------------------------------------------ scenery from the Kenney kits
        struct PropDef { public string model; public float height; public PropDef(string m, float h) { model = m; height = h; } }

        static PropDef P(string m, float h) => new PropDef(m, h);

        PropDef[] PropsFor(int place)
        {
            switch (th.fest)
            {
                case Fest.Christmas:
                    return new[] { P("nature-tree_pineRoundA", 4.2f), P("holiday-snowman", 2f), P("holiday-present-a-cube", 0.8f), P("nature-tree_pineTallA", 5f),
                                   P("holiday-reindeer", 1.8f), P("holiday-candy-cane-red", 1.6f), P("holiday-present-b-round", 0.9f), P("holiday-sled", 0.8f),
                                   P("holiday-nutcracker", 1.8f), P("holiday-lantern", 1.2f), P("holiday-snow-pile", 0.6f), P("holiday-gingerbread-man", 1.2f) };
                case Fest.Halloween:
                    return new[] { P("graveyard-pine-crooked", 4.2f), P("graveyard-gravestone-round", 1.3f), P("graveyard-pumpkin-carved", 0.9f), P("graveyard-lightpost-single", 3.2f),
                                   P("graveyard-gravestone-cross", 1.5f), P("graveyard-iron-fence", 1.2f), P("graveyard-pumpkin-tall-carved", 1.1f), P("graveyard-crypt-small", 2.6f),
                                   P("graveyard-candle-multiple", 0.7f), P("graveyard-gravestone-broken", 1f), P("graveyard-trunk", 0.8f), P("graveyard-pine", 4.5f) };
                case Fest.Easter:
                    return new[] { P("nature-tree_default", 4f), P("food-egg", 1.1f), P("nature-flower_yellowA", 0.7f), P("food-carrot", 1.2f), P("nature-plant_bushLarge", 1.3f),
                                   P("nature-flower_purpleA", 0.7f), P("nature-tree_oak", 4.5f), P("food-egg", 0.9f), P("nature-flower_redA", 0.7f), P("nature-mushroom_redGroup", 0.6f) };
                case Fest.Valentine:
                    return new[] { P("nature-tree_detailed", 4f), P("food-cupcake", 1.1f), P("nature-flower_redA", 0.7f), P("food-lollypop", 1.6f), P("nature-plant_bush", 1f),
                                   P("food-donut-sprinkles", 0.8f), P("nature-tree_fat", 3.8f), P("food-cake", 1f), P("nature-flower_purpleA", 0.7f), P("food-cookie", 0.6f) };
                case Fest.LunarNewYear:
                    return new[] { P("nature-crops_bambooStageB", 3.4f), P("holiday-lantern", 1.4f), P("food-dim-sum", 0.8f), P("nature-tree_plateau", 3.6f), P("holiday-lantern-hanging", 1.4f),
                                   P("nature-rock_largeA", 1.2f), P("food-rice-ball", 0.7f), P("nature-crops_bambooStageB", 3f), P("nature-pot_large", 1f), P("nature-tree_blocks", 3.4f) };
                case Fest.Summer:
                    return new[] { P("nature-tree_palmTall", 5f), P("food-watermelon", 0.9f), P("nature-tree_palmBend", 4.2f), P("nature-rock_largeC", 1f), P("food-ice-cream", 1.3f),
                                   P("nature-tree_palm", 4.4f), P("food-coconut", 0.6f), P("nature-tent_smallOpen", 1.6f), P("food-popsicle", 1.1f), P("nature-plant_bushLarge", 1.2f) };
            }
            if (Neon) return null;
            switch (place)
            {
                case 0: return new[] { P("nature-tree_oak", 4.2f), P("nature-statue_column", 2.2f), P("nature-plant_bush", 1f), P("nature-tree_default", 3.8f), P("nature-rock_largeA", 1f), P("nature-flower_yellowA", 0.6f), P("nature-grass_large", 0.5f), P("nature-tree_fat", 3.6f), P("nature-pot_large", 0.9f) };
                case 1: return new[] { P("nature-tree_pineRoundA", 4.2f), P("nature-tree_pineTallA", 5f), P("nature-rock_tallA", 1.6f), P("nature-tree_default_fall", 3.8f), P("nature-lily_large", 0.3f), P("nature-tree_pineSmallA", 2.2f), P("nature-plant_bush", 0.9f), P("nature-crops_bambooStageB", 3f) };
                case 2: return new[] { P("nature-tree_detailed", 4.2f), P("nature-plant_bushLarge", 1.2f), P("nature-flower_redA", 0.6f), P("nature-tree_oak", 4.4f), P("nature-fence_simple", 0.9f), P("nature-flower_purpleA", 0.6f), P("nature-tree_tall", 4.8f), P("nature-plant_bushDetailed", 1f) };
                case 3: return new[] { P("nature-tree_palmTall", 5f), P("nature-cactus_tall", 2.2f), P("nature-rock_largeC", 1.1f), P("nature-tree_palm", 4.2f), P("nature-statue_obelisk", 3f), P("nature-cactus_short", 1f), P("nature-rock_smallA", 0.5f), P("nature-tree_palmBend", 4f) };
                case 4: return new[] { P("nature-tree_oak", 4.5f), P("nature-plant_bushDetailed", 1.1f), P("nature-fence_planks", 0.9f), P("nature-tree_tall", 5f), P("nature-flower_purpleA", 0.6f), P("nature-plant_bushLarge", 1.2f), P("nature-tree_default", 4f), P("nature-stump_round", 0.5f) };
                case 5: return new[] { P("nature-tree_default", 4f), P("nature-plant_bush", 1f), P("nature-tree_tall", 4.8f), P("nature-flower_yellowA", 0.6f), P("nature-tree_fat", 3.8f), P("nature-plant_bushLarge", 1.2f), P("nature-log", 0.5f), P("nature-tree_detailed", 4.2f) };
                case 6: return new[] { P("nature-tree_palmBend", 4.4f), P("nature-plant_bushLarge", 1.3f), P("nature-tree_palm", 4.6f), P("nature-flower_redA", 0.7f), P("nature-tree_palmTall", 5.2f), P("nature-rock_largeA", 1f), P("nature-plant_bushDetailed", 1.1f) };
                case 7: return new[] { P("nature-tree_palmTall", 5f), P("nature-tree_default", 4f), P("nature-rock_largeC", 1f), P("nature-plant_bush", 1f), P("nature-tree_fat", 3.6f), P("nature-flower_yellowA", 0.6f), P("nature-tree_palm", 4.2f) };
                case 8: return new[] { P("nature-tree_tall", 5f), P("nature-pot_large", 1f), P("nature-plant_bush", 1f), P("nature-tree_cone", 4.6f), P("nature-flower_redA", 0.6f), P("nature-tree_tall", 4.6f), P("nature-plant_bushDetailed", 1f) };
                default: return new[] { P("nature-tree_pineRoundA", 4.4f), P("nature-tree_plateau", 3.8f), P("nature-rock_tallA", 1.8f), P("nature-crops_bambooStageB", 3.2f), P("nature-tree_pineTallA", 5f), P("nature-rock_largeA", 1.1f), P("nature-plant_bush", 1f) };
            }
        }

        void AddProp(string name, Vector3 at, float height, float yaw)
        {
            var m = Model3D.Get(name);
            if (m == null) return;
            float sc = height / Mathf.Max(0.05f, m.Height);
            var root = Matrix4x4.TRS(at - V3(0, m.min.y * sc, 0), E(0, yaw, 0), V3(sc, sc, sc));
            var tint = th.night && !Neon ? new Color(0.92f, 0.95f, 1.05f) : Color.white;
            var mat = new Mat(0.2f, 0.15f, 0.12f, 0.2f);
            if (Sways(name) && Save.Quality > 0)
            {
                // plants sway in the wind: still at the foot, most at the top
                scene.swayY = new Vector2(m.min.y + m.Height * 0.15f, m.max.y);
                mat = mat.Special(Mathf.Clamp(0.35f + height * 0.08f, 0.35f, 0.8f));
            }
            m.AddTo(scene, root, null, tint, mat);
        }

        void Props(int place)
        {
            var defs = PropsFor(place);
            if (defs == null) { NeonProps(); return; }
            var rnd = new System.Random(place * 31 + th.id.Length * 7);
            int k = 0;
            // two rows at each side of the stage
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 6; i++, k++)
                {
                    var d = defs[(k * 5 + i) % defs.Length];
                    float x = side * (12f + i * 2.4f + (float)rnd.NextDouble() * 0.8f);
                    float z = -1.2f + (i % 2) * 2.6f + (float)rnd.NextDouble() * 1.2f;
                    AddProp(d.model, V3(x, 0f, z), d.height * (0.85f + (float)rnd.NextDouble() * 0.3f), (float)rnd.NextDouble() * 360f);
                }
            // a few behind the stage, between it and the landmark
            for (int i = 0; i < 7; i++)
            {
                var d = defs[(i * 3 + 1) % defs.Length];
                float x = -10f + i * 3.3f + (float)rnd.NextDouble() * 1.4f;
                AddProp(d.model, V3(x, 0f, 6.5f + (float)rnd.NextDouble() * 2.5f), d.height * (0.8f + (float)rnd.NextDouble() * 0.3f), (float)rnd.NextDouble() * 360f);
            }
            // little things at the front corners
            for (int side = -1; side <= 1; side += 2)
            {
                var d = defs[(side + 3) % defs.Length];
                AddProp(d.model, V3(side * 11.6f, 0f, -3.6f), Mathf.Min(d.height, 1.2f), side * 30f);
            }
        }

        void NeonProps()
        {
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 5; i++)
                {
                    var at = V3(side * (12.5f + i * 2.9f), 0f, -1f + (i % 2) * 2.5f);
                    var c = th.balloons[i % 4];
                    scene.Add(Prims.Pyramid, M(at + V3(0, 1.2f, 0), V3(0.65f, 1.2f, 0.65f)), new Color(0.05f, 0.04f, 0.1f), new Mat(0.9f, 1.2f, 1.2f, 0f, 0f, 0f));
                    scene.Add(Prims.Cube, M(at + V3(0, 0.02f, 0), V3(0.7f, 0.02f, 0.7f)), c, MatGlow(0.7f));
                    scene.Add(Prims.Sphere, M(at + V3(0, 2.55f, 0), V3(0.1f, 0.1f, 0.1f)), c, MatGlow(1.1f));
                }
        }

        // ------------------------------------------------------------------ fruit bonus (food kit)
        static readonly string[] Fruits = { "food-cherries", "food-apple", "food-grapes", "food-strawberry", "food-pineapple", "food-watermelon" };

        bool DrawFruit(Drop d, Vector3 p)
        {
            var m = Model3D.Get(Fruits[Mathf.Clamp(d.fruit, 0, Fruits.Length - 1)]);
            if (m == null) return false;
            float sc = 0.62f / Mathf.Max(0.05f, Mathf.Max(m.Height, (m.max - m.min).x));
            var root = Matrix4x4.TRS(p - V3(0, (m.min.y + m.Height * 0.5f) * sc, 0), E(0, T * 110f, 0), V3(sc, sc, sc));
            m.AddTo(dyn, root, null, Color.white, new Mat(0.6f, 0.7f, 0.3f, 0.2f));
            return true;
        }
    }
}
