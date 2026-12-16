using System.Collections.Generic;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>
    /// Interface life: power-up icons, icons flying to the top bar, menu pages sliding in, the balloon wipe
    /// between stages, stars and coins flying on the clear panel and the hero walking the World Tour map.
    /// </summary>
    public partial class Game
    {
        // ------------------------------------------------------------------ power-up icons (drawn once, white, tinted when used)
        readonly Dictionary<int, Texture2D> icons = new Dictionary<int, Texture2D>();

        Texture2D Icon(int item)
        {
            if (icons.TryGetValue(item, out var t)) return t;
            const int N = 64;
            var a = new float[N * N];
            void Paint(System.Func<float, float, float> sd)
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float px = (x + 0.5f) / N * 2f - 1f, py = 1f - (y + 0.5f) / N * 2f;
                        float d = sd(px, -py);
                        float v = Mathf.Clamp01(0.5f - d * N * 0.5f);
                        int i = (N - 1 - y) * N + x;
                        a[i] = Mathf.Max(a[i], v);
                    }
            }
            float Seg(float px, float py, float ax, float ay, float bx, float by, float r)
            {
                float pax = px - ax, pay = py - ay, bax = bx - ax, bay = by - ay;
                float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
                float dx = pax - bax * h, dy = pay - bay * h;
                return Mathf.Sqrt(dx * dx + dy * dy) - r;
            }
            float Circle(float px, float py, float cx, float cy, float r) => Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy)) - r;
            float Ring(float px, float py, float cx, float cy, float r, float w) => Mathf.Abs(Circle(px, py, cx, cy, r)) - w;
            void Arrow(float x, float s)
            {
                Paint((px, py) => Seg(px, py, x, 0.7f * s, x, -0.55f * s, 0.07f));
                Paint((px, py) => Seg(px, py, x, -0.62f * s, x - 0.2f * s, -0.35f * s, 0.07f));
                Paint((px, py) => Seg(px, py, x, -0.62f * s, x + 0.2f * s, -0.35f * s, 0.07f));
            }
            switch (item)
            {
                case Item.Double: Arrow(-0.25f, 1f); Arrow(0.25f, 1f); break;
                case Item.Triple: Arrow(-0.42f, 0.9f); Arrow(0f, 1f); Arrow(0.42f, 0.9f); break;
                case Item.Sticky: Arrow(0f, 1f); Paint((px, py) => Circle(px, py, 0f, -0.68f, 0.24f)); break;
                case Item.Vulcan: for (int k = -1; k <= 1; k++) { float kx = k * 0.36f, top = k == 0 ? -0.6f : -0.4f; Paint((px, py) => Seg(px, py, kx, top, kx, top + 0.6f, 0.12f)); } break;
                case Item.Laser: Paint((px, py) => Seg(px, py, 0f, -0.8f, 0f, 0.8f, 0.1f)); Paint((px, py) => Circle(px, py, 0f, -0.75f, 0.18f)); Paint((px, py) => Ring(px, py, 0f, 0.65f, 0.25f, 0.05f)); break;
                case Item.Shield: Paint((px, py) => Ring(px, py, 0f, 0f, 0.62f, 0.1f)); Paint((px, py) => Circle(px, py, -0.2f, -0.2f, 0.12f)); break;
                case Item.Freeze: Paint((px, py) => Ring(px, py, 0f, 0f, 0.65f, 0.09f)); Paint((px, py) => Seg(px, py, 0f, 0f, 0f, -0.42f, 0.07f)); Paint((px, py) => Seg(px, py, 0f, 0f, 0.3f, 0f, 0.07f)); break;
                case Item.Slow:
                    Paint((px, py) => Seg(px, py, -0.45f, -0.7f, 0.45f, -0.7f, 0.07f)); Paint((px, py) => Seg(px, py, -0.45f, 0.7f, 0.45f, 0.7f, 0.07f));
                    Paint((px, py) => Seg(px, py, -0.4f, -0.65f, 0.4f, 0.65f, 0.07f)); Paint((px, py) => Seg(px, py, 0.4f, -0.65f, -0.4f, 0.65f, 0.07f)); break;
                case Item.Magnet:
                    Paint((px, py) => Mathf.Max(Ring(px, py, 0f, -0.05f, 0.45f, 0.17f), -py - 0.05f));
                    Paint((px, py) => Seg(px, py, -0.45f, -0.05f, -0.45f, 0.65f, 0.17f)); Paint((px, py) => Seg(px, py, 0.45f, -0.05f, 0.45f, 0.65f, 0.17f)); break;
                case Item.Dynamite: Paint((px, py) => Seg(px, py, 0f, -0.35f, 0f, 0.7f, 0.22f)); Paint((px, py) => Seg(px, py, 0f, -0.35f, 0.25f, -0.65f, 0.05f)); Paint((px, py) => Circle(px, py, 0.3f, -0.72f, 0.12f)); break;
                default: Paint((px, py) => Circle(px, py, 0f, 0f, 0.6f)); break;
            }
            t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px2 = new Color32[N * N];
            for (int i = 0; i < px2.Length; i++) px2[i] = new Color32(255, 255, 255, (byte)(a[i] * 255f));
            t.SetPixels32(px2);
            t.Apply();
            icons[item] = t;
            return t;
        }

        static int ItemOfWeapon(int w) => w switch { Weapon.Double => Item.Double, Weapon.Sticky => Item.Sticky, Weapon.Vulcan => Item.Vulcan, Weapon.Triple => Item.Triple, Weapon.Laser => Item.Laser, _ => -1 };

        /// <summary>A round icon badge.</summary>
        void Badge(Rect r, int item, Color c, float a = 1f)
        {
            Tex(r, circleTex, A(Ink, 0.55f * a));
            Tex(new Rect(r.x + r.width * 0.17f, r.y + r.height * 0.17f, r.width * 0.66f, r.height * 0.66f), Icon(item), A(c, a));
        }

        // ------------------------------------------------------------------ an icon flies from the item to the top bar
        class Fly { public int item; public Vector2 from; public float t; }
        readonly List<Fly> flies = new List<Fly>();

        void FlyIcon(int item, Vector2 world)
        {
            if (item == Item.Fruit || item == Item.Coin || item == Item.Life) return;
            flies.Add(new Fly { item = item, from = WorldToGui(world) });
            if (flies.Count > 6) flies.RemoveAt(0);
        }

        void DrawFlies()
        {
            var to = new Vector2(safeL + 30f + 230f, safeTop + HudH * 0.75f);
            for (int i = flies.Count - 1; i >= 0; i--)
            {
                var f = flies[i];
                if (Event.current.type == EventType.Repaint) f.t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(f.t / 0.6f);
                if (k >= 1f) { flies.RemoveAt(i); continue; }
                float e = k * k * (3f - 2f * k);
                var p = Vector2.Lerp(f.from, to, e) + new Vector2(0f, -Mathf.Sin(k * Mathf.PI) * 120f);
                float sz = Mathf.Lerp(90f, 46f, e);
                Badge(new Rect(p.x - sz * 0.5f, p.y - sz * 0.5f, sz, sz), f.item, ItemColour(f.item), 1f - k * 0.3f);
            }
        }

        // ------------------------------------------------------------------ menu pages slide in
        Scr lastScr = Scr.Title;
        float scrT = 1f;

        void PageAnimBegin()
        {
            if (screen != lastScr) { lastScr = screen; scrT = 0f; }
            if (Event.current.type == EventType.Repaint) scrT += Time.unscaledDeltaTime;
            if (screen == Scr.Play || scrT >= 0.3f) return;
            float k = Mathf.Clamp01(scrT / 0.3f);
            float e = 1f - (1f - k) * (1f - k) * (1f - k);
            GUI.matrix = Matrix4x4.TRS(new Vector3((1f - e) * 90f * gs, 0f, 0f), Quaternion.identity, new Vector3(gs, gs, 1f));
            GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.2f, 1f, e));
        }

        void PageAnimEnd()
        {
            GUI.matrix = Matrix4x4.Scale(new Vector3(gs, gs, 1f));
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------------ the balloon wipe between stages
        float wipeT = -1f;
        System.Action wipeAction;

        void Wipe(System.Action a)
        {
            if (wipeT >= 0f) return;
            if (shots) { a(); return; }
            wipeAction = a; wipeT = 0f;
            Sfx.I.Play("whoosh", 0.8f);
        }

        void WipeTick(float dt)
        {
            if (wipeT < 0f) return;
            float before = wipeT;
            wipeT += dt;
            if (before < 0.32f && wipeT >= 0.32f) { var a = wipeAction; wipeAction = null; a?.Invoke(); Sfx.I.Play("pop", 0.8f, 0.6f); }
            if (wipeT > 0.75f) wipeT = -1f;
        }

        void DrawWipe()
        {
            if (wipeT < 0f) return;
            float diag = Mathf.Sqrt(VW * VW + VH * VH);
            if (wipeT < 0.32f)
            {
                // a big balloon blows up from the middle until it covers the screen
                float k = wipeT / 0.32f;
                float r = diag * 0.6f * k * k;
                var c = new Rect(VW * 0.5f - r, VH * 0.55f - r * 1.05f, r * 2f, r * 2.1f);
                Tex(c, circleTex, th.balloons[2]);
                Tex(new Rect(c.x + r * 0.45f, c.y + r * 0.35f, r * 0.45f, r * 0.35f), circleTex, A(Color.white, 0.35f));
            }
            else
            {
                // ...and pops: the colour fades with a few pieces flying out
                float k = (wipeT - 0.32f) / 0.43f;
                Box(new Rect(0, 0, VW, VH), A(th.balloons[2], 1f - k), 0);
                for (int i = 0; i < 14; i++)
                {
                    float a = i / 14f * Mathf.PI * 2f + 0.3f;
                    var p = new Vector2(VW * 0.5f, VH * 0.5f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * diag * 0.25f * (0.4f + k * 1.4f);
                    float s = 60f * (1f - k);
                    Tex(new Rect(p.x - s * 0.5f, p.y - s * 0.3f, s, s * 0.6f), circleTex, A(th.balloons[2], 1f - k));
                }
            }
        }

        // ------------------------------------------------------------------ hero portraits for the shop (the real 3D characters)
        readonly Dictionary<string, RenderTexture> portraits = new Dictionary<string, RenderTexture>();
        readonly List<Cos> portraitQueue = new List<Cos>();
        Camera portraitCam;
        Batch portraitBatch;

        Texture Portrait(Cos c)
        {
            if (portraits.TryGetValue(c.id, out var rt) && rt != null && rt.IsCreated()) return rt;
            if (!portraitQueue.Contains(c)) portraitQueue.Add(c);
            return null;
        }

        /// <summary>Draws one waiting portrait per frame into its own small picture.</summary>
        void PortraitTick()
        {
            if (portraitQueue.Count == 0) return;
            var c = portraitQueue[0];
            portraitQueue.RemoveAt(0);
            var m = Model3D.Get(c.model);
            if (m == null) return;
            if (portraitCam == null)
            {
                var go = new GameObject("PortraitCam");
                portraitCam = go.AddComponent<Camera>();
                portraitCam.enabled = false;
                portraitCam.clearFlags = CameraClearFlags.SolidColor;
                portraitCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                portraitCam.fieldOfView = 22f;
                portraitCam.nearClipPlane = 0.1f; portraitCam.farClipPlane = 20f;
                portraitCam.cullingMask = 1;
                portraitBatch = new Batch("Portrait");
            }
            var rt = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            rt.Create();
            portraitBatch.Clear();
            var pose = new Matrix4x4[m.bones];
            m.Sample("idle", 0.4f, true, pose);
            float sc = 1f / Mathf.Max(0.1f, m.Height);
            var root = Matrix4x4.TRS(new Vector3(0f, -m.min.y * sc, 0f), Quaternion.Euler(0f, 200f, 0f), new Vector3(sc, sc, sc));
            var tint = c.id == "he_gold" ? new Color(1.25f, 1.05f, 0.55f) : Color.white;
            m.AddTo(portraitBatch, root, pose, tint, new Mat(0.25f, 0.25f, 0.6f, 0.25f, 0.05f, 0.15f));
            var mesh = portraitBatch.Build();
            portraitCam.targetTexture = rt;
            portraitCam.transform.position = new Vector3(0f, 0.62f, -3.1f);
            portraitCam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.5f, 0f) - portraitCam.transform.position);
            Graphics.DrawMesh(mesh, Matrix4x4.identity, litMat, 0, portraitCam);
            portraitCam.Render();
            portraitCam.targetTexture = null;
            portraits[c.id] = rt;
        }

        // ------------------------------------------------------------------ the World Tour map: a little hero walks to the next stage
        int mapWalkFrom;
        float mapWalkT;
        readonly Dictionary<int, Rect> stageRects = new Dictionary<int, Rect>();

        void DrawMapHero()
        {
            int to = Save.LastStage;
            if (!stageRects.TryGetValue(to, out var rt)) return;
            var target = new Vector2(rt.center.x, rt.y - 6f);
            Vector2 p = target;
            float hop = Mathf.Abs(Mathf.Sin(Time.time * 3f)) * 8f;
            if (mapWalkFrom > 0 && stageRects.TryGetValue(mapWalkFrom, out var rf))
            {
                if (Event.current.type == EventType.Repaint) mapWalkT += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01((mapWalkT - 0.3f) / 1.2f);
                var from = new Vector2(rf.center.x, rf.y - 6f);
                p = Vector2.Lerp(from, target, k * k * (3f - 2f * k));
                hop = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 5f)) * 26f;
                if (k >= 1f) mapWalkFrom = 0;
            }
            // a tiny hero: body, head, glasses (like the 3D one)
            p.y -= hop;
            var skin = new Color(1f, 0.84f, 0.7f);
            Tex(new Rect(p.x - 22, p.y - 40, 44, 40), circleTex, new Color(0.95f, 0.95f, 0.97f));
            Tex(new Rect(p.x - 24, p.y - 86, 48, 48), circleTex, skin);
            Box(new Rect(p.x - 24, p.y - 88, 48, 18), new Color(0.45f, 0.28f, 0.18f), 9);
            for (int k = -1; k <= 1; k += 2) Tex(new Rect(p.x + k * 10 - 7, p.y - 66, 14, 14), ringTex, Ink);
            Box(new Rect(p.x - 26, p.y - 4, 52, 8), A(Ink, 0.25f), 4);
        }
    }
}
