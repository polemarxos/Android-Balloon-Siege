using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BalloonSiege
{
    /// <summary>
    /// The 3D look. The game is still played on a flat plane (z = 0); around it sits a real 3D stage:
    /// lit glossy balloons with real shadows, a modelled hero, blocks, ladders, a floor reaching to the
    /// horizon, each place's landmark behind in the haze, and scenery at the sides.
    ///
    /// Drawing: everything that doesn't move is one mesh per stage; balloons are cached models; the hero,
    /// harpoons, items and bits are one mesh rebuilt every frame. Colours and material values live in the
    /// vertices, so the whole world takes only a handful of draw calls.
    /// </summary>
    public partial class Game
    {
        Material litMat, glassMat, hullMat;
        Light sun;
        Draw back;                                   // sky, sun, stars: behind everything
        Batch scene, sceneHull, sceneGlass;          // the stage (rebuilt when it changes)
        Batch dyn, dynHull, dynGlass, mirror, tmp, tmpHull, tmpGlass;
        string sceneKey = "", lightKey = "";
        readonly Dictionary<string, Model> models = new Dictionary<string, Model>();
        Model cloudModel; string cloudKey = "";
        Camera clearCam;

        class Model { public Mesh solid, hull, glass, mirror; }

        static Vector3 V3(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 V(float x, float y) => new Vector2(x, y);
        static Matrix4x4 M(Vector3 p, Vector3 s) => Matrix4x4.TRS(p, Quaternion.identity, s);
        static Matrix4x4 M(Vector3 p, Quaternion q, Vector3 s) => Matrix4x4.TRS(p, q, s);
        static Quaternion E(float x, float y, float z) => Quaternion.Euler(x, y, z);
        float T => Time.time;

        bool Px => th.style == Theme.Pixel;
        bool Neon => th.style == Theme.Neon;
        bool Toonish => th.style == Theme.Toon;

        void Init3D()
        {
            litMat = new Material(Resources.Load<Shader>("Lit") ?? Shader.Find("BalloonSiege/Lit"));
            glassMat = new Material(Resources.Load<Shader>("Glass") ?? Shader.Find("BalloonSiege/Glass"));
            hullMat = new Material(Resources.Load<Shader>("Outline") ?? Shader.Find("BalloonSiege/Outline"));
            draw = new Draw(3100, true);
            back = new Draw(1000, false);
            scene = new Batch("Scene"); sceneHull = new Batch("SceneHull"); sceneGlass = new Batch("SceneGlass");
            dyn = new Batch("Dyn"); dynHull = new Batch("DynHull"); dynGlass = new Batch("DynGlass"); mirror = new Batch("Mirror");
            tmp = new Batch("Tmp"); tmpHull = new Batch("TmpHull"); tmpGlass = new Batch("TmpGlass");

            var lgo = new GameObject("Sun");
            sun = lgo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowDistance = 75f;
            QualitySettings.shadowCascades = 1;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.antiAliasing = 4;
            QualitySettings.pixelLightCount = 1;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;

            // a camera that only clears the whole screen (the main camera draws under the top bar)
            var cg = new GameObject("Clear");
            clearCam = cg.AddComponent<Camera>();
            clearCam.depth = -10f; clearCam.cullingMask = 0; clearCam.clearFlags = CameraClearFlags.SolidColor;
        }

        // ------------------------------------------------------------------ materials per look
        Mat MatBalloon => Px ? new Mat(0.25f, 0.25f, 0.12f, 0f) : Neon ? new Mat(0.85f, 1.1f, 3.4f, 0f, 1.3f, 1f) : new Mat(0.7f, 0.85f, 0.35f, 0.85f, 0.04f);
        Mat MatPlastic => Px ? new Mat(0.1f, 0.08f, 0.05f, 0f) : Neon ? new Mat(0.8f, 0.9f, 1.2f, 0f, 0.05f, 1f) : new Mat(0.45f, 0.45f, 0.25f, 0.8f);
        Mat MatMetal => Neon ? new Mat(0.9f, 1.2f, 1.4f, 0f, 0.05f, 1f) : new Mat(0.85f, 1.3f, 0.45f, Px ? 0f : 0.5f);
        Mat MatCloth => Px ? new Mat(0.05f, 0.05f, 0.05f, 0f) : Neon ? new Mat(0.4f, 0.4f, 2.6f, 0f, 0.9f, 1f) : new Mat(0.2f, 0.15f, 0.25f, 0.85f);
        Mat MatStone => Px ? new Mat(0.05f, 0.03f, 0f, 0f) : Neon ? new Mat(0.6f, 0.5f, 2.2f, 0f, 0.35f, 1f) : new Mat(0.2f, 0.12f, 0.12f, 0.6f);
        Mat MatGlow(float e) => new Mat(0.5f, 0.4f, 0.3f, 0f, e);
        Mat MatGlass => new Mat(0.9f, 1.4f, 0.6f, 0f, 0.05f, 0f, 0.65f);

        Color OutlineCol => th.style == Theme.Toon ? th.outline : Color.Lerp(th.outline, Color.black, 0.3f);
        float HullW => Toonish ? 0.045f : 0f;

        /// <summary>A neon body: dark, with its colour glowing at the edges.</summary>
        Color Tone(Color c) => Neon ? Color.Lerp(Color.black, c, 0.38f) : c;

        // ------------------------------------------------------------------ light, haze, sky
        void ApplyLighting(int place)
        {
            string key = th.id + "|" + place;
            if (key == lightKey) return;
            lightKey = key;
            bool night = th.night;
            if (Neon)
            {
                sun.transform.rotation = E(55f, -20f, 0f);
                sun.color = new Color(0.75f, 0.6f, 1f);
                sun.intensity = 0.55f;
                sun.shadowStrength = 0.5f;
                RenderSettings.ambientLight = new Color(0.22f, 0.18f, 0.35f);
            }
            else if (night)
            {
                sun.transform.rotation = E(42f, -32f, 0f);
                sun.color = Color.Lerp(new Color(0.7f, 0.8f, 1f), th.sun, 0.25f);
                sun.intensity = 0.85f;
                sun.shadowStrength = 0.6f;
                RenderSettings.ambientLight = Color.Lerp(th.skyBot, Color.white, 0.25f) * 0.55f;
            }
            else
            {
                float k = (place % 5) / 4f;
                sun.transform.rotation = E(40f + (1f - k) * 12f, 34f - k * 10f, 0f);
                sun.color = Color.Lerp(new Color(1f, 0.97f, 0.9f), new Color(1f, 0.82f, 0.62f), k * (th.fest == Fest.None ? 1f : 0.3f));
                sun.intensity = Px ? 0.9f : 0.78f;
                sun.shadowStrength = Px ? 0.55f : 0.5f;
                RenderSettings.ambientLight = Color.Lerp(th.Sky(true, place), Color.white, 0.3f) * (Px ? 0.5f : 0.4f);
            }
            var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
            sh.AddAmbientLight(RenderSettings.ambientLight);
            RenderSettings.ambientProbe = sh;
        }

        void SetFog(int place)
        {
            var fc = th.Sky(false, place);
            if (!th.night && !Neon) fc = Color.Lerp(fc, th.Sky(true, place), 0.35f);
            Shader.SetGlobalColor("_SiegeFog", new Color(fc.r, fc.g, fc.b, Neon ? 0.85f : th.night ? 0.7f : 0.5f));
            Shader.SetGlobalVector("_SiegeFogRange", new Vector4(camDist + 6f, camDist + 80f, 0f, 0f));
        }

        void Sky(int place)
        {
            back.Clear();
            float zf = 200f;
            float d = camDist + zf;
            float hh = d * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * 1.4f + 20f, hw = hh * 3f;
            back.z = zf;
            var cy = cam.transform.position.y;
            back.Grad(V(0, cy), V(hw, hh), th.Sky(true, place), th.Sky(false, place));
            float sy = cy + hh * 0.25f;
            if (th.night)
            {
                for (int i = 0; i < 70; i++)
                {
                    float x = -hw * 0.6f + (i * 37.3f) % (hw * 1.2f), y = cy + (i * 13.7f) % (hh * 0.9f);
                    float tw = 0.5f + 0.5f * Mathf.Sin(T * (1.3f + i % 5) + i);
                    back.Shape(V(x, y), V(0.45f, 0.45f), new Color(1, 1, 1, 0.3f + 0.6f * tw), Px ? Draw.SRect : Draw.SStar);
                }
            }
            if (Neon)
            {
                back.z = 180f;
                back.Shape(V(0f, cy - hh * 0.05f), V(42f, 42f), th.sun, Draw.SRect, 42f, 0f, 6f, Pat.Rows, 6f, A(th.skyBot, 1f));
                back.Soft(V(0f, cy - hh * 0.05f), V(80f, 80f), A(th.sun, 0.25f));
            }
            else
            {
                var sp = V((place % 2 == 0 ? -1f : 1f) * hw * 0.22f, sy);
                back.Soft(sp, V(40f, 40f), A(th.sun, th.night ? 0.25f : 0.45f));
                if (Px) { back.Rect(sp, V(9f, 9f), th.sun); back.Rect(sp + V(-3f, 3f), V(3f, 3f), Color.Lerp(th.sun, Color.white, 0.6f)); }
                else
                {
                    back.Circle(sp, 10f, th.sun);
                    if (th.night) back.Circle(sp + V(4f, 2.5f), 8.5f, th.Sky(true, place));
                }
            }
            back.Submit(cam);
        }

        // ------------------------------------------------------------------ the frame
        void RenderWorld(Sim s)
        {
            int place = Stages.Place(s.stage);
            cam.backgroundColor = th.Sky(false, place);
            if (clearCam != null) clearCam.backgroundColor = th.bg;
            ApplyLighting(place);
            SetFog(place);
            Sky(place);
            StageMesh(s, place);
            Graphics.DrawMesh(scene.mesh, Matrix4x4.identity, litMat, 0, cam, 0, null, true, true);
            if (sceneHull.Count > 0) Graphics.DrawMesh(sceneHull.mesh, Matrix4x4.identity, hullMat, 0, cam, 0, null, false, false);
            if (sceneGlass.Count > 0) Graphics.DrawMesh(sceneGlass.mesh, Matrix4x4.identity, glassMat, 0, cam, 0, null, false, false);
            Clouds(place);

            dyn.Clear(); dynHull.Clear(); dynGlass.Clear();
            draw.Clear();
            foreach (var b in s.balloons) DrawBalloon(b, s);
            for (int i = 0; i < 2; i++) if (s.pl[i].active) DrawPlayer(i, s.pl[i], s);
            foreach (var sh in s.shots) DrawShot(sh);
            foreach (var d in s.drops) DrawDrop(d);
            foreach (var bl in s.blocks) if (bl.Alive && bl.flash > 0f) dynGlass.AddRounded(M(V3(bl.c.x, bl.c.y, 0f), Vector3.one), V3(bl.h.x + 0.03f, bl.h.y + 0.03f, 0.63f), 0.1f, new Color(1, 1, 1, 0.5f), MatGlow(1f));
            DrawParticles();
            Deco();
            if (s.freezeT > 0f) { draw.z = -2f; draw.Rect(V(0, 4.8f), V(14f, 8f), new Color(0.6f, 0.85f, 1f, 0.1f + 0.04f * Mathf.Sin(T * 6f))); }

            Graphics.DrawMesh(dyn.Build(), Matrix4x4.identity, litMat, 0, cam, 0, null, true, true);
            if (dynHull.Count > 0) Graphics.DrawMesh(dynHull.Build(), Matrix4x4.identity, hullMat, 0, cam, 0, null, false, false);
            if (dynGlass.Count > 0) Graphics.DrawMesh(dynGlass.Build(), Matrix4x4.identity, glassMat, 0, cam, 0, null, false, false);
            if (Neon)
            {
                dyn.MirrorInto(mirror, 0.6f);
                Graphics.DrawMesh(mirror.Build(), Matrix4x4.identity, litMat, 0, cam, 0, null, false, false);
            }
            draw.Submit(cam);
        }

        // ------------------------------------------------------------------ cached models
        Model GetModel(string key, Action build)
        {
            if (models.TryGetValue(key, out var m)) return m;
            tmp.Clear(); tmpHull.Clear(); tmpGlass.Clear();
            build();
            m = new Model
            {
                solid = CopyMesh(tmp, key),
                hull = tmpHull.Count > 0 ? CopyMesh(tmpHull, key + "h") : null,
                glass = tmpGlass.Count > 0 ? CopyMesh(tmpGlass, key + "g") : null,
            };
            if (Neon) { var mb = new Batch("mb"); tmp.MirrorInto(mb, 0.6f); m.mirror = CopyMesh(mb, key + "m"); }
            if (models.Count > 400) models.Clear();
            models[key] = m;
            return m;
        }

        static Mesh CopyMesh(Batch b, string name)
        {
            var src = b.Build();
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.vertices = src.vertices; m.normals = src.normals; m.colors = src.colors;
            var l = new List<Vector4>();
            src.GetUVs(2, l); m.SetUVs(2, l);
            l = new List<Vector4>();
            src.GetUVs(3, l); m.SetUVs(3, l);
            m.triangles = src.triangles;
            m.RecalculateBounds();
            return m;
        }

        void DrawModel(Model m, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var at = Matrix4x4.TRS(pos, rot, scale);
            if (m.solid.vertexCount > 0) Graphics.DrawMesh(m.solid, at, litMat, 0, cam, 0, null, true, true);
            if (m.hull != null) Graphics.DrawMesh(m.hull, at, hullMat, 0, cam, 0, null, false, false);
            if (m.glass != null) Graphics.DrawMesh(m.glass, at, glassMat, 0, cam, 0, null, false, false);
            if (m.mirror != null && Neon)
            {
                // the reflection: the model upside down under the shiny floor (the rotation mirrored too)
                var mr = new Quaternion(-rot.x, rot.y, -rot.z, rot.w);
                Graphics.DrawMesh(m.mirror, Matrix4x4.TRS(new Vector3(pos.x, -pos.y, pos.z), mr, scale), litMat, 0, cam, 0, null, false, false);
            }
        }

        /// <summary>Adds a shape to the model being built (solid + cartoon outline).</summary>
        void AddPart(Batch b, Batch h, Prim p, Matrix4x4 m, Color c, Mat mat, Func<Vector3, Color> fn = null, float hull = -1f)
        {
            b.Add(p, m, c, mat, fn);
            float w = hull < 0f ? HullW : hull;
            if (w > 0f && h != null) h.AddHull(p, m, w, OutlineCol);
        }

        void Box(Batch b, Batch h, Vector3 c, Vector3 half, Quaternion q, Color col, Mat mat, float radius, Func<Vector3, Color> fn = null, float hull = -1f)
        {
            var m = Matrix4x4.TRS(c, q, Vector3.one);
            if (Px || radius <= 0f) b.Add(Prims.Cube, Matrix4x4.TRS(c, q, half), col, mat, fn != null ? (Func<Vector3, Color>)(lp => fn(Vector3.Scale(lp, half))) : null);
            else b.AddRounded(m, half, radius, col, mat, 0f, fn);
            float w = hull < 0f ? HullW : hull;
            if (w > 0f && h != null)
            {
                if (Px || radius <= 0f) h.AddHull(Prims.Cube, Matrix4x4.TRS(c, q, half), w, OutlineCol);
                else h.AddRounded(m, half, radius, OutlineCol, default, w);
            }
        }

        Prim Ball => Px ? Prims.LowSphere : Prims.Sphere;

        // ------------------------------------------------------------------ balloons
        void DrawBalloon(Balloon b, Sim s)
        {
            float r = b.R;
            bool frozen = s.freezeT > 0f;
            var pos = V3(b.p.x, b.p.y, 0f);
            // squash a little when it bounces off the floor or a block top
            float sx = 1f, sy = 1f;
            if (b.kind != Kind.Hex && b.kind != Kind.Boss)
            {
                float h = b.p.y - r;
                if (h < 0.4f && b.v.y > 0f) { float k = 1f - h / 0.4f; sy = 1f - 0.16f * k; sx = 1f + 0.08f * k; pos.y -= r * (1f - sy); }
            }
            float yaw = Mathf.Sin(b.age * 1.3f + b.p.x) * 25f + (b.v.x > 0 ? -10f : 10f);
            var rot = E(0f, yaw, 0f);
            if (b.kind == Kind.Hex) rot = E(Mathf.Sin(b.age * 2f) * 25f, b.age * 90f * Mathf.Sign(b.v.x), b.age * 40f);
            if (b.kind == Kind.Boss) rot = E(0f, Mathf.Clamp(b.v.x, -2f, 2f) * -8f, Mathf.Sin(b.age * 2f) * 6f);

            var m = b.kind == Kind.Boss ? BossModel(b.hitFlash > 0f) : BalloonModel(b.size, b.kind);
            DrawModel(m, pos, rot, V3(sx, sy, sx));

            if (Neon) { draw.z = r * 0.8f; draw.Soft(b.p, V(r * 2.4f, r * 2.4f), A(th.Balloon(b.size, b.kind), 0.45f)); }
            if (frozen && b.kind != Kind.Ice) dynGlass.Add(Ball, M(pos, V3(r * 1.06f, r * 1.06f, r * 1.06f)), new Color(0.75f, 0.92f, 1f, 0.3f), MatGlass);
            if (b.kind == Kind.Boss && b.hitFlash > 0f) dynGlass.Add(Prims.Sphere, M(pos, V3(r * 1.03f, r * 1.03f, r * 1.03f)), new Color(1, 1, 1, 0.45f), MatGlow(1f));
            switch (b.kind)
            {
                case Kind.Bomb:
                {
                    var tip = pos + V3(r * 0.32f, r * 1.32f, -0.05f);
                    float fl = 0.12f + 0.05f * Mathf.Sin(T * 30f);
                    dyn.Add(Prims.Sphere, M(tip, V3(fl, fl, fl)), new Color(1f, 0.8f, 0.3f), MatGlow(1.4f));
                    draw.z = -0.3f;
                    draw.Shape(V(tip.x, tip.y), V(0.22f, 0.22f), new Color(1f, 0.85f, 0.3f, 0.9f), Draw.SStar, 0f, 0f, 0.15f, Pat.None, 0.3f, default, T * 400f);
                    break;
                }
                case Kind.Gold:
                case Kind.Ice:
                    if (Mathf.Repeat(T * 1.3f + b.p.x, 1f) < 0.5f)
                    {
                        draw.z = -r - 0.1f;
                        float k = Mathf.Repeat(T * 1.3f + b.p.x, 1f) * 2f;
                        draw.Shape(b.p + V(-r * 0.35f, r * 0.45f), V(0.25f, 0.25f) * Mathf.Sin(k * Mathf.PI), Color.white, Draw.SStar, 0f, rot: T * 90f);
                    }
                    break;
            }
        }

        Model BalloonModel(int size, int kind)
        {
            string key = "b|" + th.id + "|" + size + "|" + kind;
            return GetModel(key, () =>
            {
                float r = Sim.Radius[size];
                var c = th.Balloon(size, kind);
                var mat = MatBalloon;
                int shape = kind == Kind.Normal ? th.shape : Theme.BRound;
                switch (kind)
                {
                    case Kind.Hex:
                    {
                        var hm = M(Vector3.zero, E(90f, 0f, 0f), V3(r, r * 0.42f, r));
                        AddPart(tmp, tmpHull, Prims.Hex, hm, Tone(c), new Mat(0.85f, 1.2f, Neon ? 2.4f : 0.5f, Px ? 0f : 0.6f, Neon ? 0.35f : 0.06f, Neon ? 1f : 0f));
                        // a raised gem face
                        tmp.Add(Prims.Hex, M(V3(0, 0, -r * 0.2f), E(90f, 0f, 0f), V3(r * 0.62f, r * 0.3f, r * 0.62f)), Color.Lerp(Tone(c), Color.white, 0.25f), new Mat(0.9f, 1.4f, 0.4f, 0f, Neon ? 0.5f : 0.08f));
                        return;
                    }
                    case Kind.Ice:
                        tmpGlass.Add(Prims.Sphere, M(Vector3.zero, V3(r, r, r)), new Color(0.75f, 0.93f, 1f, 0.35f), MatGlass);
                        for (int k = 0; k < 4; k++)
                            tmp.Add(Prims.Hex, M(V3(0, 0, 0), E(k * 47f, k * 70f, k * 31f), V3(r * 0.16f, r * 0.75f, r * 0.16f)), new Color(0.9f, 0.97f, 1f), new Mat(0.9f, 1.5f, 0.6f, 0f, 0.35f));
                        return;
                    case Kind.Bomb:
                        AddPart(tmp, tmpHull, Ball, M(Vector3.zero, V3(r, r, r)), Neon ? new Color(0.3f, 0.12f, 0.02f) : new Color(0.13f, 0.12f, 0.17f), Neon ? new Mat(0.9f, 1.4f, 2.4f, 0f, 0.2f, 0f) : new Mat(0.9f, 1.5f, 0.3f, Px ? 0f : 0.7f));
                        tmp.Add(Prims.Cyl, M(V3(0, r * 0.95f, 0), V3(r * 0.32f, r * 0.12f, r * 0.32f)), new Color(0.5f, 0.5f, 0.55f), MatMetal);
                        tmp.Add(Prims.Cyl, M(V3(r * 0.16f, r * 1.15f, -0.03f), E(0, 0, -30f), V3(0.04f, r * 0.2f, 0.04f)), new Color(0.6f, 0.45f, 0.3f), MatCloth);
                        tmp.Add(Prims.Sphere, M(V3(0, r * 0.1f, -r * 0.82f), V3(r * 0.28f, r * 0.28f, r * 0.12f)), Color.white, new Mat(0.4f, 0.3f, 0f, 0f, Neon ? 0.6f : 0.05f));
                        return;
                    case Kind.Gold:
                        AddPart(tmp, tmpHull, Ball, M(Vector3.zero, V3(r, r, r)), new Color(1f, 0.78f, 0.2f), new Mat(0.85f, 1.6f, 0.6f, Px ? 0f : 0.6f, 0.18f, 1f));
                        tmp.Add(Prims.Cyl, M(V3(0, 0, -r * 0.78f), E(90, 0, 0), V3(r * 0.45f, r * 0.12f, r * 0.45f)), new Color(1f, 0.9f, 0.45f), new Mat(0.9f, 1.6f, 0.4f, 0f, 0.25f));
                        return;
                }
                c = Tone(c);
                switch (shape)
                {
                    case Theme.BEgg:
                        AddPart(tmp, tmpHull, Ball, M(Vector3.zero, V3(r * 0.86f, r * 1.05f, r * 0.86f)), c, mat,
                            lp => Mathf.Abs(lp.y - 0.25f) < 0.11f ? Color.white : Mathf.Abs(lp.y + 0.2f) < 0.09f ? Color.Lerp(c, th.accent, 0.7f) : (lp.y > 0.5f && Mathf.Repeat(Mathf.Atan2(lp.z, lp.x) * 3f, 1f) < 0.5f) ? Color.Lerp(c, Color.white, 0.5f) : c);
                        break;
                    case Theme.BHeart:
                        for (int k = -1; k <= 1; k += 2) AddPart(tmp, tmpHull, Ball, M(V3(k * r * 0.4f, r * 0.22f, 0), V3(r * 0.62f, r * 0.62f, r * 0.55f)), c, mat);
                        AddPart(tmp, tmpHull, Prims.Cone, M(V3(0, -r * 0.36f, 0), E(0, 0, 180f), V3(r * 0.95f, r * 0.62f, r * 0.52f)), c, mat);
                        break;
                    case Theme.BPumpkin:
                        for (int k = 0; k < 8; k++)
                        {
                            float a = k * 45f * Mathf.Deg2Rad;
                            AddPart(tmp, tmpHull, Ball, M(V3(Mathf.Cos(a) * r * 0.5f, 0, Mathf.Sin(a) * r * 0.5f), E(0, -k * 45f, 0), V3(r * 0.52f, r * 0.85f, r * 0.45f)), k % 2 == 0 ? c : Color.Lerp(c, Color.black, 0.12f), mat, null, k == 0 || k == 4 ? -1f : 0f);
                        }
                        tmp.Add(Prims.Cyl, M(V3(0, r * 0.88f, 0), E(0, 0, 12f), V3(r * 0.1f, r * 0.2f, r * 0.1f)), new Color(0.35f, 0.55f, 0.2f), MatCloth);
                        if (r > 0.4f)
                        {
                            var glow = new Mat(0.2f, 0.1f, 0f, 0f, 1.6f);
                            var gc = new Color(1f, 0.85f, 0.3f);
                            for (int k = -1; k <= 1; k += 2) tmp.Add(Prims.Wedge, M(V3(k * r * 0.32f, r * 0.18f, -r * 0.9f), V3(r * 0.15f, r * 0.13f, r * 0.08f)), gc, glow);
                            tmp.Add(Prims.Wedge, M(V3(0, -r * 0.35f, -r * 0.9f), E(0, 0, 180f), V3(r * 0.42f, r * 0.14f, r * 0.08f)), gc, glow);
                        }
                        break;
                    case Theme.BLantern:
                    {
                        AddPart(tmp, tmpHull, Ball, M(Vector3.zero, V3(r * 1.05f, r * 0.85f, r * 1.05f)), c, mat.Glow(0.35f),
                            lp => Mathf.Repeat(Mathf.Atan2(lp.z, lp.x) / (Mathf.PI * 2f) * 10f, 1f) < 0.12f ? Color.Lerp(c, new Color(1f, 0.8f, 0.2f), 0.6f) : c);
                        var gold = new Color(1f, 0.8f, 0.25f);
                        tmp.Add(Prims.Cyl, M(V3(0, r * 0.85f, 0), V3(r * 0.45f, r * 0.08f, r * 0.45f)), gold, MatMetal);
                        tmp.Add(Prims.Cyl, M(V3(0, -r * 0.85f, 0), V3(r * 0.45f, r * 0.08f, r * 0.45f)), gold, MatMetal);
                        tmp.Add(Prims.Cyl, M(V3(0, -r * 1.12f, 0), V3(0.03f, r * 0.2f, 0.03f)), gold, MatMetal);
                        tmp.Add(Prims.Cone, M(V3(0, -r * 1.35f, 0), V3(r * 0.12f, r * 0.1f, r * 0.12f)), new Color(0.9f, 0.1f, 0.12f), MatCloth);
                        break;
                    }
                    case Theme.BBeach:
                    {
                        Color[] seg = { Color.white, c, new Color(0.2f, 0.5f, 1f), Color.white, new Color(1f, 0.85f, 0.2f), new Color(0.2f, 0.75f, 0.4f) };
                        AddPart(tmp, tmpHull, Ball, M(Vector3.zero, V3(r, r, r)), c, mat,
                            lp => lp.y > 0.9f ? Color.white : seg[(int)Mathf.Repeat(Mathf.Floor((Mathf.Atan2(lp.z, lp.x) + Mathf.PI) / (Mathf.PI / 3f)), 6f)]);
                        break;
                    }
                    case Theme.BOrnament:
                    {
                        AddPart(tmp, tmpHull, Ball, M(Vector3.zero, V3(r, r, r)), c, new Mat(0.92f, 1.7f, 0.5f, 0.6f, 0.05f),
                            lp => Mathf.Abs(lp.y) < 0.12f ? new Color(1f, 0.85f, 0.35f) : c);
                        var gold = new Color(0.9f, 0.78f, 0.4f);
                        tmp.Add(Prims.Cyl, M(V3(0, r * 0.98f, 0), V3(r * 0.24f, r * 0.13f, r * 0.24f)), gold, MatMetal);
                        tmp.Add(Prims.Cyl, M(V3(0, r * 1.2f, 0), E(90, 0, 0), V3(r * 0.11f, 0.02f, r * 0.11f)), gold, MatMetal);
                        break;
                    }
                    default:
                        AddPart(tmp, tmpHull, Ball, M(Vector3.zero, V3(r, r, r)), c, mat);
                        // the knot
                        AddPart(tmp, tmpHull, Prims.Cone, M(V3(0, -r * 1.02f, 0), V3(r * 0.13f + 0.03f, r * 0.1f + 0.02f, r * 0.13f + 0.03f)), c, mat);
                        break;
                }
            });
        }

        Model BossModel(bool hurt)
        {
            return GetModel("boss|" + th.id + "|" + hurt, () =>
            {
                float r = Sim.BossR;
                var c = Tone(th.Balloon(3, Kind.Boss));
                AddPart(tmp, tmpHull, Ball, M(Vector3.zero, V3(r, r, r)), c, MatBalloon);
                var ink = Neon ? Color.white : new Color(0.12f, 0.08f, 0.15f);
                var inkM = new Mat(0.6f, 0.6f, 0.1f, 0f, Neon ? 0.8f : 0f);
                for (int k = -1; k <= 1; k += 2)
                {
                    var e = V3(k * r * 0.33f, r * 0.18f, -r * 0.86f);
                    if (hurt)
                    {
                        tmp.Add(Prims.Cube, M(e, E(0, 0, 45f), V3(0.2f, 0.05f, 0.05f)), ink, inkM);
                        tmp.Add(Prims.Cube, M(e, E(0, 0, -45f), V3(0.2f, 0.05f, 0.05f)), ink, inkM);
                    }
                    else
                    {
                        tmp.Add(Prims.Sphere, M(e, V3(0.3f, 0.36f, 0.16f)), Color.white, new Mat(0.9f, 1.2f, 0.1f, 0f, Neon ? 0.4f : 0.02f));
                        tmp.Add(Prims.Sphere, M(e + V3(k * 0.04f, -0.04f, -0.12f), V3(0.14f, 0.16f, 0.08f)), ink, new Mat(0.95f, 2f, 0f, 0f));
                        tmp.Add(Prims.Cube, M(e + V3(0f, 0.44f, -0.06f), E(0, 0, k * -18f), V3(0.27f, 0.06f, 0.06f)), ink, inkM);
                    }
                }
                tmp.Add(Prims.Sphere, M(V3(0, -r * 0.4f, -r * 0.88f), V3(r * 0.34f, hurt ? r * 0.22f : r * 0.1f, 0.12f)), new Color(0.25f, 0.05f, 0.1f), new Mat(0.5f, 0.5f, 0f, 0f));
                // crown
                var gold = new Color(1f, 0.8f, 0.2f);
                tmp.Add(Prims.Cyl, M(V3(0, r * 0.95f, 0), V3(r * 0.5f, 0.18f, r * 0.5f)), gold, MatMetal.Glow(0.1f));
                for (int k = 0; k < 5; k++)
                {
                    float a = (k * 72f + 90f) * Mathf.Deg2Rad;
                    tmp.Add(Prims.Cone, M(V3(Mathf.Cos(a) * r * 0.45f, r * 0.95f + 0.38f, Mathf.Sin(a) * r * 0.45f), V3(0.17f, 0.24f, 0.17f)), gold, MatMetal.Glow(0.1f));
                    tmp.Add(Prims.Sphere, M(V3(Mathf.Cos(a) * r * 0.45f, r * 0.95f + 0.66f, Mathf.Sin(a) * r * 0.45f), V3(0.07f, 0.07f, 0.07f)), new Color(1f, 0.25f, 0.35f), new Mat(0.9f, 1.5f, 0.2f, 0f, 0.4f));
                }
                tmp.Add(Prims.Sphere, M(V3(0, r * 0.95f, -r * 0.5f), V3(0.12f, 0.12f, 0.08f)), new Color(0.3f, 0.5f, 1f), new Mat(0.95f, 2f, 0.3f, 0f, 0.4f));
            });
        }

        // ------------------------------------------------------------------ players
        void DrawPlayer(int i, Player p, Sim s)
        {
            bool blink = p.inv > 0f && !p.Down && Mathf.Repeat(T * 12f, 1f) < 0.35f;
            if (blink) return;
            var oc = Cos.Find(CosOf(i, Cos.Outfit)) ?? Cos.All[0];
            Color body = Tone(oc.c1), pants = Tone(oc.c2);
            var skin = Tone(new Color(1f, 0.8f, 0.64f));
            var cloth = MatCloth; var skinM = Neon ? MatCloth : new Mat(0.3f, 0.25f, 0.2f, Px ? 0f : 0.85f);

            Matrix4x4 root;
            bool ladder = p.onLadder;
            float yaw = ladder ? 180f : -p.face * 38f;
            if (p.Down)
            {
                float wob = Mathf.Sin(T * 3f) * 0.06f;
                root = Matrix4x4.TRS(V3(p.x, p.y + 0.45f + wob, 0f), E(0, 0, p.face * 90f) * E(0, -20f, 0), Vector3.one) * Matrix4x4.Translate(V3(0, -0.5f, 0));
            }
            else root = Matrix4x4.TRS(V3(p.x, p.y, 0f), E(0, yaw, 0), Vector3.one);

            float sw = p.Down ? 0f : Mathf.Sin(p.walk) * (ladder ? 0.6f : (p.moveX != 0 || i != me ? 0.7f : 0.2f));
            void Piece(Vector3 c, Vector3 h, Color col, Mat mat, Matrix4x4 pivot)
            {
                var m = pivot * Matrix4x4.Translate(c);
                if (Px) { dyn.Add(Prims.Cube, m * Matrix4x4.Scale(h), col, mat); return; }
                float rad = Mathf.Min(Mathf.Min(h.x, h.z) * 0.9f, h.y);
                dyn.AddRounded(m, h, rad, col, mat);
                if (HullW > 0f) dynHull.AddRounded(m, h, rad, OutlineCol, default, HullW * 0.7f);
            }
            void Ballp(Vector3 c, Vector3 s3, Color col, Mat mat, bool hull)
            {
                var m = root * Matrix4x4.TRS(c, Quaternion.identity, s3);
                dyn.Add(Ball, m, col, mat);
                if (hull && HullW > 0f) dynHull.AddHull(Ball, m, HullW * 0.7f, OutlineCol);
            }

            // legs swing from the hips
            for (int k = -1; k <= 1; k += 2)
            {
                var hip = root * Matrix4x4.TRS(V3(k * 0.11f, 0.36f + (ladder ? Mathf.Max(0f, sw * k) * 0.12f : 0f), 0f), E(ladder ? 0f : sw * k * 35f, 0, 0), Vector3.one);
                Piece(V3(0, -0.17f, 0), V3(0.085f, 0.16f, 0.09f), pants, cloth, hip);
                Piece(V3(0, -0.31f, -0.05f), V3(0.09f, 0.05f, 0.13f), Tone(new Color(0.25f, 0.18f, 0.15f)), cloth, hip);
            }
            // body and belt
            Piece(V3(0, 0.54f, 0), V3(0.24f, 0.2f, 0.16f), body, cloth, root);
            Piece(V3(0, 0.37f, 0), V3(0.245f, 0.04f, 0.165f), Tone(new Color(0.2f, 0.15f, 0.12f)), cloth, root);
            // arms: on a ladder both reach up; otherwise one arm holds the harpoon gun up
            for (int k = -1; k <= 1; k += 2)
            {
                float lift = ladder ? 150f + Mathf.Max(0f, -sw * k) * 25f : (k == 1 ? 150f : -sw * 30f);
                var sh = root * Matrix4x4.TRS(V3(k * 0.31f, 0.68f, 0f), E(-lift, 0, k * 8f), Vector3.one);
                Piece(V3(0, -0.15f, 0), V3(0.065f, 0.15f, 0.065f), body, cloth, sh);
                Piece(V3(0, -0.32f, 0), V3(0.07f, 0.06f, 0.07f), skin, skinM, sh);
                if (k == 1 && !ladder && !p.Down)
                {
                    var gun = sh * Matrix4x4.Translate(V3(0, -0.36f, 0));
                    dyn.Add(Prims.Cyl, gun * Matrix4x4.TRS(V3(0, -0.12f, 0), Quaternion.identity, V3(0.06f, 0.16f, 0.06f)), Tone(new Color(0.55f, 0.58f, 0.65f)), MatMetal);
                    dyn.Add(Prims.Cone, gun * Matrix4x4.TRS(V3(0, -0.33f, 0), E(180f, 0, 0), V3(0.05f, 0.06f, 0.05f)), Tone(new Color(0.85f, 0.88f, 0.95f)), MatMetal);
                }
            }
            // head, face, cap
            Ballp(V3(0, 0.9f, 0), V3(0.2f, 0.2f, 0.2f), skin, skinM, true);
            if (!ladder)
            {
                var eye = Neon ? Color.white : new Color(0.08f, 0.08f, 0.12f);
                for (int k = -1; k <= 1; k += 2) Ballp(V3(k * 0.07f, 0.92f, -0.18f), V3(0.03f, 0.04f, 0.02f), eye, new Mat(0.9f, 1.5f, 0f, 0f, Neon ? 0.8f : 0f), false);
                Ballp(V3(0, 0.86f, -0.2f), V3(0.035f, 0.03f, 0.03f), skin, skinM, false);
            }
            Ballp(V3(0, 1.0f, 0.01f), V3(0.215f, 0.13f, 0.215f), pants, cloth, true);
            Piece(V3(0, 0.99f, -0.2f), V3(0.13f, 0.022f, 0.1f), pants, cloth, root);

            if (p.Down)
            {
                dynGlass.Add(Prims.Sphere, M(V3(p.x, p.y + 0.5f + Mathf.Sin(T * 3f) * 0.06f, 0f), V3(0.85f, 0.85f, 0.85f)), new Color(0.7f, 0.9f, 1f, 0.18f), MatGlass);
                for (int k = 0; k < 3; k++)
                {
                    float a = T * 4f + k * 2.1f;
                    dyn.Add(Prims.Cone, M(V3(p.x + Mathf.Cos(a) * 0.35f, p.y + 1.05f + Mathf.Sin(a * 2f) * 0.05f, Mathf.Sin(a) * 0.35f), E(0, a * 60f, 0), V3(0.07f, 0.09f, 0.07f)), new Color(1f, 0.9f, 0.3f), MatGlow(0.8f));
                }
            }
            if (p.shield)
            {
                float pulse = 1f + 0.04f * Mathf.Sin(T * 6f);
                dynGlass.Add(Prims.Sphere, M(V3(p.x, p.y + 0.55f, 0f), V3(0.78f, 0.78f, 0.78f) * pulse), new Color(0.5f, 0.9f, 1f, 0.12f), MatGlass.Glow(0.3f));
            }
            if (s.players > 1 && screen == Scr.Play && !p.Down)
                dyn.Add(Prims.Cone, M(V3(p.x, p.y + 1.45f + Mathf.Sin(T * 4f) * 0.05f, 0f), E(180f, T * 120f, 0), V3(0.12f, 0.1f, 0.12f)), i == me ? th.accent : Color.white, MatGlow(0.6f));
        }

        // ------------------------------------------------------------------ harpoons
        void DrawShot(Shot s)
        {
            if (s.kind == 1)
            {
                var bc = Neon ? th.wire : new Color(1f, 0.85f, 0.35f);
                dyn.AddRounded(M(V3(s.x, (s.y0 + s.tip) * 0.5f, 0f), Vector3.one), V3(0.07f, Mathf.Max(0.08f, (s.tip - s.y0) * 0.5f), 0.07f), 0.07f, bc, MatGlow(0.9f));
                return;
            }
            if (s.stuck > 0f && s.stuck < 0.8f && Mathf.Repeat(T * 10f, 1f) < 0.4f) return;
            string w = CosOf(s.owner, Cos.WireKind);
            var cos = Cos.Find(w);
            Color c1 = th.wire, c2 = Color.Lerp(th.wire, Color.black, 0.3f);
            if (cos != null && w != "wi_theme" && w != "wi_rainbow") { c1 = cos.c1; c2 = cos.c2; }
            if (!Neon && th.style == Theme.Toon && w == "wi_theme") { c1 = new Color(0.85f, 0.87f, 0.95f); c2 = new Color(0.55f, 0.58f, 0.7f); }
            var wm = w == "wi_laser" || Neon ? MatGlow(1.1f) : w == "wi_gold" ? MatMetal : new Mat(0.6f, 0.8f, 0.3f, 0f);
            if (w == "wi_laser")
            {
                dyn.AddRounded(M(V3(s.x, (s.y0 + s.tip) * 0.5f, 0f), Vector3.one), V3(0.05f, Mathf.Max(0.06f, (s.tip - s.y0) * 0.5f), 0.05f), 0.05f, c2, MatGlow(1.5f));
                dynGlass.AddRounded(M(V3(s.x, (s.y0 + s.tip) * 0.5f, 0f), Vector3.one), V3(0.13f, Mathf.Max(0.14f, (s.tip - s.y0) * 0.5f), 0.13f), 0.12f, new Color(c1.r, c1.g, c1.b, 0.35f), MatGlow(1f));
            }
            else
            {
                // a twisted cable: a helix of short links
                float step = 0.13f, rad = w == "wi_rope" ? 0.05f : 0.06f;
                var prev = V3(s.x + rad, s.y0, 0f);
                int k = 0;
                for (float y = s.y0 + step; y <= s.tip; y += step, k++)
                {
                    float a = y * 9f;
                    var cur = V3(s.x + Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
                    Color c = w == "wi_rainbow" ? Color.HSVToRGB(Mathf.Repeat(k * 0.05f + T * 0.5f, 1f), 0.75f, 1f) : (k % 2 == 0 ? c1 : c2);
                    var mid = (prev + cur) * 0.5f;
                    var dir = cur - prev;
                    float th2 = w == "wi_rope" ? 0.05f : w == "wi_gold" ? 0.045f : 0.035f;
                    dyn.Add(Prims.Cube, Matrix4x4.TRS(mid, Quaternion.FromToRotation(Vector3.up, dir.normalized), V3(th2, dir.magnitude * 0.55f, th2)), c, wm);
                    prev = cur;
                }
            }
            var tipC = Neon ? th.wire : new Color(0.82f, 0.85f, 0.92f);
            if (s.stuck > 0f) dyn.Add(Prims.Sphere, M(V3(s.x, s.tip - 0.1f, 0f), V3(0.16f, 0.13f, 0.16f)), new Color(1f, 0.5f, 0.65f), new Mat(0.8f, 1.2f, 0.3f, 0f, 0.15f));
            else dyn.Add(Prims.Cone, M(V3(s.x, s.tip - 0.08f, 0f), V3(0.13f, 0.16f, 0.13f)), tipC, Neon ? MatGlow(1f) : MatMetal);
        }

        // ------------------------------------------------------------------ items
        void DrawDrop(Drop d)
        {
            if (d.life < 2f && Mathf.Repeat(T * 8f, 1f) < 0.35f) return;
            var p = V3(d.p.x, d.p.y + Mathf.Sin(T * 4f + d.p.x) * 0.06f, 0f);
            var spin = E(0, T * 110f, 0);
            Color bg = ItemColour(d.type);
            bool orb = d.type != Item.Fruit && d.type != Item.Coin;
            if (orb)
            {
                dynGlass.Add(Prims.Sphere, M(p, V3(0.34f, 0.34f, 0.34f)), new Color(bg.r, bg.g, bg.b, 0.22f), MatGlass.Glow(0.2f));
                draw.z = 0.4f;
                draw.Soft(V(p.x, p.y), V(0.75f, 0.75f), A(bg, 0.35f));
            }
            var metal = new Color(0.85f, 0.88f, 0.95f);
            Matrix4x4 R(Vector3 off, Vector3 sc, Quaternion q) => Matrix4x4.TRS(p, spin, Vector3.one) * Matrix4x4.TRS(off, q, sc);
            var I = Quaternion.identity;
            switch (d.type)
            {
                case Item.Double:
                    for (int k = -1; k <= 1; k += 2) { dyn.Add(Prims.Cyl, R(V3(k * 0.08f, -0.04f, 0), V3(0.03f, 0.12f, 0.03f), I), metal, MatMetal); dyn.Add(Prims.Cone, R(V3(k * 0.08f, 0.13f, 0), V3(0.07f, 0.07f, 0.07f), I), metal, MatMetal); }
                    break;
                case Item.Sticky:
                    dyn.Add(Prims.Cyl, R(V3(0, -0.05f, 0), V3(0.03f, 0.13f, 0.03f), I), metal, MatMetal);
                    dyn.Add(Prims.Sphere, R(V3(0, 0.12f, 0), V3(0.1f, 0.09f, 0.1f), I), new Color(1f, 0.5f, 0.65f), MatBalloon);
                    break;
                case Item.Vulcan:
                    for (int k = -1; k <= 1; k++) dyn.AddRounded(R(V3(k * 0.1f, (k == 0 ? 0.05f : -0.03f), 0), Vector3.one, I), V3(0.035f, 0.09f, 0.035f), 0.035f, new Color(1f, 0.82f, 0.3f), MatGlow(0.5f));
                    break;
                case Item.Shield:
                    for (int k = 0; k < 12; k++) { float a = k * 30f * Mathf.Deg2Rad; dyn.Add(Prims.Sphere, R(V3(Mathf.Cos(a) * 0.16f, Mathf.Sin(a) * 0.16f, 0), V3(0.045f, 0.045f, 0.045f), I), new Color(0.4f, 0.95f, 1f), MatGlow(0.7f)); }
                    break;
                case Item.Freeze:
                    dyn.Add(Prims.Cyl, R(Vector3.zero, V3(0.18f, 0.04f, 0.18f), E(90, 0, 0)), Color.white, MatPlastic);
                    dyn.Add(Prims.Cube, R(V3(0, 0.06f, -0.05f), V3(0.015f, 0.08f, 0.01f), I), new Color(0.1f, 0.1f, 0.2f), MatPlastic);
                    dyn.Add(Prims.Cube, R(V3(0.05f, 0, -0.05f), V3(0.06f, 0.015f, 0.01f), I), new Color(0.1f, 0.1f, 0.2f), MatPlastic);
                    break;
                case Item.Dynamite:
                    dyn.Add(Prims.Cyl, R(Vector3.zero, V3(0.08f, 0.17f, 0.08f), I), new Color(0.85f, 0.15f, 0.15f), MatPlastic);
                    dyn.Add(Prims.Sphere, R(V3(0.04f, 0.24f, 0), V3(0.05f, 0.05f, 0.05f) * (1f + 0.3f * Mathf.Sin(T * 25f)), I), new Color(1f, 0.8f, 0.2f), MatGlow(1.5f));
                    break;
                case Item.Slow:
                    dyn.Add(Prims.Cone, R(V3(0, 0.08f, 0), V3(0.12f, 0.08f, 0.12f), E(180, 0, 0)), new Color(0.85f, 0.75f, 1f), MatPlastic.Glow(0.2f));
                    dyn.Add(Prims.Cone, R(V3(0, -0.08f, 0), V3(0.12f, 0.08f, 0.12f), I), new Color(0.85f, 0.75f, 1f), MatPlastic.Glow(0.2f));
                    dyn.Add(Prims.Cyl, R(V3(0, 0.17f, 0), V3(0.13f, 0.015f, 0.13f), I), new Color(0.6f, 0.45f, 0.3f), MatPlastic);
                    dyn.Add(Prims.Cyl, R(V3(0, -0.17f, 0), V3(0.13f, 0.015f, 0.13f), I), new Color(0.6f, 0.45f, 0.3f), MatPlastic);
                    break;
                case Item.Life:
                    for (int k = -1; k <= 1; k += 2) dyn.Add(Prims.Sphere, R(V3(k * 0.07f, 0.04f, 0), V3(0.1f, 0.1f, 0.08f), I), new Color(1f, 0.25f, 0.35f), MatBalloon);
                    dyn.Add(Prims.Cone, R(V3(0, -0.07f, 0), V3(0.16f, 0.1f, 0.08f), E(0, 0, 180f)), new Color(1f, 0.25f, 0.35f), MatBalloon);
                    break;
                case Item.Fruit:
                {
                    var fc = FruitColour(d.fruit);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        dyn.Add(Prims.Sphere, R(V3(k * 0.12f, -0.08f, 0), V3(0.14f, 0.14f, 0.14f), I), fc, MatBalloon);
                        dyn.Add(Prims.Cube, R(V3(k * 0.06f, 0.12f, 0), V3(0.015f, 0.14f, 0.015f), E(0, 0, k * 25f)), new Color(0.3f, 0.55f, 0.2f), MatCloth);
                    }
                    break;
                }
                case Item.Coin:
                    dyn.Add(Prims.Cyl, M(p, E(90, T * 200f, 0), V3(0.24f, 0.04f, 0.24f)), new Color(1f, 0.78f, 0.2f), MatMetal.Glow(0.2f));
                    break;
            }
        }

        static Color ItemColour(int t) => t switch
        {
            Item.Double => new Color(1f, 0.82f, 0.4f),
            Item.Sticky => new Color(1f, 0.56f, 0.64f),
            Item.Vulcan => new Color(0.56f, 0.83f, 1f),
            Item.Shield => new Color(0.5f, 0.95f, 0.7f),
            Item.Freeze => new Color(0.8f, 0.9f, 1f),
            Item.Dynamite => new Color(1f, 0.62f, 0.11f),
            Item.Slow => new Color(0.85f, 0.75f, 1f),
            Item.Life => new Color(1f, 0.6f, 0.7f),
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

        // ------------------------------------------------------------------ particles
        void DrawParticles()
        {
            foreach (var q in particles)
            {
                float k = q.life / q.max;
                var c = A(q.c, q.c.a * (1f - k));
                var p3 = V3(q.p.x, q.p.y, q.z);
                float sz = q.size * (1f - k * 0.6f);
                switch (q.style)
                {
                    case 7:
                        draw.z = -0.5f;
                        draw.Shape(q.p, V(q.size, q.size) * (0.6f + k * 0.9f), new Color(0, 0, 0, 0), Draw.SRect, q.size * (0.6f + k * 0.9f), 0.07f * (1f - k) + 0.01f, 0f, Pat.None, 0.3f, A(q.c, 0.8f * (1f - k)));
                        break;
                    case 0:
                        dyn.Add(Prims.Cube, M(p3, E(q.rot + q.spin * q.life, q.rot * 2f, q.spin * q.life * 0.5f), V3(sz, sz * 0.7f, sz * 0.5f)), q.c, Neon ? MatGlow(0.8f) : MatBalloon);
                        break;
                    case 1:
                        dyn.Add(Prims.Cube, M(p3, E(q.rot + q.spin * q.life, q.spin * q.life, 0), V3(sz * 1.3f, sz * 0.7f, 0.01f)), q.c, MatPlastic.Glow(0.2f));
                        break;
                    case 2: draw.z = q.z - 0.5f; draw.Shape(q.p, V(q.size, q.size) * 1.8f, c, Draw.SStar, 0f, 0f, 0.05f, Pat.None, 0.3f, default, q.rot + q.spin * q.life); break;
                    case 3: dyn.Add(Prims.Sphere, M(p3, V3(sz, sz, sz)), q.c, MatBalloon); break;
                    case 4: draw.z = q.z - 0.5f; draw.Line(q.p, q.p - q.v * 0.04f, 0.05f, c); break;
                    case 5: dynGlass.Add(Prims.Sphere, M(p3, V3(sz, sz, sz) * 1.5f), new Color(q.c.r, q.c.g, q.c.b, 0.15f * (1f - k)), MatGlass); break;
                    case 6: dyn.Add(Prims.Sphere, M(p3, V3(sz, sz, sz) * 0.8f), q.c, MatGlow(1.6f)); break;
                }
            }
        }

        // ------------------------------------------------------------------ the stage: floor, frame, ladders, blocks, landmark, scenery
        void StageMesh(Sim s, int place)
        {
            var sb = new System.Text.StringBuilder(64);
            sb.Append(th.id).Append('|').Append(place).Append('|').Append(s.stage).Append('|');
            foreach (var bl in s.blocks) sb.Append(bl.Alive ? (char)('0' + Mathf.Clamp(bl.steel ? 9 : bl.hp, 0, 9)) : 'x');
            string key = sb.ToString();
            if (key == sceneKey) return;
            sceneKey = key;
            scene.Clear(); sceneHull.Clear(); sceneGlass.Clear();
            Floor();
            Pillars();
            foreach (var l in s.ladders) Ladder3D(l);
            foreach (var bl in s.blocks) if (bl.Alive) Block3D(bl);
            Landmark3D(place);
            Props(place);
            scene.Build(); sceneHull.Build(); sceneGlass.Build();
        }

        void Floor()
        {
            var g = th.ground; var top = th.groundTop;
            if (Neon)
            {
                // a black mirror with a glowing grid running to the horizon
                sceneGlass.Add(Prims.Cube, M(V3(0, -0.02f, 40f), V3(120f, 0.02f, 46f)), new Color(0.03f, 0.02f, 0.08f, 0.6f), new Mat(0.95f, 1.6f, 0f, 0f, 0f, 0f, 0.1f));
                scene.Add(Prims.Cube, M(V3(0, -1.0f, -6.05f), V3(120f, 1f, 0.05f)), new Color(0.04f, 0.03f, 0.1f), new Mat(0.5f, 0.5f, 0f, 0f));
                var gl = th.groundTop;
                for (int i = -30; i <= 30; i++) scene.Add(Prims.Cube, M(V3(i * 2f, 0.003f, 40f), V3(0.035f, 0.004f, 46f)), gl, MatGlow(Mathf.Abs(i) % 5 == 0 ? 1.4f : 0.8f));
                for (int k = 0; k < 24; k++) { float z = -5f + k * k * 0.22f; scene.Add(Prims.Cube, M(V3(0, 0.003f, z), V3(120f, 0.004f, 0.035f)), gl, MatGlow(0.9f)); }
                scene.Add(Prims.Cube, M(V3(0, 0.006f, -2.6f), V3(Sim.HalfW + 0.4f, 0.006f, 0.05f)), th.accent, MatGlow(1.6f));
                return;
            }
            var mat = MatStone;
            // the far ground to the horizon
            scene.Add(Prims.Cube, M(V3(0, -0.55f, 45f), V3(160f, 0.5f, 45f)), Color.Lerp(g, th.far, 0.35f), mat);
            // the arena: a slab with a top of strips (tiles in the pixel look)
            scene.Add(Prims.Cube, M(V3(0, -0.9f, 0.6f), V3(60f, 0.78f, 6.6f)), g, mat);
            var top2 = Color.Lerp(top, g, th.fest == Fest.Christmas || th.fest == Fest.Summer ? 0.12f : Px ? 0.35f : 0.8f);
            for (int i = -30; i < 30; i++)
            {
                if (Px)
                    for (int k = -6; k < 7; k++)
                        scene.Add(Prims.Cube, M(V3(i + 0.5f, -0.07f, k + 0.5f), V3(0.5f, 0.07f, 0.5f)), ((i + k) & 1) == 0 ? top : top2, mat);
                else
                    scene.Add(Prims.Cube, M(V3(i + 0.5f, -0.07f, 0.6f), V3(0.5f, 0.07f, 6.6f)), (i & 1) == 0 ? top : top2, MatPlastic);
            }
            if (th.fest == Fest.Christmas)
                for (int i = 0; i < 14; i++) scene.Add(Prims.Sphere, M(V3(-26f + i * 4.1f, -0.05f, 4.5f + (i % 3)), V3(1.4f, 0.35f, 0.9f)), Color.white, MatPlastic);
        }

        void Pillars()
        {
            for (int k = -1; k <= 1; k += 2)
            {
                float x = k * (Sim.HalfW + 0.5f);
                if (Px)
                {
                    for (int i = 0; i < 11; i++)
                        scene.Add(Prims.Cube, M(V3(x, 0.5f + i, 0.3f), V3(0.45f, 0.5f, 0.6f)), i % 2 == 0 ? th.steel : Color.Lerp(th.steel, Color.black, 0.15f), MatStone);
                    scene.Add(Prims.Cube, M(V3(x, 11.2f, 0.3f), V3(0.6f, 0.2f, 0.75f)), th.blockEdge, MatStone);
                }
                else if (Neon)
                {
                    scene.Add(Prims.Cyl, M(V3(x, 5.5f, 0.3f), V3(0.22f, 5.5f, 0.22f)), new Color(0.05f, 0.04f, 0.1f), new Mat(0.9f, 1.4f, 2f, 0f, 0f, 0f));
                    for (int i = 0; i < 6; i++) scene.Add(Prims.Cyl, M(V3(x, 0.3f + i * 2.1f, 0.3f), V3(0.26f, 0.04f, 0.26f)), th.groundTop, MatGlow(1.4f));
                    scene.Add(Prims.Sphere, M(V3(x, 11.3f, 0.3f), V3(0.32f, 0.32f, 0.32f)), th.accent, MatGlow(1.3f));
                }
                else
                {
                    // candy-cane posts with a ball on top
                    var c1 = th.fest == Fest.Halloween ? new Color(0.35f, 0.3f, 0.38f) : Color.white;
                    var c2 = th.fest == Fest.Halloween ? new Color(0.25f, 0.2f, 0.28f) : th.fest == Fest.LunarNewYear ? new Color(1f, 0.8f, 0.2f) : th.accent;
                    for (int i = 0; i < 22; i++)
                        scene.Add(Prims.Cyl, M(V3(x, 0.25f + i * 0.5f, 0.3f), V3(0.3f, 0.25f, 0.3f)), i % 2 == 0 ? c1 : c2, MatPlastic);
                    var m = M(V3(x, 5.5f, 0.3f), V3(0.3f, 5.5f, 0.3f));
                    if (HullW > 0f) sceneHull.AddHull(Prims.Cyl, m, HullW, OutlineCol);
                    var bm = M(V3(x, 11f, 0.3f), V3(0.5f, 0.5f, 0.5f));
                    scene.Add(Prims.Sphere, bm, th.balloons[k > 0 ? 3 : 2], MatBalloon);
                    if (HullW > 0f) sceneHull.AddHull(Prims.Sphere, bm, HullW, OutlineCol);
                }
            }
        }

        void Ladder3D(Ladder l)
        {
            var c = Tone(th.ladder);
            float hw = 0.36f, z = 0.42f, h = (l.y1 - l.y0) * 0.5f;
            var mat = Neon ? MatGlow(0.8f) : MatPlastic;
            for (int k = -1; k <= 1; k += 2) Box(scene, sceneHull, V3(l.x + k * hw, l.y0 + h, z), V3(0.06f, h, 0.06f), Quaternion.identity, c, mat, 0.05f);
            for (float y = l.y0 + 0.3f; y < l.y1; y += 0.42f)
                scene.Add(Px ? Prims.Cube : Prims.Cyl, M(V3(l.x, y, z), E(0, 0, 90f), V3(0.04f, hw, 0.04f)), c, mat);
        }

        void Block3D(Block b)
        {
            var col = b.steel ? th.steel : th.block;
            var edge = b.steel ? th.steelEdge : th.blockEdge;
            var h = V3(b.h.x, b.h.y, 0.6f);
            var c = V3(b.c.x, b.c.y, 0f);
            if (Neon)
            {
                scene.AddRounded(M(c, Vector3.one), h, 0.08f, new Color(0.04f, 0.03f, 0.09f), new Mat(0.9f, 1.4f, 0.4f, 0f));
                // glowing edges on the front and the back
                for (int f = -1; f <= 1; f += 2)
                {
                    float z = f * h.z;
                    scene.Add(Prims.Cube, M(V3(c.x, c.y + h.y, z), V3(h.x, 0.025f, 0.025f)), col, MatGlow(1.5f));
                    scene.Add(Prims.Cube, M(V3(c.x, c.y - h.y, z), V3(h.x, 0.025f, 0.025f)), col, MatGlow(1.5f));
                    scene.Add(Prims.Cube, M(V3(c.x - h.x, c.y, z), V3(0.025f, h.y, 0.025f)), col, MatGlow(1.5f));
                    scene.Add(Prims.Cube, M(V3(c.x + h.x, c.y, z), V3(0.025f, h.y, 0.025f)), col, MatGlow(1.5f));
                }
                return;
            }
            if (Px && !b.steel)
            {
                // bricks with mortar between them
                scene.Add(Prims.Cube, M(c, h - V3(0.02f, 0.02f, 0.02f)), edge, MatStone);
                int rows = Mathf.Max(1, Mathf.RoundToInt(h.y * 2f / 0.32f));
                float rh = h.y * 2f / rows;
                for (int row = 0; row < rows; row++)
                {
                    float y = c.y - h.y + rh * (row + 0.5f);
                    float off = row % 2 == 0 ? 0f : 0.3f;
                    for (float x0 = c.x - h.x - off; x0 < c.x + h.x - 0.01f; x0 += 0.6f)
                    {
                        float l = Mathf.Max(x0, c.x - h.x), r2 = Mathf.Min(x0 + 0.6f, c.x + h.x);
                        if (r2 - l < 0.05f) continue;
                        float shade = 0.92f + 0.08f * Mathf.Sin(x0 * 7.3f + row * 2.1f);
                        scene.Add(Prims.Cube, M(V3((l + r2) * 0.5f, y, c.z), V3((r2 - l) * 0.5f - 0.025f, rh * 0.5f - 0.025f, h.z)), col * shade, MatPlastic);
                    }
                }
            }
            else
            {
                Box(scene, sceneHull, c, h, Quaternion.identity, col, b.steel ? MatMetal : MatPlastic, Px ? 0f : 0.12f);
                if (!Px && !b.steel)
                    scene.AddRounded(M(c + V3(0, h.y * 0.55f, -0.02f), Vector3.one), V3(h.x - 0.08f, h.y * 0.32f, h.z - 0.06f), 0.08f, Color.Lerp(col, Color.white, 0.35f), MatPlastic);
            }
            if (b.steel)
                for (int kx = -1; kx <= 1; kx += 2)
                    for (int ky = -1; ky <= 1; ky += 2)
                        scene.Add(Ball, M(V3(c.x + kx * (h.x - 0.14f), c.y + ky * (h.y - 0.11f), -h.z), V3(0.06f, 0.06f, 0.04f)), edge, MatMetal);
            if (!b.steel && b.hp >= 2)
            {
                scene.Add(Prims.Cube, M(V3(c.x - 0.15f, c.y + 0.05f, -h.z - 0.01f), E(0, 0, 35f), V3(0.2f, 0.02f, 0.01f)), Color.Lerp(edge, Color.black, 0.4f), MatStone);
                scene.Add(Prims.Cube, M(V3(c.x + 0.08f, c.y - 0.06f, -h.z - 0.01f), E(0, 0, -25f), V3(0.15f, 0.02f, 0.01f)), Color.Lerp(edge, Color.black, 0.4f), MatStone);
            }
        }

        // ------------------------------------------------------------------ landmarks, in 3D behind the play field
        const float LZ = 11f, LK = 1.45f;
        Color LFar => Neon ? Color.Lerp(Color.black, th.far, 0.25f) : th.far;
        Color LDetail => Neon ? th.farEdge : Color.Lerp(th.far, th.farEdge, 0.45f);

        /// <summary>A piece of the landmark: x/y as in the old flat layout, hx/hy/hz half size, z further back.</summary>
        void LM(Prim p, float x, float y, float hx, float hy, float hz, float z = 0f, Quaternion? q = null, bool detail = false, Color? col = null)
        {
            if (Px && p == Prims.Sphere) p = Prims.LowSphere;
            if (Px && p == Prims.Cyl) p = Prims.Cube;
            var m = Matrix4x4.TRS(V3(x * LK, y * LK, LZ + z * LK), q ?? Quaternion.identity, V3(hx * LK, hy * LK, hz * LK));
            var c = col ?? (detail ? LDetail : LFar);
            var mat = Neon && detail ? MatGlow(1.4f) : MatStone;
            scene.Add(p, m, c, mat);
            if (HullW > 0f && !detail) sceneHull.AddHull(p, m, 0.06f, OutlineCol);
        }

        void Landmark3D(int place)
        {
            switch (place)
            {
                case 0: // Athens: the Acropolis hill and the Parthenon
                    LM(Prims.Sphere, 3.5f, -0.6f, 7f, 2.2f, 5f, 2f);
                    LM(Prims.Cube, 3.5f, 1.75f, 3.3f, 0.2f, 1.6f);
                    LM(Prims.Cube, 3.5f, 2.05f, 3.1f, 0.12f, 1.45f);
                    for (int row = 0; row < 2; row++)
                        for (int i = 0; i < 8; i++) LM(Prims.Cyl, 0.75f + i * 0.79f, 2.95f, 0.17f, 0.8f, 0.17f, row * 2.2f - 1.1f, null, row == 1);
                    LM(Prims.Cube, 3.5f, 3.9f, 3.1f, 0.18f, 1.45f);
                    LM(Prims.Wedge, 3.5f, 4.45f, 3.1f, 0.38f, 1.4f);
                    break;
                case 1: // Mt Fuji and a pagoda
                    LM(Prims.Cone, 3.5f, 2.6f, 7.5f, 2.6f, 5f, 8f);
                    LM(Prims.Cone, 3.5f, 4.45f, 2.38f, 0.82f, 1.6f, 8f, null, false, Color.Lerp(th.far, Color.white, Neon ? 0.3f : 0.88f));
                    for (int i = 0; i < 4; i++)
                    {
                        float y = 0.6f + i * 1.0f;
                        LM(Prims.Cube, -6.5f, y, 0.55f - i * 0.08f, 0.4f, 0.55f - i * 0.08f);
                        LM(Prims.Pyramid, -6.5f, y + 0.47f, 1.15f - i * 0.12f, 0.2f, 1.15f - i * 0.12f, 0f, null, true);
                    }
                    LM(Prims.Cyl, -6.5f, 4.75f, 0.05f, 0.4f, 0.05f, 0f, null, true);
                    break;
                case 2: // Paris: the Eiffel Tower and a row of houses
                {
                    float x = 3.8f;
                    for (int kx = -1; kx <= 1; kx += 2)
                        for (int kz = -1; kz <= 1; kz += 2)
                            LM(Prims.Cube, x + kx * 1.15f, 1.6f, 0.16f, 1.75f, 0.16f, kz * 1.15f, E(-kz * 18f, 0, kx * 18f));
                    LM(Prims.Cube, x, 3.25f, 1.1f, 0.12f, 1.1f);
                    for (int kx = -1; kx <= 1; kx += 2)
                        for (int kz = -1; kz <= 1; kz += 2)
                            LM(Prims.Cube, x + kx * 0.4f, 4.9f, 0.11f, 1.7f, 0.11f, kz * 0.4f, E(-kz * 6f, 0, kx * 6f));
                    LM(Prims.Cube, x, 6.6f, 0.42f, 0.1f, 0.42f, 0f, null, true);
                    LM(Prims.Pyramid, x, 7.45f, 0.18f, 0.85f, 0.18f);
                    for (int i = 0; i < 5; i++)
                    {
                        float bx = -8f + i * 1.75f, bh = 1.2f + (i % 2) * 0.4f;
                        LM(Prims.Cube, bx, bh * 0.5f, 0.8f, bh * 0.5f, 0.9f, 1f);
                        LM(Prims.Wedge, bx, bh + 0.25f, 0.8f, 0.25f, 0.9f, 1f, null, true);
                        for (int w = -1; w <= 1; w++) LM(Prims.Cube, bx + w * 0.45f, bh * 0.55f, 0.12f, 0.18f, 0.02f, 0.08f, null, true);
                    }
                    break;
                }
                case 3: // Giza: the pyramids
                    LM(Prims.Pyramid, -1f, 2.3f, 4.2f, 2.3f, 4.2f, 6f);
                    LM(Prims.Pyramid, 5.5f, 1.7f, 3.1f, 1.7f, 3.1f, 2f);
                    LM(Prims.Pyramid, -7.5f, 1.1f, 2.0f, 1.1f, 2.0f, 0f);
                    LM(Prims.Pyramid, -1f, 4.2f, 0.62f, 0.34f, 0.62f, 6f, null, false, Color.Lerp(th.far, Color.white, 0.5f));
                    break;
                case 4: // London: Big Ben and Westminster
                {
                    float x = -4.5f;
                    LM(Prims.Cube, x, 3.0f, 0.85f, 3.0f, 0.85f);
                    LM(Prims.Cube, x, 6.4f, 0.95f, 0.45f, 0.95f);
                    LM(Prims.Cyl, x, 6.4f, 0.55f, 0.04f, 0.55f, -0.95f, E(90, 0, 0), false, Neon ? th.farEdge : new Color(0.98f, 0.95f, 0.85f));
                    LM(Prims.Cube, x, 6.55f, 0.03f, 0.35f, 0.02f, -1.0f, null, true);
                    LM(Prims.Cube, x + 0.12f, 6.4f, 0.25f, 0.03f, 0.02f, -1.0f, null, true);
                    LM(Prims.Pyramid, x, 7.6f, 0.9f, 0.85f, 0.9f);
                    LM(Prims.Cyl, x, 8.6f, 0.05f, 0.35f, 0.05f, 0f, null, true);
                    LM(Prims.Cube, 2.5f, 1.4f, 6.2f, 1.4f, 1.2f, 1f);
                    for (int i = 0; i < 9; i++) LM(Prims.Pyramid, -3.2f + i * 1.4f, 3.05f, 0.25f, 0.35f, 0.25f, 0.4f, null, true);
                    for (int i = 0; i < 12; i++) LM(Prims.Cube, -3.4f + i * 1.05f, 1.6f, 0.15f, 0.4f, 0.02f, -0.22f, null, true);
                    break;
                }
                case 5: // New York: a skyline with lit windows
                {
                    float[] hs = { 2.4f, 3.6f, 2.0f, 5.0f, 3.1f, 6.6f, 2.8f, 4.2f, 3.4f, 2.2f, 4.8f, 2.6f };
                    var win = th.night || Neon ? new Color(1f, 0.85f, 0.45f) : LDetail;
                    for (int i = 0; i < hs.Length; i++)
                    {
                        float x = -9.2f + i * 1.65f, h = hs[i], z = (i % 3) * 1.2f;
                        LM(Prims.Cube, x, h * 0.5f, 0.7f, h * 0.5f, 0.7f, z);
                        for (int k = 0; k < (int)(h / 0.8f); k++)
                            LM(Prims.Cube, x, 0.45f + k * 0.8f, 0.48f, 0.12f, 0.02f, z - 0.7f, null, true, win);
                    }
                    LM(Prims.Pyramid, -9.2f + 5 * 1.65f, 7.3f, 0.35f, 0.7f, 0.35f, 2.4f);
                    LM(Prims.Cyl, -9.2f + 5 * 1.65f, 8.3f, 0.05f, 0.5f, 0.05f, 2.4f, null, true);
                    break;
                }
                case 6: // Rio: Sugarloaf, the bay and a cable car
                    LM(Prims.Sphere, 4.8f, 0f, 2.6f, 5.2f, 2.6f, 3f);
                    LM(Prims.Sphere, -1.2f, 0f, 2.2f, 3.4f, 2.2f, 1f);
                    LM(Prims.Sphere, -7f, 0f, 3.2f, 2.0f, 2.6f, 0f);
                    LM(Prims.Cube, 0f, 0.05f, 20f, 0.05f, 4f, -1f, null, false, Neon ? th.farEdge * 0.3f : Color.Lerp(new Color(0.35f, 0.65f, 0.9f), th.far, th.night ? 0.7f : 0.15f));
                    LM(Prims.Cube, 2f, 4.15f, 2.6f, 0.02f, 0.02f, 2f, E(0, 0, 21f), true);
                    LM(Prims.Cube, 1.9f, 3.85f, 0.3f, 0.22f, 0.2f, 2f, null, false, new Color(0.9f, 0.3f, 0.3f));
                    break;
                case 7: // Sydney: the Opera House and the bridge
                {
                    var white = Neon ? LFar : Color.Lerp(th.far, Color.white, 0.8f);
                    for (int i = 0; i < 5; i++)
                    {
                        float x = -6.5f + i * 1.1f, h = 2.4f - Mathf.Abs(i - 1.5f) * 0.4f;
                        LM(Prims.Cone, x, 0.8f + h * 0.5f, 0.9f, h * 0.5f, 0.7f, 0f, E(0, 0, -20f), false, white);
                    }
                    LM(Prims.Cube, -4.3f, 0.45f, 3.6f, 0.45f, 1.2f);
                    for (int k = 0; k <= 16; k++)
                    {
                        float a = Mathf.PI * k / 16f;
                        LM(Prims.Cube, 4.8f - Mathf.Cos(a) * 4.2f, 0.6f + Mathf.Sin(a) * 3.0f, 0.18f, 0.18f, 0.5f, 2f, E(0, 0, -Mathf.Cos(a) * 55f), true);
                    }
                    LM(Prims.Cube, 4.8f, 1.8f, 4.9f, 0.1f, 0.6f, 2f);
                    LM(Prims.Cube, 0.4f, 1.6f, 0.3f, 1.6f, 0.6f, 2f);
                    LM(Prims.Cube, 9.2f, 1.6f, 0.3f, 1.6f, 0.6f, 2f);
                    break;
                }
                case 8: // Venice: the bell tower, coloured houses, the canal and a gondola
                {
                    LM(Prims.Cube, 5.5f, 3.5f, 0.7f, 3.5f, 0.7f, 1f);
                    LM(Prims.Cube, 5.5f, 7.4f, 0.75f, 0.45f, 0.75f, 1f, null, true);
                    LM(Prims.Pyramid, 5.5f, 8.4f, 0.7f, 0.6f, 0.7f, 1f);
                    Color[] hues = { new Color(0.95f, 0.7f, 0.55f), new Color(0.95f, 0.85f, 0.6f), new Color(0.85f, 0.55f, 0.5f), new Color(0.95f, 0.78f, 0.7f) };
                    for (int i = 0; i < 6; i++)
                    {
                        float x = -8.6f + i * 1.9f, h = 2.2f + (i % 3) * 0.6f;
                        var hc = Neon ? LFar : Color.Lerp(th.far, hues[i % 4], th.fest == Fest.None && !Px ? 0.6f : 0.25f);
                        LM(Prims.Cube, x, h * 0.5f, 0.9f, h * 0.5f, 0.9f, 0f, null, false, hc);
                        for (int k = -1; k <= 1; k += 2) LM(Prims.Cube, x + k * 0.35f, h - 0.6f, 0.16f, 0.28f, 0.02f, -0.9f, null, true);
                    }
                    LM(Prims.Cube, 0f, 0.04f, 20f, 0.04f, 1.4f, -1.6f, null, false, Neon ? th.farEdge * 0.3f : Color.Lerp(new Color(0.3f, 0.6f, 0.75f), th.far, th.night ? 0.7f : 0.15f));
                    LM(Prims.Cube, -2f, 0.22f, 1.4f, 0.08f, 0.2f, -1.6f, null, false, new Color(0.1f, 0.1f, 0.12f));
                    LM(Prims.Cube, -3.3f, 0.4f, 0.06f, 0.25f, 0.08f, -1.6f, E(0, 0, 25f), false, new Color(0.1f, 0.1f, 0.12f));
                    break;
                }
                case 9: // the Great Wall over the hills
                    LM(Prims.Sphere, -4f, 0f, 7f, 3.5f, 4f, 3f);
                    LM(Prims.Sphere, 6f, 0f, 5f, 2.6f, 3f, 1f);
                    for (int k = 0; k < 22; k++)
                    {
                        float x = -10f + k * 0.95f;
                        float y = HillY(x);
                        float z = x < 1f ? 2f : 0.4f;
                        LM(Prims.Cube, x, y + 0.25f, 0.5f, 0.25f, 0.35f, z);
                        if (k % 2 == 0) LM(Prims.Cube, x, y + 0.6f, 0.18f, 0.12f, 0.35f, z, null, true);
                        if (k % 7 == 3) { LM(Prims.Cube, x, y + 0.8f, 0.45f, 0.55f, 0.45f, z); LM(Prims.Pyramid, x, y + 1.55f, 0.6f, 0.2f, 0.6f, z, null, true); }
                    }
                    break;
            }
            // far hills around the horizon (not in the neon look)
            if (!Neon)
            {
                var hc = Color.Lerp(th.ground, th.far, 0.6f);
                for (int i = 0; i < 9; i++)
                {
                    float x = -80f + i * 20f + (place * 7 % 11), w = 14f + (i * 5) % 9;
                    var m = M(V3(x, -2f, 70f + (i % 3) * 10f), V3(w, 9f + (i * 7) % 6, 10f));
                    scene.Add(Px ? Prims.LowSphere : Prims.Sphere, m, Color.Lerp(hc, th.Sky(false, place), 0.25f + (i % 3) * 0.12f), MatStone);
                }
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

        // ------------------------------------------------------------------ scenery at the sides of the field
        void Props(int place)
        {
            var rnd = new System.Random(place * 31 + th.id.Length * 7);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 5; i++)
                {
                    float x = side * (12.2f + i * 2.9f + (float)rnd.NextDouble() * 1.2f);
                    float z = -1.5f + (float)rnd.NextDouble() * 5f + i * 0.8f;
                    float s = 0.8f + (float)rnd.NextDouble() * 0.5f;
                    Prop(V3(x, 0f, z), s, i, rnd);
                }
        }

        void Prop(Vector3 at, float s, int i, System.Random rnd)
        {
            var I = Quaternion.identity;
            void P(Prim p, Vector3 c, Vector3 h, Color col, Mat mat, Quaternion? q = null, bool hull = true)
            {
                if (Px && p == Prims.Sphere) p = Prims.LowSphere;
                if (Px && p == Prims.Cyl) p = Prims.Cube;
                var m = Matrix4x4.TRS(at + c * s, q ?? I, h * s);
                scene.Add(p, m, col, mat);
                if (hull && HullW > 0f) sceneHull.AddHull(p, m, HullW, OutlineCol);
            }
            var wood = Tone(new Color(0.5f, 0.33f, 0.2f));
            switch (th.fest)
            {
                case Fest.Christmas:
                    if (i % 3 == 2)
                    {   // a snowman
                        P(Prims.Sphere, V3(0, 0.6f, 0), V3(0.65f, 0.6f, 0.65f), Color.white, MatPlastic);
                        P(Prims.Sphere, V3(0, 1.45f, 0), V3(0.45f, 0.42f, 0.45f), Color.white, MatPlastic);
                        P(Prims.Sphere, V3(0, 2.05f, 0), V3(0.3f, 0.3f, 0.3f), Color.white, MatPlastic);
                        P(Prims.Cone, V3(0, 2.05f, -0.4f), V3(0.06f, 0.16f, 0.06f), new Color(1f, 0.5f, 0.1f), MatPlastic, E(-90, 0, 0), false);
                        P(Prims.Cyl, V3(0, 2.4f, 0), V3(0.24f, 0.18f, 0.24f), new Color(0.1f, 0.1f, 0.12f), MatPlastic);
                    }
                    else
                    {   // a pine tree with lights
                        P(Prims.Cyl, V3(0, 0.4f, 0), V3(0.15f, 0.4f, 0.15f), wood, MatCloth);
                        for (int k = 0; k < 3; k++) P(Prims.Cone, V3(0, 1.2f + k * 0.8f, 0), V3(1.1f - k * 0.28f, 0.7f, 1.1f - k * 0.28f), new Color(0.15f, 0.45f, 0.25f), MatPlastic);
                        P(Prims.Sphere, V3(0, 3.35f, 0), V3(0.16f, 0.16f, 0.16f), new Color(1f, 0.85f, 0.3f), MatGlow(1.5f), null, false);
                        for (int k = 0; k < 7; k++) { float a = k * 1.7f; P(Prims.Sphere, V3(Mathf.Cos(a) * (0.8f - k * 0.08f), 1.0f + k * 0.3f, Mathf.Sin(a) * 0.6f - 0.2f), V3(0.08f, 0.08f, 0.08f), th.balloons[k % 4], MatGlow(1.2f), null, false); }
                    }
                    break;
                case Fest.Halloween:
                    if (i % 2 == 0)
                    {   // a gravestone and a glowing pumpkin
                        P(Prims.Cube, V3(0, 0.55f, 0), V3(0.45f, 0.55f, 0.12f), new Color(0.45f, 0.43f, 0.5f), MatStone, E(0, 0, (float)rnd.NextDouble() * 10f - 5f));
                        P(Prims.Sphere, V3(0.8f, 0.3f, -0.3f), V3(0.38f, 0.3f, 0.38f), new Color(1f, 0.55f, 0.1f), MatPlastic.Glow(0.25f));
                    }
                    else
                    {   // a bare tree
                        P(Prims.Cyl, V3(0, 1.2f, 0), V3(0.16f, 1.2f, 0.16f), new Color(0.2f, 0.15f, 0.12f), MatCloth);
                        for (int k = 0; k < 4; k++) P(Prims.Cyl, V3((k % 2 == 0 ? -1 : 1) * 0.4f, 1.4f + k * 0.35f, 0), V3(0.06f, 0.5f, 0.06f), new Color(0.2f, 0.15f, 0.12f), MatCloth, E(0, 0, (k % 2 == 0 ? 50f : -50f)));
                    }
                    break;
                case Fest.LunarNewYear:
                    P(Prims.Cyl, V3(0, 1.3f, 0), V3(0.08f, 1.3f, 0.08f), new Color(0.6f, 0.1f, 0.1f), MatPlastic);
                    P(Prims.Cube, V3(0.4f, 2.55f, 0), V3(0.45f, 0.04f, 0.04f), new Color(0.6f, 0.1f, 0.1f), MatPlastic);
                    P(Prims.Sphere, V3(0.75f, 2.1f, 0), V3(0.36f, 0.3f, 0.36f), new Color(0.95f, 0.12f, 0.12f), MatPlastic.Glow(0.6f));
                    break;
                case Fest.Summer:
                    // a palm tree
                    for (int k = 0; k < 6; k++) P(Prims.Cyl, V3(k * 0.08f, 0.25f + k * 0.5f, 0), V3(0.16f - k * 0.01f, 0.26f, 0.16f - k * 0.01f), new Color(0.6f, 0.45f, 0.3f), MatCloth, E(0, 0, -8f));
                    for (int k = 0; k < 6; k++) { float a = k * 60f; P(Prims.Sphere, V3(0.5f, 3.1f, 0) + E(0, a, 0) * V3(0.9f, -0.2f, 0), V3(1.0f, 0.12f, 0.3f), new Color(0.25f, 0.65f, 0.3f), MatPlastic, E(0, a, -20f)); }
                    if (i % 2 == 0) P(Prims.Sphere, V3(-0.8f, 0.3f, -0.6f), V3(0.3f, 0.3f, 0.3f), new Color(1f, 0.4f, 0.3f), MatBalloon);
                    break;
                case Fest.Easter:
                    if (i % 2 == 0) P(Prims.Sphere, V3(0, 0.55f, 0), V3(0.45f, 0.58f, 0.45f), th.balloons[i % 4], MatBalloon);
                    for (int k = 0; k < 3; k++)
                    {
                        var fx = V3(0.7f + k * 0.35f, 0, -0.3f + k * 0.2f);
                        P(Prims.Cyl, fx + V3(0, 0.35f, 0), V3(0.03f, 0.35f, 0.03f), new Color(0.3f, 0.6f, 0.25f), MatCloth, null, false);
                        P(Prims.Sphere, fx + V3(0, 0.75f, 0), V3(0.16f, 0.16f, 0.1f), th.balloons[(k + i) % 4], MatPlastic);
                        P(Prims.Sphere, fx + V3(0, 0.75f, -0.08f), V3(0.06f, 0.06f, 0.05f), new Color(1f, 0.85f, 0.3f), MatPlastic, null, false);
                    }
                    break;
                case Fest.Valentine:
                    P(Prims.Cyl, V3(0, 0.9f, 0), V3(0.08f, 0.9f, 0.08f), Color.white, MatPlastic);
                    for (int k = -1; k <= 1; k += 2) P(Prims.Sphere, V3(k * 0.32f, 2.15f, 0), V3(0.45f, 0.45f, 0.35f), th.balloons[2 + (i % 2)], MatBalloon);
                    P(Prims.Cone, V3(0, 1.75f, 0), V3(0.72f, 0.48f, 0.32f), th.balloons[2 + (i % 2)], MatBalloon, E(0, 0, 180f));
                    break;
                default:
                    if (Neon)
                    {
                        P(Prims.Pyramid, V3(0, 1.3f, 0), V3(0.7f, 1.3f, 0.7f), new Color(0.05f, 0.04f, 0.1f), new Mat(0.9f, 1.4f, 2.2f, 0f, 0f, 0f), null, false);
                        P(Prims.Cube, V3(0, 0.02f, 0), V3(0.75f, 0.02f, 0.75f), th.balloons[i % 4], MatGlow(1.5f), null, false);
                        P(Prims.Sphere, V3(0, 2.75f, 0), V3(0.12f, 0.12f, 0.12f), th.balloons[i % 4], MatGlow(2f), null, false);
                    }
                    else if (Px)
                    {   // a blocky tree
                        P(Prims.Cube, V3(0, 0.7f, 0), V3(0.22f, 0.7f, 0.22f), new Color(0.45f, 0.3f, 0.18f), MatCloth);
                        var leaf = new Color(0.3f, 0.65f, 0.3f);
                        P(Prims.Cube, V3(0, 1.8f, 0), V3(0.8f, 0.5f, 0.8f), leaf, MatCloth);
                        P(Prims.Cube, V3(0, 2.5f, 0), V3(0.5f, 0.3f, 0.5f), Color.Lerp(leaf, Color.white, 0.15f), MatCloth);
                        if (i % 2 == 1) P(Prims.Cube, V3(1f, 0.25f, -0.4f), V3(0.35f, 0.25f, 0.35f), new Color(0.35f, 0.6f, 0.3f), MatCloth);
                    }
                    else
                    {   // lollipop trees and candy mushrooms
                        P(Prims.Cyl, V3(0, 0.9f, 0), V3(0.07f, 0.9f, 0.07f), Color.white, MatPlastic);
                        var cc = th.balloons[i % 4];
                        P(Prims.Sphere, V3(0, 2.2f, 0), V3(0.65f, 0.65f, 0.25f), cc, MatBalloon);
                        if (i % 2 == 0)
                        {
                            P(Prims.Cyl, V3(1f, 0.25f, -0.5f), V3(0.12f, 0.25f, 0.12f), Color.white, MatPlastic);
                            P(Prims.Sphere, V3(1f, 0.5f, -0.5f), V3(0.4f, 0.25f, 0.4f), th.accent, MatBalloon);
                        }
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ clouds: cached puffs that drift
        void Clouds(int place)
        {
            if (Neon) return;
            string key = th.id;
            if (cloudKey != key || cloudModel == null)
            {
                cloudKey = key;
                tmp.Clear(); tmpHull.Clear(); tmpGlass.Clear();
                var c = A(th.cloud, 1f);
                var mat = new Mat(0.1f, 0.05f, 0.35f, Px ? 0f : 0.7f, th.night ? 0f : 0.15f);
                if (Px)
                {
                    tmp.Add(Prims.Cube, M(V3(0, 0, 0), V3(2.4f, 0.6f, 1.2f)), c, mat);
                    tmp.Add(Prims.Cube, M(V3(-0.6f, 0.8f, 0), V3(1.2f, 0.5f, 1f)), c, mat);
                    tmp.Add(Prims.Cube, M(V3(0.9f, 0.6f, 0.2f), V3(0.9f, 0.4f, 0.9f)), c, mat);
                }
                else
                {
                    tmp.Add(Prims.Sphere, M(V3(0, 0, 0), V3(2.4f, 0.9f, 1.4f)), c, mat);
                    tmp.Add(Prims.Sphere, M(V3(-0.9f, 0.7f, 0), V3(1.3f, 1.1f, 1.1f)), c, mat);
                    tmp.Add(Prims.Sphere, M(V3(0.9f, 0.55f, 0.2f), V3(1.1f, 0.95f, 1f)), c, mat);
                    tmp.Add(Prims.Sphere, M(V3(1.9f, 0.1f, 0f), V3(0.9f, 0.6f, 0.8f)), c, mat);
                }
                cloudModel = new Model { solid = CopyMesh(tmp, "cloud") };
            }
            for (int i = 0; i < 6; i++)
            {
                float z = 28f + (i % 3) * 9f;
                float span = 90f;
                float x = Mathf.Repeat(i * 17.3f + T * (0.25f + (i % 3) * 0.08f), span) - span * 0.5f;
                float y = 13f + (i % 4) * 2.2f;
                float s = 1.4f + (i % 3) * 0.5f;
                Graphics.DrawMesh(cloudModel.solid, M(V3(x, y, z), V3(s, s, s)), litMat, 0, cam, 0, null, false, false);
            }
        }

        // ------------------------------------------------------------------ falling event scenery (snow, hearts…)
        void Deco()
        {
            switch (th.deco)
            {
                case Theme.DSnow:
                    for (int i = 0; i < 90; i++)
                    {
                        float x = Mathf.Repeat(i * 4.37f + Mathf.Sin(T * 0.7f + i) * 0.6f, 44f) - 22f;
                        float y = 13f - Mathf.Repeat(i * 2.13f + T * (0.6f + (i % 4) * 0.2f), 14f);
                        draw.z = -3f + (i % 7) * 1.4f;
                        draw.Circle(V(x, y), 0.05f + (i % 3) * 0.03f, new Color(1, 1, 1, 0.9f));
                    }
                    break;
                case Theme.DHearts:
                    for (int i = 0; i < 16; i++)
                    {
                        float x = Mathf.Repeat(i * 3.71f, 34f) - 17f + Mathf.Sin(T + i) * 0.3f;
                        float y = Mathf.Repeat(i * 1.9f + T * 0.5f, 13f) - 0.5f;
                        draw.z = 1f + (i % 5) * 1.5f;
                        draw.Shape(V(x, y), V(0.2f, 0.2f), A(th.accent, 0.35f), Draw.SHeart);
                    }
                    break;
                case Theme.DBats:
                    for (int i = 0; i < 6; i++)
                    {
                        float x = Mathf.Repeat(i * 5.3f + T * (0.8f + i * 0.2f), 40f) - 20f;
                        float y = 8f + Mathf.Sin(T * 2f + i) * 0.6f + (i % 3) * 0.9f;
                        float flap = Mathf.Sin(T * 14f + i) * 25f;
                        draw.z = 3f + (i % 3) * 2f;
                        draw.Shape(V(x - 0.22f, y), V(0.24f, 0.07f), new Color(0.08f, 0.05f, 0.1f), Draw.SEllipse, 0f, rot: flap);
                        draw.Shape(V(x + 0.22f, y), V(0.24f, 0.07f), new Color(0.08f, 0.05f, 0.1f), Draw.SEllipse, 0f, rot: -flap);
                        draw.Circle(V(x, y), 0.1f, new Color(0.08f, 0.05f, 0.1f));
                    }
                    break;
                case Theme.DLanterns:
                    for (int i = 0; i < 12; i++)
                    {
                        float x = Mathf.Repeat(i * 3.1f + T * 0.2f, 40f) - 20f;
                        float y = Mathf.Repeat(i * 1.3f + T * 0.35f, 14f) - 1f;
                        draw.z = 4f + (i % 4) * 3f;
                        draw.Soft(V(x, y), V(0.8f, 0.8f), new Color(1f, 0.6f, 0.2f, 0.35f));
                        draw.Shape(V(x, y), V(0.22f, 0.28f), new Color(1f, 0.55f, 0.2f, 0.9f), Draw.SRect, 0.08f);
                    }
                    break;
                case Theme.DPetals:
                    for (int i = 0; i < 26; i++)
                    {
                        float x = Mathf.Repeat(i * 3.11f + T * 0.4f, 34f) - 17f;
                        float y = 12f - Mathf.Repeat(i * 1.7f + T * 0.5f, 13f);
                        draw.z = -2f + (i % 6) * 1.5f;
                        draw.Shape(V(x, y), V(0.1f, 0.055f), A(i % 2 == 0 ? th.accent : Color.white, 0.85f), Draw.SEllipse, 0f, rot: T * 90f + i * 40f);
                    }
                    break;
                case Theme.DSun:
                    for (int i = 0; i < 4; i++)
                    {
                        float x = Mathf.Repeat(i * 7f + T * 0.6f, 40f) - 20f;
                        draw.z = 8f + i * 2f;
                        draw.Shape(V(x, 11f + i * 0.5f), V(0.32f, 0.07f), new Color(1, 1, 1, 0.9f), Draw.SEllipse, 0f, rot: 12f * Mathf.Sin(T * 3f + i));
                    }
                    break;
            }
        }
    }
}
