using System.Collections.Generic;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>
    /// Sounds and music. Recorded sounds (CC0, Resources/Audio) are used where there is one; the rest are
    /// little synthesised sounds made once at start. Music streams from Resources/Audio/Music.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource[] src;
        int next;
        const int Rate = 44100;

        void Awake()
        {
            I = this;
            src = new AudioSource[12];
            for (int i = 0; i < src.Length; i++) { src[i] = gameObject.AddComponent<AudioSource>(); src[i].playOnAwake = false; }
            Make("shoot", 0.12f, (t, k) => (Sq(t, 900f + 900f * k) * 0.5f + Noise() * 0.15f) * Env(k, 0.003f) * 0.32f);
            Make("vulcan", 0.05f, (t, k) => (Sq(t, 1400f - 500f * k) * 0.5f + Noise() * 0.3f) * Env(k, 0.002f) * 0.25f);
            Make("pop", 0.16f, (t, k) => (Noise() * (1f - k) * 0.7f + Sin(t, 520f - 300f * k) * 0.5f) * Env(k, 0.001f) * 0.6f);
            Make("block", 0.12f, (t, k) => (Tri(t, 300f - 120f * k) * 0.5f + Noise() * 0.4f * (1f - k)) * Env(k, 0.002f) * 0.5f);
            Make("steel", 0.16f, (t, k) => (Sin(t, 1250f) + Sin(t, 1870f) * 0.6f) * Env(k, 0.002f) * 0.25f);
            Make("item", 0.2f, (t, k) => Sin(t, 600f + 600f * k) * Env(k, 0.02f) * 0.3f);
            Make("pickup", 0.3f, (t, k) => Tri(t, k < 0.33f ? 784f : k < 0.66f ? 988f : 1319f) * Env(k, 0.01f) * 0.5f);
            Make("coin", 0.18f, (t, k) => Sq(t, k < 0.3f ? 1319f : 1760f) * Env(k, 0.005f) * 0.3f);
            Make("hurt", 0.7f, (t, k) => (Sq(t, 420f - 300f * k) * 0.6f + Noise() * 0.2f) * Env(k, 0.005f) * 0.42f);
            Make("shield", 0.35f, (t, k) => (Sin(t, 300f + 200f * Mathf.Sin(k * 40f)) * 0.6f) * Env(k, 0.01f) * 0.45f);
            Make("revive", 0.5f, (t, k) => Tri(t, 440f + 880f * k) * Env(k, 0.02f) * 0.45f);
            Make("freeze", 0.5f, (t, k) => (Sin(t, 2200f - 1200f * k) * 0.4f + Sin(t, 3300f - 1800f * k) * 0.3f) * Env(k, 0.01f) * 0.35f);
            Make("bomb", 0.6f, (t, k) => (Noise() * 0.9f + Sin(t, 70f) * 0.5f) * Env(k, 0.002f) * 0.6f);
            Make("ice", 0.25f, (t, k) => (Sin(t, 2600f) * 0.4f + Noise() * 0.5f * (1f - k)) * Env(k, 0.001f) * 0.4f);
            Make("clear", 0.9f, (t, k) => Tri(t, k < 0.2f ? 523f : k < 0.4f ? 659f : k < 0.6f ? 784f : 1047f) * Env(k, 0.01f) * 0.5f);
            Make("over", 1.0f, (t, k) => Tri(t, k < 0.25f ? 392f : k < 0.5f ? 330f : k < 0.75f ? 262f : 196f) * Env(k, 0.01f) * 0.5f);
            Make("boss", 0.25f, (t, k) => (Sin(t, 110f - 40f * k) + Noise() * 0.3f) * Env(k, 0.003f) * 0.6f);
            Make("bossdown", 1.1f, (t, k) => (Noise() * 0.6f * (1f - k) + Tri(t, 200f + 400f * k) * 0.4f) * Env(k, 0.003f) * 0.6f);
            Make("tick", 0.06f, (t, k) => Sin(t, 1500f) * Env(k, 0.002f) * 0.3f);
            Make("click", 0.05f, (t, k) => Sin(t, 900f) * Env(k, 0.003f) * 0.3f);
            Make("wind", 1.4f, (t, k) => Noise() * Mathf.Sin(k * Mathf.PI) * (0.5f + 0.5f * Mathf.Sin(t * 9f)) * 0.22f);
            Make("spit", 0.22f, (t, k) => (Sin(t, 300f + 500f * k) * 0.6f + Noise() * 0.2f) * Env(k, 0.005f) * 0.5f);
            Make("boing", 0.35f, (t, k) => Sin(t, 180f + 260f * Mathf.Sin(k * Mathf.PI * 0.8f) + 40f * Mathf.Sin(t * 60f)) * Env(k, 0.004f) * 0.55f);
            Make("laser", 0.18f, (t, k) => (Sin(t, 2400f - 1800f * k) * 0.5f + Sq(t, 1200f - 900f * k) * 0.2f) * Env(k, 0.002f) * 0.35f);
            Make("whoosh", 0.3f, (t, k) => Noise() * Mathf.Sin(k * Mathf.PI) * 0.25f);

            // recorded sounds replace the synthesised ones of the same name
            foreach (var c in Resources.LoadAll<AudioClip>("Audio"))
                if (c != null && !c.name.StartsWith("level") && c.name != "menu" && c.name != "ending") rec[c.name] = c;
            if (rec.TryGetValue("bomb2", out var b2)) layer["bomb"] = b2;
            if (rec.TryGetValue("thud", out var th)) layer["boss"] = th;

            music = gameObject.AddComponent<AudioSource>();
            music.loop = true; music.playOnAwake = false; music.volume = 0f;
            ApplySettings();
        }

        readonly Dictionary<string, AudioClip> rec = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioClip> layer = new Dictionary<string, AudioClip>();
        AudioSource music;
        string musicName = "";
        float musicVol, musicPitch = 1f;
        const float MusicLevel = 0.42f;

        public void ApplySettings()
        {
            AudioListener.volume = Save.Sound || Save.Music == 1 ? 1f : 0f;
        }

        public void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (!Save.Sound) return;
            AudioClip c;
            // a recorded sound if there is one (the synthesised shot and hit stay: short and punchy)
            bool keepSynth = name == "shoot" || name == "vulcan" || name == "bomb" || name == "boss";
            if (keepSynth || !rec.TryGetValue(name, out c)) clips.TryGetValue(name, out c);
            if (c == null) return;
            var s = src[next++ % src.Length];
            s.pitch = pitch;
            s.PlayOneShot(c, vol);
            if (layer.TryGetValue(name, out var l)) { var s2 = src[next++ % src.Length]; s2.pitch = pitch; s2.PlayOneShot(l, vol * 0.8f); }
        }

        /// <summary>Which music should play ("" = none). Fades between tracks.</summary>
        public void Music(string name, float pitch = 1f, float level = 1f)
        {
            if (music == null) return;
            if (Save.Music != 1) name = "";
            musicPitch = pitch;
            if (name != musicName)
            {
                musicName = name;
                if (name.Length == 0) { musicVol = 0f; return; }
                var c = Resources.Load<AudioClip>("Audio/Music/" + name);
                if (c == null) return;
                music.clip = c; music.time = 0f; music.volume = 0f; music.Play();
            }
            musicVol = name.Length > 0 ? MusicLevel * level : 0f;
        }

        void Update()
        {
            if (music == null) return;
            float dt = Time.unscaledDeltaTime;
            music.volume = Mathf.MoveTowards(music.volume, musicVol, dt * 0.8f);
            music.pitch = Mathf.MoveTowards(music.pitch, musicPitch, dt * 0.6f);
            if (music.volume <= 0.001f && musicVol <= 0f && music.isPlaying) music.Stop();
        }

        static System.Random rnd = new System.Random(7);
        static float Noise() => (float)(rnd.NextDouble() * 2.0 - 1.0);
        static float Sin(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);
        static float Sq(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t) > 0f ? 0.6f : -0.6f;
        static float Tri(float t, float f) { float x = Mathf.Repeat(t * f, 1f); return 4f * Mathf.Abs(x - 0.5f) - 1f; }
        static float Env(float k, float attack) => Mathf.Min(1f, k / Mathf.Max(attack * 10f, 1e-3f)) * Mathf.Pow(1f - k, 1.6f);

        void Make(string name, float len, System.Func<float, float, float> f)
        {
            int n = Mathf.CeilToInt(len * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)Rate, i / (float)n), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(d, 0);
            clips[name] = c;
        }
    }
}
