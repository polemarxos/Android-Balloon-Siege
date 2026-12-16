using System.Globalization;
using System.Text;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>
    /// 0.4.0 additions on the game side: difficulty and shop upgrades going into the game, the new events
    /// (wind, boss attacks, bonuses, springs, combos), the power-up timers on the HUD, co-op pointers and
    /// the extra snapshot data for the joined phone.
    /// </summary>
    public partial class Game
    {
        int partnerUp;                 // the mate's shop upgrades (host)
        int hostDifficulty = 1;        // joined phone: the host's difficulty

        /// <summary>Difficulty and upgrades go into a new game before it starts.</summary>
        void SetupSim(Sim s, bool online)
        {
            s.difficulty = mode == Mode.Guest ? hostDifficulty : Save.Difficulty;
            s.up[0] = mode == Mode.Guest ? 0 : Upg.Bits();
            s.up[1] = online && mode != Mode.Guest ? partnerUp : 0;
            if (mode == Mode.Guest) { s.up[1] = Upg.Bits(); }
        }

        static string DiffName(int d) => d == 0 ? "Easy" : d == 1 ? "Normal" : "Arcade";

        void MusicTick()
        {
            if (shots) { Sfx.I.Music(""); return; }
            if (screen != Scr.Play || sim == null) { Sfx.I.Music("menu"); return; }
            if (sim.over) { Sfx.I.Music(""); return; }
            if (sim.cleared) { Sfx.I.Music(sim.stage >= Stages.Count ? "ending" : "", 1f); return; }
            string track = sim.boss ? "boss" : "level" + (Stages.Place(sim.stage) % 5 + 1);
            bool hurry = sim.timeLeft <= 10f && sim.timeLeft > 0f && sim.freezeT <= 0f;
            float pitch = slowmo > 0f ? 0.85f : hurry ? 1.12f : 1f;
            Sfx.I.Music(track, pitch, paused ? 0.4f : 1f);
        }

        float GoldMul => screen == Scr.Play && sim != null && sim.difficulty == 2 ? 2f : 1f;

        // ------------------------------------------------------------------ the new events
        void OnEventMore(Ev e, Vector2 pos)
        {
            bool mine = e.o == me;
            switch (e.type)
            {
                case Ev.Wind:
                    if (e.o == 0) { Sfx.I.Play("wind", 0.7f); Popup(new Vector2(-e.a * 6f, 7.4f), e.a > 0 ? "WIND  >>>" : "<<<  WIND", Color.white, 1.4f); }
                    break;
                case Ev.BossAttack:
                    switch (e.a)
                    {
                        case 0: Sfx.I.Play("boss", 0.9f, 0.7f); Burst(pos, Color.white, 12, 5); break;
                        case 1: Sfx.I.Play("spit", 0.9f); Burst(pos, th.Balloon(0, Kind.Normal), 8); break;
                        case 2: Sfx.I.Play("wind", 1f, 0.8f); Toast(sim.bossName + " blows!", 1.2f); break;
                    }
                    break;
                case Ev.Bonus:
                    if (e.a == 1) { Popup(pos + new Vector2(0, 0.5f), "TOP POP!", new Color(1f, 0.9f, 0.4f), 0.9f); Sfx.I.Play("select", 0.5f, 1.3f); }
                    else if (e.a == 2) { Toast("Perfect aim! +2,000", 2.2f); Sfx.I.Play("award", 0.9f); }
                    break;
                case Ev.Spring:
                    Sfx.I.Play("boing", 0.8f);
                    Burst(new Vector2(e.x, 0.2f), new Color(1f, 0.9f, 0.6f), 8, 5);
                    springKick[Mathf.Clamp(sim.SpringAt(e.x), 0, 7)] = 0.35f;
                    break;
                case Ev.Combo:
                    Popup(pos, Weapon.Name(e.a).ToUpper() + " + " + Weapon.Name(e.o).ToUpper(), th.accent, 1.6f);
                    Sfx.I.Play("powerup", 0.9f, 1.1f);
                    break;
                case Ev.Second:
                    Sfx.I.Play("shield", 1f, 0.8f); Burst(pos, new Color(1f, 0.5f, 0.6f), 18, 3); Shake(0.12f);
                    Popup(pos + new Vector2(0, 0.8f), "SECOND CHANCE", new Color(1f, 0.6f, 0.7f), 1.4f);
                    break;
                case Ev.Split:
                    Sfx.I.Play("boss", 1f, 1.2f); Shake(0.25f); Burst(pos, th.Balloon(3, Kind.Boss), 30, 5);
                    Toast(sim.bossName + " splits in two!", 2f);
                    break;
            }
        }
        readonly float[] springKick = new float[8];

        // ------------------------------------------------------------------ HUD: power-up timers, chain bar, co-op pointer
        void HudMore(Sim s)
        {
            float top = HudH + safeTop + 14f;
            float x = safeL + 30f;
            var p = s.pl[me];
            void Chip(string label, float k, Color c)
            {
                float w = TextW(label, Head, 24) + 44f;
                var r = new Rect(x, top, w, 52);
                bool blink = k < 0.25f && Mathf.Repeat(Time.time * 4f, 1f) < 0.4f;
                Card(r, A(Ink, 0.72f), 26, 3);
                Box(new Rect(r.x + 10, r.yMax - 12, (w - 20) * Mathf.Clamp01(k), 6), A(c, blink ? 0.4f : 0.95f), 3);
                Txt(new Rect(r.x, r.y - 4, w, 46), label, 24, blink ? A(c, 0.6f) : c, TextAnchor.MiddleCenter, Head);
                x += w + 12f;
            }
            if (s.freezeT > 0f) Chip("FREEZE " + Mathf.CeilToInt(s.freezeT), s.freezeT / 5f, new Color(0.7f, 0.92f, 1f));
            if (s.slowT > 0f) Chip("SLOW " + Mathf.CeilToInt(s.slowT), s.slowT / 8f, new Color(0.85f, 0.75f, 1f));
            if (p.magnetT > 0f) Chip("MAGNET " + Mathf.CeilToInt(p.magnetT), p.magnetT / 10f, new Color(1f, 0.55f, 0.55f));
            if (p.comboT > 0f) Chip("COMBO " + Mathf.CeilToInt(p.comboT), p.comboT / 8f, th.accent);
            if (p.second) Chip("2ND CHANCE", 1f, new Color(1f, 0.6f, 0.7f));

            // the chain bar: keep popping before it runs out
            if (s.chain >= 2 && chainShow > 0f)
            {
                float w = 300f, cx = VW * 0.5f;
                var r = new Rect(cx - w * 0.5f, top, w, 52);
                Card(r, A(Ink, 0.72f), 26, 3);
                float k = Mathf.Clamp01(chainShow / Sim.ChainWindow);
                var c = Color.Lerp(new Color(1f, 0.85f, 0.35f), new Color(1f, 0.4f, 0.5f), Mathf.Clamp01((s.chain - 2) / 8f));
                Box(new Rect(r.x + 10, r.yMax - 12, (w - 20) * k, 6), c, 3);
                Txt(new Rect(r.x, r.y - 4, w, 46), "CHAIN x" + s.chain + "  ·  " + s.ChainMult.ToString("0.##", CultureInfo.InvariantCulture) + "x", 24, c, TextAnchor.MiddleCenter, Head);
            }

            // co-op: point to a mate who needs help
            if (s.players > 1)
            {
                var o = s.pl[1 - me];
                if (o.downT > 0f && !p.Down)
                {
                    var g = WorldToGui(new Vector2(o.x, o.y + 2.3f + Mathf.Sin(Time.time * 6f) * 0.15f));
                    TxtO(new Rect(g.x - 200, g.y - 50, 400, 80), "HELP! " + Mathf.CeilToInt(o.downT), 48, new Color(1f, 0.6f, 0.65f), Ink, TextAnchor.MiddleCenter, Head);
                    var me3 = WorldToGui(new Vector2(p.x, p.y + 2.4f));
                    var d = (g - me3);
                    if (d.magnitude > 160f)
                    {
                        var dir = d.normalized;
                        var at = me3 + dir * 90f;
                        float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                        var m = GUI.matrix;
                        GUIUtility.RotateAroundPivot(ang, at * gs);
                        TxtO(new Rect(at.x - 50, at.y - 50, 100, 100), ">", 84, new Color(1f, 0.6f, 0.65f), Ink, TextAnchor.MiddleCenter, Head);
                        GUI.matrix = m;
                    }
                }
            }
        }
        float chainShow;

        // ------------------------------------------------------------------ shop: upgrades page
        void DrawUpgrades(float top, float x0, float w)
        {
            int cols = 3;
            float cw = (w - (cols - 1) * 20f) / cols, ch = 250f;
            scrollMax = Mathf.Max(0f, Mathf.Ceil(Upg.All.Length / (float)cols) * (ch + 20f) - (VH - top - safeBot - 20f));
            for (int i = 0; i < Upg.All.Length; i++)
            {
                var u = Upg.All[i];
                float x = x0 + (i % cols) * (cw + 20f), y = top + (i / cols) * (ch + 20f) - scroll;
                if (y + ch < top - 10f || y > VH) continue;
                var r = new Rect(x, y, cw, ch);
                Card(r, Panel, Rad(80));
                if (u.On) Frame(r, Main, 5f, Rad(80));
                var tc = Lum(Panel) > 0.55f ? th.text : Color.white;
                // a badge with a symbol for the upgrade
                var br = new Rect(r.x + 24, r.y + 24, 92, 92);
                Tex(br, circleTex, u.On ? Main : A(th.dim, 0.5f));
                string sym = u.bit switch { Upgrade.HeadStart => "2x", Upgrade.LongPower => "+50%", Upgrade.Lucky => "?", Upgrade.ShieldStart => "S", _ => "+1" };
                Txt(br, sym, Fit(sym, Head, 40, 80), TextOn(u.On ? Main : th.dim), TextAnchor.MiddleCenter, Head);
                Txt(new Rect(r.x + 136, r.y + 22, r.width - 156, 52), u.name, Fit(u.name, Head, 38, r.width - 156), tc, TextAnchor.MiddleLeft, Head);
                Txt(new Rect(r.x + 136, r.y + 74, r.width - 156, 100), u.desc, 29, tc, TextAnchor.UpperLeft, Body, true);
                if (!u.Owned) Price(new Rect(r.x + 16, r.y + 182, r.width - 32, 52), u.price, tc);
                else
                {
                    string sub = u.On ? "ON  ·  tap to switch off" : "OFF  ·  tap to switch on";
                    Txt(new Rect(r.x + 16, r.y + 182, r.width - 32, 52), sub, Fit(sub, Head, 30, r.width - 32), u.On ? Main : A(tc, 0.75f), TextAnchor.MiddleCenter, Head);
                }
                if (y >= top - 20f && Clicked(r))
                {
                    if (u.Owned) { Save.SetUpOn(u.id, !Save.UpOn(u.id)); Save.Flush(); SendLook(); }
                    else if (Save.Gold >= u.price) { Save.Gold -= u.price; Save.Own(u.id); Save.SetUpOn(u.id, true); Save.Flush(); Sfx.I.Play("coin"); Note("Bought: " + u.name); SendLook(); }
                    else Note("You need " + (u.price - Save.Gold).ToString("N0") + " more gold.");
                }
            }
        }

        // ------------------------------------------------------------------ online: the extra snapshot part
        void HostSendMore(StringBuilder sb)
        {
            sb.Append('|').Append(F(sim.wind)).Append(',').Append(F(sim.chainT)).Append(',').Append(F(sim.gustT)).Append(',').Append(sim.gustDir).Append(',').Append(sim.difficulty).Append(';');
            for (int i = 0; i < 2; i++)
            {
                var p = sim.pl[i];
                sb.Append(p.weapon2).Append(',').Append(F(p.comboT)).Append(',').Append(F(p.magnetT)).Append(',').Append(p.second ? 1 : 0).Append(',').Append(F(p.vy)).Append(';');
            }
            bool any = false;
            foreach (var b in sim.blocks) if (b.moveAxis != 0) { any = true; break; }
            if (any) for (int i = 0; i < sim.blocks.Count; i++) { if (i > 0) sb.Append(':'); sb.Append(F(sim.blocks[i].c.x)).Append(',').Append(F(sim.blocks[i].c.y)); }
            sb.Append(';');
            for (int i = 0; i < sim.balloons.Count; i++)
            {
                var b = sim.balloons[i];
                if (i > 0) sb.Append(':');
                if (b.kind == Kind.Boss) sb.Append(F(b.br)).Append(',').Append(F(b.puff)).Append(',').Append(b.bossType);
            }
        }

        void ApplySnapshotMore(string part)
        {
            var g = part.Split(';');
            if (g.Length < 5) return;
            var a = g[0].Split(',');
            sim.wind = Pf(a[0]); sim.chainT = Pf(a[1]); sim.gustT = Pf(a[2]); sim.gustDir = int.Parse(a[3]);
            chainShow = sim.chainT;
            for (int i = 0; i < 2; i++)
            {
                var f = g[1 + i].Split(',');
                var p = sim.pl[i];
                p.weapon2 = int.Parse(f[0]); p.comboT = Pf(f[1]); p.magnetT = Pf(f[2]); p.second = f[3] == "1"; p.vy = Pf(f[4]);
            }
            if (g[3].Length > 0)
            {
                var bs = g[3].Split(':');
                for (int i = 0; i < bs.Length && i < sim.blocks.Count; i++) { var f = bs[i].Split(','); sim.blocks[i].c = new Vector2(Pf(f[0]), Pf(f[1])); }
            }
            var bb = g[4].Split(':');
            for (int i = 0; i < bb.Length && i < sim.balloons.Count; i++)
            {
                if (bb[i].Length == 0) continue;
                var f = bb[i].Split(',');
                var b = sim.balloons[i];
                b.br = Pf(f[0]); b.puff = Pf(f[1]); b.bossType = int.Parse(f[2]);
            }
        }
    }
}
