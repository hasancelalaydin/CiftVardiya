using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Düz gölgeli (low-poly) mesh biriktirici. Şehir parçaları önce burada toplanır,
    /// sonra malzeme başına tek mesh olarak çizilir (az draw call = kasma yok).
    /// Yüzler Unity kuralına göre önden bakınca saat yönünde (a=sol alt, b=sol üst, c=sağ üst, d=sağ alt).
    /// </summary>
    public class MeshBuilder
    {
        public readonly List<Vector3> verts = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int> tris = new List<int>();

        public int VertexCount => verts.Count;

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) =>
            Quad(a, b, c, d, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c) => Tri(a, b, c, Vector2.zero, Vector2.up, Vector2.one);

        /// <summary>
        /// Kutu ekler. UV'ler metre cinsinden * uvScale (dokunun gerçek boyutta tekrar etmesi için).
        /// <paramref name="top"/> verilirse üst yüz oraya (çatı malzemesi) yazılır.
        /// </summary>
        public void Box(Matrix4x4 m, Vector3 size, Vector2 uvScale, Vector2 uvOffset = default,
            MeshBuilder top = null, bool bottom = false, bool skipTop = false)
        {
            float x = size.x * 0.5f, y = size.y * 0.5f, z = size.z * 0.5f;
            var s = this;
            // ön (-z)
            s.FaceUV(m, new Vector3(-x, -y, -z), new Vector3(-x, y, -z), new Vector3(x, y, -z), new Vector3(x, -y, -z), size.x, size.y, uvScale, uvOffset);
            // arka (+z)
            s.FaceUV(m, new Vector3(x, -y, z), new Vector3(x, y, z), new Vector3(-x, y, z), new Vector3(-x, -y, z), size.x, size.y, uvScale, uvOffset);
            // sol (-x)
            s.FaceUV(m, new Vector3(-x, -y, z), new Vector3(-x, y, z), new Vector3(-x, y, -z), new Vector3(-x, -y, -z), size.z, size.y, uvScale, uvOffset);
            // sağ (+x)
            s.FaceUV(m, new Vector3(x, -y, -z), new Vector3(x, y, -z), new Vector3(x, y, z), new Vector3(x, -y, z), size.z, size.y, uvScale, uvOffset);
            if (!skipTop)
            {
                var t = top ?? this;
                t.FaceUV(m, new Vector3(-x, y, -z), new Vector3(-x, y, z), new Vector3(x, y, z), new Vector3(x, y, -z), size.x, size.z, uvScale, Vector2.zero);
            }
            if (bottom)
                s.FaceUV(m, new Vector3(-x, -y, z), new Vector3(-x, -y, -z), new Vector3(x, -y, -z), new Vector3(x, -y, z), size.x, size.z, uvScale, Vector2.zero);
        }

        public void Box(Vector3 center, Vector3 size, float rotY = 0f) =>
            Box(Matrix4x4.TRS(center, Quaternion.Euler(0, rotY, 0), Vector3.one), size, Vector2.one);

        public void Box(Vector3 center, Vector3 size, Quaternion rot) =>
            Box(Matrix4x4.TRS(center, rot, Vector3.one), size, Vector2.one);

        void FaceUV(Matrix4x4 m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float w, float h, Vector2 uvScale, Vector2 off)
        {
            float u = w * uvScale.x, v = h * uvScale.y;
            Quad(m.MultiplyPoint3x4(a), m.MultiplyPoint3x4(b), m.MultiplyPoint3x4(c), m.MultiplyPoint3x4(d),
                off, off + new Vector2(0, v), off + new Vector2(u, v), off + new Vector2(u, 0));
        }

        /// <summary>Beşik çatı (sırt X ekseni boyunca). Taban merkezi m'nin orijininde.</summary>
        public void GableRoof(Matrix4x4 m, float width, float depth, float height, float overhang = 0.4f)
        {
            float x = width * 0.5f + overhang, z = depth * 0.5f + overhang;
            Vector3 fl = new Vector3(-x, 0, -z), fr = new Vector3(x, 0, -z), bl = new Vector3(-x, 0, z), br = new Vector3(x, 0, z);
            Vector3 rl = new Vector3(-x, height, 0), rr = new Vector3(x, height, 0);
            Vector3 P(Vector3 p) => m.MultiplyPoint3x4(p);
            Quad(P(fl), P(rl), P(rr), P(fr));       // ön eğim
            Quad(P(br), P(rr), P(rl), P(bl));       // arka eğim
            Tri(P(bl), P(rl), P(fl));               // sol üçgen
            Tri(P(fr), P(rr), P(br));               // sağ üçgen
            Quad(P(bl), P(fl), P(fr), P(br));       // alt (saçak altından görünür)
        }

        /// <summary>Düz gölgeli silindir; merkez m'nin orijininde, Y ekseni boyunca.</summary>
        public void Cylinder(Matrix4x4 m, float radius, float height, int segments = 8, bool caps = true, float topRadius = -1)
        {
            if (topRadius < 0) topRadius = radius;
            float h = height * 0.5f;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2 / segments, a1 = (i + 1) * Mathf.PI * 2 / segments;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 b0 = d0 * radius + Vector3.down * h, b1 = d1 * radius + Vector3.down * h;
                Vector3 t0 = d0 * topRadius + Vector3.up * h, t1 = d1 * topRadius + Vector3.up * h;
                Quad(m.MultiplyPoint3x4(b0), m.MultiplyPoint3x4(t0), m.MultiplyPoint3x4(t1), m.MultiplyPoint3x4(b1));
                if (caps)
                {
                    if (topRadius > 0.001f)
                        Tri(m.MultiplyPoint3x4(Vector3.up * h), m.MultiplyPoint3x4(t1), m.MultiplyPoint3x4(t0));
                    Tri(m.MultiplyPoint3x4(Vector3.down * h), m.MultiplyPoint3x4(b0), m.MultiplyPoint3x4(b1));
                }
            }
        }

        /// <summary>Koni; taban m'nin orijininde.</summary>
        public void Cone(Matrix4x4 m, float radius, float height, int segments = 7)
        {
            Vector3 tip = m.MultiplyPoint3x4(Vector3.up * height);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2 / segments, a1 = (i + 1) * Mathf.PI * 2 / segments;
                Vector3 p0 = m.MultiplyPoint3x4(new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius);
                Vector3 p1 = m.MultiplyPoint3x4(new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius);
                Tri(p0, tip, p1);
            }
        }

        /// <summary>Pürüzlü low-poly küre (ağaç tacı, çalı, kaya). Merkez m'nin orijininde.</summary>
        public void Blob(Matrix4x4 m, Vector3 radii, int seed, float jitter = 0.18f)
        {
            var ico = Icosphere();
            var rnd = new System.Random(seed);
            var pts = new Vector3[ico.verts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                float j = 1f + ((float)rnd.NextDouble() * 2 - 1) * jitter;
                var v = ico.verts[i] * j;
                pts[i] = m.MultiplyPoint3x4(new Vector3(v.x * radii.x, v.y * radii.y, v.z * radii.z));
            }
            for (int i = 0; i < ico.tris.Length; i += 3)
                Tri(pts[ico.tris[i]], pts[ico.tris[i + 1]], pts[ico.tris[i + 2]]);
        }

        /// <summary>Uzaktaki dağlar: pürüzlü koni.</summary>
        public void Mountain(Matrix4x4 m, float radius, float height, int seed)
        {
            var rnd = new System.Random(seed);
            int seg = 9;
            var ring = new Vector3[seg];
            var mid = new Vector3[seg];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg + (float)rnd.NextDouble() * 0.3f;
                float r = radius * (0.75f + (float)rnd.NextDouble() * 0.4f);
                ring[i] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                float r2 = r * (0.45f + (float)rnd.NextDouble() * 0.15f);
                mid[i] = new Vector3(Mathf.Cos(a) * r2, height * (0.45f + (float)rnd.NextDouble() * 0.2f), Mathf.Sin(a) * r2);
            }
            Vector3 tip = new Vector3(((float)rnd.NextDouble() - 0.5f) * radius * 0.2f, height, ((float)rnd.NextDouble() - 0.5f) * radius * 0.2f);
            for (int i = 0; i < seg; i++)
            {
                int n = (i + 1) % seg;
                Vector3 a0 = m.MultiplyPoint3x4(ring[i]), a1 = m.MultiplyPoint3x4(ring[n]);
                Vector3 b0 = m.MultiplyPoint3x4(mid[i]), b1 = m.MultiplyPoint3x4(mid[n]);
                Tri(a0, b0, b1);
                Tri(a0, b1, a1);
                Tri(b0, m.MultiplyPoint3x4(tip), b1);
            }
        }

        public void Append(MeshBuilder src, Matrix4x4 m)
        {
            int baseIndex = verts.Count;
            for (int i = 0; i < src.verts.Count; i++)
            {
                verts.Add(m.MultiplyPoint3x4(src.verts[i]));
                normals.Add(m.MultiplyVector(src.normals[i]).normalized);
                uvs.Add(src.uvs[i]);
            }
            for (int i = 0; i < src.tris.Count; i++) tris.Add(baseIndex + src.tris[i]);
        }

        public Mesh ToMesh(string name = "mesh")
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- ikosfer şablonu (bir kez alt bölünmüş) ----
        class IcoData { public Vector3[] verts; public int[] tris; }
        static IcoData ico;

        static IcoData Icosphere()
        {
            if (ico != null) return ico;
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            // Unity saat yönü sargısı için üçgenleri ters çevir
            for (int i = 0; i < f.Count; i += 3) { int tmp = f[i + 1]; f[i + 1] = f[i + 2]; f[i + 2] = tmp; }

            var mid = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
                if (mid.TryGetValue(key, out int idx)) return idx;
                v.Add(((v[a] + v[b]) * 0.5f).normalized);
                mid[key] = v.Count - 1;
                return v.Count - 1;
            }
            var f2 = new List<int>();
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                f2.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            ico = new IcoData { verts = v.ToArray(), tris = f2.ToArray() };
            return ico;
        }
    }

    /// <summary>Malzeme başına MeshBuilder tutar; Flush ile tek tek GameObject'e döker.</summary>
    public class BatchSet
    {
        readonly Dictionary<Material, MeshBuilder> builders = new Dictionary<Material, MeshBuilder>();
        readonly List<Material> order = new List<Material>();

        public MeshBuilder this[Material m]
        {
            get
            {
                if (!builders.TryGetValue(m, out var b))
                {
                    b = new MeshBuilder();
                    builders[m] = b;
                    order.Add(m);
                }
                return b;
            }
        }

        public List<MeshRenderer> Flush(Transform parent, string name, bool castShadows = true, int layer = 0)
        {
            var result = new List<MeshRenderer>();
            foreach (var mat in order)
            {
                var b = builders[mat];
                if (b.VertexCount == 0) continue;
                var go = new GameObject(name + "_" + mat.name);
                go.layer = layer;
                go.transform.SetParent(parent, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh(go.name);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                result.Add(r);
            }
            builders.Clear();
            order.Clear();
            return result;
        }
    }
}
