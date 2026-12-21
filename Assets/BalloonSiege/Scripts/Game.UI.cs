using System.Collections.Generic;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>Menus, the top bar and the on-screen buttons, drawn with IMGUI in a virtual screen 1080 high.</summary>
    public partial class Game
    {
        readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();
        int onlineStep;               // 0 menu, 1 room, 2 typing a code, 3 room list
        string joinCode = "";
        bool pickForRoom;
        TouchScreenKeyboard kb;
        string note = ""; float noteT;
        Texture2D gloss, shadeTex, circleTex, ringTex, heartTex, starTex;

        public static readonly string[] FontNames = { "PressStart2P", "Orbitron", "Fredoka", "Bungee", "Nunito", "MountainsOfChristmas", "Creepster", "Pacifico", "LilitaOne", "Chewy" };

        void LoadFonts()
        {
            foreach (var n in FontNames)
            {
                var f = Resources.Load<Font>("Fonts/" + n);
                if (f != null) fonts[n] = f;
            }
            gloss = Ramp(0.22f, 0f);
            shadeTex = Ramp(0f, 0.28f);
            circleTex = Sdf((u, v) => new Vector2(u, v).magnitude - 0.92f);
            ringTex = Sdf((u, v) => Mathf.Abs(new Vector2(u, v).magnitude - 0.8f) - 0.12f);
            heartTex = Sdf(HeartSdf);
            starTex = Sdf(StarSdf);
        }

        static Texture2D Ramp(float a, float b)
        {
            var t = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            bool dark = b > 0f;
            for (int y = 0; y < 64; y++) t.SetPixel(0, y, new Color(dark ? 0f : 1f, dark ? 0f : 1f, dark ? 0f : 1f, dark ? Mathf.Lerp(0f, b, 1f - y / 63f) : Mathf.Lerp(0f, a, y / 63f)));
            t.Apply();
            return t;
        }

        static Texture2D Sdf(System.Func<float, float, float> f)
        {
            const int N = 96;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float a = Mathf.Clamp01(0.5f - f(u, v) * N * 0.5f);
                    px[y * N + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static float HeartSdf(float u, float v)
        {
            float s = 1.75f; float px = Mathf.Abs(u) / s * 1.15f, py = (v + 0.85f) / s;
            if (py + px > 1f) return (new Vector2(px - 0.25f, py - 0.75f).magnitude - 0.3536f) * s;
            float a = new Vector2(px, py - 1f).sqrMagnitude, m = 0.5f * Mathf.Max(px + py, 0f);
            float b = new Vector2(px - m, py - m).sqrMagnitude;
            return Mathf.Sqrt(Mathf.Min(a, b)) * Mathf.Sign(px - py) * s;
        }

        /// <summary>A five-pointed star pointing up (iq's sdStar5).</summary>
        static float StarSdf(float u, float v)
        {
            const float r = 0.95f, rf = 0.45f;
            var k1 = new Vector2(0.809016994375f, -0.587785252292f);
            var k2 = new Vector2(-k1.x, k1.y);
            var p = new Vector2(Mathf.Abs(u), v);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            var ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }

        Font Body => fonts.TryGetValue("Nunito", out var f) ? f : null;
        Font HeadOf(Theme t) => fonts.TryGetValue(t.font, out var f) ? f : Body;
        /// <summary>The clear, round UI font for buttons, titles, numbers and the top bar (every look).</summary>
        Font Head => fonts.TryGetValue("Fredoka", out var f) ? f : Body;
        /// <summary>The look's own decorative font: only for the logo and the big stage banners.</summary>
        Font Logo => HeadOf(th);

        GUIStyle Style(Font f, int size, TextAnchor a, bool wrap)
        {
            string k = (f != null ? f.name : "-") + size + a + wrap;
            if (!styles.TryGetValue(k, out var st))
            {
                st = new GUIStyle(GUI.skin.label) { font = f, fontSize = size, alignment = a, wordWrap = wrap, clipping = TextClipping.Overflow, richText = false };
                // the body font is drawn bold: thin letters are hard to read on a phone
                if (f != null && f.name == "Nunito") st.fontStyle = FontStyle.Bold;
                st.padding = new RectOffset(0, 0, 0, 0); st.margin = new RectOffset(0, 0, 0, 0);
                styles[k] = st;
            }
            return st;
        }

        void Txt(Rect r, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter, Font f = null, bool wrap = false)
        {
            var st = Style(f ?? Body, size, a, wrap);
            // light text gets a soft dark shadow so it stays readable on any background
            if (Lum(c) > 0.55f && c.a > 0.3f && !noShadow)
            {
                float o = Mathf.Max(2f, size * 0.07f);
                st.normal.textColor = new Color(0f, 0f, 0f, 0.55f * c.a);
                GUI.Label(new Rect(r.x + o * 0.3f, r.y + o, r.width, r.height), s, st);
            }
            st.normal.textColor = c;
            GUI.Label(r, s, st);
        }
        bool noShadow;

        void TxtS(Rect r, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter, Font f = null, bool wrap = false)
        {
            float o = Mathf.Max(2f, size * 0.06f);
            var sc = Lum(c) > 0.5f ? new Color(0f, 0f, 0f, 0.5f * c.a) : new Color(1f, 1f, 1f, 0.35f * c.a);
            Txt(new Rect(r.x + o * 0.4f, r.y + o, r.width, r.height), s, size, sc, a, f, wrap);
            Txt(r, s, size, c, a, f, wrap);
        }

        /// <summary>Text with a thick outline (logo, banners).</summary>
        void TxtO(Rect r, string s, int size, Color c, Color o, TextAnchor a = TextAnchor.MiddleCenter, Font f = null)
        {
            float w = Mathf.Max(3f, size * 0.06f);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI / 4f;
                Txt(new Rect(r.x + Mathf.Cos(ang) * w, r.y + Mathf.Sin(ang) * w + w * 0.6f, r.width, r.height), s, size, o, a, f);
            }
            Txt(r, s, size, c, a, f);
        }

        int Fit(string s, Font f, int size, float maxW)
        {
            while (size > 14 && Style(f, size, TextAnchor.MiddleCenter, false).CalcSize(new GUIContent(s)).x > maxW) size -= 2;
            return size;
        }

        float TextW(string s, Font f, int size) => Style(f, size, TextAnchor.MiddleCenter, false).CalcSize(new GUIContent(s)).x;

        static void Box(Rect r, Color c, float radius)
        {
            if (c.a <= 0f) return;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);
        }

        static void Frame(Rect r, Color c, float width, float radius)
        {
            if (c.a <= 0f || width <= 0f) return;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, width, radius);
        }

        void Tex(Rect r, Texture2D t, Color c) => GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true, 0f, c, 0f, 0f);

        bool PixelUI => th.style == Theme.Pixel;
        float Rad(float h) => PixelUI ? 4f : Mathf.Min(h * 0.5f, 30f);

        /// <summary>A panel with a drop shadow and a soft gloss on top.</summary>
        void Card(Rect r, Color c, float radius, float shadow = 8f)
        {
            if (c.a <= 0f) return;
            if (shadow > 0f) Box(new Rect(r.x, r.y + shadow, r.width, r.height), new Color(0f, 0f, 0f, 0.32f * c.a), radius);
            Box(r, new Color(c.r, c.g, c.b, Mathf.Max(c.a, Mathf.Min(1f, c.a * 1.15f))), radius);
            Frame(r, new Color(1f, 1f, 1f, 0.08f * c.a), 2f, radius);
            if (th.style != Theme.Neon) GUI.DrawTexture(new Rect(r.x, r.y, r.width, r.height * 0.55f), gloss, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, c.a), 0f, radius);
        }

        static float Lum(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
        static Color A(Color c, float a) { c.a = a; return c; }
        static readonly Color Ink = new Color(0.08f, 0.06f, 0.14f);

        Color Panel => th.panel;
        Color TextOn(Color bg) => Lum(bg) > 0.55f ? Ink : Color.white;
        Color Main => th.accent;
        Color TextCol => th.text;

        bool Clicked(Rect r)
        {
            if (click.HasValue && r.Contains(click.Value)) { click = null; Sfx.I.Play("click", 0.5f); return true; }
            return false;
        }

        /// <summary>kind 0 = main button, 1 = outlined, 2 = quiet.</summary>
        bool Btn(Rect r, string label, int kind = 1, int size = 40, bool enabled = true)
        {
            var main = Main;
            bool hot = enabled && down && r.Contains(mouse) && r.Contains(pressPos) && !dragging;
            float rad = Rad(r.height);
            Color fill, text;
            if (kind == 0) { fill = main; text = TextOn(main); }
            else if (kind == 1) { fill = Panel; text = Lum(Panel) > 0.55f ? th.text : Color.white; }
            else { fill = A(Panel, 0.8f); text = th.dim; }
            if (!enabled) { fill = A(fill, 0.4f); text = A(text, 0.45f); }
            // pressed: the button squashes down a little
            var rr = hot ? new Rect(r.x + r.width * 0.02f, r.y + 5 + r.height * 0.03f, r.width * 0.96f, r.height * 0.94f) : r;
            if (th.style == Theme.Neon && kind == 0) Box(new Rect(r.x - 6, r.y - 6, r.width + 12, r.height + 12), A(main, 0.2f), rad + 6);
            Card(rr, fill, rad, hot ? 2f : kind == 2 ? 5f : 8f);
            if (kind == 1) Frame(rr, A(main, 0.9f), PixelUI ? 4f : 3f, rad);
            if (th.style == Theme.Neon && kind != 2) Frame(rr, main, 2f, rad);
            var f = Head;
            int size2 = Fit(label, f, size, r.width - 36f);
            if (kind == 0) TxtS(rr, label, size2, text, TextAnchor.MiddleCenter, f);
            else Txt(rr, label, size2, text, TextAnchor.MiddleCenter, f);
            return enabled && Clicked(r);
        }

        // ------------------------------------------------------------------ OnGUI
        void OnGUI()
        {
            GUI.matrix = Matrix4x4.Scale(new Vector3(gs, gs, 1f));
            PollKeyboard();
            PageAnimBegin();
            switch (screen)
            {
                case Scr.Title: DrawTitle(); break;
                case Scr.Map: DrawMap(); break;
                case Scr.Themes: DrawThemes(); break;
                case Scr.Online: DrawOnline(); break;
                case Scr.Settings: DrawSettings(); break;
                case Scr.Help: DrawHelp(); break;
                case Scr.Shop: DrawShop(); break;
                case Scr.Awards: DrawAwards(); break;
                case Scr.Play: DrawPlay(); break;
            }
            PageAnimEnd();
            if (screen == Scr.Play) DrawFlies();
            DrawToasts(screen == Scr.Play ? HudH + safeTop + 150f : VH - safeBot - 260f);
            if (noteT > 0f && Event.current.type == EventType.Repaint) noteT -= Time.unscaledDeltaTime;
            if (noteT > 0f)
            {
                var r = new Rect(VW * 0.5f - 520, VH - safeBot - 150, 1040, 100);
                Card(r, A(Ink, 0.92f), 30);
                Txt(r, note, Fit(note, Body, 34, 980), Color.white, TextAnchor.MiddleCenter, Body);
            }
            DrawWipe();
        }

        void Note(string s) { note = s; noteT = 2.8f; }

        void PollKeyboard()
        {
            if (kb == null) return;
            if (kb.status == TouchScreenKeyboard.Status.Done || kb.status == TouchScreenKeyboard.Status.LostFocus) { Save.Name = kb.text; Save.Flush(); kb = null; Note("Name saved: " + Save.Name); }
            else if (kb.status != TouchScreenKeyboard.Status.Visible) kb = null;
        }

        void AskName()
        {
            // the game shows what you type in the name button itself (the phone's own text box is hidden)
            TouchScreenKeyboard.hideInput = true;
            if (TouchScreenKeyboard.isSupported) kb = TouchScreenKeyboard.Open(Save.Name, TouchScreenKeyboardType.Default, false, false, false, false, "Your name", 14);
            else Note("Names can be changed on the phone.");
        }

        void Dim(float a) => Box(new Rect(0, 0, VW, VH), A(Color.Lerp(th.bg, Ink, 0.35f), Mathf.Min(0.92f, a < 0.5f ? a : a + 0.14f)), 0);

        float L0 => safeL + 50f;
        float R0 => VW - safeR - 50f;

        /// <summary>The bar at the top of menu pages. Returns where the content starts.</summary>
        float Header(string title, System.Action back)
        {
            float top = safeTop + 20f;
            Box(new Rect(0, 0, VW, top + 110), A(th.bg, 0.96f), 0);
            GUI.DrawTexture(new Rect(0, top + 110, VW, 24), shadeTex, ScaleMode.StretchToFill, true, 0f, new Color(1, 1, 1, Lum(th.bg) > 0.5f ? 0.4f : 1f), 0f, 0f);
            if (Btn(new Rect(L0, top + 15, 190, 80), "BACK", 2, 32)) back();
            TxtS(new Rect(L0 + 220, top, VW - L0 * 2 - 440, 110), title, Fit(title, Head, 54, VW - L0 * 2 - 460), TitleCol, TextAnchor.MiddleCenter, Head);
            return top + 130;
        }

        Color TitleCol => Lum(th.bg) > 0.55f ? th.text : Color.white;

        void GoldChip(float right, float y)
        {
            string g = Save.Gold.ToString("N0");
            float w = TextW(g, Head, 32) + 96f;
            var r = new Rect(right - w, y, w, 76);
            Card(r, A(Panel, 0.95f), Rad(76), 5);
            Tex(new Rect(r.x + 16, r.y + 16, 44, 44), circleTex, new Color(1f, 0.8f, 0.25f));
            Tex(new Rect(r.x + 28, r.y + 28, 20, 20), starTex, new Color(1f, 0.95f, 0.65f));
            Txt(new Rect(r.x + 70, r.y, w - 80, 76), g, 32, Lum(Panel) > 0.55f ? th.text : Color.white, TextAnchor.MiddleLeft, Head);
        }

        // ------------------------------------------------------------------ title
        void DrawTitle()
        {
            Dim(0.35f);
            var hf = Logo;
            float lx = L0, lw = Mathf.Min(900f, VW * 0.5f - lx);
            float bob = Mathf.Sin(Time.time * 2f) * 6f;
            var oc = th.style == Theme.Neon ? A(th.accent, 0.35f) : th.outline;
            int s1 = Fit("BALLOON", hf, 150, lw);
            TxtO(new Rect(lx, safeTop + 120 + bob, lw, 170), "BALLOON", s1, th.balloons[3], oc, TextAnchor.MiddleLeft, hf);
            TxtO(new Rect(lx, safeTop + 280 - bob, lw, 170), "SIEGE", s1, th.balloons[2], oc, TextAnchor.MiddleLeft, hf);
            Txt(new Rect(lx + 6, safeTop + 455, lw, 50), "Shoot · split · pop your way around the world", Fit("Shoot · split · pop your way around the world", Body, 36, lw), Color.white, TextAnchor.MiddleLeft, Body);

            GoldChip(R0, safeTop + 24f);
            float bw = Mathf.Min(620f, VW * 0.4f), bx = R0 - bw, by = safeTop + 120f;
            int st = Save.LastStage;
            if (Btn(new Rect(bx, by, bw, 118), "WORLD TOUR", 0, 50)) Wipe(() => StartSolo(st));
            Txt(new Rect(bx, by + 120, bw, 44), "Stage " + st + " · " + Stages.Title(st) + " · " + DiffName(Save.Difficulty), 30, Color.white);
            if (Btn(new Rect(bx, by + 170, bw, 100), "CO-OP ONLINE", 1, 40)) { Go(Scr.Online); onlineStep = 0; }
            float hw = (bw - 20f) * 0.5f, ry = by + 290f;
            if (Btn(new Rect(bx, ry, hw, 88), "STAGES", 1, 32)) { pickForRoom = false; Go(Scr.Map); }
            if (Btn(new Rect(bx + hw + 20, ry, hw, 88), "THEMES", 1, 32)) Go(Scr.Themes);
            if (Btn(new Rect(bx, ry + 106, hw, 88), "SHOP", 1, 32)) { shopKind = 0; scroll = 0f; Go(Scr.Shop); }
            if (Btn(new Rect(bx + hw + 20, ry + 106, hw, 88), "AWARDS " + Achievements.DoneCount() + "/" + Achievements.All.Length, 1, 28)) Go(Scr.Awards);
            if (Btn(new Rect(bx, ry + 212, hw, 76), "HOW TO PLAY", 2, 26)) Go(Scr.Help);
            if (Btn(new Rect(bx + hw + 20, ry + 212, hw, 76), "SETTINGS", 2, 26)) Go(Scr.Settings);
            UpdateCard(new Rect(bx, ry + 306, bw, 136));

            var f = Festival.Current;
            if (f != Fest.None) EventCard(new Rect(lx, VH - safeBot - 300, Mathf.Min(lw, 760), 200), f);
            Txt(new Rect(lx, VH - safeBot - 80, lw, 44), "Best " + Save.Best.ToString("N0") + "  ·  " + Save.TotalStars() + " / 150 stars", 30, Color.white, TextAnchor.MiddleLeft);
        }

        void EventCard(Rect r, Fest f)
        {
            int ti = Theme.IndexOf(f);
            var et = Theme.All[ti];
            var hf = HeadOf(et);
            Card(r, A(et.panel, 0.97f), PixelUI ? 4f : 28f);
            Frame(r, et.accent, 4, PixelUI ? 4f : 28f);
            var tc = Lum(et.panel) > 0.55f ? et.text : Color.white;
            string head = Festival.Name(f) + " event!";
            TxtS(new Rect(r.x + 24, r.y + 12, r.width - 48, 64), head, Fit(head, hf, 42, r.width - 48), et.accent, TextAnchor.MiddleLeft, hf);
            bool owned = Save.EventThemeOwned(f);
            string line = owned ? "The " + et.name + " theme is yours for good." : "Score " + Festival.Goal.ToString("N0") + " points during the event to keep the " + et.name + " theme.";
            Txt(new Rect(r.x + 24, r.y + 74, r.width - 48, 70), line, 28, tc, TextAnchor.UpperLeft, Body, true);
            if (!owned)
            {
                float k = Mathf.Clamp01(Festival.Points(f) / (float)Festival.Goal);
                var bar = new Rect(r.x + 24, r.y + r.height - 46, r.width - 48, 24);
                Box(bar, A(tc, 0.2f), 12);
                Box(new Rect(bar.x, bar.y, Mathf.Max(24f, bar.width * k), bar.height), et.accent, 12);
            }
            if (Clicked(r)) { Save.Theme = ti; th = Theme.Current; }
        }

        // ------------------------------------------------------------------ stage map
        float ContentTop => safeTop + 150f;
        Vector2? headerClick;

        /// <summary>Keeps a tap on the header away from the content scrolled under it (the header is drawn last).</summary>
        void HoldHeaderClick(float top)
        {
            headerClick = null;
            if (click.HasValue && click.Value.y < top) { headerClick = click; click = null; }
        }

        void ReleaseHeaderClick() { if (headerClick.HasValue) { click = headerClick; headerClick = null; } }

        void DrawMap()
        {
            Dim(0.7f);
            var hf = Head;
            float top = ContentTop;
            HoldHeaderClick(top);
            float rowH = 150f, gap = 16f;
            float w = Mathf.Min(1500f, VW - L0 * 2f), x0 = (VW - w) * 0.5f;
            scrollMax = Mathf.Max(0f, Stages.Places.Length * (rowH + gap) + 40f - (VH - top - safeBot));
            for (int pl = 0; pl < Stages.Places.Length; pl++)
            {
                float y = top + 10f + pl * (rowH + gap) - scroll;
                if (y > VH || y + rowH < top - 160f) continue;
                var r = new Rect(x0, y, w, rowH);
                int first = pl * 5 + 1;
                bool open = first <= Save.MaxStage;
                Card(r, A(Panel, open ? 0.96f : 0.6f), PixelUI ? 4f : 26f);
                var tc = Lum(Panel) > 0.55f ? th.text : Color.white;
                int stars = 0; for (int k = 0; k < 5; k++) stars += Save.Stars(first + k);
                Txt(new Rect(r.x + 30, r.y + 18, 420, 60), Stages.Places[pl], Fit(Stages.Places[pl], hf, 40, 420), open ? tc : A(tc, 0.5f), TextAnchor.MiddleLeft, hf);
                Txt(new Rect(r.x + 30, r.y + 78, 420, 44), Stages.Countries[pl] + "  ·  " + stars + "/15 stars", 28, A(Color.white, open ? 0.85f : 0.5f), TextAnchor.MiddleLeft);
                float bx = r.x + 470f, bsz = Mathf.Min(150f, (w - 500f) / 5f - 16f);
                for (int k = 0; k < 5; k++)
                {
                    int st = first + k;
                    bool unlocked = st <= Save.MaxStage;
                    var br = new Rect(bx + k * (bsz + 16f), r.y + 14f, bsz, rowH - 58f);
                    stageRects[st] = br;
                    string lab = Stages.IsBoss(st) ? "BOSS" : st.ToString();
                    bool cur = st == Save.LastStage;
                    if (Btn(br, lab, cur ? 0 : 1, 32, unlocked))
                    {
                        if (pickForRoom) { hostStage = st; net.UpdateInfo(st); screen = Scr.Online; onlineStep = 1; }
                        else Wipe(() => StartSolo(st));
                    }
                    int sStars = Save.Stars(st);
                    for (int q = 0; q < 3; q++)
                        Tex(new Rect(br.center.x - 45 + q * 32, br.yMax + 8, 26, 26), starTex, q < sStars ? new Color(1f, 0.8f, 0.2f) : A(th.dim, 0.35f));
                }
            }
            if (!pickForRoom) DrawMapHero();
            ReleaseHeaderClick();
            Header(pickForRoom ? "PICK A STAGE" : "WORLD TOUR", () => Go(pickForRoom ? Scr.Online : Scr.Title));
        }

        // ------------------------------------------------------------------ themes
        void DrawThemes()
        {
            Dim(0.7f);
            float top = ContentTop;
            HoldHeaderClick(top);
            int cols = 3;
            float w = Mathf.Min(1560f, VW - L0 * 2f), x0 = (VW - w) * 0.5f;
            float cw = (w - (cols - 1) * 24f) / cols, ch = 250f;
            scrollMax = Mathf.Max(0f, Mathf.Ceil(Theme.All.Length / (float)cols) * (ch + 24f) - (VH - top - safeBot - 20f));
            for (int i = 0; i < Theme.All.Length; i++)
            {
                var t = Theme.All[i];
                float x = x0 + (i % cols) * (cw + 24f), y = top + (i / cols) * (ch + 24f) - scroll;
                if (y + ch < top - 10f || y > VH) continue;
                var r = new Rect(x, y, cw, ch);
                bool use = Save.Theme == i && t.Usable;
                ThemeCard(r, t, use);
                if (y >= top - 20f && Clicked(r))
                {
                    if (t.Usable) { Save.Theme = i; Save.Flush(); th = Theme.Current; }
                    else Note(t.name + " comes back for " + Festival.Name(t.fest) + " (" + Festival.Dates(t.fest) + ")");
                }
            }
            ReleaseHeaderClick();
            Header("THEMES", () => Go(Scr.Title));
        }

        void ThemeCard(Rect r, Theme t, bool inUse)
        {
            float rad = t.style == Theme.Pixel ? 4f : 26f;
            Card(r, t.panel, rad);
            if (inUse) Frame(r, t.accent, 6f, rad);
            // little preview: sky, ground and the four balloon colours
            var pv = new Rect(r.x + 16, r.y + 16, r.width - 32, 140);
            Box(pv, t.skyBot, t.style == Theme.Pixel ? 2f : 16f);
            Box(new Rect(pv.x, pv.y, pv.width, pv.height * 0.5f), A(t.skyTop, 0.8f), t.style == Theme.Pixel ? 2f : 16f);
            Box(new Rect(pv.x, pv.yMax - 26, pv.width, 26), t.ground, 0f);
            Box(new Rect(pv.x, pv.yMax - 28, pv.width, 6), t.groundTop, 0f);
            for (int k = 0; k < 4; k++)
            {
                float sz = 30f + k * 14f;
                var c = new Rect(pv.x + 30 + k * (pv.width - 100) / 3.3f, pv.y + 70 - k * 8 - sz * 0.5f, sz, sz);
                Tex(new Rect(c.x - 3, c.y - 3, c.width + 6, c.height + 6), circleTex, t.style == Theme.Neon ? A(t.balloons[k], 0.4f) : t.outline);
                Tex(c, circleTex, t.style == Theme.Neon ? Color.Lerp(t.bg, t.balloons[k], 0.25f) : t.balloons[k]);
                if (t.style == Theme.Neon) Tex(c, ringTex, t.balloons[k]);
            }
            var tc = Lum(t.panel) > 0.55f ? t.text : Color.white;
            var hf = HeadOf(t);
            Txt(new Rect(r.x + 20, r.y + 162, r.width - 40, 46), t.name, Fit(t.name, hf, 32, r.width - 40), tc, TextAnchor.MiddleLeft, hf);
            string sub;
            if (inUse) sub = "In use";
            else if (t.fest == Fest.None) sub = "Tap to use";
            else if (Save.EventThemeOwned(t.fest)) sub = "Yours for good · tap to use";
            else if (Festival.Current == t.fest) sub = "Event on! " + Festival.Points(t.fest).ToString("N0") + " / " + Festival.Goal.ToString("N0") + " points to keep it";
            else sub = "Event theme · " + Festival.Dates(t.fest);
            Txt(new Rect(r.x + 20, r.y + 206, r.width - 40, 34), sub, Fit(sub, Body, 22, r.width - 40), A(tc, 0.75f), TextAnchor.MiddleLeft);
        }

        // ------------------------------------------------------------------ shop
        int shopKind;

        void DrawShop()
        {
            Dim(0.7f);
            float top = ContentTop + 96f;
            float w = Mathf.Min(1560f, VW - L0 * 2f), x0 = (VW - w) * 0.5f;
            HoldHeaderClick(top);
            if (shopKind == 3)
            {
                DrawUpgrades(top, x0, w);
                ReleaseHeaderClick();
                Box(new Rect(0, ContentTop - 20f, VW, 116f), A(th.bg, 0.96f), 0);
                ShopTabs(x0, w);
                Header("SHOP", () => Go(Scr.Title));
                GoldChip(R0, safeTop + 30f);
                return;
            }
            var list = new List<Cos>();
            foreach (var c in Cos.All) if (c.kind == shopKind) list.Add(c);
            int cols = 4;
            float cw = (w - (cols - 1) * 20f) / cols, ch = 250f;
            scrollMax = Mathf.Max(0f, Mathf.Ceil(list.Count / (float)cols) * (ch + 20f) - (VH - top - safeBot - 20f));
            string eq = Cos.Equipped(shopKind);
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                float x = x0 + (i % cols) * (cw + 20f), y = top + (i / cols) * (ch + 20f) - scroll;
                if (y + ch < top - 10f || y > VH) continue;
                var r = new Rect(x, y, cw, ch);
                bool on = c.id == eq;
                Card(r, Panel, Rad(80));
                if (on) Frame(r, Main, 5f, Rad(80));
                ShopPreview(new Rect(r.x + 20, r.y + 18, r.width - 40, 120), c);
                var tc = Lum(Panel) > 0.55f ? th.text : Color.white;
                Txt(new Rect(r.x + 16, r.y + 146, r.width - 32, 44), c.name, Fit(c.name, Head, 30, r.width - 32), tc, TextAnchor.MiddleCenter, Head);
                string sub;
                if (on) sub = "EQUIPPED";
                else if (c.Owned) sub = c.kind == Cos.Outfit ? "Tap to play" : "Tap to wear";
                else if (c.award != null) sub = "Award: " + AwardName(c.award);
                else sub = c.price.ToString("N0") + " gold";
                if (!on && !c.Owned && c.award == null) Price(new Rect(r.x + 16, r.y + 190, r.width - 32, 48), c.price, tc);
                else Txt(new Rect(r.x + 16, r.y + 190, r.width - 32, 48), sub, Fit(sub, Head, 30, r.width - 32), on ? Main : tc, TextAnchor.MiddleCenter, Head);
                if (y >= top - 20f && Clicked(r))
                {
                    if (c.Owned) { Cos.Equip(c); Save.Flush(); }
                    else if (c.award != null) Note("Win the award \"" + AwardName(c.award) + "\" to get it.");
                    else if (Save.Gold >= c.price) { Save.Gold -= c.price; Save.Own(c.id); Cos.Equip(c); Save.Flush(); Sfx.I.Play("coin"); Note("Bought: " + c.name); }
                    else Note("You need " + (c.price - Save.Gold).ToString("N0") + " more gold.");
                }
            }
            ReleaseHeaderClick();
            Box(new Rect(0, ContentTop - 20f, VW, 116f), A(th.bg, 0.96f), 0);
            ShopTabs(x0, w);
            Header("SHOP", () => Go(Scr.Title));
            GoldChip(R0, safeTop + 30f);
        }

        void ShopTabs(float x0, float w)
        {
            float tw = (w - 60f) / 4f;
            int[] order = { 0, 3, 1, 2 };
            for (int k = 0; k < 4; k++)
            {
                int kind = order[k];
                string label = kind == 3 ? "UPGRADES" : Cos.KindNames[kind];
                if (Btn(new Rect(x0 + k * (tw + 20f), ContentTop, tw, 74), label, shopKind == kind ? 0 : 2, 30)) { shopKind = kind; scroll = 0f; }
            }
        }

        static string BossHint(int stage) => (stage / 10) switch
        {
            1 => "He belly-flops from up high",
            2 => "She spits little balloons at you",
            3 => "He blows you across the stage",
            4 => "At half health he splits in two",
            _ => "The emperor knows every trick",
        };

        /// <summary>A price: a coin and the number, in the clear UI font.</summary>
        void Price(Rect r, int price, Color tc)
        {
            string s = price.ToString("N0");
            float w = TextW(s, Head, 34) + 50f;
            float x = r.center.x - w * 0.5f, cy = r.center.y;
            Tex(new Rect(x, cy - 19, 38, 38), circleTex, new Color(1f, 0.8f, 0.25f));
            Tex(new Rect(x + 10, cy - 9, 18, 18), starTex, new Color(1f, 0.95f, 0.65f));
            bool can = Save.Gold >= price;
            Txt(new Rect(x + 48, r.y, w, r.height), s, 34, can ? tc : A(tc, 0.6f), TextAnchor.MiddleLeft, Head);
        }

        static string AwardName(string id)
        {
            foreach (var a in Achievements.All) if (a.id == id) return a.name;
            return id;
        }

        void ShopPreview(Rect r, Cos c)
        {
            Box(r, A(th.skyBot, 0.9f), Rad(40));
            var cx = r.center.x;
            switch (c.kind)
            {
                case Cos.Outfit:
                {
                    var pt = Portrait(c);
                    if (pt != null) { GUI.DrawTexture(new Rect(cx - r.height * 0.6f, r.y - r.height * 0.1f, r.height * 1.2f, r.height * 1.2f), pt, ScaleMode.ScaleToFit, true); break; }
                    var skin = new Color(1f, 0.82f, 0.65f);
                    Box(new Rect(cx - 30, r.y + 76, 22, 34), c.c2, 6);
                    Box(new Rect(cx + 8, r.y + 76, 22, 34), c.c2, 6);
                    Box(new Rect(cx - 40, r.y + 44, 80, 40), c.c1, 12);
                    Tex(new Rect(cx - 26, r.y + 8, 52, 52), circleTex, skin);
                    Box(new Rect(cx - 28, r.y + 6, 56, 22), c.c2, 10);
                    Box(new Rect(cx + 14, r.y + 18, 30, 10), c.c2, 4);
                    break;
                }
                case Cos.WireKind:
                {
                    for (int k = 0; k < 8; k++)
                    {
                        Color col = c.id == "wi_rainbow" ? Color.HSVToRGB(k / 8f, 0.75f, 1f) : c.id == "wi_theme" ? th.wire : (k % 2 == 0 ? c.c1 : c.c2);
                        float yy = r.yMax - 14 - k * 12;
                        Box(new Rect(cx - 5 + (k % 2 == 0 ? -4 : 4), yy - 12, 10, 14), col, 3);
                    }
                    Tex(new Rect(cx - 16, r.y + 6, 32, 32), starTex, th.wire);
                    break;
                }
                default:
                {
                    Texture2D t = c.id == "fx_hearts" ? heartTex : c.id == "fx_stars" || c.id == "fx_fireworks" ? starTex : c.id == "fx_bubbles" ? ringTex : circleTex;
                    for (int k = 0; k < 9; k++)
                    {
                        float a = k * 0.7f + Time.time, d = 26f + (k % 3) * 14f;
                        var col = c.id == "fx_confetti" || c.id == "fx_fireworks" ? Color.HSVToRGB(k / 9f, 0.7f, 1f) : c.id == "fx_hearts" ? new Color(1f, 0.35f, 0.5f) : c.id == "fx_sparks" ? new Color(1f, 0.85f, 0.4f) : th.balloons[k % 4];
                        Tex(new Rect(cx + Mathf.Cos(a) * d - 10, r.center.y + Mathf.Sin(a) * d * 0.7f - 10, 20, 20), t, col);
                    }
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ awards
        void DrawAwards()
        {
            Dim(0.7f);
            float top = ContentTop;
            HoldHeaderClick(top);
            float w = Mathf.Min(1560f, VW - L0 * 2f), x0 = (VW - w) * 0.5f;
            int cols = 2;
            float cw = (w - 24f) / cols, ch = 130f;
            var all = Achievements.All;
            scrollMax = Mathf.Max(0f, Mathf.Ceil(all.Length / (float)cols) * (ch + 18f) - (VH - top - safeBot - 20f));
            for (int i = 0; i < all.Length; i++)
            {
                var a = all[i];
                float x = x0 + (i % cols) * (cw + 24f), y = top + (i / cols) * (ch + 18f) - scroll;
                if (y + ch < top - 10f || y > VH) continue;
                var r = new Rect(x, y, cw, ch);
                bool done = Achievements.Done(a.id);
                Card(r, A(Panel, done ? 1f : 0.75f), Rad(80));
                if (done) Frame(r, Main, 4f, Rad(80));
                var tc = Lum(Panel) > 0.55f ? th.text : Color.white;
                Tex(new Rect(r.x + 24, r.y + 30, 70, 70), starTex, done ? new Color(1f, 0.8f, 0.2f) : A(th.dim, 0.4f));
                Txt(new Rect(r.x + 112, r.y + 14, cw - 300, 50), a.name, Fit(a.name, Head, 30, cw - 300), tc, TextAnchor.MiddleLeft, Head);
                Txt(new Rect(r.x + 112, r.y + 62, cw - 300, 40), a.desc, Fit(a.desc, Body, 24, cw - 300), A(tc, 0.75f), TextAnchor.MiddleLeft);
                Txt(new Rect(r.xMax - 180, r.y + 14, 160, 50), "+" + a.gold, 28, Main, TextAnchor.MiddleRight, Head);
                if (!done && a.goal > 1)
                {
                    float k = Mathf.Clamp01(Achievements.Progress(a.id) / (float)a.goal);
                    var bar = new Rect(r.x + 112, r.y + 104, cw - 300, 12);
                    Box(bar, A(tc, 0.15f), 6);
                    Box(new Rect(bar.x, bar.y, Mathf.Max(12f, bar.width * k), 12), Main, 6);
                    Txt(new Rect(r.xMax - 180, r.y + 88, 160, 40), Mathf.Min(Achievements.Progress(a.id), a.goal).ToString("N0") + "/" + a.goal.ToString("N0"), 20, A(tc, 0.7f), TextAnchor.MiddleRight);
                }
            }
            ReleaseHeaderClick();
            Header("AWARDS", () => Go(Scr.Title));
        }

        // ------------------------------------------------------------------ settings and help
        void DrawSettings()
        {
            Dim(0.7f);
            float top = Header("SETTINGS", () => Go(Scr.Title));
            float w = Mathf.Min(900f, VW - L0 * 2f), x = (VW - w) * 0.5f, y = top + 10f;
            if (kb != null && kb.active)
            {
                // typing: show the name as it is typed, with a blinking cursor
                var nr = new Rect(x, y, w, 90);
                Card(nr, Panel, Rad(90));
                Frame(nr, Main, 5f, Rad(90));
                string t = kb.text ?? "";
                string shown = t + (Mathf.Repeat(Time.unscaledTime * 2f, 1f) < 0.55f ? "|" : " ");
                Txt(new Rect(nr.x + 30, nr.y, nr.width - 60, nr.height), shown, Fit(shown, Head, 40, nr.width - 60), Color.white, TextAnchor.MiddleCenter, Head);
                Txt(new Rect(nr.x, nr.yMax + 4, nr.width, 34), "Type your name, then press the tick on the keyboard", 26, A(Color.white, 0.85f), TextAnchor.MiddleCenter, Body);
            }
            else if (Btn(new Rect(x, y, w, 90), "NAME: " + Save.Name + "  (tap to change)", 1, 32)) AskName();
            y += 110f;
            if (Btn(new Rect(x, y, w, 90), "DIFFICULTY: " + Save.DifficultyNames[Save.Difficulty], 1, 32))
            {
                Save.Difficulty = (Save.Difficulty + 1) % 3;
                Note(Save.Difficulty == 0 ? "Easy: more time, slower balloons" : Save.Difficulty == 1 ? "Normal: the game as it's meant to be" : "Arcade: one life, double gold");
            }
            y += 110f;
            float hw2 = (w - 20f) * 0.5f;
            if (Btn(new Rect(x, y, hw2, 90), "SOUND: " + (Save.Sound ? "ON" : "OFF"), 1, 32)) { Save.Sound = !Save.Sound; Sfx.I.ApplySettings(); }
            if (Btn(new Rect(x + hw2 + 20f, y, hw2, 90), "MUSIC: " + (Save.Music == 1 ? "ON" : "OFF"), 1, 32)) { Save.Music = 1 - Save.Music; Sfx.I.ApplySettings(); }
            y += 110f;
            if (Btn(new Rect(x, y, hw2, 90), "VIBRATION: " + (Save.Vibrate ? "ON" : "OFF"), 1, 32)) Save.Vibrate = !Save.Vibrate;
            string[] sz = { "SMALL", "NORMAL", "BIG" };
            if (Btn(new Rect(x + hw2 + 20f, y, hw2, 90), "BUTTONS: " + sz[Save.PadSize], 1, 32)) Save.PadSize = (Save.PadSize + 1) % 3;
            y += 110f;
            string[] q = { "LOW", "MEDIUM", "HIGH" };
            if (Btn(new Rect(x, y, hw2, 90), "GRAPHICS: " + q[Save.Quality], 1, 32)) { Save.Quality = (Save.Quality + 1) % 3; ApplyQuality(); Note(Save.Quality == 0 ? "Low: smooth on older phones" : Save.Quality == 1 ? "Medium: balanced" : "High: every effect on"); }
            if (Btn(new Rect(x + hw2 + 20f, y, hw2, 90), "UPDATES: " + (Save.AutoUpdate ? "AUTO" : "ASK"), 1, 32))
            {
                Save.AutoUpdate = !Save.AutoUpdate;
                Note(Save.AutoUpdate ? "New versions download by themselves; you tap Install" : "The game asks before downloading a new version");
                StartUpdateCheck(true);
            }
            y += 120f;
            Txt(new Rect(x, y, w, 150), "Version " + Application.version + ".  Music: Juhani Junkala (CC0). Sounds: Kenney, AntumDeluge and OpenGameArt (CC0). 3D models: Kenney (kenney.nl, CC0). Fonts: Press Start 2P, Orbitron, Fredoka, Bungee, Nunito, Creepster, Pacifico, Lilita One (SIL OFL); Chewy, Mountains of Christmas (Apache 2.0)", 20, th.dim, TextAnchor.UpperCenter, Body, true);
            Save.Flush();
        }

        void DrawHelp()
        {
            Dim(0.8f);
            float top = Header("HOW TO PLAY", () => Go(Scr.Title));
            float w = Mathf.Min(1600f, VW - L0 * 2f), x0 = (VW - w) * 0.5f;
            float cw = (w - 40f) / 3f;
            string[] heads = { "Controls", "Balloons", "Power-ups" };
            string[] bodies =
            {
                "Left thumb: slide left and right to walk, up and down on a ladder to climb (and up on a spring to jump).\nRight thumb: FIRE shoots a harpoon wire straight up.\n\nA balloon that touches you costs a life and the stage starts again. Pop every balloon before the time runs out!\n\nPlaces have their own tricks: ice, sand, wind, moving platforms, springs and conveyor belts.\n\nCo-op: you share the lives. Walk into your mate's bubble to help them up.",
                "Big balloons split into two smaller ones. The smallest just pop.\n\nHexagons fly in straight lines. Ice balloons shatter into three shards. Bombs blow up everything near them. Gold balloons give gold.\n\nPop balloons quickly one after another for a chain. Hit one right at the top of its bounce for a TOP POP, and clear a stage without missing a shot for PERFECT AIM.\n\nEvery 10th stage is a boss with its own tricks.",
                "Double / Triple wire: two or three harpoons at once.\nSticky wire: stays on the ceiling.\nVulcan gun: hold FIRE.\nLaser: an instant beam.\nPick up a second weapon and both work together for 8 s!\nShield: survives one hit.\nFreeze clock, Slow-mo, Magnet (pulls items to you), Dynamite, +1 life, fruit and gold.\nThe shop sells upgrades.",
            };
            for (int k = 0; k < 3; k++)
            {
                var r = new Rect(x0 + k * (cw + 20f), top, cw, VH - top - safeBot - 30f);
                Card(r, A(Panel, 0.96f), Rad(80));
                var tc = Lum(Panel) > 0.55f ? th.text : Color.white;
                Txt(new Rect(r.x + 24, r.y + 16, r.width - 48, 60), heads[k], 36, Main, TextAnchor.MiddleLeft, Head);
                Txt(new Rect(r.x + 24, r.y + 84, r.width - 48, r.height - 100), bodies[k], 27, tc, TextAnchor.UpperLeft, Body, true);
            }
        }

        // ------------------------------------------------------------------ online
        float quickT = -1f;

        void QuickJoinTick(float dt)
        {
            if (quickT < 0f) return;
            quickT += dt;
            if (net.state == Net.St.Browsing && quickT > 1.8f)
            {
                var open = net.OpenRooms();
                if (open.Count > 0) { quickT = -1f; joinCode = open[0].code; net.Join(joinCode); onlineStep = 1; }
                else if (quickT > 3.5f) { quickT = -1f; net.Create(true, hostStage); onlineStep = 1; Note("No open rooms right now, so you made one. Wait for a mate!"); }
            }
            else if (net.state == Net.St.Failed) quickT = -1f;
        }

        void DrawOnline()
        {
            Dim(0.75f);
            float top = Header("CO-OP ONLINE", () => { net.Stop(); quickT = -1f; joinCode = ""; if (onlineStep == 0) Go(Scr.Title); else onlineStep = 0; });
            float w = Mathf.Min(1000f, VW - L0 * 2f), x = (VW - w) * 0.5f, y = top + 6f;
            var tc = TitleCol;
            if (quickT >= 0f) { Txt(new Rect(x, y + 120, w, 80), "Looking for an open room…", 40, tc); return; }
            switch (onlineStep)
            {
                case 0:
                {
                    if (Btn(new Rect(x, y, w, 76), "YOUR NAME: " + Save.Name, 2, 28)) AskName();
                    y += 96f;
                    float hw = (w - 20f) * 0.5f;
                    if (Btn(new Rect(x, y, hw, 110), "CREATE ROOM", 0, 36)) { net.Create(Save.PublicRooms, hostStage = Save.LastStage); onlineStep = 1; }
                    if (Btn(new Rect(x + hw + 20, y, hw, 110), "QUICK JOIN", 1, 36)) { quickT = 0f; net.Browse(); }
                    y += 128f;
                    if (Btn(new Rect(x, y, hw, 96), "JOIN WITH CODE", 1, 30)) { joinCode = ""; onlineStep = 2; }
                    if (Btn(new Rect(x + hw + 20, y, hw, 96), "OPEN ROOMS", 1, 30)) { net.Browse(); onlineStep = 3; }
                    y += 116f;
                    if (Btn(new Rect(x, y, w, 76), "NEW ROOMS ARE " + (Save.PublicRooms ? "PUBLIC (LISTED)" : "PRIVATE (CODE ONLY)"), 2, 26)) { Save.PublicRooms = !Save.PublicRooms; Save.Flush(); }
                    y += 96f;
                    Txt(new Rect(x, y, w, 90), "Two phones, one game: shared lives, and you can save each other. The one who makes the room picks the stage.", 24, A(tc, 0.8f), TextAnchor.UpperCenter, Body, true);
                    break;
                }
                case 1:
                {
                    if (net.state == Net.St.Failed)
                    {
                        Txt(new Rect(x, y + 40, w, 120), net.error, 34, tc, TextAnchor.MiddleCenter, Body, true);
                        if (Btn(new Rect(x + w * 0.25f, y + 200, w * 0.5f, 100), "OK", 0, 36)) { net.Stop(); onlineStep = 0; }
                        break;
                    }
                    if (net.state == Net.St.Connecting) { Txt(new Rect(x, y + 120, w, 80), "Connecting…", 40, tc); break; }
                    if (net.host)
                    {
                        Txt(new Rect(x, y, w, 50), "ROOM CODE", 30, A(tc, 0.8f), TextAnchor.MiddleCenter, Head);
                        TxtO(new Rect(x, y + 50, w, 150), net.code, 130, Main, th.style == Theme.Neon ? A(Main, 0.3f) : th.outline, TextAnchor.MiddleCenter, Head);
                        bool mate = net.partner.Length > 0 && net.state == Net.St.Lobby;
                        Txt(new Rect(x, y + 212, w, 50), mate ? net.partner + " has joined!" : "Waiting for your mate… tell them the code" + (net.pub ? " or let them Quick Join" : ""), 28, tc);
                        float hw = (w - 20f) * 0.5f;
                        if (Btn(new Rect(x, y + 290, hw, 96), "STAGE " + hostStage, 1, 32)) { pickForRoom = true; Go(Scr.Map); }
                        Txt(new Rect(x, y + 388, hw, 40), Stages.Title(hostStage), 24, A(tc, 0.8f));
                        if (Btn(new Rect(x + hw + 20, y + 290, hw, 96), "START", 0, 40, mate)) StartHosted(hostStage, false);
                    }
                    else
                    {
                        Txt(new Rect(x, y + 20, w, 60), "Room " + net.code, 40, tc, TextAnchor.MiddleCenter, Head);
                        string s = net.state == Net.St.Lobby ? "You're in! Waiting for " + PartnerName + " to start…" : "Joining…";
                        Txt(new Rect(x, y + 110, w, 60), s, 32, tc);
                    }
                    if (Btn(new Rect(x + w * 0.3f, VH - safeBot - 130, w * 0.4f, 86), "LEAVE", 2, 30)) { net.Stop(); onlineStep = 0; }
                    break;
                }
                case 2:
                {
                    Txt(new Rect(x, y, w, 50), "Type the 4-digit code", 30, A(tc, 0.8f));
                    string shown = joinCode.PadRight(4, '_');
                    TxtO(new Rect(x, y + 46, w, 120), string.Join(" ", shown.ToCharArray()), 96, Main, th.style == Theme.Neon ? A(Main, 0.3f) : th.outline, TextAnchor.MiddleCenter, Head);
                    float kw = 190f, kh = 86f, kx = VW * 0.5f - (kw * 3 + 40) * 0.5f, ky = y + 180f;
                    string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "DEL", "0", "JOIN" };
                    for (int i = 0; i < keys.Length; i++)
                    {
                        var r = new Rect(kx + (i % 3) * (kw + 20f), ky + (i / 3) * (kh + 14f), kw, kh);
                        string k = keys[i];
                        bool join = k == "JOIN";
                        if (Btn(r, k, join ? 0 : 1, 34, !join || joinCode.Length == 4))
                        {
                            if (k == "DEL") { if (joinCode.Length > 0) joinCode = joinCode.Substring(0, joinCode.Length - 1); }
                            else if (join) { net.Join(joinCode); onlineStep = 1; }
                            else if (joinCode.Length < 4) joinCode += k;
                        }
                    }
                    break;
                }
                case 3:
                {
                    if (net.state == Net.St.Failed)
                    {
                        Txt(new Rect(x, y + 40, w, 120), net.error, 34, tc, TextAnchor.MiddleCenter, Body, true);
                        if (Btn(new Rect(x + w * 0.25f, y + 200, w * 0.5f, 100), "OK", 0, 36)) { net.Stop(); onlineStep = 0; }
                        break;
                    }
                    var open = net.OpenRooms();
                    if (open.Count == 0) Txt(new Rect(x, y + 80, w, 120), net.state == Net.St.Browsing ? "No open rooms right now.\nMake one and wait for a mate!" : "Looking…", 32, tc, TextAnchor.MiddleCenter, Body, true);
                    for (int i = 0; i < open.Count && i < 6; i++)
                    {
                        var rm = open[i];
                        var r = new Rect(x, y + i * 104f, w, 90);
                        if (Btn(r, rm.name + "  ·  Stage " + rm.level + " " + Stages.Title(rm.level), 1, 28)) { joinCode = rm.code; net.Join(rm.code); onlineStep = 1; }
                    }
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ playing
        void DrawPlay()
        {
            var s = sim;
            // world popups (points, chain)
            foreach (var q in popups)
            {
                var g = WorldToGui(q.p + new Vector2(0, q.t * 0.8f));
                float a = 1f - q.t / q.len;
                TxtO(new Rect(g.x - 200, g.y - 30, 400, 60), q.text, 34, A(q.c, a), A(th.style == Theme.Neon ? Color.black : th.outline, a), TextAnchor.MiddleCenter, Head);
            }
            DrawHud(s);
            if (!s.cleared && !s.over && !paused) DrawControls();

            if (banner > 0f && !s.over)
            {
                float a = Mathf.Clamp01(banner * 2f);
                string t1 = s.boss ? "BOSS STAGE" : "STAGE " + s.stage;
                string t2 = s.boss ? s.bossName.ToUpper() : Stages.Title(s.stage).ToUpper();
                TxtO(new Rect(0, VH * 0.32f, VW, 140), t1, 110, A(Main, a), A(th.style == Theme.Neon ? Color.black : th.outline, a), TextAnchor.MiddleCenter, Logo);
                TxtO(new Rect(0, VH * 0.32f + 140, VW, 80), t2, 54, A(Color.white, a), A(Ink, a), TextAnchor.MiddleCenter, Head);
                if (banner > 0.9f) TxtO(new Rect(0, VH * 0.32f + 230, VW, 70), "READY?", 44, A(th.accent, a), A(Ink, a), TextAnchor.MiddleCenter, Head);
                string hint = Hazard.Hint(s.hazard);
                if (s.boss) hint = BossHint(s.stage);
                if (hint.Length > 0) TxtO(new Rect(0, VH * 0.32f + 310, VW, 60), hint, 36, A(Color.white, a), A(Ink, a), TextAnchor.MiddleCenter, Body);
            }

            if (partnerGone) { Overlay("YOUR MATE LEFT", "The game can't go on without them.", "MENU", null, () => LeaveGame(), null); return; }
            if (s.over) { GameOverPanel(s); return; }
            if (s.cleared && s.clearT > 1.8f) { ClearPanel(s); return; }
            if (paused)
            {
                if (mode == Mode.Solo) Overlay("PAUSED", "", "RESUME", "RESTART", () => paused = false, () => { paused = false; Retry(); }, "QUIT", () => QuitToMenu());
                else Overlay("PAUSED", "", "RESUME", "QUIT", () => paused = false, () => QuitToMenu());
            }
        }

        void DrawHud(Sim s)
        {
            float top = safeTop;
            var bar = new Rect(0, 0, VW, HudH + top);
            Box(bar, A(th.style == Theme.Neon ? Color.black : th.outline, 0.72f), 0);
            GUI.DrawTexture(new Rect(0, 0, VW, (HudH + top) * 0.55f), gloss, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, 0.35f), 0f, 0f);
            Box(new Rect(0, bar.yMax - 2, VW, 2), A(th.accent, 0.45f), 0);
            if (th.style == Theme.Neon) Box(new Rect(0, bar.yMax - 2, VW, 2), A(th.accent, 0.7f), 0);
            var hf = Head;
            float y = top + 4f, h = HudH - 8f;
            float lx = safeL + 30f, rx = VW - safeR - 30f;
            // left: my (or player 1's) score, lives
            Color p1c = Cos.Find(CosOf(0, Cos.Outfit))?.c1 ?? Color.red;
            string sc1 = (s.players > 1 ? (me == 0 ? "YOU " : "1P ") : "1P ") + s.pl[0].score.ToString("000000");
            Txt(new Rect(lx, y, 520, h * 0.55f), sc1, Fit(sc1, hf, 30, 420), Color.Lerp(p1c, Color.white, 0.35f), TextAnchor.MiddleLeft, hf);
            for (int i = 0; i < Mathf.Min(s.lives, 5); i++) Tex(new Rect(lx + i * 38, y + h * 0.58f, 32, 30), heartTex, new Color(1f, 0.35f, 0.45f));
            float wx = lx + 210f;
            // weapon icons (the combo weapon too) and the shield
            var mp = s.pl[me];
            float ix = wx;
            int wi = ItemOfWeapon(mp.weapon);
            if (wi >= 0) { Badge(new Rect(ix, y + h * 0.5f, 42, 42), wi, ItemColour(wi)); ix += 48f; }
            if (mp.comboT > 0f && ItemOfWeapon(mp.weapon2) >= 0) { Txt(new Rect(ix - 4, y + h * 0.5f, 20, 42), "+", 26, th.accent, TextAnchor.MiddleCenter, Head); ix += 18f; Badge(new Rect(ix, y + h * 0.5f, 42, 42), ItemOfWeapon(mp.weapon2), ItemColour(ItemOfWeapon(mp.weapon2))); ix += 48f; }
            if (mp.shield) { Badge(new Rect(ix, y + h * 0.5f, 42, 42), Item.Shield, ItemColour(Item.Shield)); ix += 48f; }
            if (mp.magnetT > 0f) { Badge(new Rect(ix, y + h * 0.5f, 42, 42), Item.Magnet, ItemColour(Item.Magnet), Mathf.Repeat(Time.time * 4f, 1f) < 0.4f && mp.magnetT < 2f ? 0.4f : 1f); }

            // middle: stage and time
            string st = s.boss ? s.bossName.ToUpper() : "STAGE " + s.stage + " · " + Stages.Title(s.stage).ToUpper();
            Txt(new Rect(VW * 0.5f - 400, y, 800, h * 0.5f), st, Fit(st, hf, 26, 700), Color.white, TextAnchor.MiddleCenter, hf);
            int tl = Mathf.CeilToInt(s.timeLeft);
            Color tcol = tl <= 15 && Mathf.Repeat(Time.time * 2f, 1f) < 0.6f ? new Color(1f, 0.35f, 0.35f) : s.freezeT > 0f ? new Color(0.6f, 0.9f, 1f) : Color.white;
            if (tl <= 10 && s.freezeT <= 0f && !s.cleared) tcol = Color.Lerp(new Color(1f, 0.3f, 0.3f), Color.white, 0.5f + 0.5f * Mathf.Cos(Time.time * Mathf.PI * 2f));
            if (s.boss)
            {
                // the boss health (both halves once Count Inflato has split)
                int hp = 0, max = 0;
                foreach (var b in s.balloons) if (b.kind == Kind.Boss) { hp += b.hp; max += b.maxHp; }
                var hb = new Rect(VW * 0.5f - 260, y + h * 0.56f, 520, 26);
                Box(hb, A(Color.white, 0.2f), 13);
                if (max > 0) Box(new Rect(hb.x, hb.y, Mathf.Max(26f, hb.width * hp / Mathf.Max(1f, max)), hb.height), new Color(1f, 0.35f, 0.5f), 13);
                Txt(new Rect(hb.xMax + 14, y + h * 0.5f, 120, h * 0.5f), "TIME " + tl, 22, tcol, TextAnchor.MiddleLeft, hf);
            }
            else Txt(new Rect(VW * 0.5f - 300, y + h * 0.5f, 600, h * 0.5f), "TIME " + tl.ToString("000"), 28, tcol, TextAnchor.MiddleCenter, hf);

            // right: partner score and pause
            var pr = new Rect(rx - 84, y + 4, 84, h - 8);
            if (Btn(pr, "II", 2, 30)) { if (mode == Mode.Guest) Overlay2 = true; else paused = !paused; }
            if (s.players > 1)
            {
                Color p2c = Cos.Find(CosOf(1, Cos.Outfit))?.c1 ?? Color.blue;
                string nm = me == 1 ? "YOU " : (net.partner.Length > 0 ? net.partner.ToUpper() + " " : "2P ");
                string sc2 = nm + s.pl[1].score.ToString("000000");
                Txt(new Rect(rx - 640, y, 530, h * 0.55f), sc2, Fit(sc2, hf, 30, 520), Color.Lerp(p2c, Color.white, 0.35f), TextAnchor.MiddleRight, hf);
                string w2 = WeaponLabel(s.pl[1 - me]);
                if (s.pl[1 - me].downT > 0f) w2 = "DOWN! " + Mathf.CeilToInt(s.pl[1 - me].downT);
                Txt(new Rect(rx - 640, y + h * 0.55f, 530, h * 0.45f), w2, 22, s.pl[1 - me].downT > 0f ? new Color(1f, 0.5f, 0.5f) : A(Color.white, 0.75f), TextAnchor.MiddleRight, Body);
            }
            HudMore(s);
            if (Overlay2) GuestMenu();
        }

        bool Overlay2;

        void GuestMenu()
        {
            Overlay("MENU", "The game goes on while this is open.", "BACK", "LEAVE", () => Overlay2 = false, () => { Overlay2 = false; LeaveGame(); });
        }

        static string WeaponLabel(Player p)
        {
            string w = p.weapon == Weapon.Wire ? "" : Weapon.Name(p.weapon).ToUpper().Replace(" WIRE", "").Replace(" GUN", "");
            if (p.comboT > 0f && p.weapon2 != Weapon.Wire) w += " + " + Weapon.Name(p.weapon2).ToUpper().Replace(" WIRE", "").Replace(" GUN", "");
            if (p.shield) w = w.Length > 0 ? w + " + SHIELD" : "SHIELD";
            return w;
        }

        void DrawControls()
        {
            float sc = PadScale;
            bool stickOn = stickFinger >= 0 || mouseStick;
            var home = stickOn ? stickBase : StickHome;
            float br = 110f * sc;
            bool light = Lum(th.bg) > 0.55f;
            var pale = light ? th.outline : Color.white;
            var ring = A(pale, stickOn ? 0.4f : 0.25f);
            Tex(new Rect(home.x - br, home.y - br, br * 2, br * 2), circleTex, A(light ? Color.white : Ink, stickOn ? 0.3f : 0.18f));
            Tex(new Rect(home.x - br, home.y - br, br * 2, br * 2), ringTex, ring);
            var knob = stickOn ? stickBase + Vector2.ClampMagnitude(stickPos - stickBase, br) : home;
            float kr = 52f * sc;
            Tex(new Rect(knob.x - kr, knob.y - kr, kr * 2, kr * 2), circleTex, A(pale, stickOn ? 0.55f : 0.35f));
            // arrows
            Txt(new Rect(home.x - br - 30, home.y - 30, 60, 60), "<", 50, A(pale, 0.5f));
            Txt(new Rect(home.x + br - 30, home.y - 30, 60, 60), ">", 50, A(pale, 0.5f));

            var f = FireHome; float fr = FireR;
            Tex(new Rect(f.x - fr, f.y - fr, fr * 2, fr * 2), circleTex, A(th.accent, fireDown ? 0.65f : 0.35f));
            Tex(new Rect(f.x - fr, f.y - fr, fr * 2, fr * 2), ringTex, A(pale, fireDown ? 0.7f : 0.45f));
            Txt(new Rect(f.x - fr, f.y - fr, fr * 2, fr * 2), "FIRE", Mathf.RoundToInt(38 * sc), A(TextOn(th.accent), 0.95f), TextAnchor.MiddleCenter, Head);
        }

        void DrawToasts(float y)
        {
            foreach (var t in toasts)
            {
                float a = Mathf.Clamp01(Mathf.Min(t.t * 6f, (t.len - t.t) * 3f));
                float w = Mathf.Min(VW - 200f, TextW(t.text, Body, 32) + 80f);
                var r = new Rect((VW - w) * 0.5f, y, w, 70);
                Card(r, A(Ink, 0.85f * a), 35, 4);
                Txt(r, t.text, Fit(t.text, Body, 32, w - 40), A(Color.white, a), TextAnchor.MiddleCenter, Body);
                y += 82f;
            }
        }

        void Overlay(string title, string sub, string b1, string b2, System.Action a1, System.Action a2, string b3 = null, System.Action a3 = null)
        {
            Dim(0.6f);
            float w = 760f, h = 260f + (sub.Length > 0 ? 50f : 0f) + (b3 != null ? 110f : 0f);
            var r = new Rect((VW - w) * 0.5f, (VH - h) * 0.5f, w, h);
            Card(r, Panel, Rad(80));
            var tc = Lum(Panel) > 0.55f ? th.text : Color.white;
            TxtS(new Rect(r.x, r.y + 20, w, 80), title, Fit(title, Head, 56, w - 40), Main, TextAnchor.MiddleCenter, Head);
            float y = r.y + 110;
            if (sub.Length > 0) { Txt(new Rect(r.x + 30, y, w - 60, 44), sub, Fit(sub, Body, 28, w - 60), tc); y += 52; }
            float bw = b2 != null ? (w - 80f) * 0.5f : w - 60f;
            if (Btn(new Rect(r.x + 30, y, bw, 100), b1, 0, 36)) a1?.Invoke();
            if (b2 != null && Btn(new Rect(r.x + 50 + bw, y, bw, 100), b2, 1, 36)) a2?.Invoke();
            if (b3 != null && Btn(new Rect(r.x + 30, y + 116, w - 60, 86), b3, 2, 30)) a3?.Invoke();
        }

        void ClearPanel(Sim s)
        {
            Dim(0.5f);
            float w = 860f, h = 560f;
            var r = new Rect((VW - w) * 0.5f, (VH - h) * 0.5f, w, h);
            Card(r, Panel, Rad(80));
            var tc = Lum(Panel) > 0.55f ? th.text : Color.white;
            bool last = s.stage >= Stages.Count;
            string t = last ? "WORLD TOUR COMPLETE!" : s.boss ? "BOSS POPPED!" : "STAGE CLEAR!";
            TxtS(new Rect(r.x, r.y + 20, w, 90), t, Fit(t, Head, 60, w - 40), Main, TextAnchor.MiddleCenter, Head);
            int stars = clearStars;
            for (int q = 0; q < 3; q++)
            {
                // empty slots, then each earned star flies in from below with a spin and lands with a bounce
                var slot = new Vector2(r.center.x - 160 + q * 160, r.y + 175);
                Tex(new Rect(slot.x - 48, slot.y - 48, 96, 96), starTex, A(tc, 0.2f));
                if (q >= stars) continue;
                float k = Mathf.Clamp01((s.clearT - 1.9f - q * 0.3f) / 0.45f);
                if (k <= 0f) continue;
                float e = 1f - (1f - k) * (1f - k);
                var from = new Vector2(VW * 0.5f, VH + 80f);
                var p = Vector2.Lerp(from, slot, e) + new Vector2(0f, -Mathf.Sin(k * Mathf.PI) * 160f);
                float sz = 96f * (k < 1f ? 0.7f + 0.3f * e : 1f + 0.18f * Mathf.Max(0f, 1f - (s.clearT - 1.9f - q * 0.3f - 0.45f) * 5f));
                var m = GUI.matrix;
                if (k < 1f) GUIUtility.RotateAroundPivot((1f - e) * 360f, p * gs);
                Tex(new Rect(p.x - sz * 0.5f, p.y - sz * 0.5f, sz, sz), starTex, new Color(1f, 0.8f, 0.2f));
                GUI.matrix = m;
            }
            // coins fly from the panel to the gold counter while the gold counts up
            GoldChip(R0, safeTop + HudH + 24f);
            for (int q = 0; q < 8; q++)
            {
                float k = Mathf.Clamp01((s.clearT - 2.2f - q * 0.1f) / 0.6f);
                if (k <= 0f || k >= 1f) continue;
                var from = new Vector2(r.center.x + 120f, r.y + 262f);
                var to = new Vector2(R0 - 60f, safeTop + HudH + 62f);
                var p = Vector2.Lerp(from, to, k * k) + new Vector2(0f, -Mathf.Sin(k * Mathf.PI) * 120f);
                Tex(new Rect(p.x - 18, p.y - 18, 36, 36), circleTex, new Color(1f, 0.8f, 0.25f));
                Tex(new Rect(p.x - 8, p.y - 8, 16, 16), starTex, new Color(1f, 0.95f, 0.65f));
            }
            float cnt = Mathf.Clamp01((s.clearT - 2.2f) / 1.0f);
            cnt = 1f - (1f - cnt) * (1f - cnt);
            int bonusNow = Mathf.RoundToInt(Mathf.CeilToInt(s.timeLeft) * 20 * cnt), goldNow = Mathf.RoundToInt((15 + 3 * s.stage) * (s.boss ? 2 : 1) * GoldMul * cnt);
            Txt(new Rect(r.x, r.y + 240, w, 46), "Time bonus " + bonusNow.ToString("N0") + "   ·   +" + goldNow + " gold", 30, tc);
            string sc = s.players > 1 ? "You " + s.pl[me].score.ToString("N0") + "  ·  " + PartnerName + " " + s.pl[1 - me].score.ToString("N0") : "Score " + s.pl[0].score.ToString("N0");
            Txt(new Rect(r.x, r.y + 290, w, 46), sc, 30, A(tc, 0.85f));
            float bw = (w - 80f) * 0.5f, by = r.y + 380;
            if (mode == Mode.Guest)
            {
                Txt(new Rect(r.x, by + 10, w, 60), "Waiting for " + PartnerName + "…", 32, tc);
                if (Btn(new Rect(r.x + w * 0.3f, by + 90, w * 0.4f, 70), "LEAVE", 2, 26)) LeaveGame();
                return;
            }
            if (last)
            {
                if (Btn(new Rect(r.x + 30, by, w - 60, 100), "BACK TO THE MENU", 0, 36)) QuitToMenu();
                return;
            }
            if (Btn(new Rect(r.x + 30, by, bw, 100), "NEXT STAGE", 0, 36)) Wipe(NextStage);
            if (Btn(new Rect(r.x + 50 + bw, by, bw, 100), mode == Mode.Host ? "ROOM" : "MAP", 1, 34))
            {
                if (mode == Mode.Solo)
                {
                    mapWalkFrom = s.stage; mapWalkT = 0f;
                    Save.LastStage = Mathf.Min(s.stage + 1, Save.MaxStage);
                    screen = Scr.Map; pickForRoom = false;
                    scroll = Mathf.Max(0f, Stages.Place(Save.LastStage) * 166f - 150f);
                }
                else QuitToMenu();
            }
        }

        void GameOverPanel(Sim s)
        {
            string sc = s.players > 1 ? "Team score " + s.Total.ToString("N0") : "Score " + s.pl[0].score.ToString("N0");
            if (mode == Mode.Guest) Overlay("GAME OVER", sc + " · waiting for " + PartnerName, "LEAVE", null, () => LeaveGame(), null);
            else Overlay("GAME OVER", sc, "TRY AGAIN", "MENU", () => Wipe(Retry), () => QuitToMenu());
        }
    }
}
