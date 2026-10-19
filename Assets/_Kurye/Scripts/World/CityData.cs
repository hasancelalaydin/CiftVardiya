using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    public enum Zone { Carsi, Lale, Cinarli, Sanayi, Baglar, Liman, Park }

    public enum PointKind { Restaurant, CustomerDoor, Depot, DropSpot, GasStation, Home }

    /// <summary>Haritada etkileşime girilebilen yer: restoran, müşteri kapısı, depo, benzinlik, ev.</summary>
    public class ServicePoint
    {
        public string name;
        public PointKind kind;
        public Vector3 position;     // kaldırımda, durulacak nokta
        public Vector3 facing;       // binadan dışarı bakan yön
        public string street;
        public int number;
        public Zone zone;
        public string[] menu;        // restoranlar için
        public Color brand = Color.white;

        public string Neighborhood => CityData.ZoneName(zone);
        public string Address => number > 0 ? $"{street} No:{number}, {Neighborhood}" : $"{street}, {Neighborhood}";
    }

    public class CityData
    {
        public int blocksX, blocksZ;
        public float pitch;
        public RoadGraph roads;
        public Bounds bounds;

        public readonly List<ServicePoint> restaurants = new List<ServicePoint>();
        public readonly List<ServicePoint> customerDoors = new List<ServicePoint>();
        public readonly List<ServicePoint> depots = new List<ServicePoint>();
        public readonly List<ServicePoint> dropSpots = new List<ServicePoint>();
        public ServicePoint gasStation;
        public ServicePoint home;

        public readonly List<Vector3> lampHeads = new List<Vector3>();
        public readonly List<Rect> footprints = new List<Rect>();   // haritada çizilecek bina tabanları (x,z)
        public readonly List<Rect> parkAreas = new List<Rect>();
        public readonly List<Vector3[]> sidewalkLoops = new List<Vector3[]>();
        public readonly List<Zone> sidewalkLoopZones = new List<Zone>();

        // Gece/gündüz ile değişen malzemeler
        public readonly List<Material> windowMats = new List<Material>();
        public readonly List<Material> neonMats = new List<Material>();
        public readonly List<Color> neonColors = new List<Color>();
        public Material lampBulbMat;
        public Material shopGlassMat;

        public static readonly string[] HorizontalStreets =
        {
            "Lale Caddesi", "Gül Caddesi", "Papatya Caddesi", "Menekşe Caddesi", "Zambak Caddesi", "Sümbül Caddesi",
            "Nergis Caddesi", "Karanfil Caddesi", "Orkide Caddesi", "Manolya Caddesi", "Kardelen Caddesi", "Yasemin Caddesi",
            "Begonya Caddesi", "Lavanta Caddesi"
        };

        public static readonly string[] VerticalStreets =
        {
            "Çınar Sokak", "Meşe Sokak", "Ihlamur Sokak", "Kavak Sokak", "Söğüt Sokak", "Akasya Sokak", "Ladin Sokak",
            "Servi Sokak", "Erguvan Sokak", "Defne Sokak", "Ardıç Sokak", "Zeytin Sokak", "Badem Sokak", "Nar Sokak"
        };

        public static string ZoneName(Zone z)
        {
            switch (z)
            {
                case Zone.Carsi: return "Çarşı";
                case Zone.Lale: return "Lale Mahallesi";
                case Zone.Cinarli: return "Çınarlı";
                case Zone.Sanayi: return "Sanayi";
                case Zone.Baglar: return "Bağlar";
                case Zone.Liman: return "Liman";
                case Zone.Park: return "Park";
                default: return "?";
            }
        }

        public Vector3 BlockCenter(int bx, int bz) => new Vector3((bx + 0.5f) * pitch, 0, (bz + 0.5f) * pitch);
    }

    /// <summary>
    /// Kavşak ızgarası. Düğümler kavşaklar, kenarlar cadde parçaları.
    /// GPS, polis ve trafik buradan yol bulur.
    /// </summary>
    public class RoadGraph
    {
        public readonly int nx, nz;     // düğüm sayısı (blok + 1)
        public readonly float pitch;
        public const float LaneOffset = 3.2f;

        public RoadGraph(int blocksX, int blocksZ, float pitch)
        {
            nx = blocksX + 1;
            nz = blocksZ + 1;
            this.pitch = pitch;
        }

        public int Count => nx * nz;
        public int Id(int i, int j) => j * nx + i;
        public int I(int id) => id % nx;
        public int J(int id) => id / nx;
        public Vector3 Pos(int id) => new Vector3(I(id) * pitch, 0, J(id) * pitch);

        public void Neighbors(int id, List<int> result)
        {
            result.Clear();
            int i = I(id), j = J(id);
            if (i > 0) result.Add(Id(i - 1, j));
            if (i < nx - 1) result.Add(Id(i + 1, j));
            if (j > 0) result.Add(Id(i, j - 1));
            if (j < nz - 1) result.Add(Id(i, j + 1));
        }

        public int Nearest(Vector3 p)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt(p.x / pitch), 0, nx - 1);
            int j = Mathf.Clamp(Mathf.RoundToInt(p.z / pitch), 0, nz - 1);
            return Id(i, j);
        }

        /// <summary>Bir noktaya en yakın cadde üzerindeki nokta (yol ortası).</summary>
        public Vector3 NearestRoadPoint(Vector3 p)
        {
            float maxX = (nx - 1) * pitch, maxZ = (nz - 1) * pitch;
            float vx = Mathf.Clamp(Mathf.Round(p.x / pitch) * pitch, 0, maxX);
            float hz = Mathf.Clamp(Mathf.Round(p.z / pitch) * pitch, 0, maxZ);
            var onVertical = new Vector3(vx, 0, Mathf.Clamp(p.z, 0, maxZ));
            var onHorizontal = new Vector3(Mathf.Clamp(p.x, 0, maxX), 0, hz);
            return (onVertical - p).sqrMagnitude < (onHorizontal - p).sqrMagnitude ? onVertical : onHorizontal;
        }

        /// <summary>Izgara üzerinde A*. Eşit maliyetli yollar arasında rastgele seçim yapar ki araçlar hep aynı rotayı kullanmasın.</summary>
        public List<int> Path(int from, int to, System.Random rnd = null)
        {
            var path = new List<int>();
            if (from == to) { path.Add(from); return path; }
            var came = new Dictionary<int, int>();
            var g = new Dictionary<int, float> { [from] = 0 };
            var open = new List<int> { from };
            var nb = new List<int>(4);
            while (open.Count > 0)
            {
                int best = 0;
                float bestF = float.MaxValue;
                for (int k = 0; k < open.Count; k++)
                {
                    float f = g[open[k]] + H(open[k], to) + (rnd != null ? (float)rnd.NextDouble() * 0.01f : 0f);
                    if (f < bestF) { bestF = f; best = k; }
                }
                int cur = open[best];
                if (cur == to) break;
                open.RemoveAt(best);
                Neighbors(cur, nb);
                foreach (var n in nb)
                {
                    float ng = g[cur] + 1;
                    if (!g.TryGetValue(n, out float old) || ng < old)
                    {
                        g[n] = ng;
                        came[n] = cur;
                        if (!open.Contains(n)) open.Add(n);
                    }
                }
            }
            if (!came.ContainsKey(to)) { path.Add(from); return path; }
            int c = to;
            while (c != from) { path.Add(c); c = came[c]; }
            path.Add(from);
            path.Reverse();
            return path;
        }

        float H(int a, int b) => Mathf.Abs(I(a) - I(b)) + Mathf.Abs(J(a) - J(b));

        /// <summary>a'dan b'ye giderken sağ şeridin merkez çizgisi üzerindeki nokta.</summary>
        public static Vector3 Lane(Vector3 a, Vector3 b, float t)
        {
            var dir = (b - a);
            dir.y = 0;
            dir.Normalize();
            var right = Vector3.Cross(Vector3.up, dir);
            return Vector3.Lerp(a, b, t) + right * LaneOffset;
        }
    }
}
