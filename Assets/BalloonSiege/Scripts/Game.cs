using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace BalloonSiege
{
    public enum Scr { Title, Map, Themes, Online, Play, Settings, Help, Shop, Awards }
    public enum Mode { Solo, Host, Guest }

    /// <summary>
    /// Balloon Siege: a Pang-style arcade game. Shoot harpoons up, split the balloons, clear the stage.
    /// Everything (scene, art, sounds) is made in code. Landscape; the screen is always 1080 virtual pixels high.
    /// </summary>
    public partial class Game : MonoBehaviour
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        Camera cam;
        Draw draw;
        public Scr screen = Scr.Title;
        public Mode mode = Mode.Solo;
        Sim sim = new Sim();
        readonly Sim demo = new Sim();
        readonly Net net = new Net();
        Theme th;
        int me;                       // my player: 0 (host / solo) or 1 (joined phone)
        bool paused, partnerGone;
        float sendT;
        int lastEvSeq;
        int hostStage = 1;
        float snapAge;
        int snapState;
        bool snapPaused;
        int lastMyScore;

        // layout (virtual pixels: the screen is always 1080 high)
        float gs = 1f, VW = 1920f, VH = 1080f, ppu = 80f, safeL, safeR, safeTop, safeBot;
        const float HudH = 92f;
        const float FieldBottom = -0.75f, FieldTop = Sim.Ceil + 0.1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<Game>() == null) new GameObject("BalloonSiege").AddComponent<Game>();
        }

        void Awake()
        {
            Invoke(nameof(StartUpdateCheckAuto), 3f);
            Application.targetFrameRate = 60;
            Input.multiTouchEnabled = true;
            cam = Camera.main;
            if (cam == null) { var go = new GameObject("Main Camera") { tag = "MainCamera" }; cam = go.AddComponent<Camera>(); go.AddComponent<AudioListener>(); }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.depth = 0f;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.enabled = false;
            gameObject.AddComponent<Sfx>();
            Init3D();
            LoadFonts();
            th = Theme.Current;
            StartDemo();
            Save.Name.ToString();
            if (Festival.Current != Fest.None)
            {
                int ti = Theme.IndexOf(Festival.Current);
                string k = "evseen_" + (int)Festival.Current + "_" + System.DateTime.Now.Year;
                if (ti >= 0 && PlayerPrefs.GetInt(k, 0) == 0) { PlayerPrefs.SetInt(k, 1); Save.Theme = ti; th = Theme.Current; }
            }
        }

        void StartDemo()
        {
            demo.god = true;
            demo.pl[0].ai = demo.pl[1].ai = true;
            demo.Start(Random.Range(1, 30), -1, 2);
        }

        void OnApplicationPause(bool p)
        {
            ResumedCheck(p);
            if (p) { Save.Flush(); if (screen == Scr.Play && mode != Mode.Guest) paused = true; }
        }

        void OnApplicationQuit() { net.Stop(); Save.Flush(); }

        // ------------------------------------------------------------------ main loop
        void Update()
        {
            th = Theme.Current;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Layout();
            PointerUpdate();
            KeyboardUpdate();

            if (slowmo > 0f) slowmo -= dt;
            float simDt = dt * TimeScale;
            if (hitStop > 0f) { hitStop -= dt; simDt = 0f; }
            if (screen != Scr.Play)
            {
                demo.Step(dt);
                demo.events.Clear();
                if (demo.cleared || demo.over || demo.restartT > 0f) StartDemo();
            }

            net.Tick(dt, screen == Scr.Play);
            NetMessages();

            if (screen == Scr.Play)
            {
                PlayInput();
                bool frozen = paused || partnerGone || banner > 0.9f;
                if (mode == Mode.Guest) GuestStep(dt);
                else if (!frozen) { sim.Step(simDt); AfterStep(); }
                if (mode == Mode.Host) HostSend(dt);
                Feedback();
                Points();
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }
            else Screen.sleepTimeout = SleepTimeout.SystemSetting;
            Particles(simDt > 0f ? simDt : dt * 0.05f);
            TickToasts(dt);
            QuickJoinTick(dt);
        }

        void LateUpdate()
        {
            bool play = screen == Scr.Play;
            RenderWorld(play ? sim : demo);
            if (screen == Scr.Shop) PortraitTick();
        }

        const float Fov = 30f, Pitch = 7f;
        public float camDist = 26f;
        float camLean, camPunch;
        void Punch(float k) { camPunch = Mathf.Max(camPunch, k); }

        /// <summary>A perspective camera under the top bar that always fits the play field (20 wide, ground to
        /// ceiling); wider screens see more of the 3D scenery at the sides.</summary>
        void Layout()
        {
            gs = Screen.height / 1080f;
            VH = 1080f; VW = Screen.width / gs;
            var sa = Screen.safeArea;
            safeL = sa.x / gs;
            safeR = (Screen.width - sa.xMax) / gs;
            safeTop = (Screen.height - sa.yMax) / gs;
            safeBot = sa.y / gs;
            float top = screen == Scr.Play ? HudH + safeTop : 0f;
            float availH = Mathf.Max(100f, VH - top - safeBot);
            // the camera covers the whole screen (so the finishing effects see everything); its projection is
            // shifted so the play field sits in the area under the top bar
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.orthographic = false;
            cam.fieldOfView = Fov;
            cam.nearClipPlane = 0.5f; cam.farClipPlane = 400f;
            float aspect = VW / availH;
            float tanV = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            float halfH = (FieldTop - FieldBottom) * 0.5f + 0.3f;
            float halfW = Sim.HalfW + 1.3f;
            camDist = Mathf.Max(halfH / tanV, halfW / (tanV * aspect));
            float midY = (FieldTop + FieldBottom) * 0.5f + 0.15f;
            float perPx = 2f * camDist * tanV / availH;
            float offX = (safeR - safeL) * 0.5f * perPx;
            var rot = Quaternion.Euler(Pitch, 0f, 0f);
            var target = new Vector3(offX, midY, 0f);
            var sh = shake > 0f ? Random.insideUnitCircle * shake : Vector2.zero;
            // camera life: a gentle lean towards the hero and a short zoom punch on big moments
            if (screen == Scr.Play && sim != null && !sim.cleared)
            {
                float want = Mathf.Clamp(sim.pl[me].x, -Sim.HalfW, Sim.HalfW) * 0.06f;
                camLean = Mathf.Lerp(camLean, want, Time.unscaledDeltaTime * 1.5f);
            }
            else camLean = Mathf.Lerp(camLean, 0f, Time.unscaledDeltaTime * 2f);
            camPunch = Mathf.MoveTowards(camPunch, 0f, Time.unscaledDeltaTime * 2.5f);
            target.x += camLean;
            rot = Quaternion.Euler(Pitch, camLean * 1.2f, 0f);
            float dist = camDist * (1f - 0.045f * Mathf.Sin(Mathf.Clamp01(camPunch) * Mathf.PI));
            var pos = target - rot * Vector3.forward * dist;
            if (screen == Scr.Play)
            {
                // stage intro: the camera starts on the landmark and sweeps down to the stage
                if (introCam && banner <= 0.6f) introCam = false;
                if (introCam)
                {
                    float k = Mathf.Clamp01((banner - 0.6f) / 1.8f);
                    k = k * k * (3f - 2f * k);
                    var iPos = new Vector3(-5f, 6.5f, -6f);
                    var iRot = Quaternion.LookRotation(new Vector3(3f, 6.5f, 11f) - iPos);
                    pos = Vector3.Lerp(pos, iPos, k);
                    rot = Quaternion.Slerp(rot, iRot, k);
                }
                // stage clear: move in on the cheering hero
                if (sim.cleared)
                {
                    float k = Mathf.Clamp01(sim.clearT / 1.4f);
                    k = k * k * (3f - 2f * k) * 0.5f;
                    var h = sim.pl[me];
                    var hPos = new Vector3(h.x, h.y + 0.9f, 0f) - rot * Vector3.forward * (camDist * 0.4f);
                    pos = Vector3.Lerp(pos, hPos, k);
                }
            }
            cam.transform.rotation = rot;
            cam.transform.position = pos + new Vector3(sh.x, sh.y, 0f);
            ppu = 1f / perPx;
            // a taller view, shifted down to the area under the top bar
            float full = Screen.height / gs;
            float tanFull = tanV * full / availH;
            float vfov = 2f * Mathf.Atan(tanFull) * Mathf.Rad2Deg;
            var P = Matrix4x4.Perspective(vfov, (float)Screen.width / Mathf.Max(1, Screen.height), cam.nearClipPlane, cam.farClipPlane);
            float centre = (safeBot + availH * 0.5f) / full * 2f - 1f;
            P[1, 2] = -centre;
            cam.projectionMatrix = P;
        }

        Vector2 WorldToGui(Vector2 w)
        {
            var s = cam.WorldToScreenPoint(new Vector3(w.x, w.y, 0f));
            return new Vector2(s.x / gs, (Screen.height - s.y) / gs);
        }

        float FieldLeftGui => WorldToGui(new Vector2(-Sim.HalfW, 0f)).x;
        float FieldRightGui => WorldToGui(new Vector2(Sim.HalfW, 0f)).x;

        // ------------------------------------------------------------------ pointer (menus)
        Vector2 mouse, pressPos, lastMouse;
        bool down, pressed, released, dragging;
        Vector2? click;
        float scroll, scrollMax;

        void PointerUpdate()
        {
            click = null; pressed = released = false;
            mouse = new Vector2(Input.mousePosition.x / gs, (Screen.height - Input.mousePosition.y) / gs);
            if (Input.GetMouseButtonDown(0)) { down = true; pressed = true; pressPos = mouse; dragging = false; }
            if (down && Input.GetMouseButton(0))
            {
                if (!dragging && (mouse - pressPos).magnitude > 28f) dragging = true;
                if (dragging && screen != Scr.Play) scroll = Mathf.Clamp(scroll - (mouse.y - lastMouse.y), 0f, scrollMax);
            }
            if (down && Input.GetMouseButtonUp(0))
            {
                down = false; released = true;
                if (!dragging) click = mouse;
            }
            lastMouse = mouse;
        }

        void KeyboardUpdate()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            switch (screen)
            {
                case Scr.Play:
                    if (mode == Mode.Guest) LeaveGame();
                    else paused = !paused;
                    break;
                case Scr.Title: Application.Quit(); break;
                case Scr.Online: net.Stop(); joinCode = ""; onlineStep = 0; Go(Scr.Title); break;
                case Scr.Map: Go(pickForRoom ? Scr.Online : Scr.Title); break;
                default: Go(Scr.Title); break;
            }
        }

        void Go(Scr s)
        {
            screen = s;
            scroll = 0f;
            Sfx.I.Play("click", 0.5f);
        }

        // ------------------------------------------------------------------ play controls: a stick on the left, FIRE on the right
        int stickFinger = -1, fireFinger = -1;
        Vector2 stickBase, stickPos;
        bool fireDown;
        int myTaps;
        bool mouseStick, mouseFire;

        float PadScale => Save.PadSize == 0 ? 0.82f : Save.PadSize == 2 ? 1.2f : 1f;
        Vector2 StickHome => new Vector2(safeL + 175f * PadScale + 10f, VH - safeBot - 185f * PadScale);
        Vector2 FireHome => new Vector2(VW - safeR - 175f * PadScale - 10f, VH - safeBot - 185f * PadScale);
        float FireR => 118f * PadScale;

        bool InStickZone(Vector2 g) => g.x < VW * 0.42f && g.y > HudH + safeTop;
        bool InFireZone(Vector2 g) => g.x > VW * 0.58f && g.y > HudH + safeTop + 60f;

        void PlayInput()
        {
            var p = sim.pl[me];
            int mx = 0, my = 0;
            bool held = false;

            if (Input.touchSupported)
            {
                bool sawStick = false, sawFire = false;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var t = Input.GetTouch(i);
                    var g = new Vector2(t.position.x / gs, (Screen.height - t.position.y) / gs);
                    if (t.phase == TouchPhase.Began)
                    {
                        if (stickFinger < 0 && InStickZone(g)) { stickFinger = t.fingerId; stickBase = g; }
                        else if (fireFinger < 0 && InFireZone(g)) { fireFinger = t.fingerId; myTaps++; }
                    }
                    bool ended = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                    if (t.fingerId == stickFinger) { if (ended) stickFinger = -1; else { sawStick = true; stickPos = g; } }
                    if (t.fingerId == fireFinger) { if (ended) fireFinger = -1; else sawFire = true; }
                }
                if (!sawStick) stickFinger = -1;
                if (!sawFire) fireFinger = -1;
            }
            else
            {
                // mouse (desktop): left part of the screen is the stick, right part fires
                if (pressed && !mouseStick && !mouseFire)
                {
                    if (InStickZone(mouse)) { mouseStick = true; stickBase = mouse; }
                    else if (InFireZone(mouse)) { mouseFire = true; myTaps++; }
                }
                if (!down) { mouseStick = mouseFire = false; }
                if (mouseStick) stickPos = mouse;
            }

            bool stickOn = stickFinger >= 0 || mouseStick;
            if (stickOn)
            {
                var d = stickPos - stickBase;
                float maxR = 110f * PadScale;
                if (d.magnitude > maxR) { stickBase += d - d.normalized * maxR; d = stickPos - stickBase; }
                if (Mathf.Abs(d.x) > 22f * PadScale) mx = d.x > 0 ? 1 : -1;
                if (Mathf.Abs(d.y) > 48f * PadScale && Mathf.Abs(d.y) > Mathf.Abs(d.x) * 0.7f) my = d.y < 0 ? 1 : -1;
            }
            held = fireFinger >= 0 || mouseFire;

            // keyboard
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) mx = -1;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) mx = 1;
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) my = 1;
            if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) my = -1;
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.LeftControl)) myTaps++;
            if (Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.LeftControl)) held = true;

            fireDown = held;
            bool blocked = paused || sim.cleared || sim.over || partnerGone || (mode == Mode.Guest && (snapState != 0 || snapPaused));
            if (blocked || p.ai) { if (!p.ai) { p.moveX = 0; p.moveY = 0; p.fireHeld = false; p.tapsUsed = p.fireTaps = myTaps; } return; }
            p.moveX = mx; p.moveY = my; p.fireHeld = held;
            p.fireTaps = myTaps;
        }

        // ------------------------------------------------------------------ starting and leaving games
        void StartSolo(int st)
        {
            mode = Mode.Solo; me = 0;
            pcos = "";
            sim = new Sim();
            SetupSim(sim, false);
            sim.Start(st, -1, 1);
            BeginPlay();
        }

        void StartHosted(int st, bool keep)
        {
            mode = Mode.Host; me = 0;
            int lives = sim.lives;
            int[] sc = { sim.pl[0].score, sim.pl[1].score };
            int[] wp = { sim.pl[0].weapon, sim.pl[1].weapon };
            if (!keep) { sim = new Sim(); if (!shots) Award(Achievements.Add("online")); }
            SetupSim(sim, true);
            sim.Start(st, keep ? lives : -1, 2);
            if (keep) for (int i = 0; i < 2; i++) { sim.pl[i].score = sc[i]; sim.pl[i].weapon = wp[i]; }
            net.Send("S|" + st + "|" + sim.difficulty);
            net.UpdateInfo(st);
            BeginPlay();
        }

        void BeginPlay()
        {
            Save.LastStage = sim.stage;
            lastEvSeq = sim.evSeq;
            lastMyScore = sim.pl[me].score;
            paused = partnerGone = false;
            wasCleared = false; overShown = false;
            particles.Clear(); toasts.Clear();
            screen = Scr.Play;
            banner = 2.4f;
            introCam = true;
            stickFinger = fireFinger = -1;
            myTaps = 0; sentTaps = 0;
            for (int i = 0; i < 2; i++) sim.pl[i].fireTaps = sim.pl[i].tapsUsed = 0;
            if (sim.boss) Sfx.I.Play("bossintro", 0.9f);
            if (!Save.SeenHelp && !shots) { Save.SeenHelp = true; Toast("Left thumb: move and climb · Right thumb: FIRE", 4f); }
        }

        void NextStage()
        {
            int nx = Mathf.Min(Stages.Count, sim.stage + 1);
            if (mode == Mode.Host) StartHosted(nx, true);
            else
            {
                int lives = sim.lives, sc = sim.pl[0].score, wp = sim.pl[0].weapon;
                SetupSim(sim, false);
                sim.Start(nx, lives, 1);
                sim.pl[0].score = sc; sim.pl[0].weapon = wp;
                BeginPlay();
            }
        }

        void Retry()
        {
            if (mode == Mode.Host) StartHosted(sim.stage, false);
            else StartSolo(sim.stage);
        }

        void QuitToMenu()
        {
            if (mode == Mode.Host) { net.Send("L"); screen = Scr.Online; onlineStep = 1; }
            else if (mode == Mode.Guest) { screen = Scr.Online; onlineStep = 1; }
            else screen = Scr.Title;
            paused = false;
            Save.Flush();
        }

        void LeaveGame()
        {
            net.Stop();
            pcos = "";
            onlineStep = 0;
            mode = Mode.Solo;
            screen = Scr.Title;
            paused = false;
        }

        // ------------------------------------------------------------------ online
        void NetMessages()
        {
            while (net.Poll(out string m))
            {
                if (m == "joined") { Sfx.I.Play("pickup"); SendLook(); continue; }
                if (m == "look") { pcos = net.partnerCos; continue; }
                if (m.StartsWith("E|")) { Toast(PartnerName + ": " + m.Substring(2), 1.8f); continue; }
                if (m.StartsWith("U|")) { int.TryParse(m.Substring(2), out partnerUp); if (mode == Mode.Host) sim.up[1] = partnerUp; continue; }
                if (m == "left" || m == "lost")
                {
                    if (screen == Scr.Play && mode == Mode.Host) { partnerGone = true; Sfx.I.Play("hurt"); }
                    else if (screen == Scr.Play && mode == Mode.Guest) { partnerGone = true; net.Stop(); }
                    continue;
                }
                if (mode == Mode.Host || (net.host && screen != Scr.Play))
                {
                    if (m.StartsWith("I|"))
                    {
                        var p = m.Split('|');
                        if (p.Length >= 5 && int.TryParse(p[1], out int mx) && int.TryParse(p[2], out int my) && int.TryParse(p[4], out int taps))
                        {
                            var pl = sim.pl[1];
                            pl.moveX = Mathf.Clamp(mx, -1, 1); pl.moveY = Mathf.Clamp(my, -1, 1);
                            pl.fireHeld = p[3] == "1";
                            pl.fireTaps = taps;
                        }
                    }
                    continue;
                }
                // joined phone
                if (m.StartsWith("S|"))
                {
                    var sp = m.Split('|');
                    int st = int.Parse(sp[1]);
                    hostDifficulty = sp.Length > 2 && int.TryParse(sp[2], out int hd) ? hd : 1;
                    if (screen != Scr.Play && !shots) Award(Achievements.Add("online"));
                    mode = Mode.Guest; me = 1;
                    int keepScore = sim.pl[1].score;
                    bool same = screen == Scr.Play;
                    sim = new Sim();
                    SetupSim(sim, true);
                    sim.Start(st, -1, 2);
                    if (same) sim.pl[1].score = keepScore;
                    snapState = 0; snapPaused = false;
                    BeginPlay();
                    lastEvSeq = int.MaxValue;   // set from the first snapshot
                }
                else if (m.StartsWith("P|") && mode == Mode.Guest && screen == Scr.Play) ApplySnapshot(m);
                else if (m == "L" && mode == Mode.Guest) { screen = Scr.Online; onlineStep = 1; }
            }
        }

        static string F(float v) => v.ToString("0.##", Inv);

        void HostSend(float dt)
        {
            sendT += dt;
            if (sendT < 0.05f) return;
            sendT = 0f;
            var sb = new StringBuilder(1024);
            int st = sim.cleared ? 1 : sim.over ? 2 : sim.restartT > 0f ? 3 : 0;
            sb.Append("P|").Append(st).Append('|').Append(paused || partnerGone ? 1 : 0).Append('|').Append(sim.lives).Append('|')
              .Append(sim.pl[0].score).Append(',').Append(sim.pl[1].score).Append('|')
              .Append(F(sim.timeLeft)).Append(',').Append(F(sim.freezeT)).Append(',').Append(F(sim.slowT)).Append(',').Append(F(sim.timeMax)).Append('|')
              .Append(sim.chain).Append('|');
            for (int i = 0; i < 2; i++)
            {
                var p = sim.pl[i];
                if (i > 0) sb.Append(';');
                int fl = (p.onLadder ? 1 : 0) | (p.shield ? 2 : 0) | (p.downT > 0f ? 4 : 0) | (p.dyingT > 0f ? 8 : 0) | (p.inv > 0f ? 16 : 0);
                sb.Append(F(p.x)).Append(',').Append(F(p.y)).Append(',').Append(p.face).Append(',').Append(fl).Append(',').Append(p.weapon).Append(',').Append(F(p.downT));
            }
            sb.Append('|');
            for (int i = 0; i < sim.balloons.Count; i++)
            {
                var b = sim.balloons[i];
                if (i > 0) sb.Append(';');
                sb.Append(F(b.p.x)).Append(',').Append(F(b.p.y)).Append(',').Append(F(b.v.x)).Append(',').Append(F(b.v.y)).Append(',')
                  .Append(b.size).Append(',').Append(b.kind).Append(',').Append(b.hp).Append(',').Append(b.maxHp);
            }
            sb.Append('|');
            for (int i = 0; i < sim.shots.Count; i++)
            {
                var s = sim.shots[i];
                if (i > 0) sb.Append(';');
                sb.Append(s.owner).Append(',').Append(s.kind).Append(',').Append(F(s.x)).Append(',').Append(F(s.y0)).Append(',').Append(F(s.tip)).Append(',').Append(s.stuck > 0f ? 1 : 0);
            }
            sb.Append('|');
            foreach (var bl in sim.blocks) sb.Append(bl.Alive ? (char)('0' + Mathf.Clamp(bl.steel ? 9 : bl.hp, 0, 9)) : 'X');
            sb.Append('|');
            for (int i = 0; i < sim.drops.Count; i++)
            {
                var d = sim.drops[i];
                if (i > 0) sb.Append(';');
                sb.Append(F(d.p.x)).Append(',').Append(F(d.p.y)).Append(',').Append(d.type).Append(',').Append(d.fruit).Append(',').Append(F(d.life));
            }
            sb.Append('|');
            int from = Mathf.Max(0, sim.events.Count - 14);
            for (int i = from; i < sim.events.Count; i++)
            {
                var e = sim.events[i];
                if (i > from) sb.Append(';');
                sb.Append(e.seq).Append(',').Append(e.type).Append(',').Append(F(e.x)).Append(',').Append(F(e.y)).Append(',').Append(e.a).Append(',').Append(e.o);
            }
            sb.Append('|').Append(sim.stage);
            HostSendMore(sb);
            net.Send(sb.ToString());
        }

        void GuestStep(float dt)
        {
            snapAge += dt;
            if (sim.cleared) sim.clearT += dt; else sim.clearT = 0f;
            // balloons keep moving between snapshots
            if (sim.freezeT <= 0f && snapState == 0 && !snapPaused) sim.StepBalloons(dt * (sim.slowT > 0f ? 0.5f : 1f) * sim.speed);
            foreach (var s in sim.shots) if (s.stuck <= 0f) { s.tip = Mathf.Min(Sim.Ceil, s.tip + (s.kind == 1 ? 19f : 13.5f) * dt); if (s.kind == 1) s.y0 = s.tip - 0.45f; }
            if (snapState == 0 && !snapPaused && sim.freezeT <= 0f) sim.timeLeft = Mathf.Max(0f, sim.timeLeft - dt);
            var p = sim.pl[1];
            sendT += dt;
            if (sendT >= 0.05f || p.fireTaps != sentTaps)
            {
                sendT = 0f;
                sentTaps = p.fireTaps;
                net.Send("I|" + p.moveX + "|" + p.moveY + "|" + (p.fireHeld ? 1 : 0) + "|" + p.fireTaps);
            }
            // my own player moves right away, the snapshot corrects it
            if (!p.Down && snapState == 0 && !snapPaused && !p.onLadder && p.moveX != 0)
                p.x = Mathf.Clamp(p.x + p.moveX * Sim.WalkSpeed * dt, -Sim.HalfW + Sim.PW, Sim.HalfW - Sim.PW);
            if (snapAge > 6f && !partnerGone) partnerGone = true;
        }
        int sentTaps;

        void ApplySnapshot(string m)
        {
            var p = m.Split('|');
            if (p.Length < 13) return;
            bool first = lastEvSeq == int.MaxValue;
            try
            {
                snapAge = 0f;
                snapState = int.Parse(p[1]);
                snapPaused = p[2] == "1";
                sim.lives = int.Parse(p[3]);
                var sc = p[4].Split(',');
                sim.pl[0].score = int.Parse(sc[0]); sim.pl[1].score = int.Parse(sc[1]);
                var tm = p[5].Split(',');
                sim.timeLeft = Pf(tm[0]); sim.freezeT = Pf(tm[1]); sim.slowT = Pf(tm[2]); sim.timeMax = Pf(tm[3]);
                sim.chain = int.Parse(p[6]);

                var ps = p[7].Split(';');
                for (int i = 0; i < 2 && i < ps.Length; i++)
                {
                    var f = ps[i].Split(',');
                    var pl = sim.pl[i];
                    float nx = Pf(f[0]);
                    if (i != me || Mathf.Abs(nx - pl.x) > 0.6f || pl.onLadder) pl.x = nx;
                    else pl.x = Mathf.Lerp(pl.x, nx, 0.3f);
                    pl.y = Pf(f[1]);
                    pl.face = int.Parse(f[2]);
                    int fl = int.Parse(f[3]);
                    pl.onLadder = (fl & 1) != 0; pl.shield = (fl & 2) != 0;
                    pl.downT = (fl & 4) != 0 ? Mathf.Max(0.01f, Pf(f[5])) : 0f;
                    pl.dyingT = (fl & 8) != 0 ? 1f : 0f;
                    pl.inv = (fl & 16) != 0 ? 1f : 0f;
                    pl.weapon = int.Parse(f[4]);
                    if (i != me) pl.walk += 0.5f;
                }

                sim.balloons.Clear();
                if (p[8].Length > 0)
                    foreach (var bs in p[8].Split(';'))
                    {
                        var f = bs.Split(',');
                        sim.balloons.Add(new Balloon
                        {
                            p = new Vector2(Pf(f[0]), Pf(f[1])), v = new Vector2(Pf(f[2]), Pf(f[3])),
                            size = int.Parse(f[4]), kind = int.Parse(f[5]), hp = int.Parse(f[6]), maxHp = int.Parse(f[7]), age = 1f,
                        });
                    }
                // a little ahead: the snapshot is ~50 ms old
                if (sim.freezeT <= 0f && snapState == 0) sim.StepBalloons(0.05f * sim.speed);

                sim.shots.Clear();
                if (p[9].Length > 0)
                    foreach (var ss in p[9].Split(';'))
                    {
                        var f = ss.Split(',');
                        sim.shots.Add(new Shot { owner = int.Parse(f[0]), kind = int.Parse(f[1]), x = Pf(f[2]), y0 = Pf(f[3]), tip = Pf(f[4]), stuck = f[5] == "1" ? 1f : 0f });
                    }

                string hp = p[10];
                for (int i = 0; i < sim.blocks.Count && i < hp.Length; i++)
                {
                    var bl = sim.blocks[i];
                    char c = hp[i];
                    if (c == 'X') { bl.hp = 0; bl.steel = false; }
                    else if (!bl.steel) { int v = c - '0'; if (v != bl.hp) bl.flash = 0.15f; bl.hp = v; }
                }

                sim.drops.Clear();
                if (p[11].Length > 0)
                    foreach (var ds in p[11].Split(';'))
                    {
                        var f = ds.Split(',');
                        sim.drops.Add(new Drop { p = new Vector2(Pf(f[0]), Pf(f[1])), type = int.Parse(f[2]), fruit = int.Parse(f[3]), life = Pf(f[4]), landed = true });
                    }

                if (p[12].Length > 0)
                {
                    int maxSeq = 0;
                    foreach (var es in p[12].Split(';'))
                    {
                        var f = es.Split(',');
                        var e = new Ev { seq = int.Parse(f[0]), type = int.Parse(f[1]), x = Pf(f[2]), y = Pf(f[3]), a = int.Parse(f[4]), o = int.Parse(f[5]) };
                        maxSeq = Mathf.Max(maxSeq, e.seq);
                        if (first) continue;
                        if (e.seq > lastEvSeq) OnEvent(e);
                    }
                    lastEvSeq = first ? maxSeq : Mathf.Max(lastEvSeq, maxSeq);
                }
                else if (first) lastEvSeq = 0;
                if (p.Length > 14) ApplySnapshotMore(p[14]);
                sim.cleared = snapState == 1; sim.over = snapState == 2;
                sim.restartT = snapState == 3 ? 1f : 0f;
                if (first) { lastMyScore = sim.pl[me].score; wasCleared = sim.cleared; }
            }
            catch (System.Exception e) { Debug.LogWarning("[BalloonSiege] bad snapshot: " + e.Message); }
        }

        static float Pf(string s) => float.Parse(s, NumberStyles.Float, Inv);

        // ------------------------------------------------------------------ events → sound, shakes, particles, messages
        void AfterStep()
        {
            sim.goldGained = 0;   // gold is given through the events (GoldPop, coin pickups)
        }

        void Feedback()
        {
            if (mode != Mode.Guest)
            {
                foreach (var e in sim.events) if (e.seq > lastEvSeq) OnEvent(e);
                lastEvSeq = sim.evSeq;
            }
            bool justCleared = sim.cleared && !wasCleared;
            if (justCleared) StageCleared();
            wasCleared = sim.cleared;
            if (sim.over && !overShown) { overShown = true; if (!shots) Save.Flush(); }
        }
        bool wasCleared, overShown;

        string PartnerName => net.partner.Length > 0 ? net.partner : "Your mate";
        string NameOf(int who) => who == me ? "You" : PartnerName;

        void OnEvent(Ev e)
        {
            var pos = new Vector2(e.x, e.y);
            bool mine = e.o == me;
            switch (e.type)
            {
                case Ev.Shoot: Sfx.I.Play(e.o == 1 ? "vulcan" : e.o == 2 ? "laser" : "shoot", e.a == me ? 0.8f : 0.45f); HeroShot(e.a); break;
                case Ev.Pop:
                {
                    int size = e.a % 8, kind = e.a / 8;
                    var c = th.Balloon(size, kind);
                    Sfx.I.Play("pop", 0.9f, 1.25f - size * 0.14f + Random.Range(-0.04f, 0.04f));
                    Burst(pos, c, 10 + size * 5, EffectStyle(e.o));
                    Flash(pos, c, Sim.Radius[size] * 1.6f);
                    if (Save.Quality > 0) { Sparks(pos, Color.Lerp(c, Color.white, 0.6f), 4 + size * 2, 4f + size); for (int q = 0; q < 1 + size; q++) particles.Add(new Part { p = pos + Random.insideUnitCircle * Sim.Radius[size] * 0.5f, v = Random.insideUnitCircle, life = 0f, max = 0.5f, size = Sim.Radius[size] * 0.5f, c = A(Color.Lerp(c, Color.white, 0.7f), 0.8f), style = 8 }); }
                    if (size >= 2) { Shake(0.08f); hitStop = 0.045f; }
                    if (sim.chain >= 5) Punch(0.6f);
                    if (sim.balloons.Count == 0 && !sim.boss) { slowmo = 0.9f; Shake(0.15f); }
                    if (mine)
                    {
                        Award(Achievements.Add("pops"));
                        if (kind == Kind.Bomb) Award(Achievements.Add("bombs"));
                    }
                    break;
                }
                case Ev.Chain:
                    if (e.a >= 3) Popup(pos + new Vector2(0, 0.8f), "x" + e.a + " CHAIN", th.accent, 1f);
                    Sfx.I.Play("coin", 0.5f, 1f + Mathf.Min(e.a, 12) * 0.05f);
                    if (mine) { Award(Achievements.Max("chain5", e.a)); Award(Achievements.Max("chain10", e.a)); }
                    break;
                case Ev.BlockHit: Sfx.I.Play("blockhit", 0.7f); Burst(pos, th.block, 6, 1); Sparks(pos, new Color(1f, 0.9f, 0.6f), 3, 3f); break;
                case Ev.BlockBreak:
                    Sfx.I.Play("block", 1f, 0.9f); Burst(pos, th.block, 20); Shake(0.1f);
                    for (int q = 0; q < 4; q++) particles.Add(new Part { p = pos + new Vector2(Random.Range(-0.6f, 0.6f), 0f), v = new Vector2(Random.Range(-1f, 1f), 0.5f), life = 0f, max = 0.7f, size = 0.3f, c = A(Color.Lerp(th.block, Color.white, 0.5f), 0.9f), style = 8 });
                    break;
                case Ev.Steel: Sfx.I.Play("steel", 0.5f); Sparks(pos, new Color(1f, 0.85f, 0.4f), 6, 6f); break;
                case Ev.ItemDrop: Sfx.I.Play("item", 0.6f); break;
                case Ev.Pickup:
                {
                    int who = e.o;
                    Sfx.I.Play(e.a == Item.Coin ? (Random.value < 0.5f ? "coin" : "coin2") : Item.WeaponOf(e.a) >= 0 || e.a == Item.Magnet ? "powerup" : "pickup");
                    Burst(pos, Color.white, 10, 2);
                    Sparks(pos, ItemColour(e.a), 8, 4f);
                    HeroPick(who);
                    if (who == me && screen == Scr.Play) FlyIcon(e.a, pos);
                    Popup(pos + new Vector2(0, 0.6f), e.a == Item.Fruit ? "Bonus!" : Item.Name(e.a), Color.white, 1.1f);
                    if (who == me)
                    {
                        Haptics.Pulse(20);
                        Award(Achievements.Add("items"));
                        if (e.a == Item.Dynamite) { Award(Achievements.Add("dynamite")); Shake(0.25f); Sfx.I.Play("bomb"); }
                        if (e.a == Item.Coin) GiveGold(10);
                    }
                    else if (mode != Mode.Solo) Toast(PartnerName + " got: " + Item.Name(e.a), 1.4f);
                    if (e.a == Item.Life) Toast("+1 life!", 1.4f);
                    break;
                }
                case Ev.Freeze: Sfx.I.Play("freeze"); Toast("Time stop!", 1.2f); break;
                case Ev.Bomb: Sfx.I.Play("bomb"); Burst(pos, new Color(1f, 0.6f, 0.1f), 30, 6); Flash(pos, new Color(1f, 0.8f, 0.3f), 2.8f); Shake(0.3f); Haptics.Pulse(40); break;
                case Ev.Ice: Sfx.I.Play("ice"); Burst(pos, new Color(0.8f, 0.95f, 1f), 18, 4); break;
                case Ev.GoldPop:
                    Sfx.I.Play("coin"); Burst(pos, new Color(1f, 0.85f, 0.3f), 14, 2);
                    Popup(pos, "+" + e.a + " gold", new Color(1f, 0.85f, 0.3f), 1f);
                    if (mine) { GiveGold(e.a); Award(Achievements.Add("golds")); }
                    break;
                case Ev.ShieldBreak: Sfx.I.Play("shield"); Burst(pos, new Color(0.6f, 0.9f, 1f), 16, 5); Shake(0.1f); if (e.a == me) Haptics.Pulse(30); break;
                case Ev.Hurt:
                    Sfx.I.Play("hurt"); Shake(0.3f); Burst(pos, Color.white, 14, 2); HeroHit(e.a);
                    if (e.a == me) Haptics.Pulse(80);
                    if (mode != Mode.Solo) Toast(e.a == me ? "You're down! Wait for " + PartnerName : PartnerName + " is down! Touch them to help", 2.2f);
                    break;
                case Ev.Revive:
                    Sfx.I.Play("revive"); Burst(pos, th.accent, 16, 2); HeroHighFive(e.a, e.o);
                    Toast(e.o == me ? "You saved " + PartnerName + "!" : PartnerName + " saved you!", 1.8f);
                    if (e.o == me) Award(Achievements.Add("revives"));
                    break;
                case Ev.Restart: if (screen == Scr.Play && !shots) banner = 2.4f; break;
                case Ev.LifeLost:
                    sim.lostLife = true;
                    if (e.o == 1) Toast(sim.timeLeft <= 0.05f ? "Time up!" : "Ouch!", 1.4f);
                    break;
                case Ev.TimeLow: Sfx.I.Play("tick"); Toast("Hurry up!", 1.2f); break;
                case Ev.BossHit:
                    Sfx.I.Play("boss"); Shake(0.12f); Flash(pos, Color.white, 2.4f); Punch(1f);
                    Burst(pos, th.Balloon(3, Kind.Boss), 10, EffectStyle(e.o));
                    break;
                case Ev.BossDown:
                    Sfx.I.Play("bossdown"); Shake(0.4f); Haptics.Pulse(60); slowmo = 1.2f;
                    Burst(pos, th.Balloon(3, Kind.Boss), 50, 6); Flash(pos, Color.white, 4f); Sparks(pos, Color.white, 30, 9f); Punch(1f);
                    Toast(sim.bossName + " is popped!", 2.4f);
                    if (!shots)
                    {
                        string k = "bossbeat_" + (sim.stage / 10);
                        if (PlayerPrefs.GetInt(k, 0) == 0) { PlayerPrefs.SetInt(k, 1); Award(Achievements.Add("boss")); }
                    }
                    break;
                case Ev.Clear: Sfx.I.Play("clear"); break;
                case Ev.Over: Sfx.I.Play("over"); break;
                default: OnEventMore(e, pos); break;
            }
        }

        /// <summary>My points go to the lifetime total, the gold and the seasonal event.</summary>
        void Points()
        {
            int now = sim.pl[me].score;
            int gained = Mathf.Max(0, now - lastMyScore);
            lastMyScore = now;
            if (gained <= 0 || shots) return;
            Save.Points += gained;
            if (sim.pl[me].score > Save.Best) Save.Best = sim.pl[me].score;
            goldPoints += gained;
            if (goldPoints >= 1000) { GiveGold(10 * (goldPoints / 1000)); goldPoints %= 1000; }
            Award(Achievements.Max("score100k", sim.pl[me].score));
            if (Festival.AddPoints(gained))
            {
                var t = Theme.All[Theme.IndexOf(Festival.Current)];
                Toast(t.name + " theme unlocked for good!", 3f);
                Award(Achievements.Add("events"));
                Sfx.I.Play("clear");
            }
        }
        int goldPoints;

        void GiveGold(int g)
        {
            if (shots || g <= 0) return;
            Save.Gold += Mathf.RoundToInt(g * GoldMul);
        }

        int clearGold, clearStars;

        void StageCleared()
        {
            clearStars = sim.Stars;
            clearGold = 15 + 3 * sim.stage;
            if (sim.boss) clearGold *= 2;
            if (shots) return;
            GiveGold(clearGold);
            Save.MaxStage = Mathf.Max(Save.MaxStage, sim.stage + 1);
            Save.SetStars(sim.stage, clearStars);
            Award(Achievements.Add("clears"));
            if (mode != Mode.Solo) Award(Achievements.Add("onlineclears"));
            if (clearStars == 3) Award(Achievements.Add("perfect"));
            Award(Achievements.Max("stars30", Save.TotalStars()));
            Award(Achievements.Max("stars150", Save.TotalStars()));
            Award(Achievements.Max("places", Stages.Place(Save.MaxStage) + 1));
            if (sim.stage >= Stages.Count) Award(Achievements.Max("tour", 1));
            Save.Flush();
        }

        void Award(List<Achievement> got)
        {
            if (got == null || shots) return;
            foreach (var a in got)
            {
                Toast("Award: " + a.name + "  +" + a.gold + " gold", 2.6f);
                Sfx.I.Play("award", 1f);
            }
        }

        // ------------------------------------------------------------------ the look we swap online
        string pcos = "";             // partner's outfit,wire,effect

        void SendLook()
        {
            if (!net.Active) return;
            net.Send("C|" + Cos.Mine());
            net.Send("U|" + Upg.Bits());
        }

        /// <summary>The cosmetic of a player: mine from the shop, the mate's from what they sent.</summary>
        string CosOf(int who, int kind)
        {
            int mine = screen == Scr.Play ? me : 0;
            if (who == mine) return Cos.Equipped(kind);
            if (pcos.Length > 0)
            {
                var f = pcos.Split(',');
                if (kind < f.Length && Cos.Find(f[kind]) != null) return f[kind];
            }
            return kind == Cos.Outfit ? (who == 0 ? "he_male-e" : "he_female-b") : kind == Cos.WireKind ? "wi_theme" : "fx_pieces";
        }

        int EffectStyle(int who)
        {
            switch (CosOf(who, Cos.Effect))
            {
                case "fx_confetti": return 1;
                case "fx_stars": return 2;
                case "fx_hearts": return 3;
                case "fx_sparks": return 4;
                case "fx_bubbles": return 5;
                case "fx_fireworks": return 6;
                case "fx_snow": return 10;
                case "fx_coins": return 11;
                case "fx_leaves": return 12;
                default: return 0;
            }
        }

        // ------------------------------------------------------------------ messages
        class ToastMsg { public string text; public float t, len; }
        readonly List<ToastMsg> toasts = new List<ToastMsg>();
        void Toast(string s, float len)
        {
            if (toasts.Count > 0 && toasts[toasts.Count - 1].text == s) { toasts[toasts.Count - 1].t = 0f; return; }
            toasts.Add(new ToastMsg { text = s, len = len });
            if (toasts.Count > 3) toasts.RemoveAt(0);
        }
        void TickToasts(float dt)
        {
            for (int i = toasts.Count - 1; i >= 0; i--) { toasts[i].t += dt; if (toasts[i].t > toasts[i].len) toasts.RemoveAt(i); }
            if (banner > 0f) banner -= dt;
            MusicTick();
            WipeTick(dt);
            if (sim != null) chainShow = mode == Mode.Guest ? Mathf.Max(0f, chainShow - dt) : sim.chainT;
            for (int i = 0; i < springKick.Length; i++) springKick[i] = Mathf.Max(0f, springKick[i] - dt);
            for (int i = popups.Count - 1; i >= 0; i--) { var q = popups[i]; q.t += dt; if (q.t > q.len) popups.RemoveAt(i); }
        }
        float banner;

        class PopupMsg { public Vector2 p; public string text; public Color c; public float t, len; }
        readonly List<PopupMsg> popups = new List<PopupMsg>();
        void Popup(Vector2 at, string s, Color c, float len) { popups.Add(new PopupMsg { p = at, text = s, c = c, len = len }); if (popups.Count > 8) popups.RemoveAt(0); }

        // ------------------------------------------------------------------ particles
        struct Part { public Vector2 p, v; public float z, vz, life, max, size, rot, spin; public Color c; public int style; }
        readonly List<Part> particles = new List<Part>();

        /// <summary>style: 0 pieces, 1 confetti, 2 stars, 3 hearts, 4 sparks, 5 bubbles, 6 fireworks, 7 ring flash.</summary>
        void Burst(Vector2 at, Color c, int n, int style = 0)
        {
            if (style == 6) n *= 2;
            for (int i = 0; i < n && particles.Count < 500; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f), sp = Random.Range(1.5f, 6f) * (style == 4 || style == 6 ? 1.6f : 1f);
                var col = c;
                if (style == 1 || style == 6) col = Color.HSVToRGB(Random.value, 0.7f, 1f);
                if (style == 3) col = Color.Lerp(new Color(1f, 0.3f, 0.5f), Color.white, Random.Range(0f, 0.3f));
                if (style == 2) col = Color.Lerp(new Color(1f, 0.85f, 0.3f), Color.white, Random.Range(0f, 0.5f));
                if (style == 5) col = Color.Lerp(c, Color.white, 0.6f);
                // the newer effects reuse the shapes above in their own colours
                int shape = style;
                if (style == 10) { col = Color.Lerp(new Color(0.85f, 0.95f, 1f), Color.white, Random.value); shape = 2; }
                if (style == 11) { col = Color.Lerp(new Color(1f, 0.78f, 0.2f), new Color(1f, 0.92f, 0.55f), Random.value); shape = 6; }
                if (style == 12) { col = Color.Lerp(new Color(0.45f, 0.75f, 0.3f), new Color(0.95f, 0.65f, 0.2f), Random.value); shape = 1; }
                particles.Add(new Part
                {
                    p = at + Random.insideUnitCircle * 0.25f, v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp, z = Random.Range(-0.3f, 0.3f), vz = Random.Range(-3f, 2f),
                    life = 0f, max = Random.Range(0.4f, 0.85f) * (style == 6 ? 1.4f : 1f), size = Random.Range(0.06f, 0.14f),
                    rot = Random.Range(0f, 360f), spin = Random.Range(-500f, 500f), c = col, style = shape,
                });
            }
        }

        /// <summary>Soft puffs of dust at the feet.</summary>
        void Dust(Vector2 at, int n)
        {
            if (Save.Quality == 0 && n < 3) return;
            var c = Neon ? new Color(0.6f, 0.5f, 0.9f) : Color.Lerp(th.groundTop, Color.white, 0.55f);
            for (int i = 0; i < n && particles.Count < 500; i++)
                particles.Add(new Part { p = at + new Vector2(Random.Range(-0.2f, 0.2f), 0.08f), v = new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(0.2f, 0.8f)), z = Random.Range(-0.3f, 0.3f),
                                         life = 0f, max = Random.Range(0.35f, 0.6f), size = Random.Range(0.08f, 0.14f), c = c, style = 8 });
        }

        /// <summary>Soft glowing sparks.</summary>
        void Sparks(Vector2 at, Color c, int n, float speed = 5f)
        {
            for (int i = 0; i < n && particles.Count < 500; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                particles.Add(new Part { p = at, v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(speed * 0.4f, speed), life = 0f, max = Random.Range(0.25f, 0.5f), size = Random.Range(0.08f, 0.16f), c = c, style = 9 });
            }
        }

        void Flash(Vector2 at, Color c, float size = 1f) => particles.Add(new Part { p = at, life = 0f, max = 0.3f, c = c, style = 7, size = size });

        void Particles(float dt)
        {
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var q = particles[i];
                q.life += dt; q.p += q.v * dt; q.z += q.vz * dt; q.v *= 1f - 2.6f * dt; q.vz *= 1f - 2.6f * dt;
                if (q.style == 5) q.v += new Vector2(0f, 1.4f) * dt;
                else if (q.style != 7) q.v += new Vector2(0f, -6f) * dt;
                if (q.life >= q.max) particles.RemoveAt(i); else particles[i] = q;
            }
            shake = Mathf.MoveTowards(shake, 0f, dt * 1.2f);
        }

        float shake, slowmo, hitStop;
        float TimeScale => slowmo > 0f ? 0.3f : 1f;
        bool introCam;
        void Shake(float a) { shake = Mathf.Min(0.35f, Mathf.Max(shake, a)); }
    }
}
