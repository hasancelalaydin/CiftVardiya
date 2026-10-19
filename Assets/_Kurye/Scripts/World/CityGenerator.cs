using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Izgara şehir üreticisi. Her blok bir mahalleye ait; binalar, kaldırımlar, ağaçlar ve lambalar
    /// malzeme başına birleştirilmiş mesh'lere yazılır (blok başına birkaç draw call).
    /// Koordinatlar: kavşak (i,j) = (i*pitch, 0, j*pitch). Blok (bx,bz) iki kavşak çizgisinin arasında.
    /// </summary>
    public class CityGenerator
    {
        public const float BlockSize = 56f, RoadWidth = 14f, Walk = 4f;
        const float Inner = BlockSize / 2f - Walk;     // blok merkezinden bina hattına (24 m)
        const float SidewalkTop = 0.08f;

        readonly int bx, bz;
        readonly float pitch;
        readonly System.Random rnd;
        readonly CityData data;
        Transform root;

        // Ortak malzemeler
        Material mRoad, mAsphalt, mZebra, mWalk, mWalkCarsi, mGrass, mDirt, mRoofFlat, mRoofTile, mTrunk, mDark, mMetal,
            mHedge, mWater, mSea, mSand, mConcrete, mDoor, mPole, mBench, mFence, mShopGlass, mLampBulb, mMountain, mMountain2, mHill;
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
        }
        readonly List<Storefront> storefronts = new List<Storefront>();
        readonly Dictionary<string, int> streetNumbers = new Dictionary<string, int>();

        public CityGenerator(int blocksX, int blocksZ, int seed)
        {
            bx = blocksX;
            bz = blocksZ;
            pitch = BlockSize + RoadWidth;
            rnd = new System.Random(seed);
            data = new CityData { blocksX = blocksX, blocksZ = blocksZ, pitch = pitch, roads = new RoadGraph(blocksX, blocksZ, pitch) };
        }

        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        int RI(int a, int bExclusive) => rnd.Next(a, bExclusive);
        T Pick<T>(IList<T> list) => list[rnd.Next(list.Count)];
        bool Chance(float p) => rnd.NextDouble() < p;

        // ------------------------------------------------------------------ Bölge haritası

        public Zone ZoneOf(int x, int z)
        {
            if (IsPark(x, z)) return Zone.Park;
            int cx = bx / 2, cz = bz / 2;
            if (Mathf.Abs(x - cx) <= 1 && Mathf.Abs(z - cz) <= 1) return Zone.Carsi;
            if (x >= bx - 2 && z <= 2) return Zone.Liman;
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
            CreateMaterials();

            float maxX = bx * pitch, maxZ = bz * pitch;
            data.bounds = new Bounds(new Vector3(maxX / 2, 0, maxZ / 2), new Vector3(maxX + 80, 200, maxZ + 80));

            BuildGround(maxX, maxZ);
            BuildRoads();
            for (int x = 0; x < bx; x++)
            for (int z = 0; z < bz; z++)
                BuildBlock(x, z);
            BuildShops();
            BuildSurroundings(maxX, maxZ);
            BuildBoundary(maxX, maxZ);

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

        // ------------------------------------------------------------------ Zemin ve yollar

        void BuildGround(float maxX, float maxZ)
        {
            var batch = new BatchSet();
            float s = 1800f;
            Vector3 c = new Vector3(maxX / 2, 0, maxZ / 2);
            var g = batch[mGrass];
            float uv = s / 12f;
            g.Quad(c + new Vector3(-s, 0, -s), c + new Vector3(-s, 0, s), c + new Vector3(s, 0, s), c + new Vector3(s, 0, -s),
                Vector2.zero, new Vector2(0, uv * 2), new Vector2(uv * 2, uv * 2), new Vector2(uv * 2, 0));
            batch.Flush(root, "Zemin", false);

            var col = new GameObject("ZeminCollider");
            col.transform.SetParent(root, false);
            col.transform.position = c + Vector3.down * 0.5f;
            col.AddComponent<BoxCollider>().size = new Vector3(s * 2, 1, s * 2);
        }

        void BuildRoads()
        {
            var batch = new BatchSet();
            var road = batch[mRoad];
            var asphalt = batch[mAsphalt];
            var zebra = batch[mZebra];
            float h = RoadWidth / 2, y = 0.02f;
            int nx = bx + 1, nz = bz + 1;

            for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                Vector3 n = new Vector3(i * pitch, y, j * pitch);
                // kavşak karesi
                asphalt.Quad(n + new Vector3(-h, 0, -h), n + new Vector3(-h, 0, h), n + new Vector3(h, 0, h), n + new Vector3(h, 0, -h),
                    new Vector2(0, 0), new Vector2(0, 1.75f), new Vector2(1.75f, 1.75f), new Vector2(1.75f, 0));

                bool busy = NearCarsi(i, j);
                // kuzeye giden dikey parça
                if (j < nz - 1)
                {
                    float z0 = j * pitch + h, z1 = (j + 1) * pitch - h, x0 = i * pitch - h, x1 = i * pitch + h;
                    if (busy)
                    {
                        ZebraV(zebra, x0, x1, z0, z0 + 3, y);
                        ZebraV(zebra, x0, x1, z1 - 3, z1, y);
                        z0 += 3; z1 -= 3;
                    }
                    float L = (z1 - z0) / 8f;
                    road.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0),
                        new Vector2(0, 0), new Vector2(L, 0), new Vector2(L, 1), new Vector2(0, 1));
                }
                // doğuya giden yatay parça
                if (i < nx - 1)
                {
                    float x0 = i * pitch + h, x1 = (i + 1) * pitch - h, z0 = j * pitch - h, z1 = j * pitch + h;
                    if (busy)
                    {
                        ZebraH(zebra, x0, x0 + 3, z0, z1, y);
                        ZebraH(zebra, x1 - 3, x1, z0, z1, y);
                        x0 += 3; x1 -= 3;
                    }
                    float L = (x1 - x0) / 8f;
                    road.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0),
                        new Vector2(0, 0), new Vector2(0, 1), new Vector2(L, 1), new Vector2(L, 0));
                }
            }
            batch.Flush(root, "Yollar", false);
        }

        bool NearCarsi(int i, int j)
        {
            int cx = bx / 2, cz = bz / 2;
            return i >= cx - 1 && i <= cx + 2 && j >= cz - 1 && j <= cz + 2;
        }

        static void ZebraV(MeshBuilder b, float x0, float x1, float z0, float z1, float y) =>
            b.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0),
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));

        static void ZebraH(MeshBuilder b, float x0, float x1, float z0, float z1, float y) =>
            b.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0),
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));

        // ------------------------------------------------------------------ Bloklar

        class Ctx
        {
            public int x, z;
            public Zone zone;
            public Vector3 c;
            public BatchSet batch;
            public Transform colliders;
        }

        void BuildBlock(int x, int z)
        {
            var zone = ZoneOf(x, z);
            var ctx = new Ctx
            {
                x = x, z = z, zone = zone, c = data.BlockCenter(x, z), batch = new BatchSet(),
                colliders = new GameObject("Carpisma").transform
            };
            var blockRoot = new GameObject($"Blok_{x}_{z}_{CityData.ZoneName(zone)}").transform;
            blockRoot.SetParent(root, false);
            ctx.colliders.SetParent(blockRoot, false);

            // kaldırım plakası
            var walkMat = zone == Zone.Carsi ? mWalkCarsi : mWalk;
            ctx.batch[walkMat].Box(Matrix4x4.Translate(ctx.c + Vector3.up * (SidewalkTop / 2)),
                new Vector3(BlockSize, SidewalkTop, BlockSize), new Vector2(0.5f, 0.5f));
            // kaldırım yaya halkası (yayalar için)
            float w = BlockSize / 2 - Walk / 2;
            data.sidewalkLoops.Add(new[]
            {
                ctx.c + new Vector3(-w, SidewalkTop, -w), ctx.c + new Vector3(-w, SidewalkTop, w),
                ctx.c + new Vector3(w, SidewalkTop, w), ctx.c + new Vector3(w, SidewalkTop, -w)
            });
            data.sidewalkLoopZones.Add(zone);

            switch (zone)
            {
                case Zone.Carsi: CommercialBlock(ctx); break;
                case Zone.Lale: HouseBlock(ctx, false); break;
                case Zone.Baglar: HouseBlock(ctx, true); break;
                case Zone.Sanayi: IndustrialBlock(ctx); break;
                case Zone.Liman: PortBlock(ctx); break;
                case Zone.Park: ParkBlock(ctx); break;
                default:
                    if (IsGasBlock(x, z)) GasBlock(ctx);
                    else ApartmentBlock(ctx);
                    break;
            }

            StreetFurniture(ctx);
            ctx.batch.Flush(blockRoot, "Blok");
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

        /// <summary>Bir kenara boydan boya parsel dizer; her parsel için callback (yerel çerçeve, genişlik).</summary>
        void LayLots(Ctx ctx, int side, float start, float end, float minW, float maxW, float gap, System.Action<Matrix4x4, float, int> place)
        {
            float t = start;
            int idx = 0;
            while (end - t >= minW * 0.7f)
            {
                float wdt = R(minW, maxW);
                if (end - (t + wdt) < minW * 0.7f) wdt = end - t;
                float along = t + wdt / 2;
                var rot = Quaternion.Euler(0, SideYaw[side], 0);
                var m = Matrix4x4.TRS(ctx.c + rot * new Vector3(along, 0, -Inner), rot, Vector3.one);
                place(m, wdt - gap, idx++);
                t += wdt;
            }
        }

        // m: parsel ön orta noktası (bina hattında), yerel -z yola bakar
        Matrix4x4 Local(Matrix4x4 lot, float x, float y, float z) => lot * Matrix4x4.Translate(new Vector3(x, y, z));

        void AddCollider(Ctx ctx, Matrix4x4 m, Vector3 center, Vector3 size)
        {
            var go = new GameObject("C");
            go.transform.SetParent(ctx.colliders, false);
            go.transform.position = m.MultiplyPoint3x4(center);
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
            var sp = new ServicePoint
            {
                kind = kind,
                position = lot.MultiplyPoint3x4(new Vector3(0, SidewalkTop, -frontOffset)),
                facing = lot.MultiplyVector(Vector3.back),
                street = street,
                number = NextNumber(street),
                zone = ctx.zone
            };
            if (kind == PointKind.CustomerDoor) data.customerDoors.Add(sp);
            return sp;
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
                LayLots(ctx, side, start, end, 9f, 14f, 0.15f, (lot, wdt, i) =>
                {
                    int floors = RI(2, 6);
                    var color = Pick(CarsiColors);
                    CommercialBuilding(ctx, lot, wdt, depth, floors, color, s, true);
                });
            }
            // iç avlu zemini
            ctx.batch[mConcrete].Box(Matrix4x4.Translate(ctx.c + Vector3.up * 0.1f), new Vector3(Inner * 2 - depth * 2, 0.04f, Inner * 2 - depth * 2), Vector2.one);
        }

        void CommercialBuilding(Ctx ctx, Matrix4x4 lot, float wdt, float depth, int floors, Color color, int side, bool shop)
        {
            const float ground = 4.2f, floorH = 3.2f;
            float upper = floors * floorH;
            float H = ground + upper;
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
                // vitrin camı
                ctx.batch[mShopGlass].Box(Local(lot, 0, SidewalkTop + 1.55f, -0.04f), new Vector3(wdt * 0.82f, 2.7f, 0.1f), Vector2.one);
                // kapı çerçevesi
                ctx.batch[mDark].Box(Local(lot, 0, SidewalkTop + 3.05f, -0.06f), new Vector3(wdt * 0.86f, 0.18f, 0.14f), Vector2.one);
                string street = StreetFor(ctx, side);
                storefronts.Add(new Storefront { m = lot, width = wdt, depth = depth, bx = ctx.x, bz = ctx.z, zone = ctx.zone, street = street, number = NextNumber(street) });
            }
            else
            {
                AddDoorGeometry(ctx, lot, 0);
                AddDoor(ctx, lot, side, PointKind.CustomerDoor);
            }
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
        }

        void AddDoorGeometry(Ctx ctx, Matrix4x4 lot, float setback)
        {
            ctx.batch[mDoor].Box(Local(lot, 0, SidewalkTop + 1.15f, setback - 0.03f), new Vector3(1.3f, 2.3f, 0.12f), Vector2.one);
            ctx.batch[mDark].Box(Local(lot, 0, SidewalkTop + 2.45f, setback - 0.45f), new Vector3(1.9f, 0.1f, 0.9f), Vector2.one);
        }

        // --- Çınarlı: apartmanlar, bazen zemin katta dükkan
        void ApartmentBlock(Ctx ctx)
        {
            float depth = 13f;
            for (int side = 0; side < 4; side++)
            {
                float start = side < 2 ? -Inner : -Inner + depth + 2;
                float end = side < 2 ? Inner : Inner - depth - 2;
                int s = side;
                LayLots(ctx, side, start, end, 12f, 17f, 3f, (lot, wdt, i) =>
                {
                    var color = Pick(AptColors);
                    int floors = RI(3, 8);
                    if (Chance(0.3f))
                    {
                        CommercialBuilding(ctx, lot, wdt, depth, floors, color, s, true);
                        return;
                    }
                    const float floorH = 3.2f;
                    float H = floors * floorH + 0.6f;
                    var facade = Facade(color, rnd.Next(3));
                    ctx.batch[facade].Box(Local(lot, 0, SidewalkTop + H / 2, depth / 2), new Vector3(wdt, H, depth),
                        new Vector2(1f / 12f, 1f / 12.8f), new Vector2(RI(0, 4) * 0.25f, 0), ctx.batch[mRoofFlat]);
                    // balkonlar
                    if (Chance(0.6f))
                        for (int f = 1; f < floors; f++)
                            ctx.batch[mConcrete].Box(Local(lot, 0, SidewalkTop + f * floorH + 0.05f, -0.5f), new Vector3(wdt * 0.8f, 0.14f, 1.0f), Vector2.one);
                    Parapet(ctx, lot, wdt, depth, SidewalkTop + H, Mats.Lit(color * 0.85f + new Color(0, 0, 0, 1)));
                    RoofProps(ctx, lot, wdt, depth, SidewalkTop + H);
                    AddDoorGeometry(ctx, lot, 0);
                    AddCollider(ctx, lot, new Vector3(0, SidewalkTop + H / 2, depth / 2), new Vector3(wdt, H, depth));
                    AddDoor(ctx, lot, s, PointKind.CustomerDoor);
                });
            }
            // iç bahçe
            ctx.batch[mGrass].Box(Matrix4x4.Translate(ctx.c + Vector3.up * 0.1f), new Vector3(16, 0.04f, 16), new Vector2(0.1f, 0.1f));
            Tree(ctx.batch, ctx.c + new Vector3(R(-4, 4), 0.1f, R(-4, 4)), R(1f, 1.4f));
        }

        // --- Lale / Bağlar: bahçeli evler ve villalar
        void HouseBlock(Ctx ctx, bool villa)
        {
            ctx.batch[mGrass].Box(Matrix4x4.Translate(ctx.c + Vector3.up * 0.1f), new Vector3(Inner * 2, 0.04f, Inner * 2), new Vector2(0.1f, 0.1f));
            float depth = villa ? 11f : 9f;
            float setback = villa ? 5f : 3.5f;
            bool homePlaced = false;
            for (int side = 0; side < 4; side++)
            {
                float start = side < 2 ? -Inner : -Inner + depth + setback + 1;
                float end = side < 2 ? Inner : Inner - depth - setback - 1;
                int s = side;
                LayLots(ctx, side, start, end, villa ? 15f : 10f, villa ? 22f : 13f, villa ? 6f : 3f, (lot, wdt, i) =>
                {
                    bool isHome = !homePlaced && IsHomeBlock(ctx.x, ctx.z) && s == 3 && i == 1;
                    if (isHome) homePlaced = true;
                    House(ctx, lot, wdt, depth, setback, villa, s, isHome);
                });
            }
            for (int i = 0; i < (villa ? 7 : 4); i++)
                Tree(ctx.batch, ctx.c + new Vector3(R(-10, 10), 0.1f, R(-10, 10)), R(1f, 1.6f));
            if (villa && Chance(0.6f))
            {
                // havuz
                var p = ctx.c + new Vector3(R(-4, 4), 0.12f, R(-4, 4));
                ctx.batch[mConcrete].Box(Matrix4x4.Translate(p), new Vector3(7, 0.12f, 4.2f), Vector2.one);
                ctx.batch[mWater].Box(Matrix4x4.Translate(p + Vector3.up * 0.04f), new Vector3(6.2f, 0.1f, 3.4f), Vector2.one);
            }
        }

        void House(Ctx ctx, Matrix4x4 lot, float wdt, float depth, float setback, bool villa, int side, bool isHome)
        {
            int floors = villa ? 2 : RI(1, 3);
            float floorH = 3f;
            float H = floors * floorH;
            float bw = Mathf.Min(wdt, villa ? 14f : 10f);
            var color = isHome ? Mats.Hex("f3d9a4") : Pick(HouseColors);
            var facade = Facade(color, 1);
            ctx.batch[facade].Box(Local(lot, 0, SidewalkTop + H / 2, setback + depth / 2), new Vector3(bw, H, depth),
                new Vector2(1f / 12f, 1f / 12f), new Vector2(RI(0, 4) * 0.25f, 0.06f), null, false, true);
            // çatı
            float roofH = villa ? 2.6f : 2.2f;
            ctx.batch[mRoofTile].GableRoof(Local(lot, 0, SidewalkTop + H, setback + depth / 2), bw, depth, roofH);
            if (Chance(0.6f)) ctx.batch[mRoofTile].Box(Local(lot, bw * 0.25f, SidewalkTop + H + roofH * 0.6f, setback + depth * 0.65f), new Vector3(0.6f, 1.6f, 0.6f), Vector2.one);
            AddDoorGeometry(ctx, lot, setback);
            AddCollider(ctx, lot, new Vector3(0, SidewalkTop + (H + roofH) / 2, setback + depth / 2), new Vector3(bw, H + roofH, depth));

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
            // bahçe yolu
            ctx.batch[mConcrete].Box(Local(lot, 0, 0.13f, setback / 2), new Vector3(1.4f, 0.03f, setback), Vector2.one);
            if (Chance(0.5f)) Tree(ctx.batch, lot.MultiplyPoint3x4(new Vector3(R(-wdt / 2 + 1.5f, -1.8f), 0.1f, setback * 0.5f)), R(0.8f, 1.1f));

            if (isHome)
            {
                var sp = AddDoor(ctx, lot, side, PointKind.Home);
                sp.name = "Evin";
                data.home = sp;
                // garaj ve tabela
                ctx.batch[Mats.Lit(Mats.Hex("d8d2c4"))].Box(Local(lot, bw / 2 + 2.2f, SidewalkTop + 1.5f, setback + 3), new Vector3(4.2f, 3f, 6f), Vector2.one);
                ctx.batch[mDark].Box(Local(lot, bw / 2 + 2.2f, SidewalkTop + 1.3f, setback - 0.02f), new Vector3(3.4f, 2.5f, 0.1f), Vector2.one);
                var signM = Mats.NewEmissive(Mats.Hex("2f6fd6"), Color.black);
                data.neonMats.Add(signM);
                data.neonColors.Add(Mats.Hex("4f8fff"));
                ctx.batch[signM].Box(Local(lot, 0, SidewalkTop + 2.75f, setback - 0.2f), new Vector3(2.2f, 0.5f, 0.1f), Vector2.one);
                var label = Builders.Label(root, "EVİM", lot.MultiplyPoint3x4(new Vector3(0, SidewalkTop + 2.75f, setback - 0.27f)),
                    Quaternion.LookRotation(-lot.MultiplyVector(Vector3.back)), 0.06f, Color.white);
                label.name = "EvTabela";
            }
            else AddDoor(ctx, lot, side, PointKind.CustomerDoor);
        }

        // --- Sanayi: depolar, konteynerler, tel örgü
        void IndustrialBlock(Ctx ctx)
        {
            ctx.batch[mAsphalt].Box(Matrix4x4.Translate(ctx.c + Vector3.up * 0.1f), new Vector3(Inner * 2, 0.04f, Inner * 2), new Vector2(0.15f, 0.15f));
            for (int side = 0; side < 2; side++)
            {
                var rot = Quaternion.Euler(0, SideYaw[side], 0);
                var lot = Matrix4x4.TRS(ctx.c + rot * new Vector3(R(-3, 3), 0, -Inner + 2), rot, Vector3.one);
                float wdt = R(30, 40), depth = R(14, 17), H = R(7, 10);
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
                var signM = Mats.NewEmissive(Mats.Hex("d9a32b"), Color.black);
                data.neonMats.Add(signM);
                data.neonColors.Add(Mats.Hex("ffb02e") * 0.6f);
                ctx.batch[signM].Box(Local(lot, 0, SidewalkTop + H - 1.2f, -0.08f), new Vector3(6f, 1.2f, 0.12f), Vector2.one);
                Builders.Label(root, "DEPO " + depotNo, lot.MultiplyPoint3x4(new Vector3(0, SidewalkTop + H - 1.2f, -0.16f)),
                    Quaternion.LookRotation(-lot.MultiplyVector(Vector3.back)), 0.12f, Mats.Hex("2b2d31"));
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
            var drop = new ServicePoint
            {
                kind = PointKind.DropSpot, name = "Sanayi ara sokağı", zone = ctx.zone,
                position = ctx.c + new Vector3(Inner + 2f, SidewalkTop, R(-10, 10)),
                facing = Vector3.right, street = StreetFor(ctx, 3)
            };
            data.dropSpots.Add(drop);
        }

        readonly Dictionary<Color, Material> corrugatedCache = new Dictionary<Color, Material>();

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
            var mat = Corrugated(Pick(ContainerColors));
            for (int s = 0; s < stack; s++)
            {
                var m = Matrix4x4.TRS(p + Vector3.up * (0.1f + 1.3f + s * 2.6f), Quaternion.Euler(0, yaw, 0), Vector3.one);
                ctx.batch[mat].Box(m, new Vector3(2.44f, 2.6f, 6.06f), new Vector2(0.5f, 0.5f));
            }
            var go = new GameObject("C");
            go.transform.SetParent(ctx.colliders, false);
            go.transform.position = p + Vector3.up * (0.1f + 1.3f * stack);
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.AddComponent<BoxCollider>().size = new Vector3(2.44f, 2.6f * stack, 6.06f);
        }

        // --- Liman: konteyner istifleri, vinç, rıhtım
        void PortBlock(Ctx ctx)
        {
            ctx.batch[mConcrete].Box(Matrix4x4.Translate(ctx.c + Vector3.up * 0.1f), new Vector3(Inner * 2, 0.04f, Inner * 2), new Vector2(0.1f, 0.1f));
            for (int row = -1; row <= 1; row++)
            for (int k = -2; k <= 2; k++)
            {
                if (Chance(0.25f)) continue;
                Container(ctx, ctx.c + new Vector3(k * 7.5f, 0, row * 13f), 0, RI(1, 4));
            }
            if (ctx.x == bx - 1)
            {
                // vinç
                var b = ctx.batch[Mats.Lit(Mats.Hex("d9a32b"))];
                var basePos = ctx.c + new Vector3(Inner - 4, 0, 0);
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
                position = ctx.c + new Vector3(-Inner + 1.5f, 0.14f, R(-6, 6)), facing = Vector3.left, street = StreetFor(ctx, 2)
            };
            data.depots.Add(depot);
        }

        // --- Park
        void ParkBlock(Ctx ctx)
        {
            data.parkAreas.Add(new Rect(ctx.c.x - Inner, ctx.c.z - Inner, Inner * 2, Inner * 2));
            ctx.batch[mGrass].Box(Matrix4x4.Translate(ctx.c + Vector3.up * 0.1f), new Vector3(Inner * 2, 0.04f, Inner * 2), new Vector2(0.1f, 0.1f));
            // çapraz yürüyüş yolları
            ctx.batch[mDirt].Box(Matrix4x4.Translate(ctx.c + Vector3.up * 0.13f), new Vector3(Inner * 2, 0.03f, 4f), new Vector2(0.25f, 0.25f));
            ctx.batch[mDirt].Box(Matrix4x4.Translate(ctx.c + Vector3.up * 0.13f), new Vector3(4f, 0.03f, Inner * 2), new Vector2(0.25f, 0.25f));
            // çeşme
            ctx.batch[mConcrete].Cylinder(Matrix4x4.Translate(ctx.c + Vector3.up * 0.4f), 4.5f, 0.6f, 12);
            ctx.batch[mWater].Cylinder(Matrix4x4.Translate(ctx.c + Vector3.up * 0.62f), 4f, 0.2f, 12);
            ctx.batch[mConcrete].Cylinder(Matrix4x4.Translate(ctx.c + Vector3.up * 1.4f), 0.5f, 2f, 8);
            ctx.batch[mWater].Cylinder(Matrix4x4.Translate(ctx.c + Vector3.up * 2.5f), 1.2f, 0.3f, 10);
            AddCollider(ctx, Matrix4x4.identity, ctx.c + Vector3.up * 0.4f, new Vector3(8.5f, 0.8f, 8.5f));
            for (int i = 0; i < 26; i++)
            {
                var p = ctx.c + new Vector3(R(-Inner + 2, Inner - 2), 0.1f, R(-Inner + 2, Inner - 2));
                if (Mathf.Abs(p.x - ctx.c.x) < 4 || Mathf.Abs(p.z - ctx.c.z) < 4) continue;
                if (Chance(0.3f)) Cypress(ctx.batch, p, R(0.9f, 1.3f));
                else Tree(ctx.batch, p, R(1f, 1.7f));
            }
            for (int k = 0; k < 4; k++)
            {
                var dir = Quaternion.Euler(0, k * 90, 0);
                Bench(ctx.batch, ctx.c + dir * new Vector3(3.4f, 0.1f, 9f), k * 90 + 90);
                Lamp(ctx, ctx.c + dir * new Vector3(3f, 0.1f, 16f), k * 90);
            }
            string parkName = ctx.z > bz / 2 ? "Çınaraltı Parkı" : "Sahil Parkı";
            data.dropSpots.Add(new ServicePoint
            {
                kind = PointKind.DropSpot, name = parkName + ", çeşme başı", zone = Zone.Park,
                position = ctx.c + new Vector3(0, 0.14f, -6.5f), facing = Vector3.back, street = parkName
            });
            data.dropSpots.Add(new ServicePoint
            {
                kind = PointKind.DropSpot, name = parkName + ", arka bank", zone = Zone.Park,
                position = ctx.c + new Vector3(-12, 0.14f, 12), facing = Vector3.left, street = parkName
            });
        }

        // --- Benzinlik
        void GasBlock(Ctx ctx)
        {
            ctx.batch[mAsphalt].Box(Matrix4x4.Translate(ctx.c + Vector3.up * 0.1f), new Vector3(Inner * 2, 0.04f, Inner * 2), new Vector2(0.15f, 0.15f));
            var c = ctx.c + new Vector3(0, 0, -8);
            var red = Mats.Lit(Mats.Hex("c0392b"), 0.4f);
            var white = Mats.Lit(Mats.Hex("f2f2f2"));
            // sundurma
            ctx.batch[white].Box(Matrix4x4.Translate(c + Vector3.up * 5.4f), new Vector3(18, 0.6f, 11), Vector2.one);
            ctx.batch[red].Box(Matrix4x4.Translate(c + Vector3.up * 5.05f), new Vector3(18.2f, 0.25f, 11.2f), Vector2.one);
            foreach (var dx in new[] { -6f, 6f })
            {
                ctx.batch[white].Box(Matrix4x4.Translate(c + new Vector3(dx, 2.6f, 0)), new Vector3(0.5f, 5.2f, 0.5f), Vector2.one);
                // pompa adası
                ctx.batch[mConcrete].Box(Matrix4x4.Translate(c + new Vector3(dx, 0.2f, 0)), new Vector3(1.4f, 0.25f, 4f), Vector2.one);
                ctx.batch[red].Box(Matrix4x4.Translate(c + new Vector3(dx, 1.0f, 0)), new Vector3(0.8f, 1.6f, 1.2f), Vector2.one);
                AddCollider(ctx, Matrix4x4.identity, c + new Vector3(dx, 1.0f, 0), new Vector3(1.0f, 2f, 1.4f));
            }
            var neon = Mats.NewEmissive(Mats.Hex("c0392b"), Color.black);
            data.neonMats.Add(neon);
            data.neonColors.Add(Mats.Hex("ff4433"));
            ctx.batch[neon].Box(Matrix4x4.Translate(c + new Vector3(0, 5.4f, -5.6f)), new Vector3(8f, 0.55f, 0.1f), Vector2.one);
            Builders.Label(root, "AKARYAKIT", c + new Vector3(0, 5.4f, -5.68f), Quaternion.identity, 0.08f, Color.white);
            // market binası
            var shopLot = Matrix4x4.TRS(ctx.c + new Vector3(0, 0, Inner - 12), Quaternion.identity, Vector3.one);
            ctx.batch[Facade(Mats.Hex("eeeeee"), 2)].Box(Local(shopLot, 0, SidewalkTop + 2, 6), new Vector3(16, 4, 12), new Vector2(1f / 12f, 1f / 12.8f), default, ctx.batch[mRoofFlat]);
            AddCollider(ctx, shopLot, new Vector3(0, 2, 6), new Vector3(16, 4, 12));
            data.gasStation = new ServicePoint
            {
                kind = PointKind.GasStation, name = "Benzinlik", zone = ctx.zone,
                position = c + new Vector3(-6, 0.14f, -3.2f), facing = Vector3.back, street = StreetFor(ctx, 0)
            };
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
                float yaw = Mathf.Atan2(sx, sz) * Mathf.Rad2Deg;
                Lamp(ctx, p, yaw);
            }
            if (ctx.zone == Zone.Liman || ctx.zone == Zone.Sanayi) return;
            for (int side = 0; side < 4; side++)
            {
                var rot = Quaternion.Euler(0, SideYaw[side], 0);
                // kenar ortası lambası
                Lamp(ctx, ctx.c + rot * new Vector3(0, SidewalkTop, -edge), SideYaw[side] + 180);
                // ağaçlar
                if (ctx.zone != Zone.Carsi || Chance(0.5f))
                    for (float t = -18; t <= 18; t += 12)
                    {
                        if (Mathf.Abs(t) < 3) continue;
                        if (ctx.zone == Zone.Carsi || Chance(0.4f)) Tree(ctx.batch, ctx.c + rot * new Vector3(t + R(-1, 1), SidewalkTop, -edge + 0.2f), R(0.75f, 1f));
                        else Cypress(ctx.batch, ctx.c + rot * new Vector3(t, SidewalkTop, -edge + 0.2f), R(0.7f, 0.9f));
                    }
                if (Chance(0.5f)) Bench(ctx.batch, ctx.c + rot * new Vector3(R(-12, 12), SidewalkTop, -Inner - 0.7f), SideYaw[side] + 180);
                if (Chance(0.6f)) ctx.batch[Mats.Lit(Mats.Hex("2f6b3a"))].Cylinder(Matrix4x4.Translate(ctx.c + rot * new Vector3(R(-15, 15), SidewalkTop + 0.45f, -edge + 0.3f)), 0.3f, 0.9f, 8);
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
            data.lampHeads.Add(head - Vector3.up * 0.2f);
            var go = new GameObject("C");
            go.transform.SetParent(ctx.colliders, false);
            go.transform.position = p + Vector3.up * 2.8f;
            go.AddComponent<BoxCollider>().size = new Vector3(0.25f, 5.6f, 0.25f);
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

        // ------------------------------------------------------------------ Dükkanlar ve restoranlar

        static readonly (string name, Color color, string[] menu)[] RestaurantDefs =
        {
            ("Usta Dönerci", Mats.Hex("d35400"), new[] { "Tavuk Dürüm", "Et Döner Porsiyon", "İskender" }),
            ("Napoli Pizza", Mats.Hex("c0392b"), new[] { "Karışık Pizza", "Margarita", "Sucuklu Pizza" }),
            ("Burger Durağı", Mats.Hex("e67e22"), new[] { "Cheeseburger Menü", "Tavuk Burger", "Patates Kızartması" }),
            ("Karadeniz Pide", Mats.Hex("27ae60"), new[] { "Kıymalı Pide", "Kaşarlı Pide", "Lahmacun x3" }),
            ("Tatlı Köşe", Mats.Hex("b03a6a"), new[] { "Künefe", "Baklava", "Sütlaç" }),
            ("Kahve Durağı", Mats.Hex("6d4c41"), new[] { "Latte + Simit", "Türk Kahvesi", "Sandviç" }),
            ("Ana Eli Ev Yemekleri", Mats.Hex("8e44ad"), new[] { "Kuru Fasulye Pilav", "Karnıyarık", "Mercimek Çorbası" }),
            ("Kebap Sarayı", Mats.Hex("a93226"), new[] { "Adana Kebap", "Urfa Kebap", "Beyti" }),
            ("Mantı Evi", Mats.Hex("2e86c1"), new[] { "Kayseri Mantısı", "Gözleme", "Ayran x2" }),
            ("Balıkçı Yalı", Mats.Hex("1f618d"), new[] { "Balık Ekmek", "Midye Dolma", "Hamsi Tava" }),
            ("Çiğköfteci Mehmet", Mats.Hex("7b241c"), new[] { "Çiğköfte Dürüm", "Çiğköfte Porsiyon" }),
            ("Sushi Go", Mats.Hex("17202a"), new[] { "Sushi Seti", "Noodle" }),
        };

        static readonly (string name, Color color)[] ShopDefs =
        {
            ("MARKET", Mats.Hex("2e86c1")), ("ECZANE", Mats.Hex("c0392b")), ("BERBER", Mats.Hex("34495e")),
            ("FIRIN", Mats.Hex("b9770e")), ("KIRTASİYE", Mats.Hex("16a085")), ("TELEFONCU", Mats.Hex("2c3e50")),
            ("ÇİÇEKÇİ", Mats.Hex("b03a6a")), ("MANAV", Mats.Hex("27ae60")), ("KUAFÖR", Mats.Hex("8e44ad")),
            ("BÜFE", Mats.Hex("d4ac0d")), ("KASAP", Mats.Hex("922b21")), ("OPTİK", Mats.Hex("1f618d"))
        };

        void BuildShops()
        {
            var batch = new BatchSet();
            var shopRoot = new GameObject("Dukkanlar").transform;
            shopRoot.SetParent(root, false);

            // restoranları farklı bloklara dağıt
            var order = new List<int>();
            for (int i = 0; i < storefronts.Count; i++) order.Add(i);
            for (int i = order.Count - 1; i > 0; i--) { int k = rnd.Next(i + 1); (order[i], order[k]) = (order[k], order[i]); }
            var chosen = new HashSet<int>();
            var usedBlocks = new HashSet<int>();
            foreach (int idx in order)
            {
                if (chosen.Count >= RestaurantDefs.Length) break;
                var sf = storefronts[idx];
                int blockKey = sf.bx * 100 + sf.bz;
                if (usedBlocks.Contains(blockKey) && usedBlocks.Count < 9) continue;
                usedBlocks.Add(blockKey);
                chosen.Add(idx);
            }

            int r = 0;
            for (int i = 0; i < storefronts.Count; i++)
            {
                var sf = storefronts[i];
                bool isRest = chosen.Contains(i);
                string title;
                Color color;
                if (isRest)
                {
                    var def = RestaurantDefs[r++];
                    title = def.name;
                    color = def.color;
                    var sp = new ServicePoint
                    {
                        kind = PointKind.Restaurant, name = def.name, menu = def.menu, brand = def.color, zone = sf.zone,
                        position = sf.m.MultiplyPoint3x4(new Vector3(0, SidewalkTop, -1.8f)), facing = sf.m.MultiplyVector(Vector3.back),
                        street = sf.street, number = sf.number
                    };
                    data.restaurants.Add(sp);
                    // dışarıdaki masa-sandalye
                    for (int t = -1; t <= 1; t += 2)
                    {
                        var tp = sf.m.MultiplyPoint3x4(new Vector3(t * sf.width * 0.3f, SidewalkTop, -2.6f));
                        batch[mBench].Cylinder(Matrix4x4.Translate(tp + Vector3.up * 0.75f), 0.45f, 0.05f, 8);
                        batch[mPole].Cylinder(Matrix4x4.Translate(tp + Vector3.up * 0.37f), 0.05f, 0.74f, 4);
                    }
                }
                else
                {
                    var def = Pick(ShopDefs);
                    title = def.name;
                    color = def.color;
                }

                // tente
                var awning = Mats.Lit(color, 0.3f);
                batch[awning].Box(sf.m * Matrix4x4.TRS(new Vector3(0, SidewalkTop + 3.0f, -0.75f), Quaternion.Euler(-14, 0, 0), Vector3.one),
                    new Vector3(sf.width * 0.92f, 0.08f, 1.5f), Vector2.one);
                // tabela (gece neon)
                var signMat = Mats.NewEmissive(color, Color.black);
                data.neonMats.Add(signMat);
                data.neonColors.Add(Color.Lerp(color, Color.white, 0.35f) * (isRest ? 1.6f : 0.8f));
                batch[signMat].Box(sf.m * Matrix4x4.Translate(new Vector3(0, SidewalkTop + 3.72f, -0.12f)),
                    new Vector3(sf.width * (isRest ? 0.8f : 0.6f), 0.7f, 0.14f), Vector2.one);
                var pos = sf.m.MultiplyPoint3x4(new Vector3(0, SidewalkTop + 3.72f, -0.2f));
                var rot = Quaternion.LookRotation(-sf.m.MultiplyVector(Vector3.back));
                float size = Mathf.Min(0.07f, sf.width * 0.8f / Mathf.Max(4, title.Length) * 0.16f);
                Builders.Label(shopRoot, UpperTR(title), pos, rot, size, Color.white);
            }
            batch.Flush(shopRoot, "Dukkan");
        }

        // ------------------------------------------------------------------ Şehir dışı

        void BuildSurroundings(float maxX, float maxZ)
        {
            var batch = new BatchSet();
            var outRoot = new GameObject("Cevre").transform;
            outRoot.SetParent(root, false);
            float e = RoadWidth / 2;

            // doğuda kumsal ve deniz
            float beachX = maxX + e;
            batch[mSand].Box(Matrix4x4.Translate(new Vector3(beachX + 25, 0.03f, maxZ / 2)), new Vector3(50, 0.06f, maxZ + 400), Vector2.one);
            batch[mConcrete].Box(Matrix4x4.Translate(new Vector3(beachX + 6, 0.6f, pitch * 1.5f)), new Vector3(12, 1.2f, pitch * 3 + 10), Vector2.one);
            batch[mSea].Quad(new Vector3(beachX + 50, -0.2f, -1200), new Vector3(beachX + 50, -0.2f, 1800), new Vector3(beachX + 2400, -0.2f, 1800), new Vector3(beachX + 2400, -0.2f, -1200));
            for (int i = 0; i < 18; i++)
                Cypress(batch, new Vector3(beachX + R(30, 46), 0.05f, R(pitch * 3.5f, maxZ + 50)), R(0.9f, 1.2f));

            // şehir çevresinde ağaç kuşağı ve tepeler
            for (int i = 0; i < 160; i++)
            {
                float ang = R(0, Mathf.PI * 2);
                float rad = R(maxX * 0.62f, maxX * 0.9f);
                var p = new Vector3(maxX / 2 + Mathf.Cos(ang) * rad, 0, maxZ / 2 + Mathf.Sin(ang) * rad);
                if (p.x > beachX - 5 || (p.x > -e - 4 && p.x < maxX + e + 4 && p.z > -e - 4 && p.z < maxZ + e + 4)) continue;
                if (Chance(0.3f)) Cypress(batch, p, R(1f, 1.4f));
                else Tree(batch, p, R(1.2f, 2f));
            }
            for (int i = 0; i < 26; i++)
            {
                float ang = R(Mathf.PI * 0.55f, Mathf.PI * 1.95f);
                float rad = R(maxX * 0.95f, maxX * 1.3f);
                var p = new Vector3(maxX / 2 + Mathf.Cos(ang) * rad, -2, maxZ / 2 + Mathf.Sin(ang) * rad);
                if (p.x > beachX) continue;
                batch[mHill].Mountain(Matrix4x4.Translate(p), R(60, 120), R(18, 45), rnd.Next());
            }
            // uzak dağlar (referanstaki mor tonlar)
            for (int i = 0; i < 30; i++)
            {
                float ang = R(Mathf.PI * 0.5f, Mathf.PI * 2.0f);
                float rad = R(maxX * 1.6f, maxX * 2.4f);
                var p = new Vector3(maxX / 2 + Mathf.Cos(ang) * rad, -5, maxZ / 2 + Mathf.Sin(ang) * rad);
                batch[Chance(0.5f) ? mMountain : mMountain2].Mountain(Matrix4x4.Translate(p), R(220, 380), R(160, 360), rnd.Next());
            }
            batch.Flush(outRoot, "Cevre", true);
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
