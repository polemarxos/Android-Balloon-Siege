using System.Collections.Generic;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>
    /// Online co-op through the Agora MQTT server. One phone hosts (runs the game), the other joins
    /// with a 4-digit room code and sends its buttons; the host sends back snapshots.
    ///
    /// Topics under bg/balloonsiege/r/&lt;code&gt;/: info (retained, cleared by the host's will),
    /// c (to the host), h (to the guest). Messages are short '|'-separated strings.
    /// </summary>
    public class Net
    {
        public const string Server = "boardgamesagk.duckdns.org";
        public const int Port = 1884;
        const string Base = "bg/balloonsiege/r/";

        public enum St { Off, Connecting, Waiting, Lobby, Failed, Browsing }

        public class Room { public string code, name, title; public int level; public bool pub, full; public long t; }
        public readonly Dictionary<string, Room> rooms = new Dictionary<string, Room>();
        public bool pub = true;
        public int level = 1;
        public string partnerTheme = "", partnerCos = "";
        float infoT;
        static long Now => System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        /// <summary>Open public rooms seen in the last 2 minutes, newest first.</summary>
        public List<Room> OpenRooms()
        {
            var l = new List<Room>();
            long now = Now;
            foreach (var r in rooms.Values) if (r.pub && !r.full && now - r.t < 120) l.Add(r);
            l.Sort((a, b) => b.t.CompareTo(a.t));
            return l;
        }

        string InfoText() => "R|" + Save.Name + "|" + level + "|" + (pub ? 1 : 0) + "|" + (partnerId.Length > 0 ? 1 : 0) + "|" + Now + "|";

        /// <summary>Host: tell the room list what we are playing now.</summary>
        public void UpdateInfo(int lv)
        {
            level = lv;
            if (host && mq != null && mq.Connected) mq.Publish(T("info"), InfoText(), true);
            infoT = 0f;
        }

        /// <summary>Looks at the open rooms (no room of our own).</summary>
        public void Browse()
        {
            Stop();
            host = false; code = ""; error = "";
            rooms.Clear();
            if (offline) { state = St.Browsing; return; }
            mq = new Mqtt();
            mq.Connect(Server, Port, "bs-" + Save.Id + "-" + Random.Range(0, 9999), null);
            state = St.Connecting;
            browsing = true;
        }
        bool browsing;
        public St state = St.Off;
        public bool host;
        public string code = "", partner = "", partnerId = "", error = "";
        public float lastHeard;
        public bool offline;          // screenshots: show the screens without a connection

        Mqtt mq;
        float sinceKeep, joinT;
        bool sentJoin, gotInfo;
        readonly Queue<string> inbox = new Queue<string>();

        string T(string leaf) => Base + code + "/" + leaf;

        public bool Active => state != St.Off;

        public void Create(bool isPublic, int lv)
        {
            Stop();
            host = true;
            pub = isPublic; level = lv;
            partnerTheme = partnerCos = "";
            code = Random.Range(1000, 10000).ToString();
            partner = partnerId = ""; error = "";
            if (offline) { state = St.Waiting; return; }
            mq = new Mqtt();
            mq.Connect(Server, Port, "bs-" + Save.Id + "-" + Random.Range(0, 9999), T("info"));
            state = St.Connecting;
        }

        public void Join(string c)
        {
            Stop();
            host = false;
            partnerTheme = partnerCos = "";
            code = c;
            partner = partnerId = ""; error = "";
            sentJoin = gotInfo = false;
            joinT = 0f;
            mq = new Mqtt();
            mq.Connect(Server, Port, "bs-" + Save.Id + "-" + Random.Range(0, 9999), null);
            state = St.Connecting;
        }

        public void Stop()
        {
            if (mq != null)
            {
                if (mq.Connected)
                {
                    if (host) mq.Publish(T("info"), "", true);
                    Send("B");
                }
                mq.Close();
            }
            mq = null;
            state = St.Off;
            browsing = false;
            inbox.Clear();
        }

        /// <summary>Sends to the other phone.</summary>
        public void Send(string msg)
        {
            if (mq == null || !mq.Connected) return;
            mq.Publish(T(host ? "h" : "c"), msg);
        }

        public bool Poll(out string msg)
        {
            if (inbox.Count > 0) { msg = inbox.Dequeue(); return true; }
            msg = null;
            return false;
        }

        public void Tick(float dt, bool playing)
        {
            if (mq == null) return;
            mq.Tick();
            if (mq.state == Mqtt.St.Failed)
            {
                error = state == St.Connecting ? "Can't reach the game server. Check your internet." : "Connection lost.";
                state = St.Failed;
                mq.Close(); mq = null;
                return;
            }
            if (state == St.Connecting && mq.Connected && browsing)
            {
                mq.Subscribe(Base + "+/info");
                state = St.Browsing;
            }
            if (state == St.Browsing)
            {
                while (mq != null && mq.TryGet(out string bt, out string btx))
                {
                    var parts = bt.Split('/');
                    if (parts.Length < 4) continue;
                    string rc = parts[parts.Length - 2];
                    if (!btx.StartsWith("R|")) { rooms.Remove(rc); continue; }
                    var f = btx.Split('|');
                    if (f.Length < 6) continue;   // rooms of older versions
                    long.TryParse(f[5], out long tt);
                    int.TryParse(f[2], out int lv);
                    rooms[rc] = new Room { code = rc, name = f[1], level = lv, pub = f[3] == "1", full = f[4] == "1", t = tt, title = f.Length > 6 ? f[6] : "" };
                }
                return;
            }
            if (state == St.Connecting && mq.Connected)
            {
                if (host)
                {
                    mq.Subscribe(T("c"));
                    mq.Publish(T("info"), InfoText(), true);
                    state = St.Waiting;
                }
                else
                {
                    mq.Subscribe(T("info"));
                    mq.Subscribe(T("h"));
                    state = St.Waiting;
                }
                lastHeard = Time.unscaledTime;
            }
            if (state == St.Connecting) return;

            while (mq.TryGet(out string topic, out string text))
            {
                if (topic.EndsWith("/info"))
                {
                    if (!host && text.StartsWith("R|")) gotInfo = true;
                    else if (!host && text.Length == 0 && state == St.Lobby) inbox.Enqueue("B");
                    continue;
                }
                if (text.Length == 0) continue;
                lastHeard = Time.unscaledTime;
                if (host)
                {
                    if (text.StartsWith("J|"))
                    {
                        var p = text.Split('|');
                        if (p.Length < 3) continue;
                        if (partnerId.Length == 0 || partnerId == p[1])
                        {
                            partnerId = p[1]; partner = p[2];
                            state = St.Lobby;
                            Send("H|" + Save.Name);
                            mq.Publish(T("info"), InfoText(), true);
                            inbox.Enqueue("joined");
                        }
                        else Send("F|" + p[1]);
                        continue;
                    }
                    if (text == "B") { partnerId = ""; partner = ""; partnerTheme = partnerCos = ""; state = St.Waiting; mq.Publish(T("info"), InfoText(), true); inbox.Enqueue("left"); continue; }
                    if (text.StartsWith("T|")) { partnerTheme = text.Substring(2); inbox.Enqueue("look"); continue; }
                    if (text.StartsWith("C|")) { partnerCos = text.Substring(2); inbox.Enqueue("look"); continue; }
                    inbox.Enqueue(text);
                }
                else
                {
                    if (text.StartsWith("F|")) { if (text.Substring(2) == Save.Id && state != St.Lobby) { error = "That room is already full."; state = St.Failed; } continue; }
                    if (text.StartsWith("H|")) { partner = text.Substring(2); state = St.Lobby; inbox.Enqueue("joined"); continue; }
                    if (text == "B") { inbox.Enqueue("left"); continue; }
                    if (text.StartsWith("T|")) { partnerTheme = text.Substring(2); inbox.Enqueue("look"); continue; }
                    if (text.StartsWith("C|")) { partnerCos = text.Substring(2); inbox.Enqueue("look"); continue; }
                    inbox.Enqueue(text);
                }
            }

            if (!host && state == St.Waiting)
            {
                joinT += dt;
                if (gotInfo && !sentJoin) { sentJoin = true; mq.Publish(T("c"), "J|" + Save.Id + "|" + Save.Name); }
                if (sentJoin && joinT > 3f && joinT - dt <= 3f) mq.Publish(T("c"), "J|" + Save.Id + "|" + Save.Name);
                if (joinT > 6f && !gotInfo) { error = "No room with code " + code + ". Check the code with your mate."; state = St.Failed; }
                if (joinT > 9f && state == St.Waiting) { error = "The host didn't answer. Try again."; state = St.Failed; }
            }

            // the room list entry stays fresh while the room is open
            infoT += dt;
            if (host && infoT > 30f && (state == St.Waiting || state == St.Lobby)) UpdateInfo(level);

            // keep-alive in the lobby (during play the snapshots and paddle updates do that)
            sinceKeep += dt;
            if (state == St.Lobby && !playing && sinceKeep > 2f) { sinceKeep = 0f; Send("K"); }
            if (state == St.Lobby && Time.unscaledTime - lastHeard > 9f)
            {
                inbox.Enqueue("lost");
                if (host) { partnerId = ""; partner = ""; partnerTheme = partnerCos = ""; state = St.Waiting; UpdateInfo(level); }
                else { error = "Lost the connection to your mate."; state = St.Failed; }
            }
        }
    }
}
