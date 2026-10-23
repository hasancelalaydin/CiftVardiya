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
        /// <summary>
        /// Köşe başına arazi etiketi: NaN = zemin (araziye göre bükülür), sayı = katı nesne (bu kadar yükseltilir).
        /// <see cref="tag"/> o an eklenen köşelere yazılır; BatchSet.SetRigid/SetGround değiştirir.
        /// </summary>
        public readonly List<float> tags = new List<float>();
        public float tag = float.NaN;

        public int VertexCount => verts.Count;

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
            tags.Add(tag); tags.Add(tag); tags.Add(tag); tags.Add(tag);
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
            tags.Add(tag); tags.Add(tag); tags.Add(tag);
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
            // alçak kutular (tente, tabela, lamba paneli, raf, masa) çoğu zaman alttan görülür: alt yüzsüz kalınca
            // içi boş görünüyordu (market tavan lambaları ince çerçeve gibiydi). Yere oturan büyük kutularda gerekmez.
            if (bottom || size.y < 1.2f)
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
        public void Blob(Matrix4x4 m, Vector3 radii, int seed, float jitter = 0.18f, int detail = 1)
        {
            var ico = Icosphere(detail);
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

        /// <summary>
        /// Kürenin sadece bir kısmı (saç, kask kabuğu): birim küre üzerindeki üçgen merkezi keep(...) true ise eklenir.
        /// Merkez m'nin orijininde, yarıçaplar radii.
        /// </summary>
        public void PartialBlob(Matrix4x4 m, Vector3 radii, System.Func<Vector3, bool> keep, int detail = 2)
        {
            var ico = Icosphere(detail);
            var pts = new Vector3[ico.verts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                var v = ico.verts[i];
                pts[i] = m.MultiplyPoint3x4(new Vector3(v.x * radii.x, v.y * radii.y, v.z * radii.z));
            }
            for (int i = 0; i < ico.tris.Length; i += 3)
            {
                var c = (ico.verts[ico.tris[i]] + ico.verts[ico.tris[i + 1]] + ico.verts[ico.tris[i + 2]]) / 3f;
                if (!keep(c.normalized)) continue;
                Tri(pts[ico.tris[i]], pts[ico.tris[i + 1]], pts[ico.tris[i + 2]]);
            }
        }

        /// <summary>
        /// Elipsoit yüzeyinden düz kenarlı bir şerit (kask vizörü): yaw +z'den +x'e, pitch yukarı (derece).
        /// PartialBlob'un üçgen kenarları zikzak bırakıyordu; bu enlem/boylam ızgarası düzgün kenarlıdır.
        /// </summary>
        public void EllipsoidBand(Matrix4x4 m, Vector3 radii, float yaw0, float yaw1, float pitch0, float pitch1, int segU = 14, int segV = 4)
        {
            Vector3 P(float yaw, float pitch)
            {
                float y = yaw * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p));
                return m.MultiplyPoint3x4(new Vector3(d.x * radii.x, d.y * radii.y, d.z * radii.z));
            }
            for (int i = 0; i < segU; i++)
            for (int j = 0; j < segV; j++)
            {
                float u0 = Mathf.Lerp(yaw0, yaw1, i / (float)segU), u1 = Mathf.Lerp(yaw0, yaw1, (i + 1) / (float)segU);
                float v0 = Mathf.Lerp(pitch0, pitch1, j / (float)segV), v1 = Mathf.Lerp(pitch0, pitch1, (j + 1) / (float)segV);
                // a=(u0,v0) d=(u1,v0) c=(u1,v1) b=(u0,v1): bu sırayla normal dışa bakar
                Quad(P(u0, v0), P(u1, v0), P(u1, v1), P(u0, v1));
            }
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
                tags.Add(tag);
            }
            for (int i = 0; i < src.tris.Count; i++) tris.Add(baseIndex + src.tris[i]);
        }

        /// <summary>
        /// Dışbükey çokgen tabanlı dik prizma (xz düzleminde çokgen, y0..y1). Çapraz yolun böldüğü üçgen
        /// kaldırım dilimleri gibi kutu olmayan zemin parçaları için. UV metre * uvScale.
        /// </summary>
        public void Prism(IList<Vector2> poly, float y0, float y1, Vector2 uvScale, bool sides = true)
        {
            int n = poly.Count;
            if (n < 3) return;
            float area = 0;
            for (int i = 0; i < n; i++)
            {
                var p = poly[i];
                var q = poly[(i + 1) % n];
                area += p.x * q.y - q.x * p.y;
            }
            // üst yüz yukarıdan bakınca saat yönünde olmalı (Unity ön yüz kuralı)
            var pts = new List<Vector2>(poly);
            if (area > 0) pts.Reverse();
            Vector2 U(Vector2 p) => new Vector2(p.x * uvScale.x, p.y * uvScale.y);
            var c0 = new Vector3(pts[0].x, y1, pts[0].y);
            for (int i = 1; i < n - 1; i++)
            {
                var b = new Vector3(pts[i].x, y1, pts[i].y);
                var c = new Vector3(pts[i + 1].x, y1, pts[i + 1].y);
                Tri(c0, b, c, U(pts[0]), U(pts[i]), U(pts[i + 1]));
            }
            if (!sides) return;
            for (int i = 0; i < n; i++)
            {
                var p = pts[i];
                var q = pts[(i + 1) % n];
                float len = Vector2.Distance(p, q);
                Quad(new Vector3(q.x, y0, q.y), new Vector3(q.x, y1, q.y), new Vector3(p.x, y1, p.y), new Vector3(p.x, y0, p.y),
                    Vector2.zero, new Vector2(0, (y1 - y0) * uvScale.y), new Vector2(len * uvScale.x, (y1 - y0) * uvScale.y), new Vector2(len * uvScale.x, 0));
            }
        }

        /// <summary>
        /// Arazi yüksekliğini uygular. Zemin etiketli üçgenler tepe bölgesinde ~3 m'lik parçalara bölünüp her köşe
        /// araziye oturtulur (yol, kaldırım, çim yamaca uyar); katı etiketli köşeler (binalar) tek parça kaydırılır.
        /// Tepe bölgesine değmeyen ve katı kaydırması olmayan yapıcılar hiç değişmez.
        /// </summary>
        public void ApplyTerrain()
        {
            if (!CityTerrain.Active || verts.Count == 0) return;
            var inf = CityTerrain.Influence;
            inf = Rect.MinMaxRect(inf.xMin - 1, inf.yMin - 1, inf.xMax + 1, inf.yMax + 1);
            bool touches = false, rigid = false;
            for (int i = 0; i < verts.Count; i++)
            {
                if (!float.IsNaN(tags[i]) && tags[i] != 0f) rigid = true;
                var v = verts[i];
                if (v.x > inf.xMin && v.x < inf.xMax && v.z > inf.yMin && v.z < inf.yMax) touches = true;
                if (touches && rigid) break;
            }
            if (!touches && !rigid) return;

            var nv = new List<Vector3>(verts.Count);
            var nn = new List<Vector3>(verts.Count);
            var nu = new List<Vector2>(verts.Count);
            var nt = new List<float>(verts.Count);
            var ntris = new List<int>(tris.Count);
            var remap = new Dictionary<int, int>();
            var bent = new HashSet<int>(); // zemin üçgeni köşeleri (normali yeniden hesaplanacak)

            int Copy(int i)
            {
                if (remap.TryGetValue(i, out int k)) return k;
                k = nv.Count;
                nv.Add(verts[i]); nn.Add(normals[i]); nu.Add(uvs[i]); nt.Add(tags[i]);
                remap[i] = k;
                return k;
            }

            const float MaxEdge = 3f;
            for (int t = 0; t < tris.Count; t += 3)
            {
                int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                bool ground = float.IsNaN(tags[i0]);
                Vector3 a = verts[i0], b = verts[i1], c = verts[i2];
                bool inside = ground && touches && TriTouches(a, b, c, inf);
                if (!inside)
                {
                    ntris.Add(Copy(i0)); ntris.Add(Copy(i1)); ntris.Add(Copy(i2));
                    if (ground && touches) { bent.Add(remap[i0]); bent.Add(remap[i1]); bent.Add(remap[i2]); }
                    continue;
                }
                float longest = Mathf.Max(Flat(a, b), Mathf.Max(Flat(b, c), Flat(c, a)));
                int n = Mathf.Clamp(Mathf.CeilToInt(longest / MaxEdge), 1, 48);
                Vector2 ua = uvs[i0], ub = uvs[i1], uc = uvs[i2];
                // barisentrik ızgara: P(i,j) = a + (b-a) i/n + (c-a) j/n
                int baseIdx = nv.Count;
                for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n - j; i++)
                {
                    float fi = (float)i / n, fj = (float)j / n;
                    nv.Add(a + (b - a) * fi + (c - a) * fj);
                    nu.Add(ua + (ub - ua) * fi + (uc - ua) * fj);
                    nn.Add(normals[i0]);
                    nt.Add(float.NaN);
                    bent.Add(nv.Count - 1);
                }
                int Idx(int i, int j) => baseIdx + j * (n + 1) - j * (j - 1) / 2 + i;
                for (int j = 0; j < n; j++)
                for (int i = 0; i < n - j; i++)
                {
                    ntris.Add(Idx(i, j)); ntris.Add(Idx(i + 1, j)); ntris.Add(Idx(i, j + 1));
                    if (i + j < n - 1)
                    {
                        ntris.Add(Idx(i + 1, j)); ntris.Add(Idx(i + 1, j + 1)); ntris.Add(Idx(i, j + 1));
                    }
                }
            }

            // yükseklik
            for (int i = 0; i < nv.Count; i++)
            {
                var v = nv[i];
                v.y += float.IsNaN(nt[i]) ? CityTerrain.Height(v.x, v.z) : nt[i];
                nv[i] = v;
            }
            // bükülen zemin üçgenlerinin normalleri
            if (bent.Count > 0)
            {
                var acc = new Dictionary<int, Vector3>();
                for (int t = 0; t < ntris.Count; t += 3)
                {
                    int a = ntris[t], b = ntris[t + 1], c = ntris[t + 2];
                    if (!bent.Contains(a)) continue;
                    var fn = Vector3.Cross(nv[b] - nv[a], nv[c] - nv[a]);
                    foreach (int k in new[] { a, b, c })
                        acc[k] = acc.TryGetValue(k, out var s) ? s + fn : fn;
                }
                foreach (var kv in acc)
                    if (kv.Value.sqrMagnitude > 1e-12f) nn[kv.Key] = kv.Value.normalized;
            }

            verts.Clear(); verts.AddRange(nv);
            normals.Clear(); normals.AddRange(nn);
            uvs.Clear(); uvs.AddRange(nu);
            tags.Clear(); tags.AddRange(nt);
            tris.Clear(); tris.AddRange(ntris);
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static bool TriTouches(Vector3 a, Vector3 b, Vector3 c, Rect r)
        {
            float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
            float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
            return maxX > r.xMin && minX < r.xMax && maxZ > r.yMin && minZ < r.yMax;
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

        // ---- ikosfer şablonu: detail kez alt bölünmüş (1: 80 üçgen, low-poly ağaç; 2: 320 üçgen, pürüzsüz kafa) ----
        class IcoData { public Vector3[] verts; public int[] tris; }
        static readonly IcoData[] icoCache = new IcoData[4];

        static IcoData Icosphere(int detail = 1)
        {
            detail = Mathf.Clamp(detail, 0, icoCache.Length - 1);
            if (icoCache[detail] != null) return icoCache[detail];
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
            // Bu liste zaten dışa bakıyor: Cross(b-a, c-a) dışarı çıkar, Box ile aynı kural (Unity'de ön yüz).
            // Eskiden burada üçgenler "Unity için" ters çevriliyordu; bu tüm küreleri içi dışına çeviriyordu:
            // kafanın arkasından yüzün içi, kaskın içinden yüz görünüyordu, ağaç tepeleri ters gölgeleniyordu.

            var mid = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
                if (mid.TryGetValue(key, out int idx)) return idx;
                v.Add(((v[a] + v[b]) * 0.5f).normalized);
                mid[key] = v.Count - 1;
                return v.Count - 1;
            }
            for (int level = 0; level < detail; level++)
            {
                var f2 = new List<int>(f.Count * 4);
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    f2.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = f2;
            }
            return icoCache[detail] = new IcoData { verts = v.ToArray(), tris = f.ToArray() };
        }
    }

    /// <summary>Malzeme başına MeshBuilder tutar; Flush ile tek tek GameObject'e döker.</summary>
    public class BatchSet
    {
        readonly Dictionary<Material, MeshBuilder> builders = new Dictionary<Material, MeshBuilder>();
        readonly List<Material> order = new List<Material>();
        float tag = float.NaN;

        public MeshBuilder this[Material m]
        {
            get
            {
                if (!builders.TryGetValue(m, out var b))
                {
                    b = new MeshBuilder { tag = tag };
                    builders[m] = b;
                    order.Add(m);
                }
                return b;
            }
        }

        /// <summary>Bundan sonra eklenen her şey katı nesne: araziye göre bükülmez, tek parça yOffset kadar kalkar.</summary>
        public void SetRigid(float yOffset)
        {
            tag = yOffset;
            foreach (var b in builders.Values) b.tag = yOffset;
        }

        /// <summary>Bundan sonra eklenenler zemin: tepe bölgesinde araziye uyar.</summary>
        public void SetGround() => SetRigid(float.NaN);

        /// <summary>
        /// Malzeme başına bir GameObject oluşturur. Düz renkli (Mats.Lit) malzemeler renk paletinde birleştirilir:
        /// bir bloktaki tüm renkli parçalar yüzey türü başına tek mesh olur (çizim çağrısı azalır).
        /// </summary>
        public List<MeshRenderer> Flush(Transform parent, string name, bool castShadows = true, int layer = 0, bool terrain = true)
        {
            var result = new List<MeshRenderer>();
            var merged = new Dictionary<Material, MeshBuilder>();
            var mergedOrder = new List<Material>();
            foreach (var mat in order)
            {
                var b = builders[mat];
                if (b.VertexCount == 0) continue;
                if (terrain) b.ApplyTerrain();
                if (Mats.TryGetSolid(mat, out var color, out float smooth, out float metal) && Palette.TryUV(color, out var uv))
                {
                    for (int i = 0; i < b.uvs.Count; i++) b.uvs[i] = uv;
                    var pm = Palette.For(smooth, metal);
                    if (!merged.TryGetValue(pm, out var mb))
                    {
                        mb = new MeshBuilder();
                        merged[pm] = mb;
                        mergedOrder.Add(pm);
                    }
                    mb.Append(b, Matrix4x4.identity);
                    continue;
                }
                result.Add(Emit(parent, name + "_" + mat.name, b, mat, castShadows, layer));
            }
            foreach (var pm in mergedOrder) result.Add(Emit(parent, name + "_" + pm.name, merged[pm], pm, castShadows, layer));
            Palette.Upload();
            builders.Clear();
            order.Clear();
            tag = float.NaN;
            return result;
        }

        static MeshRenderer Emit(Transform parent, string goName, MeshBuilder b, Material mat, bool castShadows, int layer)
        {
            var go = new GameObject(goName);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh(go.name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }
    }
}
