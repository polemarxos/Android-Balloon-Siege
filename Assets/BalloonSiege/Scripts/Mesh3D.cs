using System;
using System.Collections.Generic;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>A unit shape: vertices and normals in -1..1, triangles.</summary>
    public class Prim
    {
        public Vector3[] v, n;
        public int[] t;
        public Color[] c;      // optional colour per vertex (baked models)
    }

    /// <summary>How a surface reacts to light. Stored per vertex, so a whole frame is one mesh.</summary>
    public struct Mat
    {
        public Vector4 a, b;
        /// <param name="gloss">0 broad highlight … 1 tiny sharp highlight</param>
        /// <param name="spec">highlight strength</param>
        /// <param name="rim">edge light</param>
        /// <param name="toon">0 smooth … 1 cartoon bands</param>
        /// <param name="emis">glow of its own colour</param>
        /// <param name="rimTint">0 white edge light … 1 edge light in its own colour</param>
        /// <param name="edge">see-through objects: extra opacity at the edges</param>
        public Mat(float gloss, float spec, float rim, float toon, float emis = 0f, float rimTint = 0f, float edge = 0f)
        {
            a = new Vector4(gloss, spec, rim, toon);
            b = new Vector4(emis, rimTint, edge, 0f);
        }
        public Mat Glow(float e) { var m = this; m.b.x = e; return m; }
        public Mat Rim(float r, float tint) { var m = this; m.a.z = r; m.b.y = tint; return m; }
        /// <summary>0..1: sways in the wind (plants, weighted by height); 2: water with waves.</summary>
        public Mat Special(float w) { var m = this; m.b.w = w; return m; }
    }

    public static class Prims
    {
        public static readonly Prim Sphere = Orient(MakeSphere(22, 14, false));
        public static readonly Prim LowSphere = Orient(MakeSphere(8, 6, true));
        public static readonly Prim Cube = Orient(MakeCylinderLike(4, true, 1f, true));
        public static readonly Prim Cyl = Orient(MakeCylinderLike(16, false, 1f, false));
        public static readonly Prim Hex = Orient(MakeCylinderLike(6, true, 1f, false));
        public static readonly Prim Cone = Orient(MakeCone(16, false));
        public static readonly Prim Pyramid = Orient(MakeCone(4, true));
        public static readonly Prim Wedge = Orient(MakeWedge());
        public static readonly Prim RoundCube = Orient(MakeGridCube(4));

        /// <summary>Turns every triangle so it faces away from the middle of the shape (Unity draws front faces only).</summary>
        static Prim Orient(Prim p)
        {
            var mid = Vector3.zero;
            foreach (var q in p.v) mid += q;
            mid /= Mathf.Max(1, p.v.Length);
            for (int i = 0; i < p.t.Length; i += 3)
            {
                Vector3 a = p.v[p.t[i]], b = p.v[p.t[i + 1]], c = p.v[p.t[i + 2]];
                var cr = Vector3.Cross(b - a, c - a);
                if (cr.sqrMagnitude < 1e-12f) continue;
                if (Vector3.Dot(cr, (a + b + c) / 3f - mid) < 0f) { int tmp = p.t[i + 1]; p.t[i + 1] = p.t[i + 2]; p.t[i + 2] = tmp; }
            }
            return p;
        }

        static Prim MakeSphere(int seg, int rings, bool flat)
        {
            var pts = new Vector3[(seg + 1) * (rings + 1)];
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= seg; s++)
                {
                    float th = Mathf.PI * r / rings, ph = 2f * Mathf.PI * s / seg;
                    pts[r * (seg + 1) + s] = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                }
            var tris = new List<int>();
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = r * (seg + 1) + s, b = a + seg + 1;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
            if (!flat) return new Prim { v = pts, n = (Vector3[])pts.Clone(), t = tris.ToArray() };
            return Flatten(pts, tris);
        }

        /// <summary>Every triangle gets its own vertices and a face normal (the faceted, low-poly look).</summary>
        static Prim Flatten(Vector3[] pts, List<int> tris)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = pts[tris[i]], b = pts[tris[i + 1]], c = pts[tris[i + 2]];
                var nn = Vector3.Cross(b - a, c - a);
                if (nn.sqrMagnitude < 1e-10f) continue;
                nn.Normalize();
                // outward
                if (Vector3.Dot(nn, (a + b + c) / 3f) < 0f) { nn = -nn; var tmp = b; b = c; c = tmp; }
                int k = v.Count;
                v.Add(a); v.Add(b); v.Add(c); n.Add(nn); n.Add(nn); n.Add(nn);
                t.Add(k); t.Add(k + 1); t.Add(k + 2);
            }
            return new Prim { v = v.ToArray(), n = n.ToArray(), t = t.ToArray() };
        }

        /// <summary>A prism around the y axis (y from -1 to 1) with flat or smooth sides and flat caps.
        /// box: a square prism turned 45° so its sides line up with x and z (a cube of half size 1).</summary>
        static Prim MakeCylinderLike(int sides, bool flatSides, float rad, bool box)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            float off = box ? Mathf.PI / 4f : 0f;
            float rr = box ? Mathf.Sqrt(2f) : rad;
            Vector3 P(int i) { float a = off + 2f * Mathf.PI * i / sides; return new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr); }
            for (int i = 0; i < sides; i++)
            {
                Vector3 p0 = P(i), p1 = P(i + 1);
                int k = v.Count;
                v.Add(p0 + Vector3.down); v.Add(p1 + Vector3.down); v.Add(p1 + Vector3.up); v.Add(p0 + Vector3.up);
                if (flatSides) { var nn = ((p0 + p1) * 0.5f).normalized; n.Add(nn); n.Add(nn); n.Add(nn); n.Add(nn); }
                else { n.Add(p0.normalized); n.Add(p1.normalized); n.Add(p1.normalized); n.Add(p0.normalized); }
                t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k); t.Add(k + 3); t.Add(k + 2);
            }
            for (int cap = -1; cap <= 1; cap += 2)
            {
                int c0 = v.Count;
                v.Add(new Vector3(0, cap, 0)); n.Add(new Vector3(0, cap, 0));
                for (int i = 0; i <= sides; i++) { v.Add(P(i) + new Vector3(0, cap, 0)); n.Add(new Vector3(0, cap, 0)); }
                for (int i = 0; i < sides; i++)
                {
                    if (cap > 0) { t.Add(c0); t.Add(c0 + 2 + i); t.Add(c0 + 1 + i); }
                    else { t.Add(c0); t.Add(c0 + 1 + i); t.Add(c0 + 2 + i); }
                }
            }
            return new Prim { v = v.ToArray(), n = n.ToArray(), t = t.ToArray() };
        }

        /// <summary>A cone (or pyramid): base of radius 1 at y = -1, tip at y = 1.</summary>
        static Prim MakeCone(int sides, bool flat)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            float off = sides == 4 ? Mathf.PI / 4f : 0f;
            float rr = sides == 4 ? Mathf.Sqrt(2f) : 1f;
            Vector3 P(int i) { float a = off + 2f * Mathf.PI * i / sides; return new Vector3(Mathf.Cos(a) * rr, -1f, Mathf.Sin(a) * rr); }
            var tip = new Vector3(0, 1, 0);
            for (int i = 0; i < sides; i++)
            {
                Vector3 p0 = P(i), p1 = P(i + 1);
                int k = v.Count;
                v.Add(p0); v.Add(tip); v.Add(p1);
                if (flat) { var nn = Vector3.Cross(tip - p0, p1 - p0).normalized; if (Vector3.Dot(nn, p0 + p1) < 0) nn = -nn; n.Add(nn); n.Add(nn); n.Add(nn); }
                else
                {
                    Vector3 N(Vector3 p) => new Vector3(p.x, 0.5f, p.z).normalized;
                    n.Add(N(p0)); n.Add(N((p0 + p1) * 0.5f)); n.Add(N(p1));
                }
                t.Add(k); t.Add(k + 1); t.Add(k + 2);
            }
            int c0 = v.Count;
            v.Add(new Vector3(0, -1, 0)); n.Add(Vector3.down);
            for (int i = 0; i <= sides; i++) { v.Add(P(i)); n.Add(Vector3.down); }
            for (int i = 0; i < sides; i++) { t.Add(c0); t.Add(c0 + 1 + i); t.Add(c0 + 2 + i); }
            return new Prim { v = v.ToArray(), n = n.ToArray(), t = t.ToArray() };
        }

        /// <summary>A triangular prism: triangle (-1,-1) (1,-1) (0,1) in x/y, z from -1 to 1 (roofs, pediments).</summary>
        static Prim MakeWedge()
        {
            var a = new Vector3(-1, -1, 0); var b = new Vector3(1, -1, 0); var c = new Vector3(0, 1, 0);
            var pts = new List<Vector3>(); var tris = new List<int>();
            void Q(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3) { int k = pts.Count; pts.Add(p0); pts.Add(p1); pts.Add(p2); pts.Add(p3); tris.Add(k); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k); tris.Add(k + 2); tris.Add(k + 3); }
            var f = new Vector3(0, 0, -1); var bk = new Vector3(0, 0, 1);
            int s = pts.Count; pts.Add(a + f); pts.Add(b + f); pts.Add(c + f); tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            s = pts.Count; pts.Add(a + bk); pts.Add(b + bk); pts.Add(c + bk); tris.Add(s); tris.Add(s + 2); tris.Add(s + 1);
            Q(a + f, a + bk, b + bk, b + f);
            Q(b + f, b + bk, c + bk, c + f);
            Q(c + f, c + bk, a + bk, a + f);
            // centre of the wedge for the outward test
            var flat = Flatten(pts.ToArray(), tris);
            return flat;
        }

        /// <summary>A cube (-1..1) whose faces are split into a grid, for rounded boxes.</summary>
        static Prim MakeGridCube(int N)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            Vector3[] axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var nrm in axes)
            {
                Vector3 u = Mathf.Abs(nrm.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(nrm, u);
                int k = v.Count;
                for (int i = 0; i <= N; i++)
                    for (int j = 0; j <= N; j++)
                        v.Add(nrm + u * (-1f + 2f * i / N) + w * (-1f + 2f * j / N));
                for (int i = 0; i < N; i++)
                    for (int j = 0; j < N; j++)
                    {
                        int a = k + i * (N + 1) + j, b = a + N + 1;
                        t.Add(a); t.Add(a + 1); t.Add(b);
                        t.Add(a + 1); t.Add(b + 1); t.Add(b);
                    }
            }
            // make every triangle face outwards
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; }
            }
            var arr = v.ToArray();
            return new Prim { v = arr, n = (Vector3[])arr.Clone(), t = t.ToArray() };
        }
    }

    /// <summary>
    /// Collects many shapes into one mesh (one draw call, real shadows). Colours and material values go in
    /// the vertices. Positions are already in world space.
    /// </summary>
    public class Batch
    {
        readonly List<Vector3> v = new List<Vector3>(16384), n = new List<Vector3>(16384);
        readonly List<Color> c = new List<Color>(16384);
        readonly List<Vector4> m1 = new List<Vector4>(16384), m2 = new List<Vector4>(16384);
        readonly List<int> t = new List<int>(32768);
        public readonly Mesh mesh;
        public int Count => v.Count;

        public Batch(string name)
        {
            mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
        }

        public void Clear() { v.Clear(); n.Clear(); c.Clear(); m1.Clear(); m2.Clear(); t.Clear(); }

        /// <summary>Adds a unit shape placed by m. colour(local position) can paint stripes and segments.</summary>
        public void Add(Prim p, Matrix4x4 m, Color col, Mat mat, Func<Vector3, Color> colour = null)
        {
            if (v.Count > 900000) return;
            var nm = m.inverse.transpose;
            int b = v.Count;
            for (int i = 0; i < p.v.Length; i++)
            {
                v.Add(m.MultiplyPoint3x4(p.v[i]));
                n.Add(nm.MultiplyVector(p.n[i]).normalized);
                c.Add(p.c != null ? p.c[i] * col : colour != null ? colour(p.v[i]) : col);
                m1.Add(mat.a);
                if (mat.b.w > 0f && mat.b.w <= 1f)
                {
                    var mb = mat.b;
                    mb.w = Mathf.Max(0.0001f, mat.b.w * Mathf.Clamp01((p.v[i].y - swayY.x) / Mathf.Max(1e-4f, swayY.y - swayY.x)));
                    m2.Add(mb);
                }
                else m2.Add(mat.b);
            }
            for (int i = 0; i < p.t.Length; i++) t.Add(b + p.t[i]);
        }

        /// <summary>For swaying plants: the height range (in the shape's own space) from still to swaying fully.</summary>
        public Vector2 swayY = new Vector2(0f, 1f);

        /// <summary>The same shape pushed out along its normals by w, in one colour (cartoon outlines).</summary>
        public void AddHull(Prim p, Matrix4x4 m, float w, Color col)
        {
            var nm = m.inverse.transpose;
            int b = v.Count;
            for (int i = 0; i < p.v.Length; i++)
            {
                var nn = nm.MultiplyVector(p.n[i]).normalized;
                v.Add(m.MultiplyPoint3x4(p.v[i]) + nn * w);
                n.Add(nn); c.Add(col); m1.Add(Vector4.zero); m2.Add(Vector4.zero);
            }
            for (int i = 0; i < p.t.Length; i++) t.Add(b + p.t[i]);
        }

        /// <summary>A box with rounded edges. m: position and rotation only; h: half size; r: edge radius.</summary>
        public void AddRounded(Matrix4x4 m, Vector3 h, float r, Color col, Mat mat, float hull = 0f, Func<Vector3, Color> colour = null)
        {
            if (v.Count > 900000) return;
            r = Mathf.Min(r, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.999f);
            var p = Prims.RoundCube;
            var inner = h - new Vector3(r, r, r);
            int b = v.Count;
            for (int i = 0; i < p.v.Length; i++)
            {
                var q = Vector3.Scale(p.v[i], h);
                var ins = new Vector3(Mathf.Clamp(q.x, -inner.x, inner.x), Mathf.Clamp(q.y, -inner.y, inner.y), Mathf.Clamp(q.z, -inner.z, inner.z));
                var d = q - ins;
                var nn = d.sqrMagnitude > 1e-8f ? d.normalized : p.n[i];
                var lp = ins + nn * (r + hull);
                v.Add(m.MultiplyPoint3x4(lp));
                n.Add(m.MultiplyVector(nn).normalized);
                c.Add(colour != null ? colour(q) : col);
                m1.Add(hull > 0f ? Vector4.zero : mat.a); m2.Add(hull > 0f ? Vector4.zero : mat.b);
            }
            for (int i = 0; i < p.t.Length; i++) t.Add(b + p.t[i]);
        }

        /// <summary>This batch mirrored under the floor (y = 0), for shiny-floor reflections.</summary>
        public void MirrorInto(Batch dst, float dim)
        {
            dst.Clear();
            for (int i = 0; i < v.Count; i++)
            {
                var p = v[i]; dst.v.Add(new Vector3(p.x, -p.y, p.z));
                var q = n[i]; dst.n.Add(new Vector3(q.x, -q.y, q.z));
                var cc = c[i]; dst.c.Add(new Color(cc.r * dim, cc.g * dim, cc.b * dim, cc.a));
                dst.m1.Add(m1[i]); dst.m2.Add(m2[i]);
            }
            for (int i = 0; i < t.Count; i += 3) { dst.t.Add(t[i]); dst.t.Add(t[i + 2]); dst.t.Add(t[i + 1]); }
        }

        public Mesh Build()
        {
            mesh.Clear();
            if (v.Count == 0) return mesh;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(c);
            mesh.SetUVs(2, m1);
            mesh.SetUVs(3, m2);
            mesh.SetTriangles(t, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(400f, 400f, 400f));
            return mesh;
        }
    }
}
