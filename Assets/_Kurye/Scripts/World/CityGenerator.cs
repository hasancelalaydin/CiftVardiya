using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Şehir üreticisi. Temel kavşak ızgarası üstüne: kuzeydoğuda tepe (yokuşlu Bağlar), güneyde şehri boydan boya
    /// kesen dere ve köprüler, doğuda çapraz bulvar, bazı blokların ortasından geçen ara sokaklar, okul, inşaat alanı.
    /// Her blok bir mahalleye ait; binalar, kaldırımlar, ağaçlar ve lambalar malzeme başına birleştirilmiş mesh'lere
    /// yazılır (blok başına birkaç draw call). Tepe bölgesinde zemin araziye uyar, binalar kaideyle tek parça oturur.
    /// Koordinatlar: kavşak (i,j) = (i*pitch, 0, j*pitch). Blok (bx,bz) iki kavşak çizgisinin arasında.
    /// </summary>
    public partial class CityGenerator
    {
        public const float BlockSize = 56f, RoadWidth = 14f, Walk = 4f;
        const float Inner = BlockSize / 2f - Walk;     // blok merkezinden bina hattına (24 m)
        public const float SidewalkTop = 0.08f;
        const float AlleyWidth = 6f;
        const float CreekHalf = 4f;    // dere kanalının (duvarlar dahil) yarı genişliği
        const float CreekBank = 1.6f;  // kıyıdaki yürüyüş yolu
        const int CreekRow = 2;

        static readonly (int x, int z)[] AlleyBlocks = { (3, 4), (5, 3), (5, 7), (1, 4) };
        static readonly (int x, int z)[] DiagBlocks = { (6, 3), (7, 4), (8, 5) };
        // ikinci bulvar ters yönde: sanayiden şehrin kuzeybatı köşesine (3,6) -> (0,9); harita artık simetrik değil
        static readonly (int x, int z)[] DiagBlocksNW = { (2, 6), (1, 7), (0, 8) };
        static readonly (int x, int z) SchoolBlock = (4, 1), ConstructionSiteBlock = (1, 5);
        /// <summary>İçine girilen marketler: blok -> (kenar, parsel sırası, ad, renk).</summary>
        static readonly Dictionary<(int, int), (int side, int idx, string name, string color)> MarketLots =
            new Dictionary<(int, int), (int, int, string, string)>
            {
                [(3, 1)] = (0, 1, "MAHALLE MARKET", "1f8f4e"),
                [(6, 5)] = (2, 0, "UCUZ MARKET", "d6312b"),
                [(4, 7)] = (1, 1, "KARDEŞLER BAKKAL", "2e6fd6"),
            };

        readonly int bx, bz;
        readonly float pitch;
        readonly System.Random rnd;
        readonly CityData data;
        Transform root;

        // Ortak malzemeler
        Material mRoad, mAsphalt, mZebra, mWalk, mWalkCarsi, mGrass, mDirt, mRoofFlat, mRoofTile, mTrunk, mDark, mMetal,
            mHedge, mWater, mSea, mSand, mConcrete, mDoor, mPole, mBench, mFence, mShopGlass, mLampBulb, mMountain, mMountain2, mHill,
            mCobble, mStone, mYellow, mHoarding, mManhole, mBumpStripes, mGlassClear, mCeiling, mWhite, mRed, mBlue, mOrange;
        Material[] mLeaves;
        readonly Dictionary<string, Material> facadeCache = new Dictionary<string, Material>();

        struct Storefront
        {
            public Matrix4x4 m;     // binanın yerel çerçevesi (ön yüz -z)
            public float width, depth;
            public int bx, bz;
            public Zone zone;
            public string street;
            public int number;
            public float baseY;     // arazi yüksekliği (tepe bölgesinde)
        }
        readonly List<Storefront> storefronts = new List<Storefront>();
        readonly Dictionary<string, int> streetNumbers = new Dictionary<string, int>();

        /// <summary>Bina koyulamayacak şeritler: dere, ara sokak, çapraz bulvar (yol + kaldırım + yeşil bant).</summary>
        struct Corridor { public Vector2 a, b; public float half; }
        readonly List<Corridor> corridors = new List<Corridor>();

        public CityGenerator(int blocksX, int blocksZ, int seed)
        {
            bx = blocksX;
            bz = blocksZ;
            pitch = BlockSize + RoadWidth;
            rnd = new System.Random(seed);
            data = new CityData { blocksX = blocksX, blocksZ = blocksZ, pitch = pitch, roads = new RoadGraph(blocksX, blocksZ, pitch, RoadWidth) };
        }

        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        int RI(int a, int bExclusive) => rnd.Next(a, bExclusive);
        T Pick<T>(IList<T> list) => list[rnd.Next(list.Count)];
        bool Chance(float p) => rnd.NextDouble() < p;

        static bool Has((int x, int z)[] list, int x, int z)
        {
            foreach (var b in list) if (b.x == x && b.z == z) return true;
            return false;
        }

        // ------------------------------------------------------------------ Bölge haritası

        public Zone ZoneOf(int x, int z)
        {
            if (IsPark(x, z)) return Zone.Park;
            int cx = bx / 2, cz = bz / 2;
            if (Mathf.Abs(x - cx) <= 1 && Mathf.Abs(z - cz) <= 1) return Zone.Carsi;
            if (x >= bx - 2 && z <= 2) return Zone.Liman;
            if (IsSahil(x, z)) return Zone.Sahil;
            if (x <= 2 && z <= 3) return Zone.Lale;
            if (x <= 2 && z >= bz - 3) return Zone.Sanayi;
            if (x >= bx - 3 && z >= bz - 3) return Zone.Baglar;
            return Zone.Cinarli;
        }

        bool IsPark(int x, int z) => (x == bx / 2 && z == bz / 2 + 2) || (x == bx / 2 + 2 && z == bz / 2 - 2);
        bool IsGasBlock(int x, int z) => x == 2 && z == bz / 2;
        bool IsHomeBlock(int x, int z) => x == 1 && z == 1;

        // ------------------------------------------------------------------ Ana giriş

        public CityData Generate(Transform parent)
        {
            root = new GameObject("Sehir").transform;
            root.SetParent(parent, false);
            CityTerrain.Configure(pitch, RoadWidth / 2f);
            BuildGraphFeatures();
            CreateMaterials();

            float maxX = bx * pitch, maxZ = bz * pitch;
            data.bounds = new Bounds(new Vector3(maxX / 2, 0, maxZ / 2), new Vector3(maxX + 80, 200, maxZ + 80));

            BuildGround(maxX, maxZ);
            BuildRoads();
            for (int x = 0; x < bx; x++)
            for (int z = 0; z < bz; z++)
                BuildBlock(x, z);
            BuildCreek(maxX);
            BuildShops();
            BuildBusStops();
            BuildParkedCars();
            BuildSurroundings(maxX, maxZ);
            BuildBeach(maxX, maxZ);
            BuildBoundary(maxX, maxZ);
            BuildTerrainCollider();

            data.lampBulbMat = mLampBulb;
            data.shopGlassMat = mShopGlass;

            // Güvence: ev bir sebeple yerleşmediyse Lale'deki ilk kapıyı ev yap
            if (data.home == null)
            {
                var door = data.customerDoors.Find(d => d.zone == Zone.Lale) ?? data.customerDoors[0];
                data.customerDoors.Remove(door);
                door.kind = PointKind.Home;
                door.name = "Evin";
                data.home = door;
            }
            return data;
        }

        /// <summary>Türkçe büyük harf (i→İ, ı→I); kültür verisine bağlı değil, IL2CPP'de de çalışır.</summary>
        public static string UpperTR(string s) => s.Replace('i', 'İ').Replace('ı', 'I').ToUpperInvariant();

        void CreateMaterials()
        {
            mRoad = Mats.Textured(ProcTex.Road(), Color.white, null, 0.15f);
            mRoad.name = "Yol";
            mAsphalt = Mats.Textured(ProcTex.Asphalt(), Color.white, null, 0.15f);
            mAsphalt.name = "Asfalt";
            mZebra = Mats.Textured(ProcTex.Zebra(), Color.white, null, 0.15f);
            mZebra.name = "YayaGecidi";
            mWalk = Mats.Textured(ProcTex.Sidewalk(Mats.Hex("b9b4aa"), "walk1"), Color.white);
            mWalk.name = "Kaldirim";
            mWalkCarsi = Mats.Textured(ProcTex.Sidewalk(Mats.Hex("c9a98a"), "walk2"), Color.white);
            mWalkCarsi.name = "KaldirimCarsi";
            mGrass = Mats.Textured(ProcTex.Grass(), Color.white);
            mGrass.name = "Cim";
            mDirt = Mats.Textured(ProcTex.Dirt(), Color.white);
            mDirt.name = "Toprak";
            mCobble = Mats.Textured(ProcTex.Cobble(), Color.white, null, 0.25f);
            mCobble.name = "ArnavutKaldirimi";
            mStone = Mats.Textured(ProcTex.Stone(), Color.white, null, 0.1f);
            mStone.name = "TasDuvar";
            mHoarding = Mats.Textured(ProcTex.Hoarding(), Color.white, null, 0.2f);
            mHoarding.name = "InsaatPanosu";
            mBumpStripes = Mats.Textured(ProcTex.Stripes(Mats.Hex("f2c20d")), Mats.Hex("ffffff"), null, 0.2f);
            mBumpStripes.name = "Kasis";
            mRoofFlat = Mats.Lit(Mats.Hex("6b6b6e"));
            mRoofTile = Mats.Lit(Mats.Hex("b5523b"), 0.2f);
            mTrunk = Mats.Lit(Mats.Hex("6b4a33"));
            mDark = Mats.Lit(Mats.Hex("2b2d31"), 0.3f);
            mMetal = Mats.Lit(Mats.Hex("8d949b"), 0.6f, 0.6f);
            mHedge = Mats.Lit(Mats.Hex("3f7a35"));
            mWater = Mats.Lit(Mats.Hex("3f9fd0"), 0.95f);
            mSea = Mats.Lit(Mats.Hex("2f7fb8"), 0.92f);
            mSand = Mats.Lit(Mats.Hex("e3cf9a"));
            mConcrete = Mats.Lit(Mats.Hex("a3a19b"));
            mDoor = Mats.Lit(Mats.Hex("5a3b26"), 0.3f);
            mPole = Mats.Lit(Mats.Hex("3a3f46"), 0.4f, 0.4f);
            mBench = Mats.Lit(Mats.Hex("8a5a35"));
            mFence = Mats.Lit(Mats.Hex("4a4f55"), 0.4f, 0.3f);
            mManhole = Mats.Lit(Mats.Hex("2c2e31"), 0.5f, 0.6f);
            mYellow = Mats.Lit(Mats.Hex("f2b705"), 0.35f);
            mWhite = Mats.Lit(Mats.Hex("f2f2f2"));
            mRed = Mats.Lit(Mats.Hex("c0392b"), 0.4f);
            mBlue = Mats.Lit(Mats.Hex("2e6fd6"), 0.4f);
            mOrange = Mats.Lit(Mats.Hex("ff7a1a"), 0.4f);
            mCeiling = Mats.Lit(Mats.Hex("eeeae2"));
            mGlassClear = Mats.Transparent(new Color(0.6f, 0.75f, 0.85f, 0.28f), 0.9f);
            mShopGlass = Mats.NewEmissive(Mats.Hex("33475e"), Color.black);
            mShopGlass.name = "VitrinCam";
            mLampBulb = Mats.NewEmissive(Mats.Hex("fff3c8"), Color.black);
            mLampBulb.name = "LambaAmpul";
            mMountain = Mats.Lit(Mats.Hex("8d86a8"));
            mMountain2 = Mats.Lit(Mats.Hex("a39dbb"));
            mHill = Mats.Lit(Mats.Hex("5f8f4a"));
            mLeaves = new[]
            {
                Mats.Lit(Mats.Hex("3d8b3d")), Mats.Lit(Mats.Hex("4f9e3a")), Mats.Lit(Mats.Hex("2f7a45")),
                Mats.Lit(Mats.Hex("6aa63a")), Mats.Lit(Mats.Hex("2e6b3a"))
            };
        }

        /// <summary>Cephe malzemesi: duvar rengi + pencere dokusu + gece yanan pencere haritası.</summary>
        Material Facade(Color c, int style)
        {
            string key = style + "_" + ColorUtility.ToHtmlStringRGB(c);
            if (facadeCache.TryGetValue(key, out var m)) return m;
            m = Mats.Textured(ProcTex.Facade(style), c, ProcTex.FacadeLights(style, facadeCache.Count % 3), 0.1f);
            m.name = "Cephe" + key;
            facadeCache[key] = m;
            data.windowMats.Add(m);
            return m;
        }

        static readonly Color[] CarsiColors =
        {
            Mats.Hex("e8d5b5"), Mats.Hex("d9a87c"), Mats.Hex("c97b5a"), Mats.Hex("e6c46a"), Mats.Hex("9fb8c9"),
            Mats.Hex("d8d0c4"), Mats.Hex("b88d6e"), Mats.Hex("e3b9a1")
        };
        static readonly Color[] HouseColors =
        {
            Mats.Hex("f2e3c6"), Mats.Hex("f0d7b0"), Mats.Hex("e8c9c0"), Mats.Hex("d6e3cf"), Mats.Hex("f4efe6"),
            Mats.Hex("e9d8a6"), Mats.Hex("cfe0e8")
        };
        static readonly Color[] AptColors =
        {
            Mats.Hex("d7d2c8"), Mats.Hex("c4b9a8"), Mats.Hex("b7c3c9"), Mats.Hex("d9c6a5"), Mats.Hex("aab7a3"),
            Mats.Hex("cdb6b0")
        };
        static readonly Color[] WarehouseColors =
        {
            Mats.Hex("8c97a1"), Mats.Hex("6f8fa8"), Mats.Hex("a3734f"), Mats.Hex("9aa38a"), Mats.Hex("b9b2a4")
        };
        static readonly Color[] ContainerColors =
        {
            Mats.Hex("b33a2e"), Mats.Hex("2e6fb3"), Mats.Hex("3f9a52"), Mats.Hex("d9a32b"), Mats.Hex("7a4fa0"),
            Mats.Hex("c8662f")
        };

        // ------------------------------------------------------------------ Yasak şeritler (dere, sokak, bulvar)

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        bool Blocked(Vector3 p, float margin = 0f)
        {
            var q = new Vector2(p.x, p.z);
            foreach (var c in corridors)
                if (SegDist(q, c.a, c.b) < c.half + margin) return true;
            return false;
        }

        /// <summary>Lot çerçevesinde [x0,x1] x [z0,z1] dikdörtgeni bir şeride değiyor mu (3x3 örnek nokta).</summary>
        bool AreaBlocked(Matrix4x4 m, float x0, float x1, float z0, float z1, float margin = 0.3f)
        {
            for (int i = 0; i <= 2; i++)
            for (int j = 0; j <= 2; j++)
                if (Blocked(m.MultiplyPoint3x4(new Vector3(Mathf.Lerp(x0, x1, i / 2f), 0, Mathf.Lerp(z0, z1, j / 2f))), margin)) return true;
            return false;
        }

        /// <summary>
        /// Yatay bir zemin yaması. Dere şeridinden ikiye bölünür; ara sokak / bulvar şeridine değiyorsa çizilmez.
        /// </summary>
        void GroundPatch(Ctx ctx, Material mat, Vector3 center, Vector2 size, float thick, Vector2 uv)
        {
            float x0 = center.x - size.x / 2, x1 = center.x + size.x / 2, z0 = center.z - size.y / 2, z1 = center.z + size.y / 2;
            if (ctx.alley || ctx.diag)
                foreach (var c in corridors)
                {
                    if (c.half > CreekHalf + CreekBank - 0.01f && c.half < CreekHalf + CreekBank + 0.01f) continue; // dere aşağıda bölünür
                    if (AreaBlockedBy(c, x0, x1, z0, z1)) return;
                }
            // dere şeridine değiyorsa iki parçaya böl (özyineleme yok: kayan nokta yüzünden sonsuz döngüye girmesin)
            float zc = data.creekZ, ch = CreekHalf + 0.05f;
            if (ctx.creek && z0 < zc + ch && z1 > zc - ch)
            {
                float s0 = zc - ch - z0, s1 = z1 - (zc + ch);
                if (s0 > 0.5f) ctx.batch[mat].Box(Matrix4x4.Translate(new Vector3(center.x, center.y, z0 + s0 / 2)), new Vector3(size.x, thick, s0), uv);
                if (s1 > 0.5f) ctx.batch[mat].Box(Matrix4x4.Translate(new Vector3(center.x, center.y, z1 - s1 / 2)), new Vector3(size.x, thick, s1), uv);
                return;
            }
            ctx.batch[mat].Box(Matrix4x4.Translate(center), new Vector3(size.x, thick, size.y), uv);
        }

        static bool AreaBlockedBy(Corridor c, float x0, float x1, float z0, float z1)
        {
            for (int i = 0; i <= 4; i++)
            for (int j = 0; j <= 4; j++)
                if (SegDist(new Vector2(Mathf.Lerp(x0, x1, i / 4f), Mathf.Lerp(z0, z1, j / 4f)), c.a, c.b) < c.half) return true;
            return false;
        }

        // ------------------------------------------------------------------ Arazi: katı nesneler

        /// <summary>Şu an kurulan binanın taban yüksekliği (tepede). null: zemin modu.</summary>
        float? rigidBase;

        /// <summary>Oyun nesnelerinin (çarpışma, etiket, kapı noktası) ek yüksekliği: binadaysa binanın tabanı, değilse arazi.</summary>
        float Lift(Vector3 p) => rigidBase ?? CityTerrain.Height(p);

        void BeginRigid(Ctx ctx, float baseY)
        {
            rigidBase = baseY;
            ctx.batch.SetRigid(baseY);
        }

        void EndRigid(Ctx ctx)
        {
            rigidBase = null;
            ctx.batch.SetGround();
        }

        /// <summary>
        /// Bina başlat: taban = ön yüz ortasındaki arazi yüksekliği; yamaçta alt taraf boşta kalmasın diye
        /// en alçak köşeye kadar inen taş kaide eklenir. Bina tek parça (eğilmeden) yükselir.
        /// </summary>
        void BeginBuilding(Ctx ctx, Matrix4x4 lot, float wdt, float z0, float z1)
        {
            float baseY = CityTerrain.Height(lot.MultiplyPoint3x4(new Vector3(0, 0, z0)));
            float minH = baseY;
            for (int i = 0; i <= 2; i++)
            for (int j = 0; j <= 2; j++)
                minH = Mathf.Min(minH, CityTerrain.Height(lot.MultiplyPoint3x4(new Vector3((i - 1) * wdt / 2, 0, Mathf.Lerp(z0, z1, j / 2f)))));
            BeginRigid(ctx, baseY);
            if (baseY - minH > 0.03f)
            {
                float bottom = minH - baseY - 0.3f, top = SidewalkTop + 0.03f;
                ctx.batch[mStone].Box(Local(lot, 0, (bottom + top) / 2, (z0 + z1) / 2), new Vector3(wdt + 0.3f, top - bottom, z1 - z0 + 0.3f), new Vector2(0.5f, 1f));
            }
        }

        // ------------------------------------------------------------------ Zemin ve yollar

        static List<Rect> Subtract(List<Rect> list, Rect hole)
        {
            var result = new List<Rect>();
            foreach (var r in list)
            {
                if (!r.Overlaps(hole)) { result.Add(r); continue; }
                float x0 = Mathf.Max(r.xMin, hole.xMin), x1 = Mathf.Min(r.xMax, hole.xMax);
                if (hole.yMin > r.yMin) result.Add(Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, hole.yMin));
                if (hole.yMax < r.yMax) result.Add(Rect.MinMaxRect(r.xMin, hole.yMax, r.xMax, r.yMax));
                float y0 = Mathf.Max(r.yMin, hole.yMin), y1 = Mathf.Min(r.yMax, hole.yMax);
                if (hole.xMin > r.xMin) result.Add(Rect.MinMaxRect(r.xMin, y0, hole.xMin, y1));
                if (hole.xMax < r.xMax) result.Add(Rect.MinMaxRect(hole.xMax, y0, r.xMax, y1));
            }
            return result;
        }

        void BuildGround(float maxX, float maxZ)
        {
            var batch = new BatchSet();
            float s = 1800f;
            Vector3 c = new Vector3(maxX / 2, 0, maxZ / 2);
            float e = RoadWidth / 2;
            float beachX = maxX + e;
            // çim: dış alan eksi şehir (yollar + bloklar kaplar), eksi dere yatağı, eksi deniz; tepenin kuzey eteği ayrı parça
            var rects = new List<Rect> { Rect.MinMaxRect(c.x - s, c.z - s, c.x + s, c.z + s) };
            rects = Subtract(rects, Rect.MinMaxRect(-e, -e, maxX + e, maxZ + e));
            rects = Subtract(rects, Rect.MinMaxRect(data.creekX0, data.creekZ - CreekHalf, data.creekX1, data.creekZ + CreekHalf));
            rects = Subtract(rects, Rect.MinMaxRect(beachX, c.z - s, c.x + s, c.z + s));
            var fade = Rect.MinMaxRect(6 * pitch - e, maxZ + e, 9 * pitch + e, 11 * pitch + e);
            rects = Subtract(rects, fade);
            rects.Add(fade);
            var g = batch[mGrass];
            foreach (var r in rects)
            {
                if (r.width < 0.01f || r.height < 0.01f) continue;
                float u0 = r.xMin / 12f, u1 = r.xMax / 12f, v0 = r.yMin / 12f, v1 = r.yMax / 12f;
                g.Quad(new Vector3(r.xMin, 0, r.yMin), new Vector3(r.xMin, 0, r.yMax), new Vector3(r.xMax, 0, r.yMax), new Vector3(r.xMax, 0, r.yMin),
                    new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
            }
            batch.Flush(root, "Zemin", false);

            var col = new GameObject("ZeminCollider");
            col.transform.SetParent(root, false);
            col.transform.position = c + Vector3.down * 0.5f;
            col.AddComponent<BoxCollider>().size = new Vector3(s * 2, 1, s * 2);
        }

        /// <summary>Tepe bölgesinde zeminin çarpışma yüzeyi (düz zemin kutusunun üstünde kalır).</summary>
        void BuildTerrainCollider()
        {
            var inf = CityTerrain.Influence;
            const float step = 2f;
            int nx = Mathf.CeilToInt(inf.width / step), nz = Mathf.CeilToInt(inf.height / step);
            var verts = new List<Vector3>((nx + 1) * (nz + 1));
            var tris = new List<int>(nx * nz * 6);
            for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = inf.xMin + i * step, z = inf.yMin + j * step;
                verts.Add(new Vector3(x, CityTerrain.Height(x, z), z));
            }
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + nx + 1;
                tris.Add(a); tris.Add(b); tris.Add(b + 1);
                tris.Add(a); tris.Add(b + 1); tris.Add(a + 1);
            }
            var mesh = new Mesh { name = "TepeCarpisma", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("TepeCollider");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>
        /// Çapraz bulvarın bağlandığı kavşakta yollar bu kadar geriden başlar: 45° gelen bulvar caddelerin üstüne
        /// biniyordu (şerit ve kenar çizgileri birbirini kesiyordu). Aradaki alan düz asfalt (<see cref="DiagJunctionPatch"/>).
        /// </summary>
        const float DiagTrim = 17f;

        bool DiagNode(int node)
        {
            var g = data.roads;
            if (!g.IsGrid(node)) return false;
            foreach (int e in g.EdgesAt(node)) if (g.Edge(e).kind == RoadKind.Avenue) return true;
            return false;
        }

        /// <summary>Kavşakta yolun ne kadar kısaltılacağı (kavşak karesi / T kavşağında ana cadde).</summary>
        float Trim(int node, RoadEdge e)
        {
            var g = data.roads;
            if (!g.IsGrid(node)) return e.kind == RoadKind.Alley ? RoadWidth / 2 : 0f;
            if (DiagNode(node)) return DiagTrim;
            return RoadWidth / 2;
        }

        /// <summary>Bulvar kavşağı: kavşak karesinin yanına cadde ağızları (düz asfalt) ve bulvar yönünde üçgen dolgu.</summary>
        void DiagJunctionPatch(MeshBuilder b, int n)
        {
            var g = data.roads;
            var p = g.Pos(n);
            p.y = 0.021f;
            float h = RoadWidth / 2;
            float uv = (DiagTrim - h) / 8f;
            foreach (int ei in g.EdgesAt(n))
            {
                var e = g.Edge(ei);
                var d = e.a == n ? e.dir : -e.dir;
                if (e.kind == RoadKind.Street)
                {
                    var left = new Vector3(-d.z, 0, d.x);
                    Vector3 s = p + d * h, en = p + d * DiagTrim;
                    b.Quad(s + left * h, en + left * h, en - left * h, s - left * h,
                        new Vector2(0, 0), new Vector2(uv, 0), new Vector2(uv, 1.75f), new Vector2(0, 1.75f));
                }
                else if (e.kind == RoadKind.Avenue)
                {
                    float sx = Mathf.Sign(d.x), sz = Mathf.Sign(d.z);
                    var c0 = p + new Vector3(sx * h, 0, sz * h);
                    var c1 = p + new Vector3(sx * h, 0, sz * DiagTrim);
                    var c2 = p + new Vector3(sx * DiagTrim, 0, sz * h);
                    // yukarı bakan yüz: (c1-c0)x(c2-c0) yukarı değilse sırayı çevir
                    if (Vector3.Cross(c1 - c0, c2 - c0).y < 0) (c1, c2) = (c2, c1);
                    b.Tri(c0, c1, c2, new Vector2(0, 0), new Vector2(0, uv), new Vector2(uv, 0));
                }
            }
        }

        bool Crosswalk(int node)
        {
            var g = data.roads;
            if (!g.IsGrid(node)) return false;
            int i = g.I(node), j = g.J(node);
            if (NearCarsi(i, j) || data.signalNodes.Contains(node)) return true;
            // okulun dört köşesi
            return (i == SchoolBlock.x || i == SchoolBlock.x + 1) && (j == SchoolBlock.z || j == SchoolBlock.z + 1);
        }

        bool SchoolNode(int node)
        {
            var g = data.roads;
            if (!g.IsGrid(node)) return false;
            int i = g.I(node), j = g.J(node);
            return (i == SchoolBlock.x || i == SchoolBlock.x + 1) && (j == SchoolBlock.z || j == SchoolBlock.z + 1);
        }

        void BuildRoads()
        {
            var batch = new BatchSet();
            var g = data.roads;
            float h = RoadWidth / 2;

            // kavşak kareleri
            for (int n = 0; n < g.Count; n++)
            {
                if (!g.IsGrid(n)) continue;
                var p = g.Pos(n);
                p.y = 0.02f;
                batch[mAsphalt].Quad(p + new Vector3(-h, 0, -h), p + new Vector3(-h, 0, h), p + new Vector3(h, 0, h), p + new Vector3(h, 0, -h),
                    new Vector2(0, 0), new Vector2(0, 1.75f), new Vector2(1.75f, 1.75f), new Vector2(1.75f, 0));
                if (DiagNode(n)) DiagJunctionPatch(batch[mAsphalt], n);
            }

            var manholes = new List<Vector3>();
            for (int ei = 0; ei < g.EdgeCount; ei++)
            {
                var e = g.Edge(ei);
                Vector3 pa = g.Pos(e.a), pb = g.Pos(e.b);
                pa.y = pb.y = 0;
                var dir = e.dir;
                var left = new Vector3(-dir.z, 0, dir.x);
                float hw = e.width / 2;
                float ta = Trim(e.a, e), tb = Trim(e.b, e);
                float y = e.kind == RoadKind.Alley ? SidewalkTop + 0.015f : e.kind == RoadKind.Avenue ? 0.026f : 0.02f;
                if (e.kind == RoadKind.Street)
                {
                    // okul önündeki geçitler de beyaz (sarıya boyanınca asfaltla birlikte sararıyordu)
                    if (Crosswalk(e.a)) { Zebra(batch[mZebra], pa + dir * ta, dir, left, hw, y); ta += 3; }
                    if (Crosswalk(e.b)) { Zebra(batch[mZebra], pb - dir * (tb + 3), dir, left, hw, y); tb += 3; }
                }
                var s = pa + dir * ta;
                var en = pb - dir * tb;
                s.y = en.y = y;
                float L = Vector3.Distance(s, en);
                if (L < 0.05f) continue;
                if (e.kind == RoadKind.Alley)
                {
                    float u = L / 2f, v = e.width / 2f;
                    batch[mCobble].Quad(s + left * hw, en + left * hw, en - left * hw, s - left * hw,
                        new Vector2(0, 0), new Vector2(u, 0), new Vector2(u, v), new Vector2(0, v));
                }
                else
                {
                    float u = L / 8f;
                    batch[mRoad].Quad(s + left * hw, en + left * hw, en - left * hw, s - left * hw,
                        new Vector2(0, 0), new Vector2(u, 0), new Vector2(u, 1), new Vector2(0, 1));
                    // rögar kapakları: ikisi aynı caddedeyse en az ~%40 boy aralıklı; şehirde birbirine 15 m'den yakın
                    // kapak yok, okul kasisinin üstüne de denk gelmez
                    if (L > 30f)
                    {
                        int count = Chance(0.6f) ? 1 : 2;
                        bool school = SchoolNode(e.a) && SchoolNode(e.b);
                        for (int k = 0; k < count; k++)
                        {
                            float t = count == 1 ? R(0.3f, 0.7f) : (k == 0 ? R(0.24f, 0.32f) : R(0.68f, 0.76f));
                            if (school && Mathf.Abs(t - 0.5f) * L < 5f) continue;
                            var mp = Vector3.Lerp(s, en, t) + left * (Chance(0.5f) ? 1 : -1) * RoadGraph.LaneOffset;
                            mp.y = y + 0.012f;
                            bool near = false;
                            foreach (var o in manholes) if ((o - mp).sqrMagnitude < 15f * 15f) near = true;
                            if (near) continue;
                            manholes.Add(mp);
                            batch[mManhole].Cylinder(Matrix4x4.Translate(mp), 0.4f, 0.024f, 12);
                            batch[mDark].Cylinder(Matrix4x4.Translate(mp + Vector3.up * 0.013f), 0.28f, 0.004f, 10, true);
                        }
                    }
                    // okul önü: kasis ve yola yazı
                    if (e.kind == RoadKind.Street && SchoolNode(e.a) && SchoolNode(e.b))
                        SchoolRoadMarks(batch, s, en, dir, left, hw, y);
                }
            }
            batch.Flush(root, "Yollar", false);
        }

        static void Zebra(MeshBuilder b, Vector3 start, Vector3 dir, Vector3 left, float hw, float y)
        {
            start.y = y + 0.002f;
            var end = start + dir * 3f;
            b.Quad(start + left * hw, end + left * hw, end - left * hw, start - left * hw,
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
        }

        bool NearCarsi(int i, int j)
        {
            int cx = bx / 2, cz = bz / 2;
            return i >= cx - 1 && i <= cx + 2 && j >= cz - 1 && j <= cz + 2;
        }

        // ------------------------------------------------------------------ Bloklar

        class Ctx
        {
            public int x, z;
            public Zone zone;
            public Vector3 c;
            public BatchSet batch;
            public Transform colliders;
            public bool alley, diag, creek;
            public int diagSign; // +1: güneybatı->kuzeydoğu bulvarı, -1: güneydoğu->kuzeybatı bulvarı (x aynalanır)
        }

        void BuildBlock(int x, int z)
        {
            var zone = ZoneOf(x, z);
            int diagSign = Has(DiagBlocks, x, z) ? 1 : Has(DiagBlocksNW, x, z) ? -1 : 0;
            var ctx = new Ctx
            {
                x = x, z = z, zone = zone, c = data.BlockCenter(x, z), batch = new BatchSet(),
                colliders = new GameObject("Carpisma").transform,
                alley = Has(AlleyBlocks, x, z), diag = diagSign != 0, diagSign = diagSign, creek = z == CreekRow
            };
            var blockRoot = new GameObject($"Blok_{x}_{z}_{CityData.ZoneName(zone)}").transform;
            blockRoot.SetParent(root, false);
            ctx.colliders.SetParent(blockRoot, false);

            // kaldırım plakası (+ yaya halkaları)
            var walkMat = zone == Zone.Carsi ? mWalkCarsi : mWalk;
            float half = BlockSize / 2, w = BlockSize / 2 - 1.3f;
            if (ctx.diag)
            {
                float k = RoadWidth / 2 * Mathf.Sqrt(2f); // yol yarı genişliğinin köşegen izdüşümü
                float sx = ctx.diagSign;                   // ters bulvarda x aynalanır
                var lr = new List<Vector2> { V2(ctx.c, sx * (-half + k), -half), V2(ctx.c, sx * half, -half), V2(ctx.c, sx * half, half - k) };
                var ul = new List<Vector2> { V2(ctx.c, sx * -half, -half + k), V2(ctx.c, sx * -half, half), V2(ctx.c, sx * (half - k), half) };
                ctx.batch[walkMat].Prism(lr, 0, SidewalkTop, new Vector2(0.5f, 0.5f));
                ctx.batch[walkMat].Prism(ul, 0, SidewalkTop, new Vector2(0.5f, 0.5f));
                float kw = k + 2.7f;
                AddLoop(zone, ctx.c, new Vector3(sx * (-w + kw), 0, -w), new Vector3(sx * w, 0, -w), new Vector3(sx * w, 0, w - kw));
                AddLoop(zone, ctx.c, new Vector3(sx * -w, 0, -w + kw), new Vector3(sx * -w, 0, w), new Vector3(sx * (w - kw), 0, w));
            }
            else if (ctx.creek)
            {
                float zc = data.creekZ - ctx.c.z;
                float s0 = zc - CreekHalf - (-half), s1 = half - (zc + CreekHalf);
                ctx.batch[walkMat].Box(Matrix4x4.Translate(ctx.c + new Vector3(0, SidewalkTop / 2, -half + s0 / 2)), new Vector3(BlockSize, SidewalkTop, s0), new Vector2(0.5f, 0.5f));
                ctx.batch[walkMat].Box(Matrix4x4.Translate(ctx.c + new Vector3(0, SidewalkTop / 2, half - s1 / 2)), new Vector3(BlockSize, SidewalkTop, s1), new Vector2(0.5f, 0.5f));
                float bank = CreekHalf + 0.9f;
                AddLoop(zone, ctx.c, new Vector3(-w, 0, -w), new Vector3(-w, 0, zc - bank), new Vector3(w, 0, zc - bank), new Vector3(w, 0, -w));
                AddLoop(zone, ctx.c, new Vector3(-w, 0, zc + bank), new Vector3(-w, 0, w), new Vector3(w, 0, w), new Vector3(w, 0, zc + bank));
            }
            else
            {
                ctx.batch[walkMat].Box(Matrix4x4.Translate(ctx.c + Vector3.up * (SidewalkTop / 2)),
                    new Vector3(BlockSize, SidewalkTop, BlockSize), new Vector2(0.5f, 0.5f));
                AddLoop(zone, ctx.c, new Vector3(-w, 0, -w), new Vector3(-w, 0, w), new Vector3(w, 0, w), new Vector3(w, 0, -w));
            }

            if (x == SchoolBlock.x && z == SchoolBlock.z) SchoolBlockBuild(ctx);
            else if (x == ConstructionSiteBlock.x && z == ConstructionSiteBlock.z) ConstructionBlock(ctx);
            else if (x == PoliceBlock.x && z == PoliceBlock.z) PoliceStationBlock(ctx);
            else
                switch (zone)
                {
                    case Zone.Carsi: CommercialBlock(ctx); break;
                    case Zone.Sahil: SahilBlock(ctx); break;
                    case Zone.Lale: HouseBlock(ctx, false); break;
                    case Zone.Baglar: HouseBlock(ctx, true); break;
                    case Zone.Sanayi:
                        if (ctx.diag) IndustrialDiagBlock(ctx);
                        else IndustrialBlock(ctx);
                        break;
                    case Zone.Liman: PortBlock(ctx); break;
                    case Zone.Park: ParkBlock(ctx); break;
                    default:
                        if (IsGasBlock(x, z)) GasBlock(ctx);
                        else ApartmentBlock(ctx);
                        break;
                }

            StreetFurniture(ctx);
            if (ctx.alley) AlleyDetails(ctx);
            if (ctx.diag) DiagonalDetails(ctx);
            ctx.batch.Flush(blockRoot, "Blok");
        }

        static Vector2 V2(Vector3 c, float dx, float dz) => new Vector2(c.x + dx, c.z + dz);

        void AddLoop(Zone zone, Vector3 c, params Vector3[] local)
        {
            var pts = new Vector3[local.Length];
            for (int i = 0; i < local.Length; i++) pts[i] = c + local[i] + Vector3.up * SidewalkTop;
            data.sidewalkLoops.Add(pts);
            data.sidewalkLoopZones.Add(zone);
        }

        /// <summary>Blok kenarı: 0=güney(-z), 1=kuzey(+z), 2=batı(-x), 3=doğu(+x). Yön açısı ön yüzü yola çevirir.</summary>
        static readonly float[] SideYaw = { 0f, 180f, 90f, -90f };

        string StreetFor(Ctx ctx, int side)
        {
            switch (side)
            {
                case 0: return CityData.HorizontalStreets[ctx.z % CityData.HorizontalStreets.Length];
                case 1: return CityData.HorizontalStreets[(ctx.z + 1) % CityData.HorizontalStreets.Length];
                case 2: return CityData.VerticalStreets[ctx.x % CityData.VerticalStreets.Length];
                default: return CityData.VerticalStreets[(ctx.x + 1) % CityData.VerticalStreets.Length];
            }
        }

        int NextNumber(string street)
        {
            streetNumbers.TryGetValue(street, out int n);
            n += RI(1, 4);
            streetNumbers[street] = n;
            return n;
        }

        Matrix4x4 LotAt(Ctx ctx, int side, float along)
        {
            var rot = Quaternion.Euler(0, SideYaw[side], 0);
            return Matrix4x4.TRS(ctx.c + rot * new Vector3(along, 0, -Inner), rot, Vector3.one);
        }

        /// <summary>
        /// Bir kenara boydan boya parsel dizer; her parsel için callback (yerel çerçeve, genişlik, sıra).
        /// Dere, ara sokak ve bulvar şeritleri (parsel derinliği boyunca) boş bırakılır: kenar serbest parçalara bölünür.
        /// </summary>
        void LayLots(Ctx ctx, int side, float start, float end, float minW, float maxW, float gap, float depth, System.Action<Matrix4x4, float, int> place)
        {
            // serbest parçalar
            var runs = new List<Vector2>();
            float runStart = float.NaN;
            const float step = 0.5f;
            for (float t = start; t <= end + 0.001f; t += step)
            {
                var m = LotAt(ctx, side, t);
                bool blocked = Blocked(m.MultiplyPoint3x4(Vector3.zero), 0.4f) || Blocked(m.MultiplyPoint3x4(new Vector3(0, 0, depth * 0.5f)), 0.4f)
                               || Blocked(m.MultiplyPoint3x4(new Vector3(0, 0, depth)), 0.4f);
                if (!blocked && float.IsNaN(runStart)) runStart = t;
                if ((blocked || t + step > end + 0.001f) && !float.IsNaN(runStart))
                {
                    float runEnd = blocked ? t - step : end;
                    if (runEnd - runStart > 0.1f) runs.Add(new Vector2(runStart, runEnd));
                    runStart = float.NaN;
                }
            }
            int idx = 0;
            foreach (var run in runs)
            {
                float t = run.x, e = run.y;
                while (e - t >= minW * 0.7f)
                {
                    float wdt = R(minW, maxW);
                    if (e - (t + wdt) < minW * 0.7f) wdt = e - t;
                    float along = t + wdt / 2;
                    var m = LotAt(ctx, side, along);
                    if (!AreaBlocked(m, -(wdt - gap) / 2, (wdt - gap) / 2, 0, depth)) place(m, wdt - gap, idx++);
                    t += wdt;
                }
            }
        }

        // m: parsel ön orta noktası (bina hattında), yerel -z yola bakar
        Matrix4x4 Local(Matrix4x4 lot, float x, float y, float z) => lot * Matrix4x4.Translate(new Vector3(x, y, z));

        void AddCollider(Ctx ctx, Matrix4x4 m, Vector3 center, Vector3 size)
        {
            var go = new GameObject("C");
            go.transform.SetParent(ctx.colliders, false);
            var p = m.MultiplyPoint3x4(center);
            p.y += Lift(p);
            go.transform.position = p;
            go.transform.rotation = m.rotation;
            go.AddComponent<BoxCollider>().size = size;
            if (size.y > 2.5f)
            {
                // dönüşler 90°'nin katı: dünya eksenine hizalı taban dikdörtgeni
                var c = go.transform.position;
                var ex = m.rotation * new Vector3(size.x, 0, size.z);
                float w = Mathf.Abs(ex.x), d = Mathf.Abs(ex.z);
                data.footprints.Add(new Rect(c.x - w / 2, c.z - d / 2, w, d));
            }
        }

        ServicePoint AddDoor(Ctx ctx, Matrix4x4 lot, int side, PointKind kind, float frontOffset = 1.6f)
        {
            string street = StreetFor(ctx, side);
            var pos = lot.MultiplyPoint3x4(new Vector3(0, SidewalkTop, -frontOffset));
            pos.y += CityTerrain.Height(pos);
            var sp = new ServicePoint
            {
                kind = kind,
                position = pos,
                facing = lot.MultiplyVector(Vector3.back),
                street = street,
                number = NextNumber(street),
                zone = ctx.zone
            };
            if (kind == PointKind.CustomerDoor) data.customerDoors.Add(sp);
            return sp;
        }

        TextMesh Label(Transform parent, string text, Vector3 worldPos, Quaternion rot, float size, Color color)
        {
            worldPos.y += Lift(worldPos);
            return Builders.Label(parent, text, worldPos, rot, size, color);
        }

        // --- Çarşı: bitişik nizam, zemin katta dükkanlar
        void CommercialBlock(Ctx ctx)
        {
            float depth = 14f;
            for (int side = 0; side < 4; side++)
            {
                float start = side < 2 ? -Inner : -Inner + depth;
                float end = side < 2 ? Inner : Inner - depth;
                int s = side;
                LayLots(ctx, side, start, end, 9f, 14f, 0.15f, depth, (lot, wdt, i) =>
                {
                    int floors = RI(2, 6);
                    var color = Pick(CarsiColors);
                    CommercialBuilding(ctx, lot, wdt, depth, floors, color, s, true);
                });
            }
            // iç avlu zemini
            GroundPatch(ctx, mConcrete, ctx.c + Vector3.up * 0.1f, new Vector2(Inner * 2 - depth * 2, Inner * 2 - depth * 2), 0.04f, Vector2.one);
        }

        void CommercialBuilding(Ctx ctx, Matrix4x4 lot, float wdt, float depth, int floors, Color color, int side, bool shop)
        {
            const float ground = 4.2f, floorH = 3.2f;
            float upper = floors * floorH;
            float H = ground + upper;
            BeginBuilding(ctx, lot, wdt, 0, depth);
            var facade = Facade(color, rnd.Next(3));
            var plain = Mats.Lit(color * 0.82f + new Color(0, 0, 0, 1));
            Vector2 uvScale = new Vector2(1f / 12f, 1f / 12.8f);
            Vector2 off = new Vector2(RI(0, 4) * 0.25f, 0);

            // üst katlar
            ctx.batch[facade].Box(Local(lot, 0, SidewalkTop + ground + upper / 2, depth / 2), new Vector3(wdt, upper, depth), uvScale, off, ctx.batch[mRoofFlat]);
            // zemin kat
            ctx.batch[plain].Box(Local(lot, 0, SidewalkTop + ground / 2, depth / 2), new Vector3(wdt, ground, depth), Vector2.one, default, null, false, true);
            // çatı korkuluğu ve üstü
            Parapet(ctx, lot, wdt, depth, SidewalkTop + H, plain);
            RoofProps(ctx, lot, wdt, depth, SidewalkTop + H);
            AddCollider(ctx, lot, new Vector3(0, SidewalkTop + H / 2, depth / 2), new Vector3(wdt, H, depth));

            if (shop)
            {
                string street = StreetFor(ctx, side);
                storefronts.Add(new Storefront
                {
                    m = lot, width = wdt, depth = depth, bx = ctx.x, bz = ctx.z, zone = ctx.zone, street = street, number = NextNumber(street),
                    baseY = rigidBase ?? 0f
                });
            }
            else
            {
                AddDoorGeometry(ctx, lot, 0);
                AddDoor(ctx, lot, side, PointKind.CustomerDoor);
            }
            EndRigid(ctx);
        }

        void Parapet(Ctx ctx, Matrix4x4 lot, float wdt, float depth, float top, Material mat)
        {
            float h = 0.6f, t = 0.25f;
            var b = ctx.batch[mat];
            b.Box(Local(lot, 0, top + h / 2, t / 2), new Vector3(wdt, h, t), Vector2.one);
            b.Box(Local(lot, 0, top + h / 2, depth - t / 2), new Vector3(wdt, h, t), Vector2.one);
            b.Box(Local(lot, -wdt / 2 + t / 2, top + h / 2, depth / 2), new Vector3(t, h, depth - t * 2), Vector2.one);
            b.Box(Local(lot, wdt / 2 - t / 2, top + h / 2, depth / 2), new Vector3(t, h, depth - t * 2), Vector2.one);
        }

        void RoofProps(Ctx ctx, Matrix4x4 lot, float wdt, float depth, float top)
        {
            if (Chance(0.6f))
                ctx.batch[mMetal].Box(Local(lot, R(-wdt / 3, wdt / 3), top + 0.45f, R(depth * 0.3f, depth * 0.7f)), new Vector3(1.4f, 0.9f, 1.1f), Vector2.one);
            if (Chance(0.4f))
                ctx.batch[mMetal].Cylinder(Local(lot, R(-wdt / 3, wdt / 3), top + 0.8f, R(depth * 0.3f, depth * 0.7f)), 0.7f, 1.6f, 8);
            if (Chance(0.25f))
                ctx.batch[mPole].Cylinder(Local(lot, R(-wdt / 3, wdt / 3), top + 1.5f, depth * 0.5f), 0.04f, 3f, 4);
            // güneş paneli / çanak anten
            if (Chance(0.2f))
                ctx.batch[mDark].Box(lot * Matrix4x4.TRS(new Vector3(R(-wdt / 4, wdt / 4), top + 0.5f, depth * 0.6f), Quaternion.Euler(-25, 0, 0), Vector3.one), new Vector3(2.2f, 0.06f, 1.2f), Vector2.one);
        }

        void AddDoorGeometry(Ctx ctx, Matrix4x4 lot, float setback)
        {
            ctx.batch[mDoor].Box(Local(lot, 0, SidewalkTop + 1.15f, setback - 0.03f), new Vector3(1.3f, 2.3f, 0.12f), Vector2.one);
            ctx.batch[mDark].Box(Local(lot, 0, SidewalkTop + 2.45f, setback - 0.45f), new Vector3(1.9f, 0.1f, 0.9f), Vector2.one);
            ctx.batch[mMetal].Box(Local(lot, 0.45f, SidewalkTop + 1.1f, setback - 0.12f), new Vector3(0.12f, 0.04f, 0.06f), Vector2.one);
        }

        // --- Çınarlı: apartmanlar, bazen zemin katta dükkan, bazen inşaat
        void ApartmentBlock(Ctx ctx)
        {
            float depth = 13f;
            MarketLots.TryGetValue((ctx.x, ctx.z), out var market);
            bool hasMarket = MarketLots.ContainsKey((ctx.x, ctx.z));
            bool hasMechanic = MechanicLots.TryGetValue((ctx.x, ctx.z), out var mech);
            for (int side = 0; side < 4; side++)
            {
                float start = side < 2 ? -Inner : -Inner + depth + 2;
                float end = side < 2 ? Inner : Inner - depth - 2;
                int s = side;
                LayLots(ctx, side, start, end, 12f, 17f, 3f, depth, (lot, wdt, i) =>
                {
                    if (hasMarket && market.side == s && market.idx == i)
                    {
                        WalkInMarket(ctx, lot, Mathf.Min(wdt, 15f), depth, market.name, Mats.Hex(market.color), s);
                        return;
                    }
                    if (hasMechanic && mech.side == s && mech.idx == i)
                    {
                        MechanicGarage(ctx, lot, wdt, depth, s);
                        return;
                    }
                    if (Chance(0.06f))
                    {
                        ConstructionLot(ctx, lot, wdt, depth);
                        return;
                    }
                    if (Chance(0.3f))
                    {
                        CommercialBuilding(ctx, lot, wdt, depth, RI(3, 8), Pick(AptColors), s, true);
                        return;
                    }
                    Apartment(ctx, lot, wdt, depth, s);
                });
            }
            // iç bahçe
            if (!ctx.alley && !ctx.diag)
            {
                GroundPatch(ctx, mGrass, ctx.c + Vector3.up * 0.1f, new Vector2(16, 16), 0.04f, new Vector2(0.1f, 0.1f));
                var tp = ctx.c + new Vector3(R(-4, 4), 0.1f, R(-4, 4));
                if (!Blocked(tp, 1.5f)) Tree(ctx, tp, R(1f, 1.4f));
            }
        }

        /// <summary>Balkonlu apartman (çatıda korkuluk ve ekipman), giriş kapısı müşteri kapısı olur.</summary>
        void Apartment(Ctx ctx, Matrix4x4 lot, float wdt, float depth, int side)
        {
            var color = Pick(AptColors);
            int floors = RI(3, 8);
            const float floorH = 3.2f;
            float H = floors * floorH + 0.6f;
            BeginBuilding(ctx, lot, wdt, 0, depth);
            var facade = Facade(color, rnd.Next(3));
            ctx.batch[facade].Box(Local(lot, 0, SidewalkTop + H / 2, depth / 2), new Vector3(wdt, H, depth),
                new Vector2(1f / 12f, 1f / 12.8f), new Vector2(RI(0, 4) * 0.25f, 0), ctx.batch[mRoofFlat]);
            // balkonlar (bazılarında saksı / klima)
            if (Chance(0.6f))
                for (int f = 1; f < floors; f++)
                {
                    ctx.batch[mConcrete].Box(Local(lot, 0, SidewalkTop + f * floorH + 0.05f, -0.5f), new Vector3(wdt * 0.8f, 0.14f, 1.0f), Vector2.one);
                    ctx.batch[mFence].Box(Local(lot, 0, SidewalkTop + f * floorH + 0.6f, -0.98f), new Vector3(wdt * 0.8f, 0.05f, 0.05f), Vector2.one);
                    if (Chance(0.3f)) ctx.batch[mWhite].Box(Local(lot, R(-wdt * 0.3f, wdt * 0.3f), SidewalkTop + f * floorH + 0.45f, -0.3f), new Vector3(0.8f, 0.6f, 0.35f), Vector2.one);
                }
            Parapet(ctx, lot, wdt, depth, SidewalkTop + H, Mats.Lit(color * 0.85f + new Color(0, 0, 0, 1)));
            RoofProps(ctx, lot, wdt, depth, SidewalkTop + H);
            AddDoorGeometry(ctx, lot, 0);
            AddCollider(ctx, lot, new Vector3(0, SidewalkTop + H / 2, depth / 2), new Vector3(wdt, H, depth));
            AddDoor(ctx, lot, side, PointKind.CustomerDoor);
            EndRigid(ctx);
        }

        // --- Lale / Bağlar: bahçeli evler ve villalar (Bağlar tepede)
        void HouseBlock(Ctx ctx, bool villa)
        {
            GroundPatch(ctx, mGrass, ctx.c + Vector3.up * 0.1f, new Vector2(Inner * 2, Inner * 2), 0.04f, new Vector2(0.1f, 0.1f));
            float depth = villa ? 11f : 9f;
            float setback = villa ? 5f : 3.5f;
            bool home = IsHomeBlock(ctx.x, ctx.z);
            for (int side = 0; side < 4; side++)
            {
                // evin bloğunda doğu kenarı tamamen oyuncunun apartmanı (Nuri Bey Apt.)
                if (home && side == 3)
                {
                    ApartmentHome(ctx, LotAt(ctx, 3, 0f), setback, 3);
                    continue;
                }
                float start = side < 2 ? -Inner : -Inner + depth + setback + 1;
                float end = side < 2 ? Inner : Inner - depth - setback - 1;
                int s = side;
                LayLots(ctx, side, start, end, villa ? 15f : 10f, villa ? 22f : 13f, villa ? 6f : 3f, depth + setback, (lot, wdt, i) =>
                    House(ctx, lot, wdt, depth, setback, villa, s));
            }
            for (int i = 0; i < (villa ? 7 : 4); i++)
            {
                var tp = ctx.c + new Vector3(R(-10, 10), 0.1f, R(-10, 10));
                if (home && tp.x - ctx.c.x > 6.5f) continue;
                if (!Blocked(tp, 1.5f)) Tree(ctx, tp, R(1f, 1.6f));
            }
            if (villa && Chance(0.6f))
            {
                // havuz: yamaçta düz bir taş teras üstünde
                var p = ctx.c + new Vector3(R(-4, 4), 0.12f, R(-4, 4));
                if (!Blocked(p, 5f))
                {
                    float baseY = CityTerrain.Height(p), minH = baseY;
                    foreach (var d in new[] { new Vector3(-3.5f, 0, -2.1f), new Vector3(3.5f, 0, -2.1f), new Vector3(-3.5f, 0, 2.1f), new Vector3(3.5f, 0, 2.1f) })
                        minH = Mathf.Min(minH, CityTerrain.Height(p + d));
                    BeginRigid(ctx, baseY);
                    if (baseY - minH > 0.03f)
                        ctx.batch[mStone].Box(Matrix4x4.Translate(p + Vector3.up * ((minH - baseY - 0.3f) / 2)), new Vector3(7.4f, baseY - minH + 0.3f, 4.6f), new Vector2(0.5f, 1));
                    ctx.batch[mConcrete].Box(Matrix4x4.Translate(p), new Vector3(7, 0.12f, 4.2f), Vector2.one);
                    ctx.batch[mWater].Box(Matrix4x4.Translate(p + Vector3.up * 0.04f), new Vector3(6.2f, 0.1f, 3.4f), Vector2.one);
                    EndRigid(ctx);
                }
            }
        }

        void House(Ctx ctx, Matrix4x4 lot, float wdt, float depth, float setback, bool villa, int side)
        {
            int floors = villa ? 2 : RI(1, 3);
            float floorH = 3f;
            float H = floors * floorH;
            float bw = Mathf.Min(wdt, villa ? 14f : 10f);
            var color = Pick(HouseColors);
            var facade = Facade(color, 1);
            BeginBuilding(ctx, lot, bw, setback, setback + depth);
            ctx.batch[facade].Box(Local(lot, 0, SidewalkTop + H / 2, setback + depth / 2), new Vector3(bw, H, depth),
                new Vector2(1f / 12f, 1f / 12f), new Vector2(RI(0, 4) * 0.25f, 0.06f), null, false, true);
            // çatı
            float roofH = villa ? 2.6f : 2.2f;
            ctx.batch[mRoofTile].GableRoof(Local(lot, 0, SidewalkTop + H, setback + depth / 2), bw, depth, roofH);
            if (Chance(0.6f)) ctx.batch[mRoofTile].Box(Local(lot, bw * 0.25f, SidewalkTop + H + roofH * 0.6f, setback + depth * 0.65f), new Vector3(0.6f, 1.6f, 0.6f), Vector2.one);
            AddDoorGeometry(ctx, lot, setback);
            AddCollider(ctx, lot, new Vector3(0, SidewalkTop + (H + roofH) / 2, setback + depth / 2), new Vector3(bw, H + roofH, depth));
            EndRigid(ctx);

            HouseGarden(ctx, lot, wdt, setback, villa);
            AddDoor(ctx, lot, side, PointKind.CustomerDoor);
        }

        void HouseGarden(Ctx ctx, Matrix4x4 lot, float wdt, float setback, bool villa)
        {
            // bahçe çiti (kapı aralığı ile)
            float hedgeZ = 0.35f;
            float gapW = 2.4f;
            float half = (wdt - gapW) / 2;
            if (half > 0.5f)
            {
                var hedgeMat = villa ? mFence : mHedge;
                float hh = villa ? 1.1f : 0.8f;
                ctx.batch[hedgeMat].Box(Local(lot, -(gapW / 2 + half / 2), SidewalkTop + hh / 2, hedgeZ), new Vector3(half, hh, 0.5f), Vector2.one);
                ctx.batch[hedgeMat].Box(Local(lot, gapW / 2 + half / 2, SidewalkTop + hh / 2, hedgeZ), new Vector3(half, hh, 0.5f), Vector2.one);
            }
            // bahçe yolu, posta kutusu
            ctx.batch[mConcrete].Box(Local(lot, 0, 0.13f, setback / 2), new Vector3(1.4f, 0.03f, setback), Vector2.one);
            if (Chance(0.5f)) ctx.batch[mRed].Box(Local(lot, gapW / 2 + 0.3f, SidewalkTop + 1.0f, 0.1f), new Vector3(0.35f, 0.3f, 0.25f), Vector2.one);
            if (Chance(0.5f))
            {
                var tp = lot.MultiplyPoint3x4(new Vector3(R(-wdt / 2 + 1.5f, -1.8f), 0.1f, setback * 0.5f));
                if (!Blocked(tp, 1f)) Tree(ctx, tp, R(0.8f, 1.1f));
            }
        }

        // --- Sanayi: depolar, konteynerler, tel örgü
        void IndustrialBlock(Ctx ctx)
        {
            GroundPatch(ctx, mAsphalt, ctx.c + Vector3.up * 0.1f, new Vector2(Inner * 2, Inner * 2), 0.04f, new Vector2(0.15f, 0.15f));
            for (int side = 0; side < 2; side++)
            {
                var rot = Quaternion.Euler(0, SideYaw[side], 0);
                var lot = Matrix4x4.TRS(ctx.c + rot * new Vector3(R(-3, 3), 0, -Inner + 2), rot, Vector3.one);
                float wdt = R(30, 40), depth = R(14, 17), H = R(7, 10);
                BeginBuilding(ctx, lot, wdt, -2.4f, depth);
                var mat = Corrugated(Pick(WarehouseColors));
                ctx.batch[mat].Box(Local(lot, 0, SidewalkTop + H / 2, depth / 2), new Vector3(wdt, H, depth), new Vector2(0.25f, 0.25f), default, ctx.batch[mRoofFlat]);
                // sürgülü kapılar
                for (int d = 0; d < 3; d++)
                    ctx.batch[mDark].Box(Local(lot, (d - 1) * wdt * 0.3f, SidewalkTop + 2.4f, -0.05f), new Vector3(4.2f, 4.8f, 0.12f), Vector2.one);
                // yükleme rampası
                ctx.batch[mConcrete].Box(Local(lot, 0, SidewalkTop + 0.4f, -1.2f), new Vector3(wdt * 0.8f, 0.8f, 2.4f), Vector2.one);
                AddCollider(ctx, lot, new Vector3(0, SidewalkTop + H / 2, depth / 2 - 1.2f), new Vector3(wdt, H, depth + 2.4f));
                int depotNo = data.depots.Count + 1;
                var sp = AddDoor(ctx, lot, side, PointKind.Depot, 4.2f);
                sp.name = $"Sanayi Depo {depotNo}";
                data.depots.Add(sp);
                var signM = Neon(Mats.Hex("d9a32b"), Mats.Hex("ffb02e") * 0.6f);
                ctx.batch[signM].Box(Local(lot, 0, SidewalkTop + H - 1.2f, -0.08f), new Vector3(6f, 1.2f, 0.12f), Vector2.one);
                Label(root, "DEPO " + depotNo, lot.MultiplyPoint3x4(new Vector3(0, SidewalkTop + H - 1.2f, -0.16f)),
                    Quaternion.LookRotation(-lot.MultiplyVector(Vector3.back)), 0.12f, Mats.Hex("2b2d31"));
                EndRigid(ctx);
            }
            // yan kenarlar: tel örgü ve konteyner
            for (int side = 2; side < 4; side++)
            {
                var rot = Quaternion.Euler(0, SideYaw[side], 0);
                var lot = Matrix4x4.TRS(ctx.c + rot * new Vector3(0, 0, -Inner), rot, Vector3.one);
                ctx.batch[mFence].Box(Local(lot, 0, SidewalkTop + 1.1f, 0.2f), new Vector3(20, 2.2f, 0.08f), Vector2.one);
                AddCollider(ctx, lot, new Vector3(0, 1.1f, 0.2f), new Vector3(20, 2.2f, 0.3f));
            }
            for (int i = -1; i <= 1; i++)
                if (Chance(0.75f)) Container(ctx, ctx.c + new Vector3(i * 8f + R(-1, 1), 0, R(-1, 1)), 90, RI(1, 3));
            // gece teslim noktası: sanayi ara sokağı
            var dp = ctx.c + new Vector3(Inner + 2f, SidewalkTop, R(-10, 10));
            dp.y += CityTerrain.Height(dp);
            var drop = new ServicePoint
            {
                kind = PointKind.DropSpot, name = "Sanayi ara sokağı", zone = ctx.zone,
                position = dp, facing = Vector3.right, street = StreetFor(ctx, 3)
            };
            data.dropSpots.Add(drop);
        }

        /// <summary>
        /// Bulvarın kestiği sanayi bloğu: büyük depolar sığmaz. Dört kenara, bulvar şeridini boş bırakarak
        /// atölye / küçük depo dizilir (LayLots serbest parçaları bulur); her kenarın ilki gece deposu olur.
        /// </summary>
        void IndustrialDiagBlock(Ctx ctx)
        {
            const float depth = 12f;
            for (int side = 0; side < 4; side++)
            {
                float start = side < 2 ? -Inner : -Inner + depth;
                float end = side < 2 ? Inner : Inner - depth;
                int s = side;
                LayLots(ctx, s, start, end, 11f, 18f, 0.8f, depth, (lot, wdt, i) =>
                {
                    float H = R(5.5f, 8f);
                    BeginBuilding(ctx, lot, wdt, 0, depth);
                    var mat = Corrugated(Pick(WarehouseColors));
                    ctx.batch[mat].Box(Local(lot, 0, SidewalkTop + H / 2, depth / 2), new Vector3(wdt, H, depth), new Vector2(0.25f, 0.25f), default, ctx.batch[mRoofFlat]);
                    ctx.batch[mDark].Box(Local(lot, 0, SidewalkTop + 1.9f, -0.05f), new Vector3(Mathf.Min(4f, wdt * 0.45f), 3.8f, 0.12f), Vector2.one);
                    AddCollider(ctx, lot, new Vector3(0, SidewalkTop + H / 2, depth / 2), new Vector3(wdt, H, depth));
                    if (i == 0 && s < 2)
                    {
                        int depotNo = data.depots.Count + 1;
                        var sp = AddDoor(ctx, lot, s, PointKind.Depot, 1.6f);
                        sp.name = $"Sanayi Depo {depotNo}";
                        data.depots.Add(sp);
                        var signM = Neon(Mats.Hex("d9a32b"), Mats.Hex("ffb02e") * 0.6f);
                        ctx.batch[signM].Box(Local(lot, 0, SidewalkTop + H - 1f, -0.08f), new Vector3(Mathf.Min(5f, wdt * 0.6f), 1f, 0.12f), Vector2.one);
                        Label(root, "DEPO " + depotNo, lot.MultiplyPoint3x4(new Vector3(0, SidewalkTop + H - 1f, -0.16f)),
                            Quaternion.LookRotation(-lot.MultiplyVector(Vector3.back)), 0.1f, Mats.Hex("2b2d31"));
                    }
                    else if (Chance(0.5f))
                        AddDoor(ctx, lot, s, PointKind.CustomerDoor);
                    EndRigid(ctx);
                });
            }
        }

        readonly Dictionary<Color, Material> corrugatedCache = new Dictionary<Color, Material>();
        readonly Dictionary<(Color, Color), Material> neonCache = new Dictionary<(Color, Color), Material>();

        /// <summary>
        /// Gece yanan tabela malzemesi; aynı renk/parlaklıktaki tabelalar ortak kullanır (tek mesh'te birleşirler,
        /// çizim çağrısı azalır). Gündüz/gece döngüsü emission'ı neonMats üzerinden ayarlar.
        /// </summary>
        Material Neon(Color baseColor, Color glow)
        {
            if (neonCache.TryGetValue((baseColor, glow), out var m)) return m;
            m = Mats.NewEmissive(baseColor, Color.black);
            m.name = "Neon" + ColorUtility.ToHtmlStringRGB(baseColor);
            data.neonMats.Add(m);
            data.neonColors.Add(glow);
            neonCache[(baseColor, glow)] = m;
            return m;
        }

        Material Corrugated(Color c)
        {
            if (!corrugatedCache.TryGetValue(c, out var m))
            {
                m = Mats.Textured(ProcTex.Corrugated(), c);
                m.name = "Sac" + ColorUtility.ToHtmlStringRGB(c);
                corrugatedCache[c] = m;
            }
            return m;
        }

        void Container(Ctx ctx, Vector3 p, float yaw, int stack = 1)
        {
            if (Blocked(p, 3.5f)) return;
            var mat = Corrugated(Pick(ContainerColors));
            BeginRigid(ctx, CityTerrain.Height(p));
            for (int s = 0; s < stack; s++)
            {
                var m = Matrix4x4.TRS(p + Vector3.up * (0.1f + 1.3f + s * 2.6f), Quaternion.Euler(0, yaw, 0), Vector3.one);
                ctx.batch[mat].Box(m, new Vector3(2.44f, 2.6f, 6.06f), new Vector2(0.5f, 0.5f));
            }
            var go = new GameObject("C");
            go.transform.SetParent(ctx.colliders, false);
            go.transform.position = p + Vector3.up * (0.1f + 1.3f * stack + Lift(p));
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.AddComponent<BoxCollider>().size = new Vector3(2.44f, 2.6f * stack, 6.06f);
            EndRigid(ctx);
        }

        // --- Liman: konteyner istifleri, vinç, rıhtım
        void PortBlock(Ctx ctx)
        {
            GroundPatch(ctx, mConcrete, ctx.c + Vector3.up * 0.1f, new Vector2(Inner * 2, Inner * 2), 0.04f, new Vector2(0.1f, 0.1f));
            for (int row = -1; row <= 1; row++)
            for (int k = -2; k <= 2; k++)
            {
                if (Chance(0.25f)) continue;
                Container(ctx, ctx.c + new Vector3(k * 7.5f, 0, row * 13f), 0, RI(1, 4));
            }
            if (ctx.x == bx - 1)
            {
                // vinç (derenin ağzındaysa kenara kayar)
                var b = ctx.batch[Mats.Lit(Mats.Hex("d9a32b"))];
                var basePos = ctx.c + new Vector3(Inner - 4, 0, ctx.creek ? -15f : 0f);
                foreach (var dz in new[] { -4f, 4f })
                foreach (var dx in new[] { -3f, 3f })
                    b.Box(Matrix4x4.Translate(basePos + new Vector3(dx, 11, dz)), new Vector3(0.8f, 22, 0.8f), Vector2.one);
                b.Box(Matrix4x4.Translate(basePos + new Vector3(8, 22.5f, 0)), new Vector3(34, 1.4f, 2.4f), Vector2.one);
                b.Box(Matrix4x4.Translate(basePos + new Vector3(0, 24.5f, 0)), new Vector3(7, 3, 9), Vector2.one);
                AddCollider(ctx, Matrix4x4.identity, basePos + new Vector3(0, 11, 0), new Vector3(7, 22, 9));
            }
            var drop = new ServicePoint
            {
                kind = PointKind.DropSpot, name = $"Liman, {data.depots.Count + 1}. iskele", zone = ctx.zone,
                position = ctx.c + new Vector3(R(-5, 5), 0.14f, -Inner + 1.5f), facing = Vector3.back, street = StreetFor(ctx, 0)
            };
            data.dropSpots.Add(drop);
            var depot = new ServicePoint
            {
                kind = PointKind.Depot, name = $"Liman Konteyner {RI(10, 99)}", zone = ctx.zone,
                position = ctx.c + new Vector3(-Inner + 1.5f, 0.14f, ctx.creek ? R(10, 16) : R(-6, 6)), facing = Vector3.left, street = StreetFor(ctx, 2)
            };
            data.depots.Add(depot);
        }

        // --- Park
        void ParkBlock(Ctx ctx)
        {
            data.parkAreas.Add(new Rect(ctx.c.x - Inner, ctx.c.z - Inner, Inner * 2, Inner * 2));
            GroundPatch(ctx, mGrass, ctx.c + Vector3.up * 0.1f, new Vector2(Inner * 2, Inner * 2), 0.04f, new Vector2(0.1f, 0.1f));
            // çapraz yürüyüş yolları
            GroundPatch(ctx, mDirt, ctx.c + Vector3.up * 0.13f, new Vector2(Inner * 2, 4f), 0.03f, new Vector2(0.25f, 0.25f));
            GroundPatch(ctx, mDirt, ctx.c + Vector3.up * 0.13f, new Vector2(4f, Inner * 2), 0.03f, new Vector2(0.25f, 0.25f));
            string parkName = ctx.z > bz / 2 ? "Çınaraltı Parkı" : "Dere Parkı";
            if (!ctx.creek)
            {
                // çeşme
                ctx.batch[mConcrete].Cylinder(Matrix4x4.Translate(ctx.c + Vector3.up * 0.4f), 4.5f, 0.6f, 12);
                ctx.batch[mWater].Cylinder(Matrix4x4.Translate(ctx.c + Vector3.up * 0.62f), 4f, 0.2f, 12);
                ctx.batch[mConcrete].Cylinder(Matrix4x4.Translate(ctx.c + Vector3.up * 1.4f), 0.5f, 2f, 8);
                ctx.batch[mWater].Cylinder(Matrix4x4.Translate(ctx.c + Vector3.up * 2.5f), 1.2f, 0.3f, 10);
                AddCollider(ctx, Matrix4x4.identity, ctx.c + Vector3.up * 0.4f, new Vector3(8.5f, 0.8f, 8.5f));
                data.dropSpots.Add(new ServicePoint
                {
                    kind = PointKind.DropSpot, name = parkName + ", çeşme başı", zone = Zone.Park,
                    position = ctx.c + new Vector3(0, 0.14f, -6.5f), facing = Vector3.back, street = parkName
                });
            }
            else
            {
                Footbridge(ctx, ctx.c);
                data.dropSpots.Add(new ServicePoint
                {
                    kind = PointKind.DropSpot, name = parkName + ", köprü başı", zone = Zone.Park,
                    position = new Vector3(ctx.c.x + 3.5f, 0.14f, data.creekZ - CreekHalf - 1.8f), facing = Vector3.back, street = parkName
                });
            }
            for (int i = 0; i < 26; i++)
            {
                var p = ctx.c + new Vector3(R(-Inner + 2, Inner - 2), 0.1f, R(-Inner + 2, Inner - 2));
                if (Mathf.Abs(p.x - ctx.c.x) < 4 || Mathf.Abs(p.z - ctx.c.z) < 4 || Blocked(p, 1.5f)) continue;
                if (Chance(0.3f)) Cypress(ctx, p, R(0.9f, 1.3f));
                else Tree(ctx, p, R(1f, 1.7f));
            }
            for (int k = 0; k < 4; k++)
            {
                var dir = Quaternion.Euler(0, k * 90, 0);
                var bp = ctx.c + dir * new Vector3(3.4f, 0.1f, 9f);
                if (!Blocked(bp, 0.5f)) Bench(ctx.batch, bp, k * 90 + 90);
                var lp = ctx.c + dir * new Vector3(3f, 0.1f, 16f);
                if (!Blocked(lp, 0.5f)) Lamp(ctx, lp, k * 90);
            }
            data.dropSpots.Add(new ServicePoint
            {
                kind = PointKind.DropSpot, name = parkName + ", arka bank", zone = Zone.Park,
                position = ctx.c + new Vector3(-12, 0.14f, 12), facing = Vector3.left, street = parkName
            });
        }

        // --- Benzinlik
        void GasBlock(Ctx ctx)
        {
            GroundPatch(ctx, mAsphalt, ctx.c + Vector3.up * 0.1f, new Vector2(Inner * 2, Inner * 2), 0.04f, new Vector2(0.15f, 0.15f));
            var c = ctx.c + new Vector3(0, 0, -8);
            var red = Mats.Lit(Mats.Hex("c0392b"), 0.4f);
            var white = Mats.Lit(Mats.Hex("f2f2f2"));
            // sundurma
            ctx.batch[white].Box(Matrix4x4.Translate(c + Vector3.up * 5.4f), new Vector3(18, 0.6f, 11), Vector2.one, default, null, true);
            ctx.batch[red].Box(Matrix4x4.Translate(c + Vector3.up * 5.05f), new Vector3(18.2f, 0.25f, 11.2f), Vector2.one);
            var canopyLight = Mats.Emissive(Color.white, Mats.Hex("fff6e0"), 1.2f);
            for (int i = -1; i <= 1; i++)
                ctx.batch[canopyLight].Box(Matrix4x4.Translate(c + new Vector3(i * 5f, 5.08f, 0)), new Vector3(2.4f, 0.04f, 0.5f), Vector2.one);
            foreach (var dx in new[] { -6f, 6f })
            {
                ctx.batch[white].Box(Matrix4x4.Translate(c + new Vector3(dx, 2.6f, 0)), new Vector3(0.5f, 5.2f, 0.5f), Vector2.one);
                // pompa adası
                ctx.batch[mConcrete].Box(Matrix4x4.Translate(c + new Vector3(dx, 0.2f, 0)), new Vector3(1.4f, 0.25f, 4f), Vector2.one);
                ctx.batch[red].Box(Matrix4x4.Translate(c + new Vector3(dx, 1.0f, 0)), new Vector3(0.8f, 1.6f, 1.2f), Vector2.one);
                ctx.batch[mDark].Box(Matrix4x4.Translate(c + new Vector3(dx, 1.35f, -0.62f)), new Vector3(0.5f, 0.35f, 0.04f), Vector2.one);
                ctx.batch[mDark].Cylinder(Matrix4x4.TRS(c + new Vector3(dx + 0.45f, 1.0f, 0.3f), Quaternion.Euler(0, 0, 20), Vector3.one), 0.03f, 0.9f, 5);
                AddCollider(ctx, Matrix4x4.identity, c + new Vector3(dx, 1.0f, 0), new Vector3(1.0f, 2f, 1.4f));
                // pompacının durduğu yer: adanın yanı, gelen motora dönük
                float side = dx < 0 ? 1f : -1f;
                data.pumpSpots.Add(c + new Vector3(dx + side * 1.4f, 0.12f, -1.6f));
                data.pumpYaws.Add(dx < 0 ? 200f : 160f);
            }
            var neon = Mats.NewEmissive(Mats.Hex("c0392b"), Color.black);
            data.neonMats.Add(neon);
            data.neonColors.Add(Mats.Hex("ff4433"));
            ctx.batch[neon].Box(Matrix4x4.Translate(c + new Vector3(0, 5.4f, -5.6f)), new Vector3(8f, 0.55f, 0.1f), Vector2.one);
            Builders.Label(root, "AKARYAKIT", c + new Vector3(0, 5.4f, -5.68f), Quaternion.identity, 0.08f, Color.white);
            // fiyat tabelası
            ctx.batch[mDark].Box(Matrix4x4.Translate(ctx.c + new Vector3(-Inner + 2, 2.6f, -Inner + 2)), new Vector3(0.3f, 5.2f, 0.3f), Vector2.one);
            ctx.batch[white].Box(Matrix4x4.Translate(ctx.c + new Vector3(-Inner + 2, 4.3f, -Inner + 2)), new Vector3(2.2f, 2.4f, 0.25f), Vector2.one);
            Builders.Label(root, "BENZİN 46.00", ctx.c + new Vector3(-Inner + 2, 4.7f, -Inner + 1.85f), Quaternion.identity, 0.025f, Mats.Hex("c0392b"));
            Builders.Label(root, "MOTORİN 44.50", ctx.c + new Vector3(-Inner + 2, 4.0f, -Inner + 1.85f), Quaternion.identity, 0.025f, Mats.Hex("2b2d31"));
            // içine girilen market (pompalara bakar)
            var shopLot = Matrix4x4.TRS(ctx.c + new Vector3(0, 0, Inner - 12), Quaternion.identity, Vector3.one);
            WalkInMarket(ctx, shopLot, 16f, 12f, "AKARYAKIT MARKET", Mats.Hex("c0392b"), -1);
            data.gasStation = new ServicePoint
            {
                kind = PointKind.GasStation, name = "Benzinlik", zone = ctx.zone,
                position = c + new Vector3(-6, 0.14f, -3.2f), facing = Vector3.back, street = StreetFor(ctx, 0)
            };
            GasDecor(ctx);
        }

        // ------------------------------------------------------------------ Sokak eşyaları

        void StreetFurniture(Ctx ctx)
        {
            float edge = BlockSize / 2 - 0.9f;
            // köşe lambaları
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
            {
                var p = ctx.c + new Vector3(sx * edge, SidewalkTop, sz * edge);
                if (Blocked(p, 0.5f)) continue;
                float yaw = Mathf.Atan2(sx, sz) * Mathf.Rad2Deg;
                Lamp(ctx, p, yaw);
            }
            if (ctx.zone == Zone.Liman || ctx.zone == Zone.Sanayi) return;
            for (int side = 0; side < 4; side++)
            {
                var rot = Quaternion.Euler(0, SideYaw[side], 0);
                // kenar ortası lambası
                var mp = ctx.c + rot * new Vector3(0, SidewalkTop, -edge);
                if (!Blocked(mp, 0.5f)) Lamp(ctx, mp, SideYaw[side] + 180);
                // ağaçlar
                if (ctx.zone != Zone.Carsi || Chance(0.5f))
                    for (float t = -18; t <= 18; t += 12)
                    {
                        if (Mathf.Abs(t) < 3) continue;
                        var tp = ctx.c + rot * new Vector3(t + R(-1, 1), SidewalkTop, -edge + 0.2f);
                        if (Blocked(tp, 0.8f)) continue;
                        if (ctx.zone == Zone.Carsi || Chance(0.4f)) Tree(ctx, tp, R(0.75f, 1f));
                        else Cypress(ctx, tp, R(0.7f, 0.9f));
                    }
                var bp = ctx.c + rot * new Vector3(R(-12, 12), SidewalkTop, -Inner - 0.7f);
                if (Chance(0.5f) && !Blocked(bp, 1f)) Bench(ctx.batch, bp, SideYaw[side] + 180);
                var cp = ctx.c + rot * new Vector3(R(-15, 15), SidewalkTop + 0.45f, -edge + 0.3f);
                if (Chance(0.6f) && !Blocked(cp, 0.5f)) ctx.batch[Mats.Lit(Mats.Hex("2f6b3a"))].Cylinder(Matrix4x4.Translate(cp), 0.3f, 0.9f, 8);
                // yangın musluğu
                var hp = ctx.c + rot * new Vector3(R(-20, 20), SidewalkTop + 0.35f, -edge + 0.4f);
                if (Chance(0.25f) && !Blocked(hp, 0.5f))
                {
                    ctx.batch[mRed].Cylinder(Matrix4x4.Translate(hp), 0.13f, 0.7f, 8);
                    ctx.batch[mRed].Cylinder(Matrix4x4.TRS(hp + Vector3.up * 0.15f, Quaternion.Euler(0, 0, 90), Vector3.one), 0.06f, 0.42f, 6);
                }
            }
        }

        void Lamp(Ctx ctx, Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            ctx.batch[mPole].Cylinder(Matrix4x4.Translate(p + Vector3.up * 2.8f), 0.09f, 5.6f, 6);
            ctx.batch[mPole].Box(Matrix4x4.TRS(p + Vector3.up * 5.55f + rot * Vector3.forward * 0.7f, rot, Vector3.one), new Vector3(0.1f, 0.1f, 1.4f), Vector2.one);
            var head = p + Vector3.up * 5.45f + rot * Vector3.forward * 1.35f;
            ctx.batch[mPole].Box(Matrix4x4.TRS(head + Vector3.up * 0.08f, rot, Vector3.one), new Vector3(0.45f, 0.14f, 0.6f), Vector2.one);
            ctx.batch[mLampBulb].Box(Matrix4x4.TRS(head - Vector3.up * 0.02f, rot, Vector3.one), new Vector3(0.36f, 0.06f, 0.48f), Vector2.one);
            data.lampHeads.Add(CityTerrain.OnGround(head, head.y) - Vector3.up * 0.2f);
            var go = new GameObject("C");
            go.transform.SetParent(ctx.colliders, false);
            go.transform.position = p + Vector3.up * (2.8f + CityTerrain.Height(p));
            go.AddComponent<BoxCollider>().size = new Vector3(0.25f, 5.6f, 0.25f);
        }

        // şehir içi ağaçlar: gövdeye çarpışma (motor içinden geçmesin, kamera yaprakların içine girmesin)
        void Tree(Ctx ctx, Vector3 p, float scale)
        {
            Tree(ctx.batch, p, scale);
            TrunkCollider(ctx, p, 0.2f * scale, 2.8f * scale);
        }

        void Cypress(Ctx ctx, Vector3 p, float scale)
        {
            Cypress(ctx.batch, p, scale);
            TrunkCollider(ctx, p, 0.16f * scale, 4f * scale);
        }

        static void TrunkCollider(Ctx ctx, Vector3 p, float radius, float height)
        {
            var go = new GameObject("C");
            go.transform.SetParent(ctx.colliders, false);
            go.transform.position = p + Vector3.up * (height / 2 + CityTerrain.Height(p));
            var cap = go.AddComponent<CapsuleCollider>();
            cap.radius = radius;
            cap.height = height;
        }

        void Tree(BatchSet batch, Vector3 p, float scale)
        {
            int seed = rnd.Next();
            batch[mTrunk].Cylinder(Matrix4x4.TRS(p + Vector3.up * 1.4f * scale, Quaternion.identity, Vector3.one), 0.18f * scale, 2.8f * scale, 6, false, 0.12f * scale);
            var leaf = mLeaves[rnd.Next(mLeaves.Length)];
            batch[leaf].Blob(Matrix4x4.Translate(p + Vector3.up * 3.6f * scale), new Vector3(1.8f, 1.5f, 1.8f) * scale, seed);
            if (Chance(0.7f)) batch[leaf].Blob(Matrix4x4.Translate(p + new Vector3(R(-0.8f, 0.8f), 4.6f, R(-0.8f, 0.8f)) * scale + Vector3.zero), new Vector3(1.3f, 1.1f, 1.3f) * scale, seed + 1);
        }

        void Cypress(BatchSet batch, Vector3 p, float scale)
        {
            batch[mTrunk].Cylinder(Matrix4x4.Translate(p + Vector3.up * 0.8f * scale), 0.14f * scale, 1.6f * scale, 5);
            batch[mLeaves[2]].Blob(Matrix4x4.Translate(p + Vector3.up * 4.4f * scale), new Vector3(1.0f, 3.6f, 1.0f) * scale, rnd.Next(), 0.12f);
        }

        void Bench(BatchSet batch, Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            batch[mBench].Box(Matrix4x4.TRS(p + Vector3.up * 0.48f, rot, Vector3.one), new Vector3(1.8f, 0.08f, 0.5f), Vector2.one);
            batch[mBench].Box(Matrix4x4.TRS(p + Vector3.up * 0.8f + rot * new Vector3(0, 0, 0.22f), rot * Quaternion.Euler(-12, 0, 0), Vector3.one), new Vector3(1.8f, 0.4f, 0.06f), Vector2.one);
            batch[mPole].Box(Matrix4x4.TRS(p + Vector3.up * 0.24f + rot * new Vector3(-0.75f, 0, 0), rot, Vector3.one), new Vector3(0.08f, 0.48f, 0.45f), Vector2.one);
            batch[mPole].Box(Matrix4x4.TRS(p + Vector3.up * 0.24f + rot * new Vector3(0.75f, 0, 0), rot, Vector3.one), new Vector3(0.08f, 0.48f, 0.45f), Vector2.one);
        }

        // ------------------------------------------------------------------ Şehir dışı

        void BuildSurroundings(float maxX, float maxZ)
        {
            var batch = new BatchSet();
            var far = new BatchSet();
            var outRoot = new GameObject("Cevre").transform;
            outRoot.SetParent(root, false);
            float e = RoadWidth / 2;

            // doğuda kumsal ve deniz (dere kumsalı ikiye böler)
            float beachX = maxX + e;
            float zs0 = -200, zs1 = maxZ + 200, cz0 = data.creekZ - CreekHalf, cz1 = data.creekZ + CreekHalf;
            batch[mSand].Box(Matrix4x4.Translate(new Vector3(beachX + 25, 0.03f, (zs0 + cz0) / 2)), new Vector3(50, 0.06f, cz0 - zs0), Vector2.one);
            batch[mSand].Box(Matrix4x4.Translate(new Vector3(beachX + 25, 0.03f, (cz1 + zs1) / 2)), new Vector3(50, 0.06f, zs1 - cz1), Vector2.one);
            batch[mConcrete].Box(Matrix4x4.Translate(new Vector3(beachX + 6, 0.6f, pitch * 0.9f)), new Vector3(12, 1.2f, pitch * 1.6f), Vector2.one);
            batch[mSea].Quad(new Vector3(beachX + 50, -0.2f, -1200), new Vector3(beachX + 50, -0.2f, 1800), new Vector3(beachX + 2400, -0.2f, 1800), new Vector3(beachX + 2400, -0.2f, -1200));

            // şehir çevresinde ağaç kuşağı ve tepeler
            for (int i = 0; i < 160; i++)
            {
                float ang = R(0, Mathf.PI * 2);
                float rad = R(maxX * 0.62f, maxX * 0.9f);
                var p = new Vector3(maxX / 2 + Mathf.Cos(ang) * rad, 0, maxZ / 2 + Mathf.Sin(ang) * rad);
                if (p.x > beachX - 5 || (p.x > -e - 4 && p.x < maxX + e + 4 && p.z > -e - 4 && p.z < maxZ + e + 4)) continue;
                if (Mathf.Abs(p.z - data.creekZ) < CreekHalf + 3) continue;
                if (Chance(0.3f)) Cypress(batch, p, R(1f, 1.4f));
                else Tree(batch, p, R(1.2f, 2f));
            }
            for (int i = 0; i < 26; i++)
            {
                float ang = R(Mathf.PI * 0.55f, Mathf.PI * 1.95f);
                float rad = R(maxX * 0.95f, maxX * 1.3f);
                var p = new Vector3(maxX / 2 + Mathf.Cos(ang) * rad, -2, maxZ / 2 + Mathf.Sin(ang) * rad);
                if (p.x > beachX) continue;
                if (Mathf.Abs(p.z - data.creekZ) < 70f && p.x < 0) continue; // derenin geldiği vadi açık kalsın
                far[mHill].Mountain(Matrix4x4.Translate(p), R(60, 120), R(18, 45), rnd.Next());
            }
            // uzak dağlar (referanstaki mor tonlar)
            for (int i = 0; i < 30; i++)
            {
                float ang = R(Mathf.PI * 0.5f, Mathf.PI * 2.0f);
                float rad = R(maxX * 1.6f, maxX * 2.4f);
                var p = new Vector3(maxX / 2 + Mathf.Cos(ang) * rad, -5, maxZ / 2 + Mathf.Sin(ang) * rad);
                far[Chance(0.5f) ? mMountain : mMountain2].Mountain(Matrix4x4.Translate(p), R(220, 380), R(160, 360), rnd.Next());
            }
            batch.Flush(outRoot, "Cevre", true);
            far.Flush(outRoot, "Daglar", true, 0, false);
        }

        void BuildBoundary(float maxX, float maxZ)
        {
            var b = new GameObject("SinirDuvarlari").transform;
            b.SetParent(root, false);
            float m = 30f;
            void Wall(Vector3 c, Vector3 s)
            {
                var go = new GameObject("Duvar");
                go.transform.SetParent(b, false);
                go.transform.position = c;
                go.AddComponent<BoxCollider>().size = s;
            }
            Wall(new Vector3(-m, 10, maxZ / 2), new Vector3(2, 20, maxZ + m * 2));
            Wall(new Vector3(maxX + RoadWidth / 2 + 45, 10, maxZ / 2), new Vector3(2, 20, maxZ + m * 2));
            Wall(new Vector3(maxX / 2, 10, -m), new Vector3(maxX + m * 2 + 60, 20, 2));
            Wall(new Vector3(maxX / 2, 10, maxZ + m), new Vector3(maxX + m * 2 + 60, 20, 2));
        }
    }
}
