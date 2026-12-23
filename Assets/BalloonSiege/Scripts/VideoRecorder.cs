using System.IO;
using System.Collections;
using Unity.Collections;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>
    /// Trailer footage (build server only, "-video &lt;folder&gt;"): saves every frame as a JPG (30 a second, game time
    /// stepped by Time.captureFramerate), the game's own mixed sound for exactly those frames through Unity's offline
    /// audio renderer (audio.raw: float32 interleaved; rate and channels in audio.txt) and scene marks (marks.txt).
    /// </summary>
    public class VideoRecorder : MonoBehaviour
    {
        public static VideoRecorder I;
        public static string Dir;
        public int frame;
        public bool recording;
        StreamWriter marks;
        FileStream audio;
        int channels;

        /// <summary>The folder after "-video", or null.</summary>
        public static string Arg()
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-video") return a[i + 1];
            return null;
        }

        public static VideoRecorder Begin(string dir)
        {
            Dir = dir;
            Directory.CreateDirectory(Path.Combine(dir, "frames"));
            Time.captureFramerate = 30;
            var go = new GameObject("VideoRecorder");
            DontDestroyOnLoad(go);
            I = go.AddComponent<VideoRecorder>();
            I.marks = new StreamWriter(Path.Combine(dir, "marks.txt"));
            I.audio = File.Create(Path.Combine(dir, "audio.raw"));
            switch (AudioSettings.speakerMode)
            {
                case AudioSpeakerMode.Mono: I.channels = 1; break;
                case AudioSpeakerMode.Quad: I.channels = 4; break;
                case AudioSpeakerMode.Surround: I.channels = 5; break;
                case AudioSpeakerMode.Mode5point1: I.channels = 6; break;
                case AudioSpeakerMode.Mode7point1: I.channels = 8; break;
                default: I.channels = 2; break;
            }
            File.WriteAllText(Path.Combine(dir, "audio.txt"), AudioSettings.outputSampleRate + " " + I.channels + "\n");
            AudioRenderer.Start();
            I.recording = true;
            I.StartCoroutine(I.Capture());
            return I;
        }

        public void Mark(string name)
        {
            marks.WriteLine(frame + " " + name);
            marks.Flush();
        }

        /// <summary>Waits this many seconds of game time (whole frames).</summary>
        public static IEnumerator Secs(float s)
        {
            int n = Mathf.RoundToInt(s * 30f);
            for (int i = 0; i < n; i++) yield return null;
        }

        IEnumerator Capture()
        {
            var wait = new WaitForEndOfFrame();
            Texture2D tex = null;
            while (recording)
            {
                yield return wait;
                if (!recording) break;
                int n = AudioRenderer.GetSampleCountForCaptureFrame();
                if (n > 0)
                {
                    var buf = new NativeArray<float>(n * channels, Allocator.Temp);
                    AudioRenderer.Render(buf);
                    var bytes = new byte[buf.Length * 4];
                    System.Buffer.BlockCopy(buf.ToArray(), 0, bytes, 0, bytes.Length);
                    audio.Write(bytes, 0, bytes.Length);
                    buf.Dispose();
                }
                if (tex == null || tex.width != Screen.width || tex.height != Screen.height)
                {
                    if (tex != null) Destroy(tex);
                    tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                }
                tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(Dir, "frames", "f" + frame.ToString("00000") + ".jpg"), tex.EncodeToJPG(90));
                frame++;
            }
        }

        /// <summary>Stops recording, closes the files and quits.</summary>
        public IEnumerator Finish()
        {
            Mark("done");
            recording = false;
            yield return null;
            AudioRenderer.Stop();
            audio.Close();
            marks.Close();
            Debug.Log("[Video] done, frames: " + frame);
            Application.Quit();
        }
    }
}
