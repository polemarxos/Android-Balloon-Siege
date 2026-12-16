using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>
    /// A model baked by tools/bake_models.py from a Kenney glTF file (CC0): triangles with a colour per
    /// vertex, split into one part per bone for rigged characters, plus their animations as one 3x4 matrix
    /// per bone and frame (30 fps).
    /// </summary>
    public class Model3D
    {
        public class Clip
        {
            public string name;
            public float fps;
            public int frames;
            public Matrix4x4[] m;              // frames * bones
            public float Length => frames / fps;
        }

        public Prim[] parts;
        public int[] partBone;
        public int bones;
        public string[] boneNames;
        public Vector3[] pivots;               // each bone's joint in the bind pose
        public readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>();
        public Vector3 min, max;

        static readonly Dictionary<string, Model3D> cache = new Dictionary<string, Model3D>();

        public static Model3D Get(string name)
        {
            if (cache.TryGetValue(name, out var m)) return m;
            var ta = Resources.Load<TextAsset>("Models/" + name);
            m = ta != null ? Read(ta.bytes) : null;
            if (m == null) Debug.LogWarning("[BalloonSiege] model missing: " + name);
            cache[name] = m;
            return m;
        }

        public int Bone(string name)
        {
            if (boneNames == null) return -1;
            for (int i = 0; i < boneNames.Length; i++) if (boneNames[i] == name) return i;
            return -1;
        }

        static Model3D Read(byte[] data)
        {
            using var br = new BinaryReader(new MemoryStream(data));
            if (new string(br.ReadChars(4)) != "BSM1") return null;
            var m = new Model3D();
            int pc = br.ReadInt32();
            m.parts = new Prim[pc];
            m.partBone = new int[pc];
            m.min = new Vector3(1e9f, 1e9f, 1e9f); m.max = -m.min;
            for (int i = 0; i < pc; i++)
            {
                m.partBone[i] = br.ReadInt32();
                int n = br.ReadInt32();
                var p = new Prim { v = new Vector3[n], n = new Vector3[n], c = new Color[n] };
                for (int k = 0; k < n; k++)
                {
                    p.v[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    m.min = Vector3.Min(m.min, p.v[k]); m.max = Vector3.Max(m.max, p.v[k]);
                }
                for (int k = 0; k < n; k++) p.n[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                for (int k = 0; k < n; k++) p.c[k] = new Color32(br.ReadByte(), br.ReadByte(), br.ReadByte(), br.ReadByte());
                int tc = br.ReadInt32();
                p.t = new int[tc];
                for (int k = 0; k < tc; k++) p.t[k] = br.ReadInt32();
                m.parts[i] = p;
            }
            m.bones = br.ReadInt32();
            m.boneNames = new string[m.bones];
            m.pivots = new Vector3[m.bones];
            for (int b = 0; b < m.bones; b++)
            {
                m.boneNames[b] = System.Text.Encoding.UTF8.GetString(br.ReadBytes(br.ReadInt32()));
                m.pivots[b] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            }
            int cc = br.ReadInt32();
            for (int c = 0; c < cc; c++)
            {
                var clip = new Clip { name = System.Text.Encoding.UTF8.GetString(br.ReadBytes(br.ReadInt32())), fps = br.ReadSingle(), frames = br.ReadInt32() };
                clip.m = new Matrix4x4[clip.frames * m.bones];
                for (int f = 0; f < clip.m.Length; f++)
                {
                    var mm = Matrix4x4.identity;
                    mm.m00 = br.ReadSingle(); mm.m01 = br.ReadSingle(); mm.m02 = br.ReadSingle(); mm.m03 = br.ReadSingle();
                    mm.m10 = br.ReadSingle(); mm.m11 = br.ReadSingle(); mm.m12 = br.ReadSingle(); mm.m13 = br.ReadSingle();
                    mm.m20 = br.ReadSingle(); mm.m21 = br.ReadSingle(); mm.m22 = br.ReadSingle(); mm.m23 = br.ReadSingle();
                    clip.m[f] = mm;
                }
                m.clips[clip.name] = clip;
            }
            return m;
        }

        /// <summary>The bone matrices of a clip at time t (looping or holding the last frame), blended between frames.</summary>
        public void Sample(string clipName, float t, bool loop, Matrix4x4[] outBones)
        {
            if (!clips.TryGetValue(clipName, out var c) || c.frames == 0)
            {
                for (int b = 0; b < bones; b++) outBones[b] = Matrix4x4.identity;
                return;
            }
            float f = t * c.fps;
            int last = c.frames - 1;
            if (loop && last > 0) f = Mathf.Repeat(f, last);
            else f = Mathf.Clamp(f, 0f, last);
            int f0 = Mathf.FloorToInt(f), f1 = Mathf.Min(f0 + 1, last);
            float k = f - f0;
            for (int b = 0; b < bones; b++) outBones[b] = Lerp(c.m[f0 * bones + b], c.m[f1 * bones + b], k);
        }

        public static Matrix4x4 Lerp(Matrix4x4 a, Matrix4x4 b, float k)
        {
            var r = new Matrix4x4();
            for (int i = 0; i < 16; i++) r[i] = a[i] + (b[i] - a[i]) * k;
            return r;
        }

        /// <summary>Adds the model to a batch: root places it, bones (may be null) pose it, tint multiplies its colours.</summary>
        public void AddTo(Batch b, Matrix4x4 root, Matrix4x4[] pose, Color tint, Mat mat, Batch hull = null, float hullW = 0f, Color hullCol = default)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                int bone = partBone[i];
                var m = bone >= 0 && pose != null && bone < pose.Length ? root * pose[bone] : root;
                b.Add(parts[i], m, tint, mat);
                if (hull != null && hullW > 0f) hull.AddHull(parts[i], m, hullW, hullCol);
            }
        }

        public float Height => max.y - min.y;
    }
}
