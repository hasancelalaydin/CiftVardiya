using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    public enum Zone { Carsi, Lale, Cinarli, Sanayi, Baglar, Liman, Park, Sahil }

    public enum PointKind { Restaurant, CustomerDoor, Depot, DropSpot, GasStation, Home, Mechanic, Market }

    /// <summary>Market içindeki raf: önünde durup E ile ürün seçilir.</summary>
    public class ShelfInfo
    {
        public Vector3 position;   // rafın önünde durulacak nokta
        public Vector3 facing;     // raftan dışarı (oyuncuya) bakan yön
        public string category;
    }

    /// <summary>İçine yürüyerek girilen market: raflar, kasa, kasiyer.</summary>
    public class MarketInfo
    {
        public string name;
        public Color brand;
        /// <summary>true: içine yürüyerek girilir (raflar, kasa). false: vitrinli dükkân, kapıdan alışveriş.</summary>
        public bool walkIn;
        /// <summary>Kapıdan alışverişte satılan reyonlar.</summary>
        public readonly List<string> categories = new List<string>();
        public Rect interior;      // xz, içerisi
        public float floorY;
        public Vector3 door;       // kapının dışı
        public Vector3 cashierSpot; // kasanın önünde durulacak nokta (müşteri tarafı)
        public Vector3 cashierPos;  // kasiyerin durduğu yer
        public float cashierYaw;
        public readonly List<ShelfInfo> shelves = new List<ShelfInfo>();
    }

    /// <summary>
    /// Oyuncunun evi: apartmanın 2. katındaki daire. Merdivenden çıkılır, daire kapısı E ile açılıp kapanır;
    /// içinde yatak, buzdolabı, bilgisayar. Motor apartman önündeki garajda.
    /// </summary>
    public class HomeInfo
    {
        public Rect interior;
        public float floorY;
        public Vector3 door, bed, fridge, laptop, garageDoor;
        /// <summary>Daire kapısının önü (merdiven sahanlığı) ve kapı menteşesi.</summary>
        public Vector3 flatDoor;
        /// <summary>Merdivenin ilk basamağının önü ve çıkış yönü (test için).</summary>
        public Vector3 stairStart, stairDir;
        public Transform flatDoorHinge;
        public Collider flatDoorCollider;
    }

    /// <summary>Karakol: yakalanınca buraya getirilirsin; motor otoparkta, sen kapının önünde bırakılırsın.</summary>
    public class PoliceStationInfo
    {
        public Vector3 entrance, release, scooterSpot;
        public float releaseYaw, scooterYaw;
    }

    /// <summary>Tamirhane garajı: motorla içeri girilir, tamir istenir.</summary>
    public class GarageInfo
    {
        public Rect interior;
        public Vector3 bay;     // motorun durulacağı yer (lift)
        public Vector3 mechanicPos;
        public float mechanicYaw;
    }

    /// <summary>Restoran önündeki sandalye (akşamları müşteri oturur).</summary>
    public struct SeatSpot
    {
        public Vector3 position;
        public float yaw;
        public Zone zone;
    }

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
        public HomeInfo homeInfo;
        public readonly List<ServicePoint> mechanics = new List<ServicePoint>();
        /// <summary>Tamirci garajları (mechanics ile aynı sıra).</summary>
        public readonly List<GarageInfo> garages = new List<GarageInfo>();
        public PoliceStationInfo policeStation;
        public readonly List<MarketInfo> markets = new List<MarketInfo>();
        /// <summary>Benzinlikte pompacıların durduğu yerler (pompa adasının yanı) ve baktıkları yön.</summary>
        public readonly List<Vector3> pumpSpots = new List<Vector3>();
        public readonly List<float> pumpYaws = new List<float>();
        /// <summary>Trafik ışıklı kavşaklar (düğüm numarası).</summary>
        public readonly List<int> signalNodes = new List<int>();
        /// <summary>Okul bölgesi (xz) ve okul bahçesi (çocuklar burada).</summary>
        public Rect schoolZone, schoolYard;
        public Vector3 schoolGate;
        public readonly List<Vector3> busStops = new List<Vector3>();
        public readonly List<float> busStopYaws = new List<float>();
        public readonly List<SeatSpot> seats = new List<SeatSpot>();
        /// <summary>Plajda havlu üstünde güneşlenenler ve karakolun önündeki polisler.</summary>
        public readonly List<SeatSpot> sunbathers = new List<SeatSpot>();
        public readonly List<SeatSpot> stationOfficers = new List<SeatSpot>();
        /// <summary>İnşaatta gündüz çalışan işçilerin yerleri ve yönleri.</summary>
        public readonly List<Vector3> workerSpots = new List<Vector3>();
        public readonly List<float> workerYaws = new List<float>();
        /// <summary>Kapı ağızlarındaki görünmez engeller: motor giremez, yürüyen kurye geçer (CourierController yoksayar).</summary>
        public readonly List<Collider> vehicleBarriers = new List<Collider>();
        /// <summary>Dere: z ekseninde merkez ve yarı genişlik (haritada çizilir).</summary>
        public float creekZ, creekHalf;
        public float creekX0, creekX1;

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
                case Zone.Sahil: return "Sahil";
                default: return "?";
            }
        }

        public Vector3 BlockCenter(int bx, int bz) => new Vector3((bx + 0.5f) * pitch, 0, (bz + 0.5f) * pitch);
    }

    public enum RoadKind { Street, Avenue, Alley }

    /// <summary>İki düğüm arasındaki düz yol parçası.</summary>
    public class RoadEdge
    {
        public int a, b;
        public float width;
        public RoadKind kind;
        public float length;
        public Vector3 dir;     // a'dan b'ye, yatay birim vektör

        /// <summary>Sivil trafik ara sokaklara girmez (motor ve polis girebilir).</summary>
        public bool Cars => kind != RoadKind.Alley;
        public int Other(int n) => n == a ? b : a;
    }

    /// <summary>
    /// Yol ağı. Temeli kavşak ızgarası (düğüm (i,j) = Id(i,j), konum (i*pitch, j*pitch)); üstüne çapraz bulvarlar
    /// ve blok ortasından geçen ara sokaklar eklenir (ara sokak, caddeyi ortasından bölen bir T kavşağına bağlanır).
    /// GPS, polis ve trafik buradan yol bulur. Graf, şehir üretimi bittikten sonra değişmez.
    /// </summary>
    public class RoadGraph
    {
        public readonly int nx, nz;     // ızgara düğüm sayısı (blok + 1)
        public readonly float pitch;
        public const float LaneOffset = 3.2f;

        readonly List<Vector3> nodes = new List<Vector3>();
        readonly List<RoadEdge> edges = new List<RoadEdge>();
        readonly List<List<int>> adj = new List<List<int>>();

        public RoadGraph(int blocksX, int blocksZ, float pitch, float streetWidth = 14f)
        {
            nx = blocksX + 1;
            nz = blocksZ + 1;
            this.pitch = pitch;
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
                AddNode(new Vector3(i * pitch, 0, j * pitch));
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                if (i < nx - 1) AddEdge(Id(i, j), Id(i + 1, j), streetWidth, RoadKind.Street);
                if (j < nz - 1) AddEdge(Id(i, j), Id(i, j + 1), streetWidth, RoadKind.Street);
            }
        }

        public int Count => nodes.Count;
        public int EdgeCount => edges.Count;
        public RoadEdge Edge(int e) => edges[e];
        public List<int> EdgesAt(int node) => adj[node];

        public int Id(int i, int j) => j * nx + i;
        public bool IsGrid(int id) => id < nx * nz;
        public int I(int id) => id % nx;
        public int J(int id) => id / nx;

        /// <summary>Düğüm konumu (y = arazi yüksekliği).</summary>
        public Vector3 Pos(int id) => CityTerrain.OnGround(nodes[id]);

        public int AddNode(Vector3 p)
        {
            p.y = 0;
            nodes.Add(p);
            adj.Add(new List<int>(4));
            router = null;
            return nodes.Count - 1;
        }

        public int AddEdge(int a, int b, float width, RoadKind kind)
        {
            var d = nodes[b] - nodes[a];
            d.y = 0;
            var e = new RoadEdge { a = a, b = b, width = width, kind = kind, length = d.magnitude, dir = d.normalized };
            edges.Add(e);
            adj[a].Add(edges.Count - 1);
            adj[b].Add(edges.Count - 1);
            router = null;
            return edges.Count - 1;
        }

        public int FindEdge(int a, int b)
        {
            foreach (int e in adj[a])
                if (edges[e].Other(a) == b) return e;
            return -1;
        }

        /// <summary>Kenarı p noktasından ikiye böler (ara sokak bağlantısı). Aynı yerde düğüm varsa onu döndürür.</summary>
        public int SplitEdge(int e, Vector3 p)
        {
            var ed = edges[e];
            var pa = nodes[ed.a];
            float t = Mathf.Clamp01(Vector3.Dot(p - pa, ed.dir) / ed.length);
            var at = pa + ed.dir * (ed.length * t);
            if (t * ed.length < 0.5f) return ed.a;
            if ((1 - t) * ed.length < 0.5f) return ed.b;
            int m = AddNode(at);
            int oldB = ed.b;
            // e: a→m olarak kısalır, yeni kenar m→b
            ed.b = m;
            ed.length = (at - pa).magnitude;
            adj[oldB].Remove(e);
            adj[m].Add(e);
            AddEdge(m, oldB, ed.width, ed.kind);
            return m;
        }

        /// <summary>Komşu düğümler. carsOnly: sivil trafiğin girebildiği yollar.</summary>
        public void Neighbors(int id, List<int> result, bool carsOnly = false)
        {
            result.Clear();
            foreach (int e in adj[id])
                if (!carsOnly || edges[e].Cars) result.Add(edges[e].Other(id));
        }

        public int Nearest(Vector3 p)
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                float dx = nodes[i].x - p.x, dz = nodes[i].z - p.z;
                float d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>Bir noktaya en yakın yol üzerindeki nokta (yol ortası, arazi yüksekliğinde).</summary>
        public Vector3 NearestRoadPoint(Vector3 p) => Router.PointOf(Router.Locate(p));

        RoadRouter router;
        /// <summary>Paylaşılan yön/dönüş maliyetli rota bulucu (GPS, polis). Graf değişirse yeniden kurulur.</summary>
        public RoadRouter Router => router ??= new RoadRouter(this);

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
