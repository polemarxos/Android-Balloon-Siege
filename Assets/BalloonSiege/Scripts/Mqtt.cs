using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace BalloonSiege
{
    /// <summary>
    /// Tiny MQTT 3.1.1 client (QoS 0 only) over TCP, for the Agora server.
    /// Connects on a worker thread; incoming messages are queued and read on the main thread with TryGet.
    /// </summary>
    public class Mqtt
    {
        public enum St { Idle, Connecting, Connected, Failed }

        public volatile St state = St.Idle;
        public string error = "";

        readonly ConcurrentQueue<(string topic, byte[] data)> inbox = new ConcurrentQueue<(string, byte[])>();
        readonly object wlock = new object();
        TcpClient tcp;
        NetworkStream ns;
        Thread reader;
        DateTime lastSend;
        volatile bool closing;

        public bool Connected => state == St.Connected;

        public void Connect(string host, int port, string clientId, string willTopic)
        {
            Close();
            closing = false;
            state = St.Connecting;
            error = "";
            var t = new Thread(() =>
            {
                try
                {
                    tcp = new TcpClient { NoDelay = true, ReceiveTimeout = 0, SendTimeout = 8000 };
                    var ar = tcp.BeginConnect(host, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(8000)) throw new IOException("Server not reachable");
                    tcp.EndConnect(ar);
                    ns = tcp.GetStream();

                    var body = new MemoryStream();
                    Str(body, "MQTT");
                    body.WriteByte(4);                                     // protocol level 3.1.1
                    byte flags = 0x02;                                     // clean session
                    if (!string.IsNullOrEmpty(willTopic)) flags |= 0x04 | 0x20; // will, retained
                    body.WriteByte(flags);
                    body.WriteByte(0); body.WriteByte(30);                 // keep alive 30 s
                    Str(body, clientId);
                    if (!string.IsNullOrEmpty(willTopic)) { Str(body, willTopic); body.WriteByte(0); body.WriteByte(0); } // empty retained will clears our lobby
                    Send(0x10, body.ToArray());

                    int h = ns.ReadByte();
                    int len = ReadLen();
                    var ack = ReadN(len);
                    if (h != 0x20 || ack.Length < 2 || ack[1] != 0) throw new IOException("Server refused the connection");
                    state = St.Connected;
                    reader = new Thread(ReadLoop) { IsBackground = true, Name = "mqtt-read" };
                    reader.Start();
                }
                catch (Exception e)
                {
                    error = e.Message;
                    state = St.Failed;
                    try { tcp?.Close(); } catch { }
                }
            }) { IsBackground = true, Name = "mqtt-connect" };
            t.Start();
        }

        void ReadLoop()
        {
            try
            {
                while (!closing)
                {
                    int h = ns.ReadByte();
                    if (h < 0) throw new IOException("Connection closed");
                    int len = ReadLen();
                    var body = ReadN(len);
                    if ((h >> 4) == 3)
                    {
                        int tl = (body[0] << 8) | body[1];
                        string topic = Encoding.UTF8.GetString(body, 2, tl);
                        int off = 2 + tl + (((h >> 1) & 3) > 0 ? 2 : 0);
                        var data = new byte[body.Length - off];
                        Array.Copy(body, off, data, 0, data.Length);
                        inbox.Enqueue((topic, data));
                    }
                }
            }
            catch (Exception e)
            {
                if (!closing) { error = e.Message; state = St.Failed; }
            }
        }

        public bool TryGet(out string topic, out string text)
        {
            if (inbox.TryDequeue(out var m)) { topic = m.topic; text = Encoding.UTF8.GetString(m.data); return true; }
            topic = null; text = null;
            return false;
        }

        public void Subscribe(string topic)
        {
            var b = new MemoryStream();
            b.WriteByte(0); b.WriteByte(1);
            Str(b, topic);
            b.WriteByte(0);
            SafeSend(0x82, b.ToArray());
        }

        public void Unsubscribe(string topic)
        {
            var b = new MemoryStream();
            b.WriteByte(0); b.WriteByte(2);
            Str(b, topic);
            SafeSend(0xA2, b.ToArray());
        }

        public void Publish(string topic, string text, bool retain = false)
        {
            var b = new MemoryStream();
            Str(b, topic);
            var d = Encoding.UTF8.GetBytes(text ?? "");
            b.Write(d, 0, d.Length);
            SafeSend((byte)(0x30 | (retain ? 1 : 0)), b.ToArray());
        }

        /// <summary>Call every frame: keeps the connection alive.</summary>
        public void Tick()
        {
            if (state == St.Connected && (DateTime.UtcNow - lastSend).TotalSeconds > 15) SafeSend(0xC0, new byte[0]);
        }

        public void Close()
        {
            closing = true;
            if (state == St.Connected) { try { Send(0xE0, new byte[0]); } catch { } }
            try { tcp?.Close(); } catch { }
            tcp = null; ns = null;
            state = St.Idle;
            while (inbox.TryDequeue(out _)) { }
        }

        // ---------- wire helpers ----------
        void SafeSend(byte header, byte[] body)
        {
            if (state != St.Connected) return;
            try { Send(header, body); }
            catch (Exception e) { error = e.Message; state = St.Failed; }
        }

        void Send(byte header, byte[] body)
        {
            var b = new MemoryStream();
            b.WriteByte(header);
            int n = body.Length;
            do { int d = n % 128; n /= 128; if (n > 0) d |= 128; b.WriteByte((byte)d); } while (n > 0);
            b.Write(body, 0, body.Length);
            var arr = b.ToArray();
            lock (wlock) { ns.Write(arr, 0, arr.Length); ns.Flush(); }
            lastSend = DateTime.UtcNow;
        }

        static void Str(Stream s, string v)
        {
            var d = Encoding.UTF8.GetBytes(v);
            s.WriteByte((byte)(d.Length >> 8)); s.WriteByte((byte)(d.Length & 255));
            s.Write(d, 0, d.Length);
        }

        int ReadLen()
        {
            int mul = 1, len = 0, b;
            do
            {
                b = ns.ReadByte();
                if (b < 0) throw new IOException("Connection closed");
                len += (b & 127) * mul; mul *= 128;
            } while ((b & 128) != 0);
            return len;
        }

        byte[] ReadN(int n)
        {
            var d = new byte[n];
            int got = 0;
            while (got < n)
            {
                int r = ns.Read(d, got, n - got);
                if (r <= 0) throw new IOException("Connection closed");
                got += r;
            }
            return d;
        }
    }
}
