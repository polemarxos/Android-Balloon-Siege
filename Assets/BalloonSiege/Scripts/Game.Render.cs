using UnityEngine;

namespace BalloonSiege
{
    /// <summary>Draws the field: sky, landmark, ground, blocks, ladders, items, harpoons, balloons, players, particles.</summary>
    public partial class Game
    {
        static Vector2 V(float x, float y) => new Vector2(x, y);
        float T => Time.time;

        void RenderWorld(Sim s)
        {
            int place = Stages.Place(s.stage);
            Backdrop(place);
            Landmark(place);
            Deco();
            // keep clouds and scenery inside the field
            for (int k = -1; k <= 1; k += 2) draw.Rect(V(k * (Sim.HalfW + 20f), 5f), V(20f, 40f), th.bg);
            Ground();
            foreach (var l in s.ladders) DrawLadder(l);
            for (int i = 0; i < s.blocks.Count; i++) DrawBlock(s.blocks[i]);
            foreach (var d in s.drops) DrawDrop(d);
            foreach (var sh in s.shots) DrawShot(sh);
            foreach (var b in s.balloons) DrawBalloon(b, s);
            for (int i = 0; i < 2; i++) if (s.pl[i].active) DrawPlayer(i, s.pl[i], s);
            DrawParticles();
            if (s.freezeT > 0f) draw.Rect(V(0, (FieldTop + FieldBottom) * 0.5f), V(Sim.HalfW, (FieldTop - FieldBottom) * 0.5f), new Color(0.6f, 0.85f, 1f, 0.16f + 0.05f * Mathf.Sin(T * 6f)));
            else if (s.slowT > 0f) draw.Rect(V(0, (FieldTop + FieldBottom) * 0.5f), V(Sim.HalfW, (FieldTop - FieldBottom) * 0.5f), new Color(0.8f, 0.6f, 1f, 0.08f));
            // field frame
            Color frame = th.style == Theme.Neon ? th.groundTop : th.outline;
            float fy = (FieldTop + FieldBottom) * 0.5f, fh = (FieldTop - FieldBottom) * 0.5f;
            if (th.style == Theme.Neon)
            {
                draw.Shape(V(0, fy), V(Sim.HalfW + 0.04f, fh + 0.04f), new Color(0, 0, 0, 0), Draw.SRect, 0.1f, 0.05f, 0.4f, Pat.None, 0.3f, frame);
            }
            else
            {
                draw.Shape(V(0, fy), V(Sim.HalfW + 0.12f, fh + 0.12f), new Color(0, 0, 0, 0), Draw.SRect, th.style == Theme.Pixel ? 0f : 0.3f, 0.14f, 0f, Pat.None, 0.3f, frame);
            }
        }

        // ------------------------------------------------------------------ sky and backdrop
        void Backdrop(int place)
        {
            float top = FieldTop, mid = top * 0.5f;
            draw.Grad(V(0, mid), V(Sim.HalfW, top * 0.5f), th.Sky(true, place), th.Sky(false, place));
            bool night = th.night;
            // stars
            if (night)
            {
                for (int i = 0; i < 40; i++)
                {
                    float x = -9.6f + (i * 7.31f) % 19.2f, y = 4.5f + (i * 3.17f) % 6f;
                    float tw = 0.5f + 0.5f * Mathf.Sin(T * (1.3f + i % 5) + i);
                    draw.Shape(V(x, y), V(0.05f, 0.05f), new Color(1, 1, 1, 0.35f + 0.5f * tw), th.style == Theme.Pixel ? Draw.SRect : Draw.SStar);
                }
            }
            // sun or moon
            var sp = V(place % 2 == 0 ? -6.5f : 6.8f, 8.3f - (place % 5) * 0.5f);
            if (th.style == Theme.Neon)
            {
                // a striped retro sun on the horizon
                var c = th.sun;
                draw.Shape(V(0f, 2.4f), V(3.4f, 3.4f), A(c, 0.9f), Draw.SRect, 3.4f, 0f, 0.6f, Pat.Rows, 0.55f, A(th.skyBot, 1f));
            }
            else if (th.style == Theme.Pixel)
            {
                draw.Rect(sp, V(0.7f, 0.7f), th.sun);
                draw.Rect(sp + V(-0.2f, 0.2f), V(0.25f, 0.25f), Color.Lerp(th.sun, Color.white, 0.6f));
            }
            else
            {
                draw.Soft(sp, V(2.2f, 2.2f), A(th.sun, 0.35f));
                draw.Circle(sp, 0.85f, th.sun);
                if (night) draw.Circle(sp + V(0.35f, 0.2f), 0.7f, th.Sky(true, place));
            }
            // clouds
            if (th.style != Theme.Neon)
            {
                for (int i = 0; i < 4; i++)
                {
                    float x = Mathf.Repeat(-10f + i * 6.1f + T * (0.15f + i * 0.05f), 24f) - 12f;
                    float y = 9.2f - (i % 3) * 0.9f;
                    var c = A(th.cloud, night ? 0.45f : 0.95f);
                    if (th.style == Theme.Pixel)
                    {
                        draw.Rect(V(x, y), V(0.9f, 0.22f), c);
                        draw.Rect(V(x + 0.3f, y + 0.25f), V(0.5f, 0.2f), c);
                    }
                    else
                    {
                        draw.Shape(V(x, y), V(1.2f, 0.32f), c, Draw.SRect, 0.32f);
                        draw.Circle(V(x - 0.3f, y + 0.25f), 0.45f, c);
                        draw.Circle(V(x + 0.4f, y + 0.18f), 0.36f, c);
                    }
                }
            }
            else
            {
                // horizon lines
                for (int i = 0; i < 6; i++)
                {
                    float y = 0.25f + i * i * 0.18f;
                    draw.Rect(V(0, y), V(Sim.HalfW, 0.018f), A(th.far, 0.25f));
                }
            }
        }

        // ------------------------------------------------------------------ landmarks (one per place)
        /// <summary>One piece of the landmark in the theme's style.</summary>
        void L(Vector2 c, Vector2 h, int shape = Draw.SRect, float radius = 0f, float rot = 0f, bool detail = false)
        {
            switch (th.style)
            {
                case Theme.Neon:
                    draw.Shape(c, h, detail ? A(th.farEdge, 0.5f) : A(th.far, 0.07f), shape, radius, detail ? 0f : 0.04f, detail ? 0f : 0.18f, Pat.None, 0.3f, th.farEdge, rot);
                    break;
                case Theme.Pixel:
                    draw.Shape(c, h, detail ? th.farEdge : th.far, shape, 0f, rot: rot);
                    break;
                default:
                    if (detail) draw.Shape(c, h, A(th.farEdge, 0.55f), shape, radius, rot: rot);
                    else draw.Shape(c, h, th.far, shape, radius, 0.05f, 0f, Pat.None, 0.3f, A(th.farEdge, 0.8f), rot);
                    break;
            }
        }

        void Landmark(int place)
        {
            switch (place)
            {
                case 0: // Athens: the Acropolis hill and the Parthenon
                    L(V(3.5f, 0f), V(6.5f, 1.6f), Draw.SEllipse);
                    L(V(3.5f, 1.75f), V(3.3f, 0.2f));
                    L(V(3.5f, 2.05f), V(3.1f, 0.12f));
                    for (int i = 0; i < 8; i++) L(V(0.75f + i * 0.79f, 2.95f), V(0.17f, 0.8f), Draw.SRect, 0.05f);
                    L(V(3.5f, 3.9f), V(3.1f, 0.18f));
                    L(V(3.5f, 4.45f), V(3.1f, 0.38f), Draw.STri);
                    break;
                case 1: // Mt Fuji and a pagoda
                    L(V(2.5f, 2.6f), V(7.5f, 2.6f), Draw.STri);
                    if (th.style == Theme.Neon) L(V(2.5f, 4.45f), V(2.35f, 0.8f), Draw.STri, 0f, 0f, true);
                    else draw.Shape(V(2.5f, 4.45f), V(2.35f, 0.8f), Color.Lerp(th.far, Color.white, 0.85f), Draw.STri);
                    for (int i = 0; i < 4; i++)
                    {
                        float y = 0.6f + i * 1.0f;
                        L(V(-6.5f, y), V(0.55f - i * 0.08f, 0.4f));
                        L(V(-6.5f, y + 0.45f), V(1.15f - i * 0.12f, 0.18f), Draw.STri);
                    }
                    L(V(-6.5f, 4.75f), V(0.05f, 0.4f));
                    break;
                case 2: // Paris: the Eiffel Tower
                {
                    float x = 3.8f;
                    L(V(x - 1.15f, 1.6f), V(0.18f, 1.75f), Draw.SRect, 0f, -18f);
                    L(V(x + 1.15f, 1.6f), V(0.18f, 1.75f), Draw.SRect, 0f, 18f);
                    if (th.style == Theme.Neon) L(V(x, 1.05f), V(1.1f, 0.5f), Draw.SEllipse, 0f, 0f, true);
                    else draw.Shape(V(x, 0.95f), V(0.95f, 0.75f), th.Sky(false, place), Draw.SEllipse);
                    L(V(x, 3.25f), V(1.05f, 0.12f));
                    L(V(x - 0.4f, 4.9f), V(0.13f, 1.7f), Draw.SRect, 0f, -6f);
                    L(V(x + 0.4f, 4.9f), V(0.13f, 1.7f), Draw.SRect, 0f, 6f);
                    L(V(x, 6.6f), V(0.42f, 0.1f));
                    L(V(x, 7.4f), V(0.16f, 0.85f), Draw.STri);
                    L(V(-5f, 0.9f), V(3.5f, 0.9f));
                    for (int i = 0; i < 6; i++) L(V(-7.6f + i * 1.05f, 1.1f), V(0.18f, 0.25f), Draw.SRect, 0f, 0f, true);
                    break;
                }
                case 3: // Giza: the pyramids
                    L(V(-1f, 2.3f), V(4.2f, 2.3f), Draw.STri);
                    L(V(5f, 1.7f), V(3.1f, 1.7f), Draw.STri);
                    L(V(-7f, 1.1f), V(2.0f, 1.1f), Draw.STri);
                    for (int i = 1; i < 5; i++) L(V(-1f, i * 0.9f), V(4.2f * (1f - i * 0.9f / 4.6f), 0.025f), Draw.SRect, 0f, 0f, true);
                    break;
                case 4: // London: Big Ben and Westminster
                {
                    float x = -4.5f;
                    L(V(x, 3.0f), V(0.85f, 3.0f));
                    L(V(x, 6.4f), V(0.95f, 0.45f));
                    L(V(x, 6.4f), V(0.55f, 0.55f), Draw.SRect, 0.55f, 0f, true);
                    L(V(x, 7.6f), V(0.9f, 0.85f), Draw.STri);
                    L(V(x, 8.6f), V(0.06f, 0.35f));
                    L(V(2.5f, 1.4f), V(6.2f, 1.4f));
                    for (int i = 0; i < 9; i++) L(V(-3.2f + i * 1.4f, 3.0f), V(0.22f, 0.35f), Draw.STri);
                    for (int i = 0; i < 12; i++) L(V(-3.4f + i * 1.05f, 1.6f), V(0.15f, 0.4f), Draw.SRect, 0.1f, 0f, true);
                    break;
                }
                case 5: // New York: a skyline
                {
                    float[] hs = { 2.4f, 3.6f, 2.0f, 5.0f, 3.1f, 6.6f, 2.8f, 4.2f, 3.4f, 2.2f, 4.8f, 2.6f };
                    for (int i = 0; i < hs.Length; i++)
                    {
                        float x = -9.2f + i * 1.65f, h = hs[i];
                        L(V(x, h * 0.5f), V(0.7f, h * 0.5f));
                        for (int k = 0; k < (int)(h / 0.8f); k++) L(V(x, 0.45f + k * 0.8f), V(0.45f, 0.12f), Draw.SRect, 0f, 0f, true);
                    }
                    L(V(-9.2f + 5 * 1.65f, 7.3f), V(0.35f, 0.7f), Draw.STri);
                    L(V(-9.2f + 5 * 1.65f, 8.3f), V(0.05f, 0.5f));
                    break;
                }
                case 6: // Rio: Sugarloaf mountains and a cable car
                    L(V(4.8f, 0f), V(2.6f, 5.2f), Draw.SEllipse);
                    L(V(-1.2f, 0f), V(2.2f, 3.4f), Draw.SEllipse);
                    L(V(-7f, 0f), V(3.2f, 2.0f), Draw.SEllipse);
                    draw.Line(V(-0.2f, 3.3f), V(4.2f, 5.0f), 0.04f, A(th.farEdge, 0.8f));
                    L(V(1.9f, 3.9f), V(0.3f, 0.22f), Draw.SRect, 0.06f, 0f, true);
                    break;
                case 7: // Sydney: the Opera House and the bridge
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float x = -6.5f + i * 1.1f, h = 2.4f - Mathf.Abs(i - 1.5f) * 0.4f;
                        L(V(x, 0.8f + h * 0.5f), V(0.9f, h * 0.5f), Draw.STri, 0f, -18f);
                    }
                    L(V(-4.3f, 0.45f), V(3.6f, 0.45f));
                    // bridge arch
                    for (int k = 0; k <= 16; k++)
                    {
                        float a = Mathf.PI * k / 16f;
                        var pnt = V(4.8f - Mathf.Cos(a) * 4.2f, 0.6f + Mathf.Sin(a) * 3.0f);
                        L(pnt, V(0.16f, 0.16f), Draw.SRect, 0.04f);
                    }
                    L(V(4.8f, 1.8f), V(4.9f, 0.1f));
                    L(V(0.4f, 1.6f), V(0.3f, 1.6f));
                    L(V(9.2f, 1.6f), V(0.3f, 1.6f));
                    break;
                }
                case 8: // Venice: the bell tower, houses and the canal
                    L(V(5.5f, 3.5f), V(0.7f, 3.5f));
                    L(V(5.5f, 7.4f), V(0.75f, 0.45f));
                    L(V(5.5f, 8.4f), V(0.7f, 0.6f), Draw.STri);
                    for (int i = 0; i < 6; i++)
                    {
                        float x = -8.6f + i * 1.9f, h = 2.2f + (i % 3) * 0.6f;
                        L(V(x, h * 0.5f), V(0.9f, h * 0.5f));
                        L(V(x - 0.35f, h - 0.6f), V(0.18f, 0.3f), Draw.SRect, 0.18f, 0f, true);
                        L(V(x + 0.35f, h - 0.6f), V(0.18f, 0.3f), Draw.SRect, 0.18f, 0f, true);
                    }
                    L(V(-2f, 0.25f), V(1.5f, 0.12f), Draw.SEllipse, 0f, 0f, true);
                    break;
                case 9: // the Great Wall over the hills
                    L(V(-4f, 0f), V(7f, 3.5f), Draw.SEllipse);
                    L(V(6f, 0f), V(5f, 2.6f), Draw.SEllipse);
                    for (int k = 0; k < 22; k++)
                    {
                        float x = -10f + k * 0.95f;
                        float y = HillY(x);
                        L(V(x, y + 0.25f), V(0.5f, 0.25f));
                        if (k % 2 == 0) L(V(x, y + 0.6f), V(0.18f, 0.12f));
                        if (k % 7 == 3) { L(V(x, y + 0.8f), V(0.45f, 0.55f)); L(V(x, y + 1.5f), V(0.6f, 0.2f), Draw.STri); }
                    }
                    break;
            }
        }

        static float HillY(float x)
        {
            float a = 1f - Mathf.Pow((x + 4f) / 7f, 2f);
            float b = 1f - Mathf.Pow((x - 6f) / 5f, 2f);
            float y1 = a > 0f ? 3.5f * Mathf.Sqrt(a) : 0f;
            float y2 = b > 0f ? 2.6f * Mathf.Sqrt(b) : 0f;
            return Mathf.Max(y1, y2) - 0.15f;
        }

        // ------------------------------------------------------------------ event scenery
        void Deco()
        {
            switch (th.deco)
            {
                case Theme.DSnow:
                    for (int i = 0; i < 46; i++)
                    {
                        float x = Mathf.Repeat(i * 4.37f + Mathf.Sin(T * 0.7f + i) * 0.6f, 20f) - 10f;
                        float y = Sim.Ceil - Mathf.Repeat(i * 2.13f + T * (0.6f + (i % 4) * 0.2f), Sim.Ceil);
                        draw.Circle(V(x, y), 0.05f + (i % 3) * 0.025f, new Color(1, 1, 1, 0.85f));
                    }
                    break;
                case Theme.DHearts:
                    for (int i = 0; i < 12; i++)
                    {
                        float x = Mathf.Repeat(i * 3.71f, 20f) - 10f + Mathf.Sin(T + i) * 0.3f;
                        float y = Mathf.Repeat(i * 1.9f + T * 0.5f, Sim.Ceil);
                        draw.Shape(V(x, y), V(0.18f, 0.18f), A(th.accent, 0.3f), Draw.SHeart);
                    }
                    break;
                case Theme.DBats:
                    for (int i = 0; i < 5; i++)
                    {
                        float x = Mathf.Repeat(i * 5.3f + T * (0.8f + i * 0.2f), 24f) - 12f;
                        float y = 7.5f + Mathf.Sin(T * 2f + i) * 0.6f + (i % 3) * 0.7f;
                        float flap = Mathf.Sin(T * 14f + i) * 25f;
                        draw.Shape(V(x - 0.22f, y), V(0.24f, 0.07f), th.outline, Draw.SEllipse, 0f, rot: flap);
                        draw.Shape(V(x + 0.22f, y), V(0.24f, 0.07f), th.outline, Draw.SEllipse, 0f, rot: -flap);
                        draw.Circle(V(x, y), 0.1f, th.outline);
                    }
                    break;
                case Theme.DLanterns:
                    for (int i = 0; i < 7; i++)
                    {
                        float x = -9f + i * 3f;
                        float y = 9.6f + Mathf.Sin(T * 1.5f + i) * 0.12f;
                        draw.Line(V(x, Sim.Ceil), V(x, y + 0.3f), 0.03f, A(th.farEdge, 0.7f));
                        draw.Shape(V(x, y), V(0.36f, 0.3f), new Color(0.9f, 0.1f, 0.12f), Draw.SEllipse, 0f, 0f, 0.3f, Pat.Ribs, 0.2f, new Color(1f, 0.8f, 0.2f, 0.6f));
                        draw.Rect(V(x, y - 0.33f), V(0.14f, 0.05f), new Color(1f, 0.8f, 0.2f));
                    }
                    break;
                case Theme.DPetals:
                    for (int i = 0; i < 18; i++)
                    {
                        float x = Mathf.Repeat(i * 3.11f + T * 0.4f, 20f) - 10f;
                        float y = Sim.Ceil - Mathf.Repeat(i * 1.7f + T * 0.5f, Sim.Ceil);
                        draw.Shape(V(x, y), V(0.09f, 0.05f), A(i % 2 == 0 ? th.accent : Color.white, 0.8f), Draw.SEllipse, 0f, rot: T * 90f + i * 40f);
                    }
                    break;
                case Theme.DSun:
                    for (int i = 0; i < 3; i++)
                    {
                        float x = Mathf.Repeat(i * 7f + T * 0.3f, 24f) - 12f;
                        draw.Shape(V(x, 8.8f + i * 0.4f), V(0.28f, 0.06f), th.outline, Draw.SEllipse, 0f, rot: 12f * Mathf.Sin(T * 3f + i));
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ ground, blocks, ladders
        void Ground()
        {
            float h = -FieldBottom * 0.5f;
            draw.Rect(V(0, FieldBottom * 0.5f), V(Sim.HalfW, h), th.ground);
            switch (th.style)
            {
                case Theme.Pixel:
                    for (int i = 0; i < 20; i++) draw.Rect(V(-9.5f + i, FieldBottom * 0.5f), V(0.03f, h), th.groundLine);
                    draw.Rect(V(0, -0.6f), V(Sim.HalfW, 0.03f), th.groundLine);
                    draw.Rect(V(0, -0.1f), V(Sim.HalfW, 0.1f), th.groundTop);
                    break;
                case Theme.Neon:
                    for (int i = 0; i < 11; i++) draw.Line(V(-10f + i * 2f, 0f), V(-10f + (i - 5f) * 3.5f + 10f, FieldBottom), 0.025f, A(th.groundLine, 1f));
                    draw.Rect(V(0, -0.65f), V(Sim.HalfW, 0.015f), th.groundLine);
                    draw.Shape(V(0, 0f), V(Sim.HalfW, 0.03f), th.groundTop, Draw.SRect, 0f, 0f, 0.3f);
                    break;
                default:
                    draw.Shape(V(0, -0.12f), V(Sim.HalfW, 0.12f), th.groundTop, Draw.SRect, 0f, 0f, 0f, Pat.Stripes, 0.9f, A(th.ground, 1f));
                    draw.Rect(V(0, -0.25f), V(Sim.HalfW, 0.03f), th.groundLine);
                    break;
            }
        }

        void DrawBlock(Block b)
        {
            if (!b.Alive) return;
            var col = b.steel ? th.steel : th.block;
            var edge = b.steel ? th.steelEdge : th.blockEdge;
            if (b.flash > 0f) col = Color.Lerp(col, Color.white, 0.6f);
            if (!b.steel && b.hp >= 2) col = Color.Lerp(col, edge, 0.2f);
            switch (th.style)
            {
                case Theme.Pixel:
                    draw.Rect(b.c, b.h, edge);
                    draw.Shape(b.c + V(0, 0.02f), b.h - V(0.06f, 0.06f), col, Draw.SRect, 0f, 0f, 0f, Pat.Bevel, 0.08f);
                    if (!b.steel) for (float x = b.c.x - b.h.x + 0.6f; x < b.c.x + b.h.x - 0.1f; x += 0.6f) draw.Rect(V(x, b.c.y), V(0.025f, b.h.y - 0.05f), edge);
                    else for (int k = -1; k <= 1; k += 2) draw.Rect(V(b.c.x + k * (b.h.x - 0.15f), b.c.y), V(0.05f, 0.05f), edge);
                    break;
                case Theme.Neon:
                    draw.Soft(b.c, b.h * 1.4f + V(0.3f, 0.3f), A(col, 0.18f));
                    draw.Shape(b.c, b.h, A(col, 0.15f), Draw.SRect, 0.08f, 0.05f, 0.3f, Pat.None, 0.3f, col);
                    break;
                default:
                    draw.Shape(b.c + V(0, -0.07f), b.h, A(Color.black, 0.15f), Draw.SRect, 0.12f);
                    draw.Shape(b.c, b.h, col, Draw.SRect, 0.12f, 0.05f, 0f, Pat.None, 0.4f, edge, 0f, 0.8f);
                    if (b.steel) draw.Shape(b.c, b.h - V(0.04f, 0.04f), new Color(0, 0, 0, 0), Draw.SRect, 0.1f, 0.05f, 0f, Pat.None, 0.3f, edge);
                    break;
            }
            if (!b.steel && b.hp >= 2 && th.style != Theme.Neon) draw.Line(b.c + V(-0.2f, 0.12f), b.c + V(0.15f, -0.1f), 0.04f, A(edge, 0.5f));
        }

        void DrawLadder(Ladder l)
        {
            var c = th.ladder;
            float hw = 0.36f;
            bool neon = th.style == Theme.Neon;
            float rail = th.style == Theme.Pixel ? 0.06f : 0.055f;
            for (int k = -1; k <= 1; k += 2)
            {
                var cc = V(l.x + k * hw, (l.y0 + l.y1) * 0.5f);
                var hh = V(rail, (l.y1 - l.y0) * 0.5f);
                if (neon) draw.Shape(cc, hh, c, Draw.SRect, 0.03f, 0f, 0.15f);
                else draw.Shape(cc, hh, c, Draw.SRect, th.style == Theme.Pixel ? 0f : 0.05f, 0.02f, 0f, Pat.None, 0.3f, th.outline);
            }
            for (float y = l.y0 + 0.3f; y < l.y1; y += 0.42f) draw.Rect(V(l.x, y), V(hw, 0.04f), c);
        }

        // ------------------------------------------------------------------ items
        void DrawDrop(Drop d)
        {
            if (d.life < 2f && Mathf.Repeat(T * 8f, 1f) < 0.35f) return;
            var p = d.p + V(0, Mathf.Sin(T * 4f + d.p.x) * 0.04f);
            float s = 0.32f;
            Color bg = ItemColour(d.type);
            if (d.type != Item.Fruit && d.type != Item.Coin)
            {
                if (th.style == Theme.Neon) draw.Shape(p, V(s, s), A(bg, 0.15f), Draw.SRect, 0.1f, 0.05f, 0.25f, Pat.None, 0.3f, bg);
                else draw.Shape(p, V(s, s), bg, Draw.SRect, th.style == Theme.Pixel ? 0f : 0.1f, 0.05f, 0f, Pat.None, 0.3f, Color.white, 0f, th.style == Theme.Pixel ? 0f : 0.8f);
            }
            var ink = th.style == Theme.Neon ? bg : new Color(0.12f, 0.1f, 0.2f);
            switch (d.type)
            {
                case Item.Double:
                    draw.Rect(p + V(-0.09f, 0), V(0.035f, 0.2f), ink); draw.Rect(p + V(0.09f, 0), V(0.035f, 0.2f), ink);
                    draw.Shape(p + V(-0.09f, 0.2f), V(0.08f, 0.07f), ink, Draw.STri); draw.Shape(p + V(0.09f, 0.2f), V(0.08f, 0.07f), ink, Draw.STri);
                    break;
                case Item.Sticky:
                    draw.Rect(p + V(0, -0.04f), V(0.035f, 0.18f), ink); draw.Circle(p + V(0, 0.16f), 0.1f, ink);
                    break;
                case Item.Vulcan:
                    for (int k = 0; k < 3; k++) draw.Shape(p + V(-0.12f + k * 0.12f, -0.02f + (k % 2) * 0.1f), V(0.035f, 0.08f), ink, Draw.SRect, 0.035f);
                    break;
                case Item.Shield:
                    draw.Shape(p, V(0.19f, 0.19f), new Color(0, 0, 0, 0), Draw.SRect, 0.19f, 0.06f, 0f, Pat.None, 0.3f, ink);
                    break;
                case Item.Freeze:
                    draw.Shape(p, V(0.2f, 0.2f), Color.white, Draw.SRect, 0.2f, 0.04f, 0f, Pat.None, 0.3f, ink);
                    draw.Line(p, p + V(0, 0.14f), 0.035f, ink); draw.Line(p, p + V(0.1f, 0f), 0.035f, ink);
                    break;
                case Item.Dynamite:
                    draw.Shape(p + V(0, -0.03f), V(0.09f, 0.19f), new Color(0.85f, 0.15f, 0.15f), Draw.SRect, 0.04f);
                    draw.Line(p + V(0, 0.15f), p + V(0.1f, 0.24f), 0.025f, ink);
                    draw.Shape(p + V(0.12f, 0.26f), V(0.07f, 0.07f), new Color(1f, 0.85f, 0.2f), Draw.SStar, 0f, rot: T * 300f);
                    break;
                case Item.Slow:
                    draw.Shape(p + V(0, 0.09f), V(0.13f, 0.1f), ink, Draw.STri, 0f, rot: 180f);
                    draw.Shape(p + V(0, -0.09f), V(0.13f, 0.1f), ink, Draw.STri);
                    break;
                case Item.Life:
                    draw.Shape(p, V(0.18f, 0.17f), new Color(1f, 0.3f, 0.4f), Draw.SHeart);
                    break;
                case Item.Fruit:
                {
                    var fc = FruitColour(d.fruit);
                    draw.Line(p + V(-0.12f, 0.05f), p + V(0.02f, 0.3f), 0.03f, new Color(0.3f, 0.55f, 0.2f));
                    draw.Line(p + V(0.12f, 0.02f), p + V(0.02f, 0.3f), 0.03f, new Color(0.3f, 0.55f, 0.2f));
                    draw.Shape(p + V(-0.12f, -0.05f), V(0.15f, 0.15f), fc, Draw.SRect, 0.15f, 0f, 0f, Pat.Sphere, 0.3f);
                    draw.Shape(p + V(0.12f, -0.08f), V(0.15f, 0.15f), fc, Draw.SRect, 0.15f, 0f, 0f, Pat.Sphere, 0.3f);
                    break;
                }
                case Item.Coin:
                {
                    float sx = Mathf.Abs(Mathf.Cos(T * 4f)) * 0.22f + 0.03f;
                    draw.Shape(p, V(sx, 0.25f), new Color(1f, 0.8f, 0.2f), Draw.SEllipse, 0f, 0.04f, 0f, Pat.None, 0.3f, new Color(0.7f, 0.45f, 0f));
                    break;
                }
            }
        }

        static Color ItemColour(int t) => t switch
        {
            Item.Double => new Color(1f, 0.82f, 0.4f),
            Item.Sticky => new Color(1f, 0.56f, 0.64f),
            Item.Vulcan => new Color(0.56f, 0.83f, 1f),
            Item.Shield => new Color(0.71f, 0.95f, 0.66f),
            Item.Freeze => new Color(0.91f, 0.87f, 0.99f),
            Item.Dynamite => new Color(1f, 0.62f, 0.11f),
            Item.Slow => new Color(0.85f, 0.75f, 1f),
            Item.Life => new Color(1f, 0.85f, 0.88f),
            _ => Color.white,
        };

        static Color FruitColour(int f) => f switch
        {
            0 => new Color(0.9f, 0.1f, 0.2f),
            1 => new Color(1f, 0.6f, 0.1f),
            2 => new Color(0.55f, 0.25f, 0.75f),
            3 => new Color(0.4f, 0.8f, 0.2f),
            4 => new Color(1f, 0.85f, 0.15f),
            _ => new Color(1f, 0.4f, 0.55f),
        };

        // ------------------------------------------------------------------ harpoons
        void DrawShot(Shot s)
        {
            if (s.kind == 1)
            {
                var bc = th.style == Theme.Neon ? th.wire : new Color(1f, 0.9f, 0.4f);
                draw.Shape(V(s.x, (s.y0 + s.tip) * 0.5f), V(0.06f, (s.tip - s.y0) * 0.5f), bc, Draw.SRect, 0.06f, 0f, th.style == Theme.Neon ? 0.15f : 0f);
                return;
            }
            if (s.stuck > 0f && s.stuck < 0.8f && Mathf.Repeat(T * 10f, 1f) < 0.4f) return;
            string w = CosOf(s.owner, Cos.WireKind);
            var cos = Cos.Find(w);
            Color c1 = th.wire, c2 = th.wire;
            if (cos != null && w != "wi_theme" && w != "wi_rainbow") { c1 = cos.c1; c2 = cos.c2; }
            float y = s.y0, step = 0.2f;
            int k = 0;
            if (w == "wi_laser")
            {
                draw.Shape(V(s.x, (s.y0 + s.tip) * 0.5f), V(0.05f, (s.tip - s.y0) * 0.5f), c2, Draw.SRect, 0.05f, 0f, 0.25f);
                draw.Shape(V(s.x, (s.y0 + s.tip) * 0.5f), V(0.1f, (s.tip - s.y0) * 0.5f), A(c1, 0.35f), Draw.SRect, 0.1f);
            }
            else
            {
                while (y < s.tip - 0.05f)
                {
                    float y2 = Mathf.Min(s.tip, y + step);
                    float ox = (k % 2 == 0 ? 1f : -1f) * 0.06f;
                    Color c = w == "wi_rainbow" ? Color.HSVToRGB(Mathf.Repeat(k * 0.07f + T * 0.5f, 1f), 0.75f, 1f) : (k % 2 == 0 ? c1 : c2);
                    float wdt = w == "wi_rope" ? 0.08f : w == "wi_gold" ? 0.07f : 0.045f;
                    if (w == "wi_gold") draw.Shape(V(s.x, (y + y2) * 0.5f), V(0.06f, step * 0.55f), new Color(0, 0, 0, 0), Draw.SEllipse, 0f, 0.03f, 0f, Pat.None, 0.3f, c);
                    else if (w == "wi_candy") draw.Rect(V(s.x, (y + y2) * 0.5f), V(0.06f, (y2 - y) * 0.5f), c);
                    else draw.Line(V(s.x - ox, y), V(s.x + ox, y2), wdt, c);
                    y = y2; k++;
                }
            }
            var tipC = th.style == Theme.Neon ? th.wire : th.style == Theme.Toon ? th.outline : Color.white;
            if (s.stuck > 0f) draw.Circle(V(s.x, s.tip - 0.08f), 0.13f, new Color(1f, 0.55f, 0.65f));
            else draw.Shape(V(s.x, s.tip), V(0.13f, 0.16f), tipC, Draw.STri, 0f, 0f, th.style == Theme.Neon ? 0.15f : 0f);
        }

        // ------------------------------------------------------------------ balloons
        void DrawBalloon(Balloon b, Sim s)
        {
            float r = b.R;
            var p = b.p;
            var c = th.Balloon(b.size, b.kind);
            if (b.hitFlash > 0f) c = Color.Lerp(c, Color.white, 0.45f);
            if (s.freezeT > 0f) c = Color.Lerp(c, new Color(0.75f, 0.9f, 1f), 0.35f);
            // soft shadow on the ground
            if (th.style != Theme.Neon) draw.Shape(V(p.x, 0.02f), V(r * 0.8f * Mathf.Clamp01(1.2f - p.y / 12f), 0.07f), A(Color.black, 0.12f), Draw.SEllipse);

            if (b.kind == Kind.Hex) { Hexagon(p, r, c, b.age * 40f * Mathf.Sign(b.v.x)); return; }

            int shape = b.kind == Kind.Normal ? th.shape : Theme.BRound;
            switch (th.style)
            {
                case Theme.Pixel:
                    draw.Circle(p, r + 0.05f, th.outline);
                    draw.Circle(p, r, Color.Lerp(c, Color.black, 0.28f));
                    draw.Circle(p + V(-0.07f * r, 0.07f * r), r * 0.86f, c);
                    draw.Rect(p + V(-0.38f * r, 0.38f * r), V(0.12f * r, 0.12f * r), Color.white);
                    break;
                case Theme.Neon:
                    draw.Soft(p, V(r * 1.6f, r * 1.6f), A(c, 0.35f));
                    draw.Shape(p, V(r, r), A(c, 0.14f), Draw.SRect, r, 0.07f, 0.35f, Pat.None, 0.3f, c);
                    draw.Circle(p + V(-0.4f * r, 0.4f * r), 0.09f * r + 0.03f, A(Color.white, 0.8f));
                    break;
                default:
                    ToonBalloon(p, r, c, shape);
                    break;
            }

            switch (b.kind)
            {
                case Kind.Ice:
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * 2.1f + 0.4f;
                        draw.Line(p + V(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.15f, p + V(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.75f, 0.035f, A(Color.white, 0.9f));
                    }
                    draw.Shape(p + V(r * 0.35f, r * 0.45f), V(0.1f, 0.1f), Color.white, Draw.SStar, 0f, rot: T * 60f);
                    break;
                case Kind.Bomb:
                {
                    draw.Line(p + V(0, r * 0.9f), p + V(r * 0.3f, r * 1.3f), 0.05f, new Color(0.6f, 0.45f, 0.3f));
                    float fl = 0.1f + 0.05f * Mathf.Sin(T * 30f);
                    draw.Shape(p + V(r * 0.32f, r * 1.35f), V(fl, fl), new Color(1f, 0.75f, 0.2f), Draw.SStar, 0f, 0f, 0.1f, Pat.None, 0.3f, default, T * 400f);
                    draw.Shape(p + V(0, -r * 0.05f), V(r * 0.35f, r * 0.35f), A(Color.white, th.style == Theme.Neon ? 0.7f : 0.25f), Draw.SStar);
                    break;
                }
                case Kind.Gold:
                    draw.Shape(p, V(r * 0.5f, r * 0.5f), new Color(1f, 0.95f, 0.6f), Draw.SStar, 0f, rot: T * 90f);
                    break;
                case Kind.Boss:
                    BossFace(b, p, r);
                    break;
            }
        }

        void ToonBalloon(Vector2 p, float r, Color c, int shape)
        {
            var o = th.outline;
            float bw = 0.05f + r * 0.02f;
            switch (shape)
            {
                case Theme.BEgg:
                    draw.Shape(p, V(r * 0.85f, r), c, Draw.SEgg, 0f, 0f, 0f, Pat.Rows, r * 0.5f, A(Color.white, 0.45f), 0f, 0.6f);
                    draw.Shape(p, V(r * 0.85f, r), new Color(0, 0, 0, 0), Draw.SEgg, 0f, bw, 0f, Pat.None, 0.3f, o);
                    break;
                case Theme.BHeart:
                    draw.Shape(p + V(0, -r * 0.05f), V(r * 1.05f, r * 1.0f), c, Draw.SHeart, 0f, bw, 0f, Pat.None, 0.3f, o, 0f, 0.8f);
                    break;
                case Theme.BPumpkin:
                    draw.Shape(p, V(r * 1.1f, r * 0.9f), c, Draw.SEllipse, 0f, bw, 0f, Pat.Ribs, r * 0.4f, A(o, 0.35f), 0f, 0.6f);
                    draw.Rect(p + V(0, r * 0.95f), V(r * 0.1f, r * 0.18f), new Color(0.35f, 0.55f, 0.2f));
                    if (r > 0.4f)
                    {
                        draw.Shape(p + V(-r * 0.35f, r * 0.15f), V(r * 0.15f, r * 0.13f), o, Draw.STri);
                        draw.Shape(p + V(r * 0.35f, r * 0.15f), V(r * 0.15f, r * 0.13f), o, Draw.STri);
                        draw.Shape(p + V(0, -r * 0.35f), V(r * 0.45f, r * 0.12f), o, Draw.SEllipse);
                    }
                    break;
                case Theme.BLantern:
                    draw.Shape(p, V(r * 1.08f, r * 0.92f), c, Draw.SEllipse, 0f, bw, 0f, Pat.Ribs, r * 0.45f, new Color(1f, 0.8f, 0.2f, 0.55f), 0f, 0.6f);
                    draw.Rect(p + V(0, r * 0.95f), V(r * 0.45f, r * 0.1f), new Color(1f, 0.8f, 0.2f));
                    draw.Rect(p + V(0, -r * 0.95f), V(r * 0.45f, r * 0.1f), new Color(1f, 0.8f, 0.2f));
                    draw.Rect(p + V(0, -r * 1.2f), V(0.025f + r * 0.03f, r * 0.18f), new Color(1f, 0.8f, 0.2f));
                    break;
                case Theme.BBeach:
                    draw.Shape(p, V(r, r), c, Draw.SRect, r, 0f, 0f, Pat.Beach, 0.3f, Color.Lerp(c, new Color(0.2f, 0.5f, 1f), 0.6f), 0f, 0.6f);
                    draw.Shape(p, V(r, r), new Color(0, 0, 0, 0), Draw.SRect, r, bw, 0f, Pat.None, 0.3f, o);
                    break;
                case Theme.BOrnament:
                    draw.Rect(p + V(0, r * 1.02f), V(r * 0.22f, r * 0.14f), new Color(0.85f, 0.75f, 0.4f));
                    draw.Shape(p + V(0, r * 1.22f), V(r * 0.1f, r * 0.1f), new Color(0, 0, 0, 0), Draw.SRect, r * 0.1f, 0.025f, 0f, Pat.None, 0.3f, new Color(0.85f, 0.75f, 0.4f));
                    draw.Shape(p, V(r, r), c, Draw.SRect, r, bw, 0f, Pat.Sphere, 0.3f, o);
                    break;
                default:
                    draw.Shape(p, V(r, r), c, Draw.SRect, r, bw, 0f, Pat.Sphere, 0.3f, o);
                    draw.Shape(p + V(0, -r * 1.02f), V(r * 0.12f + 0.03f, r * 0.09f + 0.02f), c, Draw.STri, 0f, 0.02f, 0f, Pat.None, 0.3f, o);
                    break;
            }
        }

        void Hexagon(Vector2 p, float r, Color c, float rot)
        {
            var hh = V(r * 0.5f, r * 0.866f);
            if (th.style == Theme.Neon)
            {
                for (int k = 0; k < 3; k++) draw.Shape(p, hh, A(c, 0.07f), Draw.SRect, 0f, rot: rot + k * 60f);
                for (int k = 0; k < 6; k++)
                {
                    float a1 = (rot + k * 60f) * Mathf.Deg2Rad, a2 = (rot + (k + 1) * 60f) * Mathf.Deg2Rad;
                    draw.Shape(Vector2.Lerp(p + V(Mathf.Cos(a1), Mathf.Sin(a1)) * r, p + V(Mathf.Cos(a2), Mathf.Sin(a2)) * r, 0.5f), V(r * 0.5f, 0.035f), c, Draw.SRect, 0.035f, 0f, 0.25f, Pat.None, 0.3f, default, rot + k * 60f + 120f);
                }
                return;
            }
            float ob = th.style == Theme.Pixel ? 0.05f : 0.07f;
            var oh = hh + V(ob * 0.5f, ob * 0.866f);
            for (int k = 0; k < 3; k++) draw.Shape(p, oh, th.outline, Draw.SRect, 0f, rot: rot + k * 60f);
            for (int k = 0; k < 3; k++) draw.Shape(p, hh, c, Draw.SRect, 0f, rot: rot + k * 60f);
            draw.Shape(p + V(-r * 0.25f, r * 0.3f), V(r * 0.22f, r * 0.12f), A(Color.white, 0.6f), th.style == Theme.Pixel ? Draw.SRect : Draw.SEllipse, 0f, rot: 30f);
        }

        void BossFace(Balloon b, Vector2 p, float r)
        {
            var ink = th.style == Theme.Neon ? Color.white : th.outline;
            float look = Mathf.Clamp(b.v.x, -1f, 1f) * 0.08f;
            bool hurt = b.hitFlash > 0f;
            for (int k = -1; k <= 1; k += 2)
            {
                var e = p + V(k * r * 0.33f, r * 0.15f);
                if (hurt) { draw.Line(e + V(-0.15f, 0.15f), e + V(0.15f, -0.15f), 0.07f, ink); draw.Line(e + V(-0.15f, -0.15f), e + V(0.15f, 0.15f), 0.07f, ink); }
                else
                {
                    draw.Shape(e, V(0.26f, 0.3f), Color.white, Draw.SEllipse, 0f, 0.04f, 0f, Pat.None, 0.3f, ink);
                    draw.Circle(e + V(look + k * 0.03f, -0.04f), 0.13f, ink);
                    draw.Line(e + V(-0.28f * k, 0.42f), e + V(0.2f * k, 0.32f), 0.07f, ink);   // angry brows
                }
            }
            draw.Shape(p + V(0, -r * 0.4f), V(r * 0.32f, hurt ? r * 0.2f : r * 0.1f), ink, Draw.SEllipse);
            // crown
            var cc = new Color(1f, 0.82f, 0.25f);
            draw.Rect(p + V(0, r * 0.98f), V(r * 0.45f, 0.14f), cc);
            for (int k = -1; k <= 1; k++) draw.Shape(p + V(k * r * 0.3f, r * 0.98f + 0.32f), V(0.16f, 0.22f), cc, Draw.STri);
            draw.Circle(p + V(0, r * 0.98f), 0.07f, new Color(0.9f, 0.2f, 0.3f));
        }

        // ------------------------------------------------------------------ players
        void DrawPlayer(int i, Player p, Sim s)
        {
            var oc = Cos.Find(CosOf(i, Cos.Outfit)) ?? Cos.All[0];
            Color body = oc.c1, pants = oc.c2;
            var skin = new Color(1f, 0.82f, 0.65f);
            var ink = th.style == Theme.Neon ? body : th.outline;
            float x = p.x, y = p.y;
            bool blink = p.inv > 0f && !p.Down && Mathf.Repeat(T * 12f, 1f) < 0.4f;
            float al = blink ? 0.35f : 1f;

            if (p.Down)
            {
                // lying down; in co-op inside a bubble with a countdown ring
                float wob = Mathf.Sin(T * 3f) * 0.05f;
                var c = V(x, y + 0.45f + wob);
                draw.Shape(c + V(0, -0.05f), V(0.5f, 0.18f), body, Draw.SRect, 0.15f, 0.03f, 0f, Pat.None, 0.3f, ink);
                draw.Circle(c + V(p.face * 0.5f, 0f), 0.18f, skin);
                for (int k = 0; k < 3; k++)
                {
                    float a = T * 4f + k * 2.1f;
                    draw.Shape(c + V(p.face * 0.5f + Mathf.Cos(a) * 0.3f, 0.3f + Mathf.Sin(a) * 0.1f), V(0.08f, 0.08f), new Color(1f, 0.9f, 0.3f), Draw.SStar);
                }
                if (p.downT > 0f)
                {
                    draw.Shape(c, V(0.85f, 0.85f), new Color(0.7f, 0.9f, 1f, 0.18f), Draw.SRect, 0.85f, 0.04f, 0f, Pat.None, 0.3f, new Color(0.7f, 0.9f, 1f, 0.9f));
                    draw.Circle(c + V(-0.35f, 0.4f), 0.1f, new Color(1, 1, 1, 0.7f));
                }
                return;
            }

            bool ladder = p.onLadder;
            float sw = Mathf.Sin(p.walk);
            float lx = ladder ? 0.12f : 0.11f;
            // legs
            for (int k = -1; k <= 1; k += 2)
            {
                float lift = ladder ? Mathf.Max(0f, sw * k) * 0.12f : 0f;
                float step = ladder ? 0f : sw * k * 0.09f;
                Piece(V(x + k * lx + step, y + 0.17f + lift), V(0.08f, 0.17f), A(pants, al), ink, 0.05f);
            }
            // body
            Piece(V(x, y + 0.52f), V(0.27f, 0.22f), A(body, al), ink, 0.1f);
            if (!ladder)
            {
                // arm with the harpoon gun
                var hand = V(x + p.face * 0.3f, y + 0.6f);
                Piece(hand, V(0.09f, 0.09f), A(skin, al), ink, 0.08f);
                Piece(hand + V(p.face * 0.08f, 0.16f), V(0.06f, 0.16f), A(new Color(0.55f, 0.55f, 0.6f), al), ink, 0.03f);
            }
            else
            {
                for (int k = -1; k <= 1; k += 2) Piece(V(x + k * 0.3f, y + 0.72f + Mathf.Max(0f, -sw * k) * 0.12f), V(0.07f, 0.12f), A(skin, al), ink, 0.05f);
            }
            // head and cap
            var head = V(x, y + 0.9f);
            Piece(head, V(0.2f, 0.2f), A(skin, al), ink, 0.2f);
            if (!ladder)
            {
                draw.Circle(head + V(p.face * 0.09f, 0.02f), 0.035f, A(new Color(0.1f, 0.1f, 0.15f), al));
                Piece(head + V(0, 0.14f), V(0.21f, 0.08f), A(pants, al), ink, 0.06f);
                Piece(head + V(p.face * 0.2f, 0.09f), V(0.12f, 0.035f), A(pants, al), ink, 0.02f);
            }
            else Piece(head + V(0, 0.08f), V(0.21f, 0.12f), A(pants, al), ink, 0.1f);

            if (p.shield)
            {
                float pulse = 1f + 0.04f * Mathf.Sin(T * 6f);
                draw.Shape(V(x, y + 0.55f), V(0.75f, 0.75f) * pulse, new Color(0.6f, 0.9f, 1f, 0.12f), Draw.SRect, 0.75f, 0.04f, 0.2f, Pat.None, 0.3f, new Color(0.6f, 0.9f, 1f, 0.9f));
            }
            // a name tag in co-op
            if (s.players > 1 && screen == Scr.Play)
                draw.Shape(V(x, y + 1.38f), V(0.1f, 0.08f), i == me ? th.accent : Color.white, Draw.STri, 0f, rot: 180f);
        }

        void Piece(Vector2 c, Vector2 h, Color fill, Color ink, float radius)
        {
            switch (th.style)
            {
                case Theme.Pixel:
                    draw.Rect(c, h + V(0.035f, 0.035f), A(th.outline, fill.a));
                    draw.Rect(c, h, fill);
                    break;
                case Theme.Neon:
                    draw.Shape(c, h, A(fill, 0.25f * fill.a), Draw.SRect, radius, 0.035f, 0.12f, Pat.None, 0.3f, A(fill, fill.a));
                    break;
                default:
                    draw.Shape(c, h, fill, Draw.SRect, radius, 0.035f, 0f, Pat.None, 0.3f, A(ink, fill.a), 0f, 0.5f);
                    break;
            }
        }

        // ------------------------------------------------------------------ particles
        void DrawParticles()
        {
            foreach (var q in particles)
            {
                float k = q.life / q.max;
                var c = A(q.c, q.c.a * (1f - k));
                switch (q.style)
                {
                    case 7:
                        draw.Shape(q.p, V(q.size, q.size) * (0.6f + k * 0.8f), new Color(0, 0, 0, 0), Draw.SRect, q.size * (0.6f + k * 0.8f), 0.06f * (1f - k) + 0.01f, 0f, Pat.None, 0.3f, A(q.c, 0.8f * (1f - k)));
                        break;
                    case 2: draw.Shape(q.p, V(q.size, q.size) * 1.6f, c, Draw.SStar, 0f, rot: q.rot + q.spin * q.life); break;
                    case 3: draw.Shape(q.p, V(q.size, q.size) * 1.5f, c, Draw.SHeart); break;
                    case 4: draw.Line(q.p, q.p - q.v * 0.04f, 0.04f, c); break;
                    case 5: draw.Shape(q.p, V(q.size, q.size) * 1.4f, new Color(0, 0, 0, 0), Draw.SRect, q.size * 1.4f, 0.025f, 0f, Pat.None, 0.3f, c); break;
                    case 1: draw.Shape(q.p, V(q.size * 1.2f, q.size * 0.5f), c, Draw.SRect, 0f, rot: q.rot + q.spin * q.life); break;
                    case 6: draw.Shape(q.p, V(q.size, q.size), c, Draw.SRect, q.size, 0f, 0.1f); break;
                    default:
                        if (th.style == Theme.Pixel) draw.Rect(q.p, V(q.size, q.size), c);
                        else draw.Shape(q.p, V(q.size, q.size * 0.7f), c, Draw.SRect, q.size * 0.3f, rot: q.rot + q.spin * q.life);
                        break;
                }
            }
        }
    }
}
