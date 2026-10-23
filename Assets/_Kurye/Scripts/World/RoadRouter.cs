using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>Yol üzerindeki bir nokta: edge kenarında, a'dan b'ye t (0..1) oranında ilerde.</summary>
    public struct EdgePos
    {
        public int edge;
        public int a, b;
        public float t;
    }

    /// <summary>
    /// Yön ve dönüş maliyetli rota bulucu (GPS ve polis kullanır).
    /// Durum = bir kenarın belli yönde geçilmesi (vardığı düğüm + geliş yönü). Dönüşün maliyeti açıyla artar
    /// (düz devam bedava, 90° = turnCost, geri dönüş = uTurnCost). Başlangıç ve hedef düğüme yuvarlanmaz, yolun
    /// üzerine yerleştirilir: yol ortasındayken rota öndeki/arkadaki kavşak arasında zıplamaz, gidiş yönünün
    /// tersine rota cezalandırılır, eşit uzunluktaki rotalardan az dönüşlüsü seçilir.
    /// A* (kuş uçuşu mesafe, asla fazla tahmin etmez). Diziler bir kez ayrılır; sorgu başına bellek ayırmaz.
    /// </summary>
    public class RoadRouter
    {
        /// <summary>90°'lik dönüş bu kadar metrelik ek yol sayılır (eşit rotalarda az dönüşlü olan kazanır).</summary>
        public float turnCost = 18f;
        /// <summary>Gidiş yönünün tersine dönmek.</summary>
        public float uTurnCost = 220f;

        /// <summary>Kavşak içindeyken (bu yarıçapta) hangi yolda olduğumuz gidiş yönüne göre seçilir.</summary>
        const float NodeRadius = 7.5f;

        readonly RoadGraph g;
        readonly float[] dist;
        readonly float[] prio;  // A* önceliği: dist + hedefe kuş uçuşu alt sınır
        readonly int[] prev;
        readonly int[] heap;
        readonly int[] heapIndex;
        readonly int[] stamp;   // dist/prev bu sorguda yazıldı mı (dizileri her sorguda temizlememek için)
        int query, heapSize;

        // A* sezgiseli: düğümler arası en kısa yol uzunluğu tablosu (dönüş cezasız). Dönüş cezaları >= 0 olduğu için
        // gerçek maliyeti asla aşmaz ama kuş uçuşundan çok daha sıkıdır: arama neredeyse sadece doğru yolu açar.
        readonly float[] nodeDist;
        readonly int nodeCount;
        int goalA, goalB;
        float goalToA, goalToB;

        // yakın yol araması için hücre ızgarası: her hücrede 36 m içindeki kenarlar
        const float Cell = 35f, CellReach = 36f;
        readonly List<int>[] cells;
        readonly int cellsX, cellsZ;
        readonly float cellMinX, cellMinZ;

        public RoadRouter(RoadGraph graph)
        {
            g = graph;
            int n = graph.EdgeCount * 2;
            dist = new float[n];
            prio = new float[n];
            prev = new int[n];
            heap = new int[n];
            heapIndex = new int[n];
            stamp = new int[n];

            // Floyd–Warshall (yüz küsur düğüm: kuruluşta birkaç ms)
            nodeCount = graph.Count;
            nodeDist = new float[nodeCount * nodeCount];
            for (int i = 0; i < nodeDist.Length; i++) nodeDist[i] = float.PositiveInfinity;
            for (int i = 0; i < nodeCount; i++) nodeDist[i * nodeCount + i] = 0;
            for (int e = 0; e < graph.EdgeCount; e++)
            {
                var ed = graph.Edge(e);
                float L = ed.length;
                if (L < nodeDist[ed.a * nodeCount + ed.b]) nodeDist[ed.a * nodeCount + ed.b] = nodeDist[ed.b * nodeCount + ed.a] = L;
            }
            for (int k = 0; k < nodeCount; k++)
            for (int i = 0; i < nodeCount; i++)
            {
                float ik = nodeDist[i * nodeCount + k];
                if (float.IsInfinity(ik)) continue;
                for (int j = 0; j < nodeCount; j++)
                {
                    float v = ik + nodeDist[k * nodeCount + j];
                    if (v < nodeDist[i * nodeCount + j]) nodeDist[i * nodeCount + j] = v;
                }
            }

            // kenar hücreleri
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            for (int i = 0; i < nodeCount; i++)
            {
                var p = graph.Pos(i);
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            cellMinX = minX - CellReach;
            cellMinZ = minZ - CellReach;
            cellsX = Mathf.CeilToInt((maxX - minX + 2 * CellReach) / Cell) + 1;
            cellsZ = Mathf.CeilToInt((maxZ - minZ + 2 * CellReach) / Cell) + 1;
            cells = new List<int>[cellsX * cellsZ];
            for (int e = 0; e < graph.EdgeCount; e++)
            {
                var ed = graph.Edge(e);
                Vector3 a = graph.Pos(ed.a), b = graph.Pos(ed.b);
                int x0 = CellX(Mathf.Min(a.x, b.x) - CellReach), x1 = CellX(Mathf.Max(a.x, b.x) + CellReach);
                int z0 = CellZ(Mathf.Min(a.z, b.z) - CellReach), z1 = CellZ(Mathf.Max(a.z, b.z) + CellReach);
                for (int cz = z0; cz <= z1; cz++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    int ci = cz * cellsX + cx;
                    (cells[ci] ??= new List<int>(8)).Add(e);
                }
            }
        }

        int CellX(float x) => Mathf.Clamp(Mathf.FloorToInt((x - cellMinX) / Cell), 0, cellsX - 1);
        int CellZ(float z) => Mathf.Clamp(Mathf.FloorToInt((z - cellMinZ) / Cell), 0, cellsZ - 1);

        // durum s: kenar s>>1, yön s&1 (0: a→b, varış b; 1: b→a, varış a)
        int Arrive(int s) { var e = g.Edge(s >> 1); return (s & 1) == 0 ? e.b : e.a; }
        Vector3 Heading(int s) { var e = g.Edge(s >> 1); return (s & 1) == 0 ? e.dir : -e.dir; }

        /// <summary>Gelen yönden giden yöne geçişin cezası.</summary>
        float Turn(Vector3 vin, Vector3 vout)
        {
            float c = vin.x * vout.x + vin.z * vout.z;
            if (c < -0.85f) return uTurnCost;
            if (c > 0.97f) return 0f;
            return turnCost * (1f - c);
        }

        static float Sq(float x) => x * x;

        /// <summary>
        /// Noktaya en yakın yol. Kavşağın içindeyken birden fazla yol aynı yakınlıkta olabilir: heading verilmişse
        /// gidiş yönüne en paralel olan seçilir (yoksa yön bilgisi kaybolur, rota zıplar).
        /// </summary>
        public EdgePos Locate(Vector3 p, Vector3 heading = default)
        {
            heading.y = 0;
            float hLen = heading.magnitude;
            if (hLen > 0.1f)
            {
                int node = g.Nearest(p);
                var np = g.Pos(node);
                if (Sq(np.x - p.x) + Sq(np.z - p.z) < NodeRadius * NodeRadius)
                {
                    var h = heading / hLen;
                    float maxDot = -1;
                    foreach (int e in g.EdgesAt(node))
                    {
                        var d = g.Edge(e).dir;
                        maxDot = Mathf.Max(maxDot, Mathf.Abs(d.x * h.x + d.z * h.z));
                    }
                    // gidiş yönüne paralel adaylar (kavşağın iki yanındaki aynı doğrultudaki yollar):
                    // noktanın gerçekten üstünde olduğu seçilir; tam kavşaktaysa geldiğimiz yol (kavşakta her yöne dönebiliriz)
                    int bestE = -1;
                    float bestDist = float.MaxValue;
                    bool bestIncoming = false;
                    foreach (int e in g.EdgesAt(node))
                    {
                        var ed = g.Edge(e);
                        if (Mathf.Abs(ed.dir.x * h.x + ed.dir.z * h.z) < maxDot - 0.05f) continue;
                        float dd = SegDistSq(e, p);
                        var into = ed.b == node ? ed.dir : -ed.dir; // bu yoldan kavşağa giriş yönü
                        bool incoming = into.x * h.x + into.z * h.z > 0;
                        bool better = dd < bestDist - 0.01f || (Mathf.Abs(dd - bestDist) <= 0.01f && incoming && !bestIncoming);
                        if (bestE < 0 || better) { bestE = e; bestDist = dd; bestIncoming = incoming; }
                    }
                    if (bestE >= 0) return Project(bestE, p);
                }
            }
            return Project(NearestEdge(p), p);
        }

        int NearestEdge(Vector3 p)
        {
            int best = -1;
            float bd = float.MaxValue;
            float cx = (p.x - cellMinX) / Cell, cz = (p.z - cellMinZ) / Cell;
            if (cx >= 0 && cz >= 0 && cx < cellsX && cz < cellsZ)
            {
                var list = cells[(int)cz * cellsX + (int)cx];
                if (list != null)
                    foreach (int e in list)
                    {
                        float d = SegDistSq(e, p);
                        if (d < bd - 1e-6f || (d < bd + 1e-6f && e < best)) { bd = d; best = e; }
                    }
                // hücre 36 m içindeki her yolu tutar; daha yakın bir yol bulunduysa kesin en yakındır
                if (best >= 0 && bd <= CellReach * CellReach) return best;
            }
            // şehir dışı: tam tarama
            best = 0;
            bd = float.MaxValue;
            for (int e = 0; e < g.EdgeCount; e++)
            {
                float d = SegDistSq(e, p);
                if (d < bd - 1e-6f) { bd = d; best = e; }
            }
            return best;
        }

        float SegDistSq(int e, Vector3 p)
        {
            var ed = g.Edge(e);
            var a = g.Pos(ed.a);
            float t = Mathf.Clamp01(((p.x - a.x) * ed.dir.x + (p.z - a.z) * ed.dir.z) / ed.length);
            float cx = a.x + ed.dir.x * ed.length * t, cz = a.z + ed.dir.z * ed.length * t;
            return Sq(cx - p.x) + Sq(cz - p.z);
        }

        EdgePos Project(int e, Vector3 p)
        {
            var ed = g.Edge(e);
            var a = g.Pos(ed.a);
            float t = Mathf.Clamp01(((p.x - a.x) * ed.dir.x + (p.z - a.z) * ed.dir.z) / ed.length);
            return new EdgePos { edge = e, a = ed.a, b = ed.b, t = t };
        }

        public Vector3 PointOf(EdgePos e) => CityTerrain.OnGround(Vector3.Lerp(g.Pos(e.a), g.Pos(e.b), e.t));

        /// <summary>Yolun yönü (a→b).</summary>
        public Vector3 DirOf(EdgePos e) => g.Edge(e.edge).dir;

        /// <summary>
        /// from'dan to'ya rota. heading sıfır değilse (motordayken) gidiş yönü hesaba katılır.
        /// nodes: geçilecek düğümler (sırayla). Dönen değer: maliyet (metre + dönüş cezaları); yol yoksa +sonsuz.
        /// </summary>
        public float Route(Vector3 from, Vector3 heading, Vector3 to, List<int> nodes, out EdgePos start, out EdgePos goal)
        {
            nodes.Clear();
            heading.y = 0;
            start = Locate(from, heading);
            goal = Locate(to);
            var se = g.Edge(start.edge);
            var ge = g.Edge(goal.edge);

            float hLen = heading.magnitude;
            float h = hLen > 0.1f ? Vector3.Dot(heading / hLen, se.dir) : 0f; // +1: a→b yönünde gidiyor

            // aynı yol parçası: doğrudan git (hedef gidiş yönündeyse)
            float best = float.PositiveInfinity;
            if (start.edge == goal.edge)
            {
                float along = goal.t - start.t; // +: a→b yönünde ilerde
                bool wrongWay = (along > 0 && h < -0.3f) || (along < 0 && h > 0.3f);
                best = Mathf.Abs(along) * se.length + (wrongWay ? uTurnCost : 0f);
            }

            goalA = ge.a;
            goalB = ge.b;
            goalToA = goal.t * ge.length;
            goalToB = (1f - goal.t) * ge.length;
            query++;
            heapSize = 0;
            Relax(start.edge * 2, (1f - start.t) * se.length + (h < -0.3f ? uTurnCost : 0f), -1);
            Relax(start.edge * 2 + 1, start.t * se.length + (h > 0.3f ? uTurnCost : 0f), -1);

            int bestState = -1;
            while (heapSize > 0)
            {
                int s = Pop();
                // A*: öncelik hiçbir zaman gerçek toplamı aşmaz (kuş uçuşu alt sınır, dönüş cezaları >= 0);
                // en iyi bulunandan pahalı bir durum çıktıysa geri kalan hepsi pahalıdır
                if (prio[s] >= best) break;
                float ds = dist[s];
                int node = Arrive(s);
                var vin = Heading(s);

                // hedef parçasına giriş
                if (node == ge.a)
                {
                    float c = ds + Turn(vin, ge.dir) + goal.t * ge.length;
                    if (c < best) { best = c; bestState = s; }
                }
                if (node == ge.b)
                {
                    float c = ds + Turn(vin, -ge.dir) + (1f - goal.t) * ge.length;
                    if (c < best) { best = c; bestState = s; }
                }

                foreach (int e in g.EdgesAt(node))
                {
                    var ed = g.Edge(e);
                    int ns = ed.a == node ? e * 2 : e * 2 + 1;
                    Relax(ns, ds + ed.length + Turn(vin, Heading(ns)), s);
                }
            }

            if (bestState < 0) return best; // doğrudan rota veya yol yok
            for (int s = bestState; s >= 0; s = prev[s]) nodes.Add(Arrive(s));
            nodes.Reverse();
            return best;
        }

        // ---- ikili yığın (azaltılabilir anahtar)

        float H(int s)
        {
            int row = Arrive(s) * nodeCount;
            return Mathf.Min(nodeDist[row + goalA] + goalToA, nodeDist[row + goalB] + goalToB);
        }

        void Relax(int s, float d, int p)
        {
            if (stamp[s] == query)
            {
                if (d >= dist[s]) return;
                prio[s] += d - dist[s];
                dist[s] = d;
                prev[s] = p;
                int k = heapIndex[s];
                if (k >= 0) Up(k);
                return;
            }
            stamp[s] = query;
            dist[s] = d;
            prev[s] = p;
            prio[s] = d + H(s);
            heap[heapSize] = s;
            heapIndex[s] = heapSize;
            Up(heapSize++);
        }

        int Pop()
        {
            int top = heap[0];
            heapIndex[top] = -1;
            heapSize--;
            if (heapSize > 0)
            {
                heap[0] = heap[heapSize];
                heapIndex[heap[0]] = 0;
                Down(0);
            }
            return top;
        }

        // eşit maliyette küçük durum numarası önce: rota her seferinde aynı çıkar (titreme yok)
        bool Less(int x, int y) => prio[x] < prio[y] || (prio[x] == prio[y] && x < y);

        void Up(int k)
        {
            int s = heap[k];
            while (k > 0)
            {
                int parent = (k - 1) >> 1;
                if (!Less(s, heap[parent])) break;
                heap[k] = heap[parent];
                heapIndex[heap[k]] = k;
                k = parent;
            }
            heap[k] = s;
            heapIndex[s] = k;
        }

        void Down(int k)
        {
            int s = heap[k];
            while (true)
            {
                int c = 2 * k + 1;
                if (c >= heapSize) break;
                if (c + 1 < heapSize && Less(heap[c + 1], heap[c])) c++;
                if (!Less(heap[c], s)) break;
                heap[k] = heap[c];
                heapIndex[heap[k]] = k;
                k = c;
            }
            heap[k] = s;
            heapIndex[s] = k;
        }
    }
}
