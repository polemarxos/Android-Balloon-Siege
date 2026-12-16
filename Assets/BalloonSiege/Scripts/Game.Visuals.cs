using System.Collections.Generic;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>
    /// 0.4.0 look: graphics quality settings, time of day, the place tricks drawn in 3D (ice, sand, belts,
    /// springs, moving platforms, wind), Kenney landmarks, water, birds, weather, small effects and the
    /// new power-ups and boss looks.
    /// </summary>
    public partial class Game
    {
        PostFX post;
        float vigBase = 0.2f;

        /// <summary>The last ten seconds: the edges of the screen pulse red.</summary>
        void Tension(Sim s)
        {
            if (post == null) return;
            bool hurry = screen == Scr.Play && s.timeLeft <= 10f && s.timeLeft > 0f && !s.cleared && !s.over && s.freezeT <= 0f;
            float k = hurry ? 0.5f + 0.5f * Mathf.Cos(Time.time * Mathf.PI * 2f) : 0f;
            post.vignette = vigBase + 0.2f * k;
            post.tint = new Color(1.15f, 0.75f, 0.75f);
            post.tintAmount = 0.12f * k;
        }

        /// <summary>Each player's colour in co-op (wire, floor ring): warm gold and sky blue.</summary>
        static Color PlayerColour(int i) => i == 0 ? new Color(1f, 0.78f, 0.3f) : new Color(0.4f, 0.8f, 1f);
        int curStage = 1;

        // ------------------------------------------------------------------ graphics quality
        void ApplyQuality()
        {
            int q = Save.Quality;
            QualitySettings.antiAliasing = q == 0 ? 2 : 4;
            QualitySettings.shadows = q == 0 ? ShadowQuality.HardOnly : ShadowQuality.All;
            QualitySettings.shadowResolution = q == 2 ? ShadowResolution.VeryHigh : q == 1 ? ShadowResolution.High : ShadowResolution.Medium;
            QualitySettings.shadowDistance = q == 2 ? 55f : 60f;
            if (sun != null) sun.shadows = q == 0 ? LightShadows.Hard : LightShadows.Soft;
            if (cam != null)
            {
                cam.allowMSAA = true;
                if (post == null) { post = cam.gameObject.GetComponent<PostFX>(); if (post == null) post = cam.gameObject.AddComponent<PostFX>(); }
                post.enabled = q > 0;
                post.bloom = q > 0;
                post.intensity = q == 2 ? 0.38f : 0.3f;
            }
            Shader.SetGlobalVector("_SiegeQ", new Vector4(q == 0 ? 0.6f : 1f, q == 2 ? 1f : q == 1 ? 0.6f : 0f, 0f, 0f));
            lightKey = "";
        }

        /// <summary>The colour grade for the look in use.</summary>
        void GradeFor(int place)
        {
            if (post == null) return;
            bool snowy = th.fest == Fest.Christmas || th.deco == Theme.DSnow;
            post.threshold = Neon ? 0.68f : snowy ? 0.97f : th.night ? 0.82f : 0.92f;
            post.saturation = Neon ? 1.1f : th.night ? 1.02f : 1.08f;
            post.contrast = th.night ? 1.04f : 1.06f;
            post.lift = th.night ? 0.015f : 0f;
            post.vignette = vigBase = Neon ? 0.3f : 0.2f;
            int tod = TimeOfDay;
            post.warmth = tod == 4 ? 0.9f : tod == 0 ? -0.3f : tod == 3 ? 0.35f : 0f;
            post.tintAmount = 0f;
        }

        // ------------------------------------------------------------------ time of day (day looks): morning → sunset across a place's five stages
        bool DayLook => !Neon && !th.night && th.fest == Fest.None;
        int TimeOfDay => DayLook ? (curStage - 1) % 5 : 2;

        Color SkyC(bool top, int place)
        {
            var c = th.Sky(top, place);
            if (!DayLook) return c;
            switch (TimeOfDay)
            {
                case 0: return Color.Lerp(c, top ? new Color(0.72f, 0.8f, 0.95f) : new Color(1f, 0.86f, 0.8f), 0.35f);
                case 3: return Color.Lerp(c, top ? new Color(0.62f, 0.75f, 0.92f) : new Color(1f, 0.85f, 0.65f), 0.25f);
                case 4: return Color.Lerp(c, top ? new Color(0.5f, 0.5f, 0.78f) : new Color(1f, 0.6f, 0.42f), 0.5f);
                default: return c;
            }
        }

        /// <summary>The sun for the place and the time of day (day looks only).</summary>
        void DaySun(int place)
        {
            int tod = TimeOfDay;
            float[] pitch = { 18f, 48f, 58f, 34f, 12f };
            float[] yaw = { -55f, -25f, 10f, 35f, 55f };
            Color[] col = { new Color(1f, 0.88f, 0.78f), new Color(1f, 0.97f, 0.92f), new Color(1f, 0.98f, 0.95f), new Color(1f, 0.9f, 0.75f), new Color(1f, 0.68f, 0.45f) };
            sun.transform.rotation = E(pitch[tod], yaw[tod], 0f);
            // each place has a slightly different light
            Color[] placeTint = { new Color(1f, 0.98f, 0.94f), new Color(0.97f, 0.98f, 1f), new Color(1f, 0.97f, 0.96f), new Color(1f, 0.93f, 0.82f), new Color(0.93f, 0.95f, 1f),
                                  new Color(0.98f, 0.98f, 1f), new Color(1f, 0.97f, 0.9f), new Color(1f, 1f, 0.97f), new Color(1f, 0.95f, 0.9f), new Color(0.98f, 0.96f, 0.92f) };
            sun.color = col[tod] * placeTint[place % 10];
            sun.intensity = tod == 4 ? 0.7f : tod == 0 ? 0.72f : 0.8f;
            sun.shadowStrength = tod == 4 || tod == 0 ? 0.45f : 0.55f;
            RenderSettings.ambientLight = Color.Lerp(SkyC(true, place), Color.white, 0.3f) * (tod == 4 ? 0.42f : 0.4f);
        }

        // ------------------------------------------------------------------ moving platforms: drawn every frame from a cached model
        void MovingBlocks(Sim s)
        {
            foreach (var b in s.blocks)
            {
                if (b.moveAxis == 0 || !b.Alive) continue;
                string key = "mb|" + th.id + "|" + b.h.x.ToString("0.00") + "|" + b.steel + "|" + b.hp;
                var m = GetModel(key, () =>
                {
                    var keepS = scene; var keepH = sceneHull; var keepG = sceneGlass;
                    scene = tmp; sceneHull = tmpHull; sceneGlass = tmpGlass;
                    Block3D(new Block { c = Vector2.zero, h = b.h, steel = b.steel, hp = b.hp });
                    // little motors under a moving platform
                    for (int k = -1; k <= 1; k += 2)
                        tmp.Add(Prims.Cyl, M(V3(k * (b.h.x - 0.3f), -b.h.y - 0.08f, 0f), V3(0.16f, 0.08f, 0.16f)), new Color(0.35f, 0.38f, 0.45f), MatMetal);
                    scene = keepS; sceneHull = keepH; sceneGlass = keepG;
                });
                DrawModel(m, V3(b.c.x, b.c.y, 0f), Quaternion.identity, Vector3.one);
                // a glowing track line for sideways ones, a little bob ring for floating ones
                if (b.moveAxis == 1)
                {
                    draw.z = 0.7f;
                    draw.Rect(V(b.home.x, b.home.y), V(b.amp + b.h.x, 0.015f), A(th.accent, 0.25f));
                }
            }
        }

        // ------------------------------------------------------------------ place tricks
        void HazardScene(Sim s)
        {
            var d = s.Def;
            if (d == null) return;
            switch (d.hazard)
            {
                case Hazard.Ice:
                    // a shiny ice sheet over the play area
                    for (int i = -10; i < 10; i++)
                        scene.Add(Prims.Cube, M(V3(i + 0.5f, 0.005f, 0.3f), V3(0.49f, 0.012f, 1.2f)), Color.Lerp(new Color(0.66f, 0.82f, 0.94f), new Color(0.75f, 0.88f, 0.98f), (i & 1)), new Mat(0.9f, 0.7f, 0.25f, 0f));
                    break;
                case Hazard.Sand:
                    for (int k = 0; k + 1 < d.sand.Count; k += 2)
                    {
                        float a = d.sand[k], b = d.sand[k + 1], cx = (a + b) * 0.5f, hw = (b - a) * 0.5f;
                        var sc = new Color(0.93f, 0.8f, 0.55f);
                        scene.AddRounded(M(V3(cx, 0.0f, 0.3f), Vector3.one), V3(hw, 0.04f, 1.25f), 0.04f, sc, MatStone);
                        for (int r = 0; r < 5; r++)
                            scene.Add(Prims.Cube, M(V3(cx, 0.045f, -0.7f + r * 0.4f), E(0, 0, 0), V3(hw * 0.9f, 0.006f, 0.03f)), sc * 0.9f, MatStone);
                    }
                    break;
                case Hazard.Springs:
                    // the spring bases (the top plates move, drawn each frame)
                    foreach (var x in d.springs)
                        scene.Add(Prims.Cyl, M(V3(x, 0.05f, 0.3f), V3(Sim.SpringW, 0.05f, 0.6f)), new Color(0.3f, 0.32f, 0.4f), MatMetal);
                    break;
                case Hazard.Conveyor:
                    for (int k = 0; k + 2 < d.belts.Count; k += 3)
                    {
                        float a = d.belts[k], b = d.belts[k + 1], cx = (a + b) * 0.5f, hw = (b - a) * 0.5f;
                        scene.AddRounded(M(V3(cx, 0.02f, 0.3f), Vector3.one), V3(hw, 0.06f, 0.9f), 0.05f, new Color(0.2f, 0.21f, 0.25f), new Mat(0.4f, 0.4f, 0.1f, 0f));
                        for (int e = -1; e <= 1; e += 2) scene.Add(Prims.Cyl, M(V3(cx + e * hw, 0.03f, 0.3f), E(90, 0, 0), V3(0.12f, 0.95f, 0.12f)), new Color(0.65f, 0.67f, 0.72f), MatMetal);
                    }
                    break;
            }
        }

        void HazardDynamic(Sim s)
        {
            var d = s.Def;
            if (d == null) return;
            if (d.hazard == Hazard.Conveyor)
            {
                // chevrons running along the belts
                for (int k = 0; k + 2 < d.belts.Count; k += 3)
                {
                    float a = d.belts[k], b = d.belts[k + 1], dir = d.belts[k + 2];
                    float off = Mathf.Repeat(T * 1.8f * dir, 1.2f);
                    for (float x = a + off; x < b; x += 1.2f)
                        for (int z = -1; z <= 1; z += 2)
                            dyn.Add(Prims.Cube, M(V3(x, 0.085f, 0.3f + z * 0.12f), E(0, dir * z * 35f, 0), V3(0.05f, 0.006f, 0.16f)), new Color(1f, 0.82f, 0.3f), MatGlow(0.6f));
                }
            }
            if (d.hazard == Hazard.Springs)
            {
                for (int k = 0; k < d.springs.Count; k++)
                {
                    float x = d.springs[k];
                    float kick = springKick[Mathf.Min(k, springKick.Length - 1)];
                    float h = 0.3f + Mathf.Sin(kick / 0.35f * Mathf.PI) * 0.18f;
                    for (int c = 0; c < 4; c++)
                        dyn.Add(Prims.Cyl, M(V3(x, 0.12f + c * h / 4f, 0.3f), V3(Sim.SpringW * 0.55f, 0.025f, 0.3f)), new Color(0.75f, 0.78f, 0.85f), MatMetal);
                    dyn.AddRounded(M(V3(x, 0.15f + h, 0.3f), Vector3.one), V3(Sim.SpringW, 0.05f, 0.55f), 0.04f, new Color(1f, 0.45f, 0.4f), MatPlastic);
                    dyn.Add(Prims.Cone, M(V3(x, 0.32f + h + Mathf.Abs(Mathf.Sin(T * 3f)) * 0.12f, 0f), V3(0.12f, 0.12f, 0.06f)), new Color(1f, 1f, 1f, 0.9f), MatGlow(0.6f));
                }
            }
            // wind: leaves and streaks across the field
            if (Mathf.Abs(s.wind) > 0.05f || s.gustT > 0f)
            {
                float w = s.gustT > 0f ? s.gustDir : s.wind;
                for (int i = 0; i < 18; i++)
                {
                    float sp = 8f + (i % 5) * 1.5f;
                    float x = Mathf.Repeat(i * 3.7f + T * sp * Mathf.Sign(w), 30f) - 15f;
                    float y = 0.6f + (i * 1.37f) % 8f + Mathf.Sin(T * 3f + i) * 0.3f;
                    float a = Mathf.Abs(w);
                    draw.z = -1.2f;
                    if (i % 3 == 0) draw.Shape(V(x, y), V(0.18f, 0.1f), A(new Color(0.55f, 0.75f, 0.35f), 0.8f * a), Draw.SEllipse, 0f, rot: T * 300f + i * 40f);
                    else draw.Line(V(x, y), V(x - Mathf.Sign(w) * 1.2f, y), 0.03f, new Color(1f, 1f, 1f, 0.18f * a));
                }
            }
        }

        // ------------------------------------------------------------------ Kenney landmarks and water
        void AddPropW(string name, Vector3 at, float width, float yaw, Color? tint = null)
        {
            var m = Model3D.Get(name);
            if (m == null) return;
            float sc = width / Mathf.Max(0.05f, (m.max - m.min).x);
            var root = Matrix4x4.TRS(at - V3(0, m.min.y * sc, 0), E(0, yaw, 0), V3(sc, sc, sc));
            m.AddTo(scene, root, null, tint ?? (th.night ? new Color(0.92f, 0.95f, 1.05f) : Color.white), new Mat(0.25f, 0.2f, 0.12f, 0.2f));
        }

        /// <summary>A strip of water with waves (the shader moves it).</summary>
        void Water(float x0, float x1, float z0, float z1, float y, Color c)
        {
            var mat = new Mat(0.9f, 1.4f, 0.4f, 0f, 0.05f).Special(2f);
            for (float x = x0; x < x1; x += 1.5f)
                for (float z = z0; z < z1; z += 1.5f)
                    scene.Add(Prims.Cube, M(V3(x + 0.75f, y, z + 0.75f), V3(0.76f, 0.01f, 0.76f)), Color.Lerp(c, Color.white, ((int)(x + z) & 1) * 0.04f), mat);
        }

        /// <summary>Kenney models that replace or join each place's landmark (not in the neon look).</summary>
        void KenneyLandmark(int place)
        {
            if (Neon) return;
            var rnd = new System.Random(place * 17 + 3);
            float R() => (float)rnd.NextDouble();
            switch (place)
            {
                case 0: // Athens: ruins and a fountain
                    AddProp("town-fountain-round-detail", V3(-8.5f, 0f, 9f), 0.9f, 0f);
                    for (int i = 0; i < 4; i++) AddProp("town-pillar-stone", V3(-13f + i * 1.3f, 0f, 11f + (i % 2)), 2.2f - (i % 3) * 0.5f, R() * 360f);
                    break;
                case 2: // Paris: houses and a café
                    for (int i = 0; i < 4; i++) AddProp("suburb-building-type-" + "abcd"[i], V3(-15f + i * 3.4f, 0f, 13f + (i % 2) * 0.8f), 3.2f + (i % 2) * 0.5f, 180f);
                    for (int i = 0; i < 3; i++) AddProp("city-detail-parasol-a", V3(7f + i * 1.8f, 0f, 9f), 1.4f, 0f);
                    AddProp("town-lantern", V3(5.6f, 0f, 8.6f), 1.8f, 0f);
                    break;
                case 3: // Giza: palms and rocks in the sand
                    for (int i = 0; i < 5; i++) AddProp(i % 2 == 0 ? "pirate-palm-detailed-straight" : "pirate-palm-detailed-bend", V3(-16f + i * 7.5f + R() * 2f, 0f, 12f + R() * 3f), 3.6f + R(), R() * 360f);
                    AddProp("pirate-rocks-sand-a", V3(9f, 0f, 9f), 1f, 30f);
                    AddProp("town-cart", V3(-8f, 0f, 8.5f), 1.1f, 70f);
                    break;
                case 4: // London: town houses either side of Big Ben
                    for (int i = 0; i < 5; i++) AddProp("city-building-" + "abcde"[i], V3(-16f + i * 2.4f - (i > 1 ? 0f : 0f), 0f, 15f + (i % 2) * 1.5f), 3.2f + (i % 3) * 0.7f, 180f);
                    for (int i = 0; i < 4; i++) AddProp("city-building-" + "fghi"[i], V3(9f + i * 2.6f, 0f, 16f + (i % 2) * 1.2f), 3f + (i % 2) * 0.8f, 180f);
                    break;
                case 5: // New York: a real skyline
                    for (int i = 0; i < 9; i++)
                    {
                        string n = i % 2 == 0 ? "city-building-skyscraper-" + "abcde"[i / 2 % 5] : "city-building-" + "jklmn"[i / 2 % 5];
                        AddProp(n, V3(-17f + i * 4.2f + R(), 0f, 15f + (i % 3) * 3f), i % 2 == 0 ? 9f + R() * 4f : 5f + R() * 2f, 180f);
                    }
                    for (int i = 0; i < 6; i++) AddProp("city-low-detail-building-" + "aceg"[i % 4], V3(-20f + i * 8f, 0f, 26f), 7f + R() * 4f, 180f);
                    break;
                case 6: // Rio: colourful houses on the hill and palms by the bay
                    for (int i = 0; i < 4; i++) AddProp("suburb-building-type-" + "efgh"[i], V3(-16f + i * 2.6f, i * 0.4f, 14f + i * 0.6f), 2.2f, 180f + R() * 20f);
                    for (int i = 0; i < 3; i++) AddProp("pirate-palm-detailed-bend", V3(6f + i * 3.5f, 0f, 9f), 3.8f, R() * 360f);
                    AddProp("pirate-boat-row-small", V3(-2f, 0.05f, 11f), 1.1f, 80f);
                    break;
                case 7: // Sydney: ships on the harbour
                    AddProp("pirate-ship-large", V3(7.5f, -0.1f, 15f), 5.5f, 100f);
                    AddProp("pirate-ship-medium", V3(-9f, -0.1f, 19f), 4f, 75f);
                    AddProp("pirate-boat-row-large", V3(1f, 0f, 10.5f), 1.1f, 95f);
                    AddProp("pirate-structure-platform-dock", V3(-3f, -0.1f, 9.6f), 0.9f, 0f);
                    break;
                case 8: // Venice: gondola-like boats, lanterns and banners
                    AddProp("pirate-boat-row-small", V3(-3f, 0.05f, 8.7f), 0.9f, 90f);
                    AddProp("pirate-boat-row-large", V3(6f, 0.05f, 9.2f), 0.9f, 85f);
                    for (int i = 0; i < 3; i++) AddProp("town-lantern", V3(-9f + i * 7f, 0f, 7.6f), 1.7f, 0f);
                    break;
                case 9: // the Great Wall: castle walls and towers along the hills
                    for (int k = 0; k < 24; k++)
                    {
                        float x = (-10f + k * 0.95f) * LK;
                        float y = HillY(x / LK) * LK;
                        float z = LZ + ((x / LK) < 1f ? 2f : 0.4f) * LK;
                        if (k % 7 == 3) AddPropW("castle-tower-square-top-roof", V3(x, y, z), 1.9f, 0f, new Color(0.95f, 0.92f, 0.88f));
                        else AddPropW("castle-wall", V3(x, y - 0.1f, z), 1.42f, 0f, new Color(0.95f, 0.92f, 0.88f));
                    }
                    AddProp("castle-flag", V3(-3.5f, 0f, 9f), 2f, 0f);
                    break;
            }
            // water strips for the harbours and the canal
            if (place == 6) Water(-30f, 30f, LZ - 3f, LZ + 9f, 0.08f, Color.Lerp(new Color(0.3f, 0.62f, 0.85f), th.far, th.night ? 0.6f : 0.1f));
            if (place == 7) Water(-30f, 30f, 10f, 24f, 0.02f, Color.Lerp(new Color(0.28f, 0.58f, 0.82f), th.far, th.night ? 0.6f : 0.1f));
            if (place == 8) Water(-30f, 30f, 7.4f, 10.4f, 0.04f, Color.Lerp(new Color(0.3f, 0.58f, 0.68f), th.far, th.night ? 0.6f : 0.1f));
        }

        /// <summary>Is this kit model a plant that should sway?</summary>
        static bool Sways(string name) => name.Contains("tree") || name.Contains("palm") || name.Contains("bush") || name.Contains("grass") || name.Contains("flower")
                                          || name.Contains("plant") || name.Contains("bamboo") || name.Contains("crops") || name.Contains("pine") || name.Contains("cactus");

        // ------------------------------------------------------------------ birds
        void Birds(int place)
        {
            if (Neon || th.night || th.fest == Fest.Halloween) return;
            float cycle = 16f;
            float t = Mathf.Repeat(T + place * 3f, cycle);
            if (t > 9f) return;
            float dir = ((int)((T + place * 3f) / cycle)) % 2 == 0 ? 1f : -1f;
            for (int i = 0; i < 5; i++)
            {
                float x = dir * (-30f + t * 7f) - dir * (i % 3) * 1.4f;
                float y = 11f + (i % 2) * 0.8f + (i / 2) * 0.5f + Mathf.Sin(T * 1.2f + i) * 0.3f;
                float z = 30f + i * 1.5f;
                float flap = Mathf.Sin(T * 10f + i * 1.7f) * 35f;
                var c = new Color(0.25f, 0.27f, 0.32f);
                for (int k = -1; k <= 1; k += 2)
                    dyn.Add(Prims.Cube, M(V3(x + k * 0.28f, y, z), E(0, 0, k * flap), V3(0.3f, 0.03f, 0.1f)), c, MatCloth);
            }
        }

        // ------------------------------------------------------------------ weather and light for each place (day and night looks)
        void Weather(int place)
        {
            if (Neon || th.fest != Fest.None) return;
            draw.z = -2.5f;
            if (th.night)
            {
                // fireflies
                for (int i = 0; i < 14; i++)
                {
                    float x = Mathf.Sin(T * 0.3f + i * 2.3f) * 11f + Mathf.Sin(T * 0.7f + i) * 1.5f;
                    float y = 0.6f + Mathf.Repeat(i * 0.73f, 3.5f) + Mathf.Sin(T * 0.9f + i * 1.9f) * 0.5f;
                    float a = 0.5f + 0.5f * Mathf.Sin(T * 3f + i * 1.3f);
                    draw.Soft(V(x, y), V(0.35f, 0.35f), new Color(1f, 0.95f, 0.5f, 0.45f * a));
                }
                return;
            }
            switch (place)
            {
                case 1: // cherry petals
                    for (int i = 0; i < 26; i++)
                    {
                        float x = Mathf.Repeat(i * 2.9f + T * 0.8f + Mathf.Sin(T * 0.6f + i) * 1.5f, 28f) - 14f;
                        float y = 10.5f - Mathf.Repeat(i * 0.83f + T * 0.9f, 11.5f);
                        draw.Shape(V(x, y), V(0.12f, 0.08f), new Color(1f, 0.78f, 0.85f, 0.85f), Draw.SEllipse, 0f, rot: T * 120f + i * 37f);
                    }
                    break;
                case 2:
                case 9: // falling leaves
                    for (int i = 0; i < 14; i++)
                    {
                        float x = Mathf.Repeat(i * 3.3f + T * 0.5f + Mathf.Sin(T * 0.9f + i) * 1.2f, 28f) - 14f;
                        float y = 10.5f - Mathf.Repeat(i * 1.1f + T * 0.7f, 11.5f);
                        var c = i % 3 == 0 ? new Color(0.95f, 0.6f, 0.2f) : i % 3 == 1 ? new Color(0.9f, 0.78f, 0.3f) : new Color(0.8f, 0.4f, 0.2f);
                        draw.Shape(V(x, y), V(0.16f, 0.09f), A(c, 0.85f), Draw.SEllipse, 0f, rot: Mathf.Sin(T * 2f + i) * 70f);
                    }
                    break;
                case 3: // blowing sand
                    for (int i = 0; i < 30; i++)
                    {
                        float x = Mathf.Repeat(i * 1.9f + T * (3f + (i % 4)), 30f) - 15f;
                        float y = 0.15f + Mathf.Repeat(i * 0.37f, 2.2f) + Mathf.Sin(T * 2f + i) * 0.1f;
                        draw.Line(V(x, y), V(x - 0.35f, y), 0.025f, new Color(0.95f, 0.85f, 0.6f, 0.35f));
                    }
                    break;
                case 4: // light rain
                    for (int i = 0; i < 40; i++)
                    {
                        float x = Mathf.Repeat(i * 1.37f + T * 1.5f, 28f) - 14f;
                        float y = 10.5f - Mathf.Repeat(i * 0.71f + T * 9f, 11.5f);
                        draw.Line(V(x, y), V(x - 0.12f, y + 0.55f), 0.018f, new Color(0.85f, 0.9f, 1f, 0.28f));
                    }
                    break;
                case 0:
                case 6: // butterflies
                    for (int i = 0; i < 4; i++)
                    {
                        float x = Mathf.Sin(T * 0.4f + i * 1.7f) * 10f, y = 1.5f + i * 0.9f + Mathf.Sin(T * 1.3f + i) * 0.6f;
                        float f = Mathf.Abs(Mathf.Sin(T * 14f + i));
                        var c = i % 2 == 0 ? new Color(1f, 0.85f, 0.3f) : new Color(0.6f, 0.75f, 1f);
                        draw.Shape(V(x - 0.07f, y), V(0.1f * f + 0.02f, 0.1f), c, Draw.SEllipse);
                        draw.Shape(V(x + 0.07f, y), V(0.1f * f + 0.02f, 0.1f), c, Draw.SEllipse);
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ contact shadows under balloons and props
        void BalloonShadow(Balloon b)
        {
            float r = b.R;
            float h = Mathf.Max(0f, b.p.y - r);
            float k = Mathf.Clamp01(1f - h / 8f);
            float ground = 0.02f;
            foreach (var bl in sim != null && screen == Scr.Play ? sim.blocks : demo.blocks)
                if (bl.Alive && Mathf.Abs(b.p.x - bl.c.x) < bl.h.x && bl.Top <= b.p.y - r + 0.01f && bl.Top + 0.02f > ground) ground = bl.Top + 0.02f;
            if (k <= 0.02f) return;
            dynGlass.Add(Prims.Cyl, M(V3(b.p.x, ground, 0f), V3(r * (0.6f + 0.4f * k), 0.004f, r * 0.45f * (0.6f + 0.4f * k))), new Color(0f, 0f, 0f, 0.22f * k), new Mat(0f, 0f, 0f, 0f));
        }
    }
}
