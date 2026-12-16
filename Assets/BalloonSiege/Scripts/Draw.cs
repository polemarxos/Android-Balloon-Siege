using System.Collections.Generic;
using UnityEngine;

namespace BalloonSiege
{
    /// <summary>Fill patterns of the Shape shader. Rows: horizontal stripes; Stripes/Ribs: vertical stripes.</summary>
    public enum Pat { None = 0, Diag = 1, Ribbon = 2, Rows = 3, Stripes = 4, Ribs = 4, Bevel = 5, Beach = 6, Shade = 7, Face = 8, Sphere = 9 }

    /// <summary>
    /// Collects the shapes of one frame into a single mesh drawn with the Shape shader (one draw call,
    /// drawn in the order the shapes were added).
    /// </summary>
    public class Draw
    {
        public const int SRect = 0, SEllipse = 1, SHeart = 2, SEgg = 3, SStar = 4, STri = 5, SSoft = 6;

        readonly List<Vector3> v = new List<Vector3>(4096);
        readonly List<Color> c = new List<Color>(4096);
        readonly List<Vector4> u0 = new List<Vector4>(4096), u1 = new List<Vector4>(4096), u2 = new List<Vector4>(4096), u3 = new List<Vector4>(4096);
        readonly List<int> idx = new List<int>(6144);
        readonly Mesh mesh;
        readonly Material mat;

        /// <summary>Depth of the next shapes (the 3D world: 0 is the play plane, + is further away).</summary>
        public float z;

        /// <summary>queue: render queue (1000 = behind everything, 3000 = with the see-through objects).
        /// depthTest: hidden behind nearer 3D objects.</summary>
        public Draw(int queue = 3000, bool depthTest = false)
        {
            mesh = new Mesh { name = "Shapes" };
            mesh.MarkDynamic();
            var sh = Resources.Load<Shader>("Shape");
            if (sh == null) sh = Shader.Find("BalloonSiege/Shape");
            mat = new Material(sh) { renderQueue = queue };
            mat.SetFloat("_ZTest", depthTest ? 4f : 8f);
        }

        public void Clear()
        {
            z = 0f;
            v.Clear(); c.Clear(); u0.Clear(); u1.Clear(); u2.Clear(); u3.Clear(); idx.Clear();
        }

        /// <summary>Adds one shape. half = half size in world units, rot in degrees.</summary>
        public void Shape(Vector2 center, Vector2 half, Color fill, int shape = SRect, float radius = 0f,
            float border = 0f, float glow = 0f, Pat pat = Pat.None, float patScale = 0.3f, Color c2 = default, float rot = 0f, float shade = 0f)
        {
            float pad = shape == SSoft ? 0f : glow + 0.04f + Mathf.Max(half.x, half.y) * 0.02f;
            Vector2 e = half + new Vector2(pad, pad);
            float cs = 1f, sn = 0f;
            if (rot != 0f) { float a = rot * Mathf.Deg2Rad; cs = Mathf.Cos(a); sn = Mathf.Sin(a); }
            int b = v.Count;
            for (int k = 0; k < 4; k++)
            {
                float lx = (k == 0 || k == 3) ? -e.x : e.x;
                float ly = (k < 2) ? -e.y : e.y;
                v.Add(new Vector3(center.x + lx * cs - ly * sn, center.y + lx * sn + ly * cs, z));
                c.Add(fill);
                u0.Add(new Vector4(lx, ly, half.x, half.y));
                u1.Add(new Vector4(radius, shape, border, glow));
                u2.Add(new Vector4((int)pat, patScale, shade, 0f));
                u3.Add(new Vector4(c2.r, c2.g, c2.b, c2.a));
            }
            idx.Add(b); idx.Add(b + 2); idx.Add(b + 1);
            idx.Add(b); idx.Add(b + 3); idx.Add(b + 2);
        }

        /// <summary>A soft round glow with no edge (light, fog, bokeh).</summary>
        public void Soft(Vector2 center, Vector2 half, Color col, float rot = 0f) => Shape(center, half, col, SSoft, 0f, rot: rot);

        /// <summary>A rectangle with one colour at the top and another at the bottom.</summary>
        public void Grad(Vector2 center, Vector2 half, Color top, Color bottom)
        {
            int b = v.Count;
            for (int k = 0; k < 4; k++)
            {
                float lx = (k == 0 || k == 3) ? -half.x : half.x;
                float ly = (k < 2) ? -half.y : half.y;
                v.Add(new Vector3(center.x + lx, center.y + ly, z));
                c.Add(k < 2 ? bottom : top);
                u0.Add(new Vector4(lx, ly, half.x + 1f, half.y + 1f));
                u1.Add(new Vector4(0f, SRect, 0f, 0f));
                u2.Add(Vector4.zero);
                u3.Add(Vector4.zero);
            }
            idx.Add(b); idx.Add(b + 2); idx.Add(b + 1);
            idx.Add(b); idx.Add(b + 3); idx.Add(b + 2);
        }

        public void Rect(Vector2 center, Vector2 half, Color fill, float radius = 0f) => Shape(center, half, fill, SRect, radius);
        public void Circle(Vector2 center, float r, Color fill) => Shape(center, new Vector2(r, r), fill, SRect, r);

        /// <summary>A thin line from a to b.</summary>
        public void Line(Vector2 a, Vector2 b, float w, Color col)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            Shape((a + b) * 0.5f, new Vector2(len * 0.5f, w * 0.5f), col, SRect, w * 0.5f, rot: Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        public void Submit(Camera cam)
        {
            mesh.Clear();
            if (v.Count == 0) return;
            mesh.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(v);
            mesh.SetColors(c);
            mesh.SetUVs(0, u0);
            mesh.SetUVs(1, u1);
            mesh.SetUVs(2, u2);
            mesh.SetUVs(3, u3);
            mesh.SetTriangles(idx, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1000f, 1000f, 10f));
            Graphics.DrawMesh(mesh, Matrix4x4.identity, mat, 0, cam);
        }
    }
}
