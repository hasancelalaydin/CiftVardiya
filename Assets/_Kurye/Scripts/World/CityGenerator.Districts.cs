using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Özel bölgeler: sahil (yüksek binalar, kumsal, iskele), karakol, içine girilen tamirhane garajı,
    /// oyuncunun apartman dairesi (2. kat, merdiven, açılır kapı) ve benzinlik süslemeleri.
    /// </summary>
    public partial class CityGenerator
    {
        static readonly (int x, int z) PoliceBlock = (5, 6);
        /// <summary>İçine motorla girilen tamirhaneler: blok -> (kenar, parsel sırası).</summary>
        static readonly Dictionary<(int, int), (int side, int idx)> MechanicLots = new Dictionary<(int, int), (int, int)>
        {
            [(2, 5)] = (0, 1),   // benzinliğin karşısı
            [(6, 4)] = (1, 1),   // doğu, sahile yakın
        };

        /// <summary>Sahil: doğu kıyısındaki iki sıra blok (liman ile Bağlar tepesi arası).</summary>
        bool IsSahil(int x, int z) => x >= bx - 2 && z >= 3 && z <= 5;

        static readonly Color[] TowerColors =
        {
            Mats.Hex("9fb8c9"), Mats.Hex("b8c4cc"), Mats.Hex("8fa9bf"), Mats.Hex("c9d3d8"), Mats.Hex("a7b7a9"), Mats.Hex("d6cfc2")
        };
        static readonly string[] TowerNames =
        {
            "SAHİL REZİDANS", "DENİZ KULE", "MAVİ PLAZA", "PANORAMA", "YILDIZ KULE", "MARİNA EVLERİ", "KORDON SİTESİ", "DALGA TOWER"
        };
        int towerName;

        // ------------------------------------------------------------------ sahil: yüksek binalar

        void SahilBlock(Ctx ctx)
        {
            const float depth = 16f;
            for (int side = 0; side < 4; side++)
            {
                float start = side < 2 ? -Inner : -Inner + depth + 2;
                float end = side < 2 ? Inner : Inner - depth - 2;
                int s = side;
                LayLots(ctx, side, start, end, 15f, 21f, 4f, depth, (lot, wdt, i) => Tower(ctx, lot, wdt, depth, s));
            }
            if (ctx.diag) return;
            // iç avlu: çim, havuz, şezlong, palmiye
            var c = ctx.c;
            GroundPatch(ctx, mGrass, c + Vector3.up * 0.1f, new Vector2(15, 15), 0.04f, new Vector2(0.1f, 0.1f));
            ctx.batch[mConcrete].Box(Matrix4x4.Translate(c + Vector3.up * 0.18f), new Vector3(9f, 0.16f, 5.6f), Vector2.one);
            ctx.batch[mWater].Box(Matrix4x4.Translate(c + Vector3.up * 0.22f), new Vector3(8f, 0.1f, 4.6f), Vector2.one);
            for (int k = 0; k < 3; k++) Lounger(ctx.batch, c + new Vector3(-3f + k * 3f, 0.12f, -4.4f), 0f, Pick(LoungerColors));
            foreach (var d in new[] { new Vector3(-6, 0, -6), new Vector3(6, 0, -6), new Vector3(-6, 0, 6), new Vector3(6, 0, 6) })
                Palm(ctx, c + d + Vector3.up * 0.1f, R(0.85f, 1.05f));
        }

        /// <summary>Yüksek bina: iki katlık kaide (dükkân ya da camlı lobi), geri çekilmiş kule, çatıda helipad / anten.</summary>
        void Tower(Ctx ctx, Matrix4x4 lot, float wdt, float depth, int side)
        {
            const float podiumH = 4.4f, floorH = 3.2f;
            int floors = RI(9, 18);
            float towerH = floors * floorH, H = podiumH + towerH;
            bool shop = Chance(0.45f);
            BeginBuilding(ctx, lot, wdt, 0, depth);
            var color = Pick(TowerColors);
            var facade = Facade(color, rnd.Next(3));
            var pc = color * 0.72f;
            pc.a = 1f;
            var podium = Mats.Lit(pc);
            var b = ctx.batch;
            b[podium].Box(Local(lot, 0, SidewalkTop + podiumH / 2, depth / 2), new Vector3(wdt, podiumH, depth), Vector2.one, default, b[mRoofFlat]);
            // kule: önden 1.2 m geride, yanlardan 0.6 m içeride
            float tw = wdt - 1.2f, td = depth - 2.0f;
            var tl = lot * Matrix4x4.Translate(new Vector3(0, 0, 1.2f));
            b[facade].Box(Local(tl, 0, SidewalkTop + podiumH + towerH / 2, td / 2), new Vector3(tw, towerH, td),
                new Vector2(1f / 12f, 1f / 12.8f), new Vector2(RI(0, 4) * 0.25f, 0), b[mRoofFlat]);
            // köşe dikmeleri ve her dört katta kat bandı
            foreach (float sx in new[] { -1f, 1f })
                b[mWhite].Box(Local(tl, sx * tw / 2, SidewalkTop + podiumH + towerH / 2, -0.05f), new Vector3(0.45f, towerH, 0.3f), Vector2.one);
            for (int f = 4; f < floors; f += 4)
                b[mWhite].Box(Local(tl, 0, SidewalkTop + podiumH + f * floorH, td / 2), new Vector3(tw + 0.24f, 0.22f, td + 0.24f), Vector2.one);
            float top = SidewalkTop + H;
            Parapet(ctx, tl, tw, td, top, mWhite);
            b[mConcrete].Box(Local(tl, R(-tw / 5, tw / 5), top + 1.4f, td * 0.62f), new Vector3(3.6f, 2.8f, 3.2f), Vector2.one);
            if (floors >= 15)
            {
                // helipad: koyu daire, beyaz H
                var hp = Local(tl, 0, top + 0.06f, td * 0.32f);
                b[mDark].Cylinder(hp, Mathf.Min(tw, td) * 0.3f, 0.1f, 16);
                b[mWhite].Box(hp * Matrix4x4.Translate(new Vector3(-0.9f, 0.06f, 0)), new Vector3(0.35f, 0.04f, 2.4f), Vector2.one);
                b[mWhite].Box(hp * Matrix4x4.Translate(new Vector3(0.9f, 0.06f, 0)), new Vector3(0.35f, 0.04f, 2.4f), Vector2.one);
                b[mWhite].Box(hp * Matrix4x4.Translate(new Vector3(0, 0.06f, 0)), new Vector3(1.8f, 0.04f, 0.35f), Vector2.one);
            }
            else
            {
                b[mPole].Cylinder(Local(tl, tw * 0.3f, top + 4f, td * 0.4f), 0.08f, 8f, 5);
                var warn = Neon(Mats.Hex("aa1111"), Mats.Hex("ff2a1a") * 2f);
                b[warn].Box(Local(tl, tw * 0.3f, top + 8.1f, td * 0.4f), new Vector3(0.3f, 0.3f, 0.3f), Vector2.one);
            }
            AddCollider(ctx, lot, new Vector3(0, SidewalkTop + podiumH / 2, depth / 2), new Vector3(wdt, podiumH, depth));
            AddCollider(ctx, tl, new Vector3(0, SidewalkTop + podiumH + towerH / 2, td / 2), new Vector3(tw, towerH, td));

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
                // camlı lobi, saçak, bina adı
                b[Mats.Lit(Mats.Hex("1d2a36"), 0.85f)].Box(Local(lot, 0, SidewalkTop + 1.6f, -0.05f), new Vector3(wdt * 0.7f, 3.0f, 0.08f), Vector2.one);
                int panes = Mathf.Max(2, Mathf.RoundToInt(wdt * 0.7f / 1.5f));
                for (int k = 0; k <= panes; k++)
                    b[mMetal].Box(Local(lot, -wdt * 0.35f + k * wdt * 0.7f / panes, SidewalkTop + 1.6f, -0.1f), new Vector3(0.06f, 3.0f, 0.06f), Vector2.one);
                b[mWhite].Box(Local(lot, 0, SidewalkTop + 3.35f, -1.1f), new Vector3(6f, 0.2f, 2.2f), Vector2.one);
                foreach (float sx in new[] { -2.8f, 2.8f })
                    b[mMetal].Cylinder(Local(lot, sx, SidewalkTop + 1.65f, -2.0f), 0.07f, 3.3f, 6);
                string name = TowerNames[towerName++ % TowerNames.Length];
                var sign = Neon(Mats.Hex("1f4f7a"), Mats.Hex("5fb0ff") * 0.6f);
                b[sign].Box(Local(lot, 0, SidewalkTop + 3.95f, -0.12f), new Vector3(Mathf.Min(wdt * 0.8f, 9f), 0.7f, 0.12f), Vector2.one);
                Label(root, name, lot.MultiplyPoint3x4(new Vector3(0, SidewalkTop + 3.95f, -0.2f)),
                    Quaternion.LookRotation(lot.MultiplyVector(Vector3.forward)), Mathf.Min(0.06f, wdt * 0.7f / Mathf.Max(6, name.Length) * 0.16f), Color.white);
                AddDoor(ctx, lot, side, PointKind.CustomerDoor);
            }
            EndRigid(ctx);
        }

        // ------------------------------------------------------------------ palmiye, şezlong, şemsiye

        static readonly Color[] LoungerColors = { Mats.Hex("f2f2f2"), Mats.Hex("2e86c1"), Mats.Hex("f4d03f"), Mats.Hex("e74c3c") };
        static readonly Color[] UmbrellaColors = { Mats.Hex("e74c3c"), Mats.Hex("2e86c1"), Mats.Hex("f39c12"), Mats.Hex("16a085"), Mats.Hex("8e44ad") };

        void Palm(Ctx ctx, Vector3 p, float s)
        {
            Palm(ctx.batch, p, s);
            TrunkCollider(ctx, p, 0.22f * s, 5.5f * s);
        }

        /// <summary>Hafif eğik gövde, sarkık yapraklar, hindistan cevizleri.</summary>
        void Palm(BatchSet batch, Vector3 p, float s)
        {
            var trunkM = Mats.Lit(Mats.Hex("8b6b47"));
            var leafM = mLeaves[Chance(0.5f) ? 1 : 3];
            float h = R(5.6f, 6.8f) * s;
            var tilt = Quaternion.Euler(0, R(0, 360), 0) * Quaternion.Euler(R(3, 9), 0, 0);
            var axis = tilt * Vector3.up;
            batch[trunkM].Cylinder(Matrix4x4.TRS(p + axis * (h / 2), tilt, Vector3.one), 0.2f * s, h, 7, false, 0.14f * s);
            // gövde halkaları
            for (int k = 1; k < 6; k++)
                batch[trunkM].Cylinder(Matrix4x4.TRS(p + axis * (h * k / 6f), tilt, Vector3.one), 0.215f * s - k * 0.01f * s, 0.12f * s, 7);
            var crown = p + axis * h;
            int n = 8;
            float a0 = R(0, 45);
            for (int k = 0; k < n; k++)
            {
                float a = a0 + k * 360f / n + R(-8, 8);
                var rot = Quaternion.Euler(0, a, 0) * Quaternion.Euler(R(18, 34), 0, 0);
                var mid = crown + rot * Vector3.forward * (1.3f * s);
                batch[leafM].Box(Matrix4x4.TRS(mid, rot, Vector3.one), new Vector3(0.55f * s, 0.05f, 2.7f * s), Vector2.one);
                // yaprağın ucu daha da sarkar
                var rot2 = Quaternion.Euler(0, a, 0) * Quaternion.Euler(R(45, 60), 0, 0);
                batch[leafM].Box(Matrix4x4.TRS(crown + rot * Vector3.forward * (2.55f * s) + rot2 * Vector3.forward * (0.55f * s), rot2, Vector3.one),
                    new Vector3(0.4f * s, 0.05f, 1.1f * s), Vector2.one);
            }
            batch[leafM].Blob(Matrix4x4.Translate(crown + Vector3.up * 0.15f), new Vector3(0.45f, 0.35f, 0.45f) * s, rnd.Next(), 0.2f);
            var nut = Mats.Lit(Mats.Hex("5a3d22"));
            for (int k = 0; k < 3; k++)
                batch[nut].Blob(Matrix4x4.Translate(crown + Quaternion.Euler(0, k * 120 + a0, 0) * Vector3.forward * 0.22f * s - Vector3.up * 0.25f * s),
                    Vector3.one * 0.13f * s, rnd.Next(), 0.1f);
        }

        /// <summary>Şezlong: yatak + eğik sırtlık + ayaklar. yaw: ayak ucunun baktığı yön.</summary>
        void Lounger(BatchSet batch, Vector3 p, float yaw, Color color)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            var m = Matrix4x4.TRS(p, rot, Vector3.one);
            var cm = Mats.Lit(color, 0.3f);
            batch[cm].Box(m * Matrix4x4.Translate(new Vector3(0, 0.32f, 0.25f)), new Vector3(0.62f, 0.07f, 1.3f), Vector2.one);
            batch[cm].Box(m * Matrix4x4.TRS(new Vector3(0, 0.55f, -0.62f), Quaternion.Euler(-48, 0, 0), Vector3.one), new Vector3(0.62f, 0.07f, 0.7f), Vector2.one);
            foreach (float sx in new[] { -0.27f, 0.27f })
            foreach (float sz in new[] { -0.3f, 0.8f })
                batch[mMetal].Box(m * Matrix4x4.Translate(new Vector3(sx, 0.15f, sz)), new Vector3(0.04f, 0.3f, 0.04f), Vector2.one);
        }

        void Umbrella(BatchSet batch, Vector3 p, Color color)
        {
            batch[mWhite].Cylinder(Matrix4x4.Translate(p + Vector3.up * 1.25f), 0.035f, 2.5f, 5);
            batch[Awning(color)].Cone(Matrix4x4.Translate(p + Vector3.up * 2.35f), 1.6f, 0.55f, 10);
            batch[mWhite].Cylinder(Matrix4x4.Translate(p + Vector3.up * 2.92f), 0.05f, 0.1f, 5);
        }

        // ------------------------------------------------------------------ sahil: kumsal, yürüyüş yolu, iskele

        /// <summary>
        /// Sahil bloklarının karşısındaki kumsal: lambalı yürüyüş yolu (yaya halkası), palmiyeler, şemsiye ve şezlonglar,
        /// cankurtaran kulesi, voleybol filesi, plaj büfesi; denizde iskele ve tekneler. Gece teslim noktaları ve
        /// plajdaki müşteriler (şemsiye numarasına teslim) eklenir.
        /// </summary>
        void BuildBeach(float maxX, float maxZ)
        {
            var batch = new BatchSet();
            var br = new GameObject("Plaj").transform;
            br.SetParent(root, false);
            var cols = new GameObject("PlajCarpisma").transform;
            cols.SetParent(br, false);
            var ctx = new Ctx { batch = batch, colliders = cols, zone = Zone.Sahil };
            float bxw = maxX + RoadWidth / 2;               // kumsalın başladığı yer (doğu caddesinin kenarı)
            float zA = 3 * pitch - RoadWidth / 2, zB = 6 * pitch + RoadWidth / 2;
            float zm = (zA + zB) / 2;

            // yürüyüş yolu (kaldırım dokusu), kum tarafında bordür
            batch[mWalk].Box(Matrix4x4.Translate(new Vector3(bxw + 3.5f, SidewalkTop / 2, zm)), new Vector3(7f, SidewalkTop, zB - zA), new Vector2(0.5f, 0.5f));
            batch[mConcrete].Box(Matrix4x4.Translate(new Vector3(bxw + 7.1f, 0.15f, zm)), new Vector3(0.3f, 0.3f, zB - zA), Vector2.one);
            var loop = new[]
            {
                new Vector3(bxw + 1.6f, SidewalkTop, zA + 2), new Vector3(bxw + 1.6f, SidewalkTop, zB - 2),
                new Vector3(bxw + 5.6f, SidewalkTop, zB - 2), new Vector3(bxw + 5.6f, SidewalkTop, zA + 2)
            };
            data.sidewalkLoops.Add(loop);
            data.sidewalkLoopZones.Add(Zone.Sahil);
            data.sidewalkLoops.Add(loop);
            data.sidewalkLoopZones.Add(Zone.Sahil);
            for (float z = zA + 6; z < zB - 4; z += 16)
            {
                Lamp(ctx, new Vector3(bxw + 0.8f, SidewalkTop, z), -90f);
                Bench(batch, new Vector3(bxw + 6.3f, SidewalkTop, z + 8), -90f);
                Palm(ctx, new Vector3(bxw + 8.6f, 0.05f, z + R(-2, 2)), R(0.9f, 1.15f));
                if (Chance(0.5f)) batch[Mats.Lit(Mats.Hex("2f6b3a"))].Cylinder(Matrix4x4.Translate(new Vector3(bxw + 6.4f, SidewalkTop + 0.45f, z + 3)), 0.3f, 0.9f, 8);
            }

            // şemsiye ve şezlong kümeleri; bazılarında müşteri bekler (şemsiye numarası)
            int umbrella = 0;
            var spots = new List<Vector3>();
            for (float z = zA + 12; z < zB - 10; z += 13)
            foreach (float x in new[] { 16f, 24f, 32f })
            {
                if (!Chance(0.72f)) continue;
                var p = new Vector3(bxw + x + R(-1.2f, 1.2f), 0.06f, z + R(-2, 2));
                Umbrella(batch, p, Pick(UmbrellaColors));
                var lc = Pick(LoungerColors);
                Lounger(batch, p + new Vector3(-0.8f, 0, 0.6f), 90f, lc);
                Lounger(batch, p + new Vector3(-0.8f, 0, -0.6f), 90f, lc);
                if (Chance(0.4f)) batch[Mats.Lit(Pick(UmbrellaColors), 0.1f)].Box(Matrix4x4.Translate(p + new Vector3(1.3f, 0.02f, 0)), new Vector3(1.8f, 0.02f, 0.9f), Vector2.one);
                umbrella++;
                spots.Add(p);
                if (Chance(0.35f)) data.sunbathers.Add(new SeatSpot { position = p + new Vector3(1.3f, 0.12f, 0), yaw = 90f, zone = Zone.Sahil });
            }
            // plaj müşterileri: şemsiyenin önünde (yürüyüş yolu tarafında) beklerler
            for (int k = 0; k < spots.Count && k < 4; k++)
            {
                var p = spots[(k * 7) % spots.Count];
                data.customerDoors.Add(new ServicePoint
                {
                    kind = PointKind.CustomerDoor, position = p + new Vector3(-2.4f, 0, 0), facing = Vector3.left,
                    street = $"Plaj, şemsiye {(k * 7) % spots.Count + 1}", number = 0, zone = Zone.Sahil
                });
            }

            // cankurtaran kulesi
            var lg = new Vector3(bxw + 28f, 0.05f, zm + 6f);
            var wood = Mats.Lit(Mats.Hex("b08a5a"));
            foreach (float sx in new[] { -0.9f, 0.9f })
            foreach (float sz in new[] { -0.9f, 0.9f })
                batch[wood].Box(Matrix4x4.Translate(lg + new Vector3(sx, 1.4f, sz)), new Vector3(0.15f, 2.8f, 0.15f), Vector2.one);
            batch[wood].Box(Matrix4x4.Translate(lg + Vector3.up * 2.85f), new Vector3(2.4f, 0.12f, 2.4f), Vector2.one);
            batch[mRed].Box(Matrix4x4.Translate(lg + Vector3.up * 3.7f), new Vector3(1.9f, 1.6f, 1.9f), Vector2.one);
            batch[mWhite].Box(Matrix4x4.Translate(lg + Vector3.up * 3.75f), new Vector3(1.95f, 0.35f, 1.95f), Vector2.one);
            batch[mRed].Box(Matrix4x4.Translate(lg + Vector3.up * 4.65f), new Vector3(2.4f, 0.15f, 2.4f), Vector2.one);
            for (int k = 0; k < 8; k++)
                batch[wood].Box(Matrix4x4.TRS(lg + new Vector3(-1.6f - k * 0.15f, 0.2f + k * 0.34f, 0), Quaternion.identity, Vector3.one), new Vector3(0.3f, 0.05f, 0.8f), Vector2.one);
            AddCollider(ctx, Matrix4x4.identity, lg + Vector3.up * 2f, new Vector3(2.2f, 4f, 2.2f));
            Builders.Label(br, "CANKURTARAN", lg + new Vector3(-0.98f, 3.75f, 0), Quaternion.Euler(0, 90, 0), 0.02f, Color.white);
            data.dropSpots.Add(new ServicePoint
            {
                kind = PointKind.DropSpot, name = "Sahil, cankurtaran kulesi arkası", zone = Zone.Sahil,
                position = lg + new Vector3(2.2f, 0.06f, 0), facing = Vector3.right, street = "Sahil Yolu"
            });

            // voleybol filesi
            var vb = new Vector3(bxw + 30f, 0.05f, zA + 26f);
            foreach (float sz in new[] { -4.5f, 4.5f })
            {
                batch[mWhite].Cylinder(Matrix4x4.Translate(vb + new Vector3(0, 1.25f, sz)), 0.05f, 2.5f, 6);
                AddCollider(ctx, Matrix4x4.identity, vb + new Vector3(0, 1.25f, sz), new Vector3(0.2f, 2.5f, 0.2f));
            }
            batch[mDark].Box(Matrix4x4.Translate(vb + Vector3.up * 2.05f), new Vector3(0.03f, 0.9f, 9f), Vector2.one);
            batch[mWhite].Box(Matrix4x4.Translate(vb + Vector3.up * 2.5f), new Vector3(0.05f, 0.07f, 9f), Vector2.one);
            foreach (float sx in new[] { -4f, 4f })
                batch[Mats.Lit(Mats.Hex("2e86c1"))].Box(Matrix4x4.Translate(vb + new Vector3(sx, 0.01f, 0)), new Vector3(0.08f, 0.02f, 9f), Vector2.one);

            // plaj büfesi (kapıdan alışveriş)
            var kb = new Vector3(bxw + 12.5f, 0.05f, zm - 22f);
            var km = Matrix4x4.TRS(kb, Quaternion.Euler(0, -90, 0), Vector3.one); // ön yüz (yerel -z) batıya, yürüyüş yoluna bakar
            batch[Mats.Lit(Mats.Hex("f2e3c6"))].Box(km * Matrix4x4.Translate(new Vector3(0, 1.4f, 2f)), new Vector3(5f, 2.8f, 4f), Vector2.one);
            batch[mBench].Box(km * Matrix4x4.Translate(new Vector3(0, 0.55f, -0.25f)), new Vector3(4.6f, 1.1f, 0.5f), Vector2.one);
            batch[Awning(Mats.Hex("16a085"))].Box(km * Matrix4x4.TRS(new Vector3(0, 2.7f, -0.7f), Quaternion.Euler(-16, 0, 0), Vector3.one), new Vector3(5.4f, 0.08f, 1.6f), new Vector2(1f / 5.4f, 1f));
            batch[mRoofFlat].Box(km * Matrix4x4.Translate(new Vector3(0, 2.9f, 2f)), new Vector3(5.2f, 0.2f, 4.2f), Vector2.one);
            var kioskSign = Neon(Mats.Hex("16a085"), Mats.Hex("3fffd0") * 0.6f);
            batch[kioskSign].Box(km * Matrix4x4.Translate(new Vector3(0, 3.35f, -0.02f)), new Vector3(3.6f, 0.6f, 0.12f), Vector2.one);
            Builders.Label(br, "PLAJ BÜFE", km.MultiplyPoint3x4(new Vector3(0, 3.35f, -0.1f)), Quaternion.LookRotation(km.MultiplyVector(Vector3.forward)), 0.05f, Color.white);
            for (int k = 0; k < 5; k++)
                batch[Mats.Lit(Builders.ClothColors[rnd.Next(Builders.ClothColors.Length)], 0.5f)].Cylinder(km * Matrix4x4.Translate(new Vector3(-1.6f + k * 0.7f, 1.22f, -0.3f)), 0.05f, 0.24f, 6);
            AddCollider(ctx, km, new Vector3(0, 1.4f, 1.75f), new Vector3(5f, 2.8f, 4.5f));
            var kiosk = new MarketInfo { name = "Plaj Büfe", brand = Mats.Hex("16a085"), walkIn = false, door = km.MultiplyPoint3x4(new Vector3(0, 0.1f, -1.3f)) };
            kiosk.categories.AddRange(new[] { "İçecekler", "Atıştırmalık" });
            data.markets.Add(kiosk);
            for (int k = 0; k < 3; k++)
            {
                var tp = km.MultiplyPoint3x4(new Vector3(-2f + k * 2f, 0, -3.4f));
                batch[mWhite].Cylinder(Matrix4x4.Translate(tp + Vector3.up * 0.72f), 0.45f, 0.04f, 10);
                batch[mPole].Cylinder(Matrix4x4.Translate(tp + Vector3.up * 0.36f), 0.04f, 0.72f, 5);
                Umbrella(batch, tp, Mats.Hex("16a085"));
            }

            // deniz: köpük şeridi, iskele (seyir), tekneler
            float sea = bxw + 50f;
            batch[Mats.Lit(Mats.Hex("e8f4f8"), 0.6f)].Box(Matrix4x4.Translate(new Vector3(sea - 0.6f, -0.12f, zm)), new Vector3(1.6f, 0.1f, maxZ + 400f), Vector2.one);
            batch[Mats.Lit(Mats.Hex("d9c48c"))].Box(Matrix4x4.Translate(new Vector3(sea - 3f, -0.02f, zm)), new Vector3(4f, 0.06f, maxZ + 400f), Vector2.one);
            var pz = zm + 30f;
            batch[mBench].Box(Matrix4x4.Translate(new Vector3(sea + 22f, 0.55f, pz)), new Vector3(52f, 0.18f, 3.2f), new Vector2(0.5f, 0.5f));
            for (float x = sea - 3f; x < sea + 48f; x += 4f)
            foreach (float sz in new[] { -1.5f, 1.5f })
                batch[wood].Cylinder(Matrix4x4.Translate(new Vector3(x, 0.1f, pz + sz)), 0.12f, 1.2f, 6);
            Railing(batch, cols, new Vector3(sea - 3f, 0.64f, pz - 1.55f), new Vector3(sea + 48f, 0.64f, pz - 1.55f), 0.9f);
            Railing(batch, cols, new Vector3(sea - 3f, 0.64f, pz + 1.55f), new Vector3(sea + 48f, 0.64f, pz + 1.55f), 0.9f);
            for (int k = 0; k < 5; k++)
                Boat(batch, new Vector3(sea + R(40, 220), -0.2f, R(zA - 150, zB + 200)), R(0, 360), R(0.8f, 1.4f));
            data.dropSpots.Add(new ServicePoint
            {
                kind = PointKind.DropSpot, name = "Plaj, büfe arkası", zone = Zone.Sahil,
                position = km.MultiplyPoint3x4(new Vector3(0, 0.1f, 4.8f)), facing = Vector3.right, street = "Sahil Yolu"
            });

            // sahilin kuzeyi (tepe tarafı): seyrek palmiyeler
            for (int i = 0; i < 12; i++)
                Palm(batch, new Vector3(bxw + R(10, 42), 0.05f, R(zB + 10, maxZ + 40)), R(0.9f, 1.2f));
            batch.Flush(br, "Plaj");
        }

        /// <summary>Denizde yelkenli: beyaz gövde, direk, iki üçgen yelken.</summary>
        void Boat(BatchSet batch, Vector3 p, float yaw, float s)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            var m = Matrix4x4.TRS(p, rot, Vector3.one * s);
            batch[mWhite].Box(m * Matrix4x4.Translate(new Vector3(0, 0.35f, 0)), new Vector3(2.2f, 0.7f, 7f), Vector2.one);
            batch[mBlue].Box(m * Matrix4x4.Translate(new Vector3(0, 0.12f, 0)), new Vector3(2.25f, 0.2f, 7.05f), Vector2.one);
            batch[mWhite].Box(m * Matrix4x4.Translate(new Vector3(0, 0.95f, -0.8f)), new Vector3(1.5f, 0.5f, 2.4f), Vector2.one);
            batch[mPole].Cylinder(m * Matrix4x4.Translate(new Vector3(0, 4.7f, 0.6f)), 0.06f, 8f, 5);
            var sail = Mats.Lit(Mats.Hex("f4f1e8"));
            Vector3 P(float x, float y, float z) => m.MultiplyPoint3x4(new Vector3(x, y, z));
            batch[sail].Tri(P(0, 1.3f, 0.5f), P(0, 8.4f, 0.55f), P(0, 1.3f, -2.6f));
            batch[sail].Tri(P(0, 1.3f, -2.6f), P(0, 8.4f, 0.55f), P(0, 1.3f, 0.5f));
            batch[sail].Tri(P(0, 1.3f, 0.75f), P(0, 7.4f, 0.7f), P(0, 1.1f, 3.3f));
            batch[sail].Tri(P(0, 1.1f, 3.3f), P(0, 7.4f, 0.7f), P(0, 1.3f, 0.75f));
        }

        // ------------------------------------------------------------------ karakol

        /// <summary>
        /// Karakol bloğu: güneyde lacivert-beyaz karakol binası ve otopark (polis araçları, motor park yeri),
        /// kuzeyde apartman sırası. Yakalanınca kapının önünde bırakılırsın, motor otoparktadır.
        /// </summary>
        void PoliceStationBlock(Ctx ctx)
        {
            var c = ctx.c;
            GroundPatch(ctx, mConcrete, c + new Vector3(0, 0.1f, -10f), new Vector2(Inner * 2, 28f), 0.04f, new Vector2(0.1f, 0.1f));
            var navy = Mats.Lit(Mats.Hex("1d3f8f"), 0.35f);

            // bina (güney kenarı, batı yarısı)
            var lot = LotAt(ctx, 0, -9f);
            const float wdt = 26f, depth = 15f, floorH = 3.5f;
            const int floors = 3;
            float H = floors * floorH + 0.6f;
            BeginBuilding(ctx, lot, wdt, 0, depth);
            var b = ctx.batch;
            var facade = Facade(Mats.Hex("e9edf2"), 2);
            b[facade].Box(Local(lot, 0, SidewalkTop + H / 2, depth / 2), new Vector3(wdt, H, depth), new Vector2(1f / 12f, 1f / 14f), Vector2.zero, b[mRoofFlat]);
            b[navy].Box(Local(lot, 0, SidewalkTop + 0.5f, -0.04f), new Vector3(wdt + 0.1f, 1.0f, 0.12f), Vector2.one);
            for (int f = 1; f <= floors; f++)
                b[navy].Box(Local(lot, 0, SidewalkTop + f * floorH - 0.1f, -0.05f), new Vector3(wdt + 0.1f, 0.22f, 0.12f), Vector2.one);
            Parapet(ctx, lot, wdt, depth, SidewalkTop + H, navy);
            RoofProps(ctx, lot, wdt, depth, SidewalkTop + H);
            // giriş: basamak, saçak, sütunlar, cam kapı, tabela, mavi lamba
            b[mConcrete].Box(Local(lot, 0, SidewalkTop + 0.05f, -0.8f), new Vector3(6.4f, 0.1f, 1.6f), Vector2.one);
            b[mWhite].Box(Local(lot, 0, SidewalkTop + 3.4f, -1.5f), new Vector3(7.4f, 0.25f, 3.0f), Vector2.one);
            foreach (float sx in new[] { -3.2f, 3.2f })
            {
                b[navy].Cylinder(Local(lot, sx, SidewalkTop + 1.7f, -2.7f), 0.16f, 3.4f, 10);
                AddCollider(ctx, lot, new Vector3(sx, SidewalkTop + 1.7f, -2.7f), new Vector3(0.35f, 3.4f, 0.35f));
            }
            b[Mats.Lit(Mats.Hex("1d2a36"), 0.85f)].Box(Local(lot, 0, SidewalkTop + 1.3f, -0.06f), new Vector3(3.2f, 2.6f, 0.08f), Vector2.one);
            b[mMetal].Box(Local(lot, 0, SidewalkTop + 1.3f, -0.11f), new Vector3(0.06f, 2.6f, 0.05f), Vector2.one);
            var sign = Neon(Mats.Hex("1d3f8f"), Mats.Hex("4f8fff") * 0.7f);
            b[sign].Box(Local(lot, 0, SidewalkTop + 4.4f, -0.08f), new Vector3(10f, 1.1f, 0.14f), Vector2.one);
            var rot = Quaternion.LookRotation(lot.MultiplyVector(Vector3.forward));
            Label(root, "POLİS MERKEZİ", lot.MultiplyPoint3x4(new Vector3(0, SidewalkTop + 4.45f, -0.16f)), rot, 0.075f, Color.white);
            Label(root, "ÇINARLI KARAKOLU", lot.MultiplyPoint3x4(new Vector3(0, SidewalkTop + 3.95f, -0.16f)), rot, 0.03f, Mats.Hex("cfe0ff"));
            var beacon = Neon(Mats.Hex("2a5bd7"), Mats.Hex("3f7fff") * 1.6f);
            b[beacon].Box(Local(lot, 0, SidewalkTop + 5.25f, -0.3f), new Vector3(1.1f, 0.42f, 0.42f), Vector2.one);
            AddCollider(ctx, lot, new Vector3(0, SidewalkTop + H / 2, depth / 2), new Vector3(wdt, H, depth));
            EndRigid(ctx);
            FlagPole(ctx, lot.MultiplyPoint3x4(new Vector3(-wdt / 2 + 1.5f, 0, -0.9f)), 8f);

            // otopark (güneydoğu): çizgili park yerleri, polis araçları, motor yeri
            var pc = c + new Vector3(14.5f, 0, -16f);
            GroundPatch(ctx, mAsphalt, pc + Vector3.up * 0.13f, new Vector2(17f, 16f), 0.03f, new Vector2(0.15f, 0.15f));
            var paint = Mats.Lit(Mats.Hex("f2f2f2"), 0.3f);
            for (int k = 0; k <= 5; k++)
                b[paint].Box(Matrix4x4.Translate(c + new Vector3(7f + k * 3f, 0.155f, -11.75f)), new Vector3(0.12f, 0.01f, 5.5f), Vector2.one);
            b[paint].Box(Matrix4x4.Translate(c + new Vector3(14.5f, 0.155f, -9f)), new Vector3(15f, 0.01f, 0.12f), Vector2.one);
            // motor park yeri: sarı çerçeve ve yerde "MOTOR"
            b[mYellow].Box(Matrix4x4.Translate(c + new Vector3(8.5f, 0.157f, -14.4f)), new Vector3(2.6f, 0.01f, 0.12f), Vector2.one);
            Builders.Label(root, "MOTOR", c + new Vector3(8.5f, 0.17f, -10f), Quaternion.Euler(90, 180, 0), 0.05f, Mats.Hex("f2c20d"));
            BeginRigid(ctx, 0f);
            foreach (float px in new[] { 14.5f, 17.5f, 20.5f })
            {
                var m = Matrix4x4.TRS(c + new Vector3(px, 0.14f, -11.9f), Quaternion.identity, Vector3.one);
                Builders.CarStatic(b, m, Mats.Hex("f4f6f8"), Builders.CarStyle.Sedan);
                b[navy].Box(m * Matrix4x4.Translate(new Vector3(0, 0.72f, 0)), new Vector3(1.83f, 0.16f, 3.2f), Vector2.one);
                b[mRed].Box(m * Matrix4x4.Translate(new Vector3(-0.3f, 1.76f, -0.3f)), new Vector3(0.5f, 0.12f, 0.3f), Vector2.one);
                b[mBlue].Box(m * Matrix4x4.Translate(new Vector3(0.3f, 1.76f, -0.3f)), new Vector3(0.5f, 0.12f, 0.3f), Vector2.one);
                AddCollider(ctx, m, new Vector3(0, 0.8f, 0), new Vector3(1.9f, 1.6f, 4.3f));
            }
            EndRigid(ctx);
            // otopark duvarı (doğu ve kuzey), girişin yanında bariyer direği
            b[mStone].Box(Matrix4x4.Translate(c + new Vector3(23.6f, 0.5f, -16f)), new Vector3(0.4f, 1.0f, 16f), new Vector2(0.5f, 1f));
            AddCollider(ctx, Matrix4x4.identity, c + new Vector3(23.6f, 0.5f, -16f), new Vector3(0.4f, 1.0f, 16f));
            b[mStone].Box(Matrix4x4.Translate(c + new Vector3(14.5f, 0.5f, -7.8f)), new Vector3(18f, 1.0f, 0.4f), new Vector2(0.5f, 1f));
            AddCollider(ctx, Matrix4x4.identity, c + new Vector3(14.5f, 0.5f, -7.8f), new Vector3(18f, 1.0f, 0.4f));
            b[mRed].Box(Matrix4x4.Translate(c + new Vector3(22.8f, 0.55f, -23.4f)), new Vector3(0.3f, 1.1f, 0.3f), Vector2.one);
            b[mBumpStripes].Box(Matrix4x4.Translate(c + new Vector3(21.2f, 1.0f, -23.4f)), new Vector3(3.2f, 0.12f, 0.12f), new Vector2(1f / 3.2f, 1f));

            data.policeStation = new PoliceStationInfo
            {
                entrance = lot.MultiplyPoint3x4(new Vector3(0, SidewalkTop, -1.2f)),
                release = lot.MultiplyPoint3x4(new Vector3(1.5f, SidewalkTop, -3.2f)),
                releaseYaw = 180f,
                scooterSpot = c + new Vector3(8.5f, 0.2f, -12f),
                scooterYaw = 180f
            };
            data.stationOfficers.Add(new SeatSpot { position = lot.MultiplyPoint3x4(new Vector3(-2.4f, SidewalkTop, -0.9f)), yaw = 180f });
            data.stationOfficers.Add(new SeatSpot { position = c + new Vector3(12f, 0.15f, -15.5f), yaw = 230f });

            // avlu: ağaçlar ve banklar
            for (int i = 0; i < 6; i++)
            {
                var tp = c + new Vector3(R(-20, 20), 0.1f, R(-5, 8));
                if (tp.x > 4 && tp.z < -6) continue;
                Tree(ctx, tp, R(0.9f, 1.3f));
            }
            Bench(b, c + new Vector3(-10f, 0.1f, 1f), 0f);
            Bench(b, c + new Vector3(-4f, 0.1f, 1f), 0f);
            // kuzey kenarı: apartmanlar
            LayLots(ctx, 1, -Inner, Inner, 12f, 17f, 3f, 13f, (l, w, i) => Apartment(ctx, l, w, 13f, 1));
        }

        /// <summary>Bayrak direği ve dalgalanmayan bayrak (iki yüzlü).</summary>
        void FlagPole(Ctx ctx, Vector3 fp, float height)
        {
            ctx.batch[mWhite].Cylinder(Matrix4x4.Translate(fp + Vector3.up * height / 2), 0.07f, height, 8);
            ctx.batch[mStone].Box(Matrix4x4.Translate(fp + Vector3.up * 0.25f), new Vector3(1.0f, 0.4f, 1.0f), new Vector2(0.5f, 1f));
            var flagMat = Mats.Textured(ProcTex.Flag(), Color.white, null, 0.2f);
            var fm = ctx.batch[flagMat];
            Vector3 f0 = fp + new Vector3(0.08f, height - 0.2f, 0), fw = new Vector3(1.8f, 0, 0), fh = new Vector3(0, -1.2f, 0);
            fm.Quad(f0 + fh, f0, f0 + fw, f0 + fw + fh, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
            fm.Quad(f0 + fw + fh, f0 + fw, f0, f0 + fh, new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, 0));
            AddCollider(ctx, Matrix4x4.identity, fp + Vector3.up * 1f, new Vector3(0.3f, 2f, 0.3f));
        }

        // ------------------------------------------------------------------ tamirhane garajı

        /// <summary>
        /// Motorla içine girilen tamirhane: geniş açık kepenk, içeride lift (sarı çizgili bölme), tezgâh, alet panosu,
        /// lastik rafı, yağ varilleri, tamir bekleyen motor. Usta içeride; motor bölmedeyken tamir istenir.
        /// </summary>
        void MechanicGarage(Ctx ctx, Matrix4x4 lot, float wdt, float depth, int side)
        {
            wdt = Mathf.Clamp(wdt, 11f, 15f);
            BeginBuilding(ctx, lot, wdt, 0, depth);
            var b = ctx.batch;
            const float H = 5.2f, wallT = 0.3f;
            var outer = Mats.Lit(Mats.Hex("d3cbbb"));
            var inner = Mats.Lit(Mats.Hex("b9b6ae"));
            var floorM = Mats.Lit(Mats.Hex("7d7b76"), 0.35f);
            void Wall(float x, float z, float sx, float sz, float y0 = 0f, float y1 = H)
            {
                b[outer].Box(Local(lot, x, SidewalkTop + (y0 + y1) / 2, z), new Vector3(sx, y1 - y0, sz), Vector2.one);
                AddCollider(ctx, lot, new Vector3(x, SidewalkTop + (y0 + y1) / 2, z), new Vector3(sx, y1 - y0, sz));
            }
            // zemin kaldırımla aynı seviyede (motor basamaksız girer)
            b[floorM].Box(Local(lot, 0, SidewalkTop + 0.005f, depth / 2), new Vector3(wdt, 0.02f, depth), Vector2.one);
            Wall(0, depth - wallT / 2, wdt, wallT);
            Wall(-wdt / 2 + wallT / 2, depth / 2, wallT, depth);
            Wall(wdt / 2 - wallT / 2, depth / 2, wallT, depth);
            float doorW = Mathf.Min(5f, wdt - 3f), doorH = 3.7f, segW = (wdt - doorW) / 2;
            Wall(-wdt / 2 + segW / 2, wallT / 2, segW, wallT);
            Wall(wdt / 2 - segW / 2, wallT / 2, segW, wallT);
            Wall(0, wallT / 2, doorW, wallT, doorH, H);
            // iç yüzler (sıva rengi), toplanmış kepenk, raylar
            b[inner].Box(Local(lot, 0, SidewalkTop + H / 2, depth - wallT - 0.01f), new Vector3(wdt - wallT * 2, H, 0.02f), Vector2.one);
            b[inner].Box(Local(lot, -wdt / 2 + wallT + 0.01f, SidewalkTop + H / 2, depth / 2), new Vector3(0.02f, H, depth - wallT * 2), Vector2.one);
            b[inner].Box(Local(lot, wdt / 2 - wallT - 0.01f, SidewalkTop + H / 2, depth / 2), new Vector3(0.02f, H, depth - wallT * 2), Vector2.one);
            b[mDark].Cylinder(lot * Matrix4x4.TRS(new Vector3(0, SidewalkTop + doorH + 0.3f, wallT + 0.3f), Quaternion.Euler(0, 0, 90), Vector3.one), 0.28f, doorW, 10);
            foreach (float sx in new[] { -doorW / 2, doorW / 2 })
                b[mMetal].Box(Local(lot, sx, SidewalkTop + doorH / 2, -0.05f), new Vector3(0.12f, doorH, 0.1f), Vector2.one);
            // çatı, tavan, korkuluk, tabela
            b[mRoofFlat].Box(Local(lot, 0, SidewalkTop + H + 0.15f, depth / 2), new Vector3(wdt, 0.3f, depth), Vector2.one);
            b[mCeiling].Box(Local(lot, 0, SidewalkTop + H - 0.05f, depth / 2), new Vector3(wdt - 0.6f, 0.1f, depth - 0.6f), Vector2.one, default, null, true);
            Parapet(ctx, lot, wdt, depth, SidewalkTop + H + 0.3f, outer);
            var signMat = Neon(Mats.Hex("e67e22"), Mats.Hex("ff9a3a") * 0.6f);
            b[signMat].Box(Local(lot, 0, SidewalkTop + doorH + 0.8f, -0.12f), new Vector3(Mathf.Min(wdt * 0.8f, 9f), 0.9f, 0.14f), Vector2.one);
            Label(root, "MOTOR TAMİR", lot.MultiplyPoint3x4(new Vector3(0, SidewalkTop + doorH + 0.8f, -0.2f)),
                Quaternion.LookRotation(lot.MultiplyVector(Vector3.forward)), 0.065f, Color.white);

            // lift bölmesi: sarı çerçeve, kaldırma kolları
            float bz = depth * 0.5f;
            foreach (float sx in new[] { -0.8f, 0.8f })
                b[mYellow].Box(Local(lot, sx, SidewalkTop + 0.02f, bz), new Vector3(0.12f, 0.01f, 3.0f), Vector2.one);
            foreach (float sz in new[] { -1.5f, 1.5f })
                b[mYellow].Box(Local(lot, 0, SidewalkTop + 0.02f, bz + sz), new Vector3(1.72f, 0.01f, 0.12f), Vector2.one);
            foreach (float sx in new[] { -1.05f, 1.05f })
            {
                b[mRed].Box(Local(lot, sx, SidewalkTop + 0.06f, bz), new Vector3(0.18f, 0.1f, 2.4f), Vector2.one);
                b[mRed].Box(Local(lot, sx * 1.25f, SidewalkTop + 0.6f, bz - 1.3f), new Vector3(0.22f, 1.2f, 0.22f), Vector2.one);
            }
            // tezgâh ve alet panosu (sağ duvar)
            float bx = wdt / 2 - wallT - 0.45f;
            b[mBench].Box(Local(lot, bx, SidewalkTop + 0.92f, depth * 0.55f), new Vector3(0.8f, 0.08f, 3.6f), Vector2.one);
            b[mDark].Box(Local(lot, bx, SidewalkTop + 0.45f, depth * 0.55f), new Vector3(0.75f, 0.9f, 3.5f), Vector2.one);
            AddCollider(ctx, lot, new Vector3(bx, SidewalkTop + 0.48f, depth * 0.55f), new Vector3(0.8f, 0.96f, 3.6f));
            b[mDark].Box(Local(lot, wdt / 2 - wallT - 0.04f, SidewalkTop + 1.9f, depth * 0.55f), new Vector3(0.05f, 1.2f, 3.2f), Vector2.one);
            for (int k = 0; k < 9; k++)
                b[k % 3 == 0 ? mRed : mMetal].Box(Local(lot, wdt / 2 - wallT - 0.1f, SidewalkTop + 1.5f + (k % 3) * 0.35f, depth * 0.55f - 1.3f + (k / 3) * 1.1f),
                    new Vector3(0.05f, 0.28f, 0.08f + (k % 2) * 0.06f), Vector2.one);
            b[mMetal].Box(Local(lot, bx, SidewalkTop + 1.05f, depth * 0.55f + 1.2f), new Vector3(0.3f, 0.2f, 0.25f), Vector2.one);  // mengene
            // lastik rafı (arka duvar)
            var tire = Mats.Lit(Mats.Hex("1a1a1a"), 0.2f);
            for (int k = 0; k < 4; k++)
            for (int h = 0; h < RI(2, 5); h++)
                b[tire].Cylinder(Local(lot, -wdt / 2 + 1.2f + k * 0.8f, SidewalkTop + 0.12f + h * 0.22f, depth - wallT - 0.45f), 0.33f, 0.21f, 10);
            // kırmızı alet dolabı, yağ varilleri, kompresör
            b[mRed].Box(Local(lot, wdt / 2 - wallT - 0.5f, SidewalkTop + 0.55f, depth - wallT - 0.5f), new Vector3(0.8f, 1.1f, 0.6f), Vector2.one);
            AddCollider(ctx, lot, new Vector3(wdt / 2 - wallT - 0.5f, SidewalkTop + 0.55f, depth - wallT - 0.5f), new Vector3(0.8f, 1.1f, 0.6f));
            for (int k = 0; k < 3; k++)
                b[mBlue].Cylinder(Local(lot, -wdt / 2 + wallT + 0.45f, SidewalkTop + 0.45f, 1.2f + k * 0.7f), 0.3f, 0.9f, 10);
            AddCollider(ctx, lot, new Vector3(-wdt / 2 + wallT + 0.45f, SidewalkTop + 0.45f, 1.9f), new Vector3(0.65f, 0.9f, 2.1f));
            b[mRed].Cylinder(lot * Matrix4x4.TRS(new Vector3(-wdt / 2 + wallT + 0.5f, SidewalkTop + 0.4f, depth - 1.6f), Quaternion.Euler(90, 0, 0), Vector3.one), 0.28f, 1.1f, 10);
            // tamir bekleyen motor (sol tarafta)
            BeginRigid(ctx, rigidBase ?? 0f);
            Builders.CarStatic(b, lot * Matrix4x4.TRS(new Vector3(-wdt / 2 + 2.3f, SidewalkTop, depth * 0.62f), Quaternion.Euler(0, 160, 0), Vector3.one),
                Mats.Hex("2e86c1"), Builders.CarStyle.ParkedBike);
            AddCollider(ctx, lot, new Vector3(-wdt / 2 + 2.3f, SidewalkTop + 0.6f, depth * 0.62f), new Vector3(0.6f, 1.2f, 2.0f));
            // tavan ışıkları
            var panel = Mats.Emissive(Color.white, Mats.Hex("fff8ea"), 1.4f);
            for (float z = 2.5f; z < depth - 1.5f; z += 3.5f)
                b[panel].Box(Local(lot, 0, SidewalkTop + H - 0.12f, z), new Vector3(2.4f, 0.04f, 0.3f), Vector2.one);
            InteriorLight(lot, new Vector3(0, SidewalkTop + H - 0.7f, depth / 2), Mathf.Max(wdt, depth) * 0.95f, 10f);

            var gi = new GarageInfo
            {
                interior = WorldRect(lot, -wdt / 2 + wallT, wdt / 2 - wallT, -0.2f, depth - wallT),
                bay = WP(lot, 0, SidewalkTop, bz),
                mechanicPos = WP(lot, 1.7f, SidewalkTop, bz + 0.4f),
                mechanicYaw = Quaternion.LookRotation(lot.MultiplyVector(Vector3.left)).eulerAngles.y
            };
            data.garages.Add(gi);
            string street = StreetFor(ctx, side);
            data.mechanics.Add(new ServicePoint
            {
                kind = PointKind.Mechanic, name = "Motor Tamircisi", zone = ctx.zone, brand = Mats.Hex("e67e22"),
                position = gi.bay, facing = lot.MultiplyVector(Vector3.back), street = street, number = NextNumber(street)
            });
            EndRigid(ctx);
        }

        // ------------------------------------------------------------------ oyuncunun apartmanı

        /// <summary>
        /// Nuri Bey Apartmanı: zemin kat girişi + merdiven boşluğu (iki kollu merdiven, sahanlıklar), sağda garaj,
        /// 2. katta oyuncunun dairesi. Daire kapısı kapalı başlar, E ile açılır/kapanır.
        /// Lot çerçevesi: ön yüz -z (yol), bina z0..z1.
        /// </summary>
        void ApartmentHome(Ctx ctx, Matrix4x4 lot, float setback, int side)
        {
            const float bw = 13f, D = 10.5f, fh = 3.0f, wallT = 0.24f, stairW = 3.1f;
            float z0 = setback, z1 = setback + D;
            float y0 = SidewalkTop;                    // zemin
            float flatY = y0 + 2 * fh;                 // 2. kat döşemesi
            float roofY = y0 + 3 * fh;
            BeginBuilding(ctx, lot, bw, z0, z1);
            var b = ctx.batch;
            var facade = Facade(Mats.Hex("efd9b4"), 0);
            var plaster = Mats.Lit(Mats.Hex("efe7d6"));
            var stairM = Mats.Lit(Mats.Hex("c9c3b6"), 0.25f);
            var floorWood = Mats.Textured(ProcTex.WoodFloor(), Color.white, null, 0.3f);
            Vector2 fuv = new Vector2(1f / 12f, 1f / 12f);
            float xL = -bw / 2, xR = bw / 2;
            float xs = xL + wallT + stairW;            // merdiven boşluğu ile daire arasındaki duvar
            float sz0 = z0 + wallT, landD = 1.5f, run = 2.4f;
            float sz1 = sz0 + landD + run + landD;     // merdiven boşluğunun arkası
            float fA = xL + wallT + stairW * 0.25f, fB = xL + wallT + stairW * 0.75f; // iki kolun ekseni

            void Solid(Material m, float xa, float xb, float ya, float yb, float za, float zb, bool col = true, Vector2? uv = null)
            {
                var center = new Vector3((xa + xb) / 2, (ya + yb) / 2, (za + zb) / 2);
                var size = new Vector3(xb - xa, yb - ya, zb - za);
                b[m].Box(Local(lot, center.x, center.y, center.z), size, uv ?? Vector2.one);
                if (col) AddCollider(ctx, lot, center, size);
            }

            // alt katlar (zemin + 1. kat) daire tarafında dolu blok; zemin katın ön sağında garaj kapısı
            Solid(facade, xs, xR, y0, flatY, z0, z1, true, fuv);
            // merdiven boşluğunun arkası (dolu), ön ve sol duvar (girişte kapı boşluğu)
            Solid(facade, xL, xs, y0, roofY, sz1, z1, true, fuv);
            Solid(facade, xL, xL + wallT, y0, roofY, z0, sz1, true, fuv);
            float doorX0 = fA - 0.65f, doorX1 = fA + 0.65f;
            Solid(facade, xL + wallT, doorX0, y0, roofY, z0, z0 + wallT, true, fuv);
            Solid(facade, doorX1, xs, y0, roofY, z0, z0 + wallT, true, fuv);
            Solid(facade, doorX0, doorX1, y0 + 2.3f, roofY, z0, z0 + wallT, true, fuv);
            // 2. kat daire duvarları (ön, arka, sağ); merdiven tarafındaki duvarda daire kapısı
            float dz0 = sz0 + 0.25f, dz1 = dz0 + 1.0f;  // daire kapısı (ön sahanlıkta)
            Solid(facade, xs, xR, flatY, roofY, z0, z0 + wallT, true, fuv);
            Solid(facade, xs, xR, flatY, roofY, z1 - wallT, z1, true, fuv);
            Solid(facade, xR - wallT, xR, flatY, roofY, z0 + wallT, z1 - wallT, true, fuv);
            Solid(plaster, xs, xs + wallT, flatY, roofY, z0 + wallT, dz0);
            Solid(plaster, xs, xs + wallT, flatY, roofY, dz1, z1 - wallT);
            Solid(plaster, xs, xs + wallT, flatY + 2.15f, roofY, dz0, dz1);
            // çatı, korkuluk, merdiven boşluğu tavanı
            Solid(mRoofFlat, xL, xR, roofY, roofY + 0.25f, z0, z1);
            Parapet(ctx, lot * Matrix4x4.Translate(new Vector3(0, 0, z0)), bw, D, roofY + 0.25f, Mats.Lit(Mats.Hex("d9c29a")));
            b[mCeiling].Box(Local(lot, (xs + xR) / 2, roofY - 0.04f, (z0 + z1) / 2), new Vector3(xR - xs - wallT, 0.08f, D - wallT * 2), Vector2.one, default, null, true);
            b[mCeiling].Box(Local(lot, (xL + xs) / 2, roofY - 0.04f, (sz0 + sz1) / 2), new Vector3(stairW, 0.08f, sz1 - sz0), Vector2.one, default, null, true);
            // merdiven boşluğu iç sıvası
            b[plaster].Box(Local(lot, xL + wallT + 0.01f, (y0 + roofY) / 2, (sz0 + sz1) / 2), new Vector3(0.02f, roofY - y0, sz1 - sz0), Vector2.one);
            b[plaster].Box(Local(lot, (xL + xs) / 2, (y0 + roofY) / 2, sz1 - 0.01f), new Vector3(stairW, roofY - y0, 0.02f), Vector2.one);
            b[plaster].Box(Local(lot, xs - 0.01f, (y0 + flatY) / 2, (sz0 + sz1) / 2), new Vector3(0.02f, flatY - y0, sz1 - sz0), Vector2.one);
            b[stairM].Box(Local(lot, (xL + xs) / 2, y0 + 0.01f, (sz0 + sz1) / 2), new Vector3(stairW, 0.02f, sz1 - sz0), Vector2.one);

            // merdiven: her kat iki kol (A arkaya çıkar, B öne döner), aradaki sahanlıklar
            const int steps = 9;
            float rise = fh / 2f, stepH = rise / steps, tread = run / steps;
            void Flight(float fx, float yStart, bool towardBack)
            {
                float zStart = towardBack ? sz0 + landD : sz0 + landD + run;
                float dir = towardBack ? 1f : -1f;
                for (int k = 0; k < steps; k++)
                {
                    float top = yStart + (k + 1) * stepH;
                    float zc = zStart + dir * (k + 0.5f) * tread;
                    b[stairM].Box(Local(lot, fx, top - 0.09f, zc), new Vector3(stairW / 2 - 0.05f, 0.18f, tread), Vector2.one);
                }
                // alt yüz (eğik plaka) ve rampa çarpışması: kurye basamakta takılmadan çıkar
                float ang = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
                var mid = new Vector3(fx, yStart + rise / 2, zStart + dir * run / 2);
                var r = Quaternion.Euler(-ang * dir, 0, 0);
                b[stairM].Box(lot * Matrix4x4.TRS(mid + Vector3.down * 0.16f, r, Vector3.one), new Vector3(stairW / 2 - 0.05f, 0.08f, Mathf.Sqrt(rise * rise + run * run)), Vector2.one);
                var go = new GameObject("Rampa");
                go.transform.SetParent(ctx.colliders, false);
                var wp = lot.MultiplyPoint3x4(mid + Vector3.down * 0.06f);
                wp.y += Lift(wp);
                go.transform.SetPositionAndRotation(wp, lot.rotation * r);
                go.AddComponent<BoxCollider>().size = new Vector3(stairW / 2 - 0.05f, 0.12f, Mathf.Sqrt(rise * rise + run * run) + 0.1f);
                // korkuluk (iki kolun arasında)
                float hx = fx + (towardBack ? 1 : -1) * (stairW / 4 - 0.03f);
                b[mFence].Box(lot * Matrix4x4.TRS(mid + new Vector3(hx - fx, 0.9f, 0), r, Vector3.one), new Vector3(0.05f, 0.05f, Mathf.Sqrt(rise * rise + run * run)), Vector2.one);
                for (int k = 0; k <= 3; k++)
                {
                    float t = k / 3f;
                    b[mFence].Box(Local(lot, hx, yStart + rise * t + 0.45f, zStart + dir * run * t), new Vector3(0.04f, 0.9f, 0.04f), Vector2.one);
                }
            }
            void Landing(float yTop, bool back)
            {
                float za = back ? sz0 + landD + run : sz0, zb = back ? sz1 : sz0 + landD;
                Solid(stairM, xL + wallT, xs, yTop - 0.2f, yTop, za, zb);
            }
            for (int f = 0; f < 2; f++)
            {
                float yb = y0 + f * fh;
                Flight(fA, yb, true);
                Landing(yb + rise, true);
                Flight(fB, yb + rise, false);
                Landing(yb + fh, false);
            }
            // kat numaraları ve sahanlık lambaları
            for (int f = 1; f <= 2; f++)
            {
                Label(root, f + ". KAT", lot.MultiplyPoint3x4(new Vector3(xL + wallT + 0.03f, y0 + f * fh + 1.8f, sz0 + 0.75f)),
                    Quaternion.LookRotation(lot.MultiplyVector(Vector3.left)), 0.025f, Mats.Hex("3a3f46"));
                b[Mats.Emissive(Color.white, Mats.Hex("fff1d6"), 1.1f)].Box(Local(lot, (xL + xs) / 2, y0 + f * fh + 2.6f, sz0 + 0.7f), new Vector3(0.4f, 0.05f, 0.4f), Vector2.one);
            }
            InteriorLight(lot, new Vector3((xL + xs) / 2, y0 + 1.5f * fh, (sz0 + sz1) / 2), 9f, 5f);
            InteriorLight(lot, new Vector3((xL + xs) / 2, flatY + 2.4f, sz0 + 0.8f), 6f, 4f);

            // daire kapısı: menteşe kapının ön kenarında (dz0); kapalıyken duvar düzleminde, açılınca daireye döner
            var hinge = new GameObject("DaireKapisi").transform;
            hinge.SetParent(root, false);
            var hp = lot.MultiplyPoint3x4(new Vector3(xs + wallT / 2, flatY, dz0));
            hp.y += Lift(hp);
            hinge.SetPositionAndRotation(hp, lot.rotation);
            hinge.gameObject.AddComponent<HomeDoor>();
            var doorMesh = new MeshBuilder();
            doorMesh.Box(Matrix4x4.Translate(new Vector3(0, 1.05f, 0.5f)), new Vector3(0.06f, 2.1f, 0.98f), Vector2.one);
            var doorPanel = Builders.Part("Kanat", hinge, doorMesh.ToMesh("daire_kapi"), Mats.Lit(Mats.Hex("6d4528"), 0.35f), Vector3.zero, Quaternion.identity, Layers.Default);
            var knob = new MeshBuilder();
            knob.Box(Matrix4x4.Translate(new Vector3(-0.06f, 1.0f, 0.85f)), new Vector3(0.06f, 0.05f, 0.14f), Vector2.one);
            knob.Box(Matrix4x4.Translate(new Vector3(0.06f, 1.0f, 0.85f)), new Vector3(0.06f, 0.05f, 0.14f), Vector2.one);
            Builders.Part("Kol", hinge, knob.ToMesh("daire_kapi_kol"), mMetal, Vector3.zero, Quaternion.identity, Layers.Default, false);
            var dcol = doorPanel.AddComponent<BoxCollider>();
            Label(root, "DAİRE 5", lot.MultiplyPoint3x4(new Vector3(xs - 0.01f, flatY + 2.35f, (dz0 + dz1) / 2)),
                Quaternion.LookRotation(lot.MultiplyVector(Vector3.right)), 0.02f, Mats.Hex("3a3f46"));
            b[mDoor].Box(Local(lot, xs + wallT / 2, flatY + 2.17f, (dz0 + dz1) / 2), new Vector3(wallT + 0.04f, 0.08f, 1.08f), Vector2.one);

            // daire içi (2. kat)
            float xa = xs + wallT, xb = xR - wallT, za = z0 + wallT, zb = z1 - wallT;
            float fy = flatY;
            b[floorWood].Box(Local(lot, (xa + xb) / 2, fy + 0.01f, (za + zb) / 2), new Vector3(xb - xa, 0.02f, zb - za), new Vector2(0.5f, 0.5f));
            b[plaster].Box(Local(lot, (xa + xb) / 2, fy + fh / 2, za + 0.01f), new Vector3(xb - xa, fh, 0.02f), Vector2.one);
            b[plaster].Box(Local(lot, (xa + xb) / 2, fy + fh / 2, zb - 0.01f), new Vector3(xb - xa, fh, 0.02f), Vector2.one);
            b[plaster].Box(Local(lot, xb - 0.01f, fy + fh / 2, (za + zb) / 2), new Vector3(0.02f, fh, zb - za), Vector2.one);
            var wood = Mats.Lit(Mats.Hex("8a5a35"), 0.3f);
            void Piece(Material m, float x, float y, float z, float sx, float sy, float sz, bool col = false)
            {
                b[m].Box(Local(lot, x, fy + y, z), new Vector3(sx, sy, sz), Vector2.one);
                if (col) AddCollider(ctx, lot, new Vector3(x, fy + y, z), new Vector3(sx, sy, sz));
            }
            // yatak (arka sol), komodin ve lamba
            float bedX = xa + 0.95f, bedZ = zb - 1.1f;
            Piece(wood, bedX, 0.2f, bedZ, 1.6f, 0.4f, 2.0f, true);
            Piece(mWhite, bedX, 0.48f, bedZ, 1.5f, 0.18f, 1.9f);
            Piece(Mats.Lit(Mats.Hex("2e6fd6"), 0.3f), bedX, 0.6f, bedZ - 0.3f, 1.54f, 0.06f, 1.25f);
            Piece(mWhite, bedX, 0.64f, zb - 0.3f, 0.7f, 0.12f, 0.35f);
            Piece(wood, bedX, 0.55f, zb - 0.03f, 1.6f, 1.1f, 0.06f);
            Piece(wood, bedX + 1.15f, 0.25f, zb - 0.25f, 0.45f, 0.5f, 0.4f);
            Piece(Mats.Emissive(Mats.Hex("fff2c8"), Mats.Hex("ffd27a"), 0.8f), bedX + 1.15f, 0.65f, zb - 0.25f, 0.18f, 0.25f, 0.18f);
            // dolap (arka sağ)
            Piece(wood, xb - 0.95f, 1.1f, zb - 0.32f, 1.8f, 2.2f, 0.6f, true);
            Piece(mDark, xb - 0.95f, 1.1f, zb - 0.63f, 0.02f, 2.0f, 0.02f);
            // mutfak: tezgâh ve buzdolabı (sağ duvar, ortada)
            float kz = za + (zb - za) * 0.5f;
            Piece(Mats.Lit(Mats.Hex("dcd6cc")), xb - 0.32f, 0.45f, kz, 0.6f, 0.9f, 2.4f, true);
            Piece(Mats.Lit(Mats.Hex("2b2d31"), 0.6f), xb - 0.32f, 0.92f, kz, 0.62f, 0.04f, 2.42f);
            Piece(mMetal, xb - 0.32f, 0.95f, kz + 0.5f, 0.4f, 0.04f, 0.5f);
            float frZ = kz - 1.65f;
            Piece(mWhite, xb - 0.37f, 0.9f, frZ, 0.7f, 1.8f, 0.7f, true);
            Piece(mMetal, xb - 0.74f, 1.1f, frZ - 0.2f, 0.03f, 0.5f, 0.04f);
            // yemek masası
            float tx = (xa + xb) / 2 + 0.6f, tz = za + (zb - za) * 0.55f;
            Piece(wood, tx, 0.73f, tz, 1.1f, 0.05f, 0.8f, true);
            foreach (float sx in new[] { -0.45f, 0.45f })
            foreach (float sz in new[] { -0.32f, 0.32f })
                Piece(wood, tx + sx, 0.36f, tz + sz, 0.05f, 0.72f, 0.05f);
            foreach (float sz in new[] { -0.7f, 0.7f })
            {
                Piece(Mats.Lit(Mats.Hex("3a2a1a")), tx, 0.45f, tz + sz, 0.42f, 0.05f, 0.42f);
                Piece(Mats.Lit(Mats.Hex("3a2a1a")), tx, 0.72f, tz + sz * 1.27f, 0.42f, 0.5f, 0.04f);
            }
            // kanepe, sehpa, televizyon (ön taraf; kapıdan girişin önü boş)
            float sofaX = (xa + xb) / 2 - 0.4f, sofaZ = za + 0.45f;
            var sofaM = Mats.Lit(Mats.Hex("8c3b2e"), 0.2f);
            Piece(sofaM, sofaX, 0.22f, sofaZ, 2.0f, 0.44f, 0.8f, true);
            Piece(sofaM, sofaX, 0.6f, za + 0.12f, 2.0f, 0.7f, 0.22f);
            Piece(sofaM, sofaX - 1.0f, 0.48f, sofaZ, 0.2f, 0.3f, 0.8f);
            Piece(sofaM, sofaX + 1.0f, 0.48f, sofaZ, 0.2f, 0.3f, 0.8f);
            Piece(wood, sofaX, 0.22f, sofaZ + 1.1f, 1.0f, 0.44f, 0.6f);
            Piece(mDark, sofaX, 0.25f, sofaZ + 2.3f, 1.4f, 0.5f, 0.4f, true);
            Piece(mDark, sofaX, 0.95f, sofaZ + 2.32f, 1.3f, 0.75f, 0.06f);
            Piece(Mats.Emissive(Mats.Hex("1d3550"), Mats.Hex("3f7fbf"), 0.7f), sofaX, 0.95f, sofaZ + 2.28f, 1.2f, 0.66f, 0.02f);
            // çalışma masası ve dizüstü (ön sağ köşe)
            float dx = xb - 0.7f, dz = za + 0.42f;
            Piece(wood, dx, 0.73f, dz, 1.2f, 0.05f, 0.6f, true);
            Piece(wood, dx - 0.55f, 0.36f, dz, 0.05f, 0.72f, 0.55f);
            Piece(wood, dx + 0.55f, 0.36f, dz, 0.05f, 0.72f, 0.55f);
            Piece(mDark, dx, 0.77f, dz + 0.05f, 0.4f, 0.03f, 0.28f);
            b[Mats.Emissive(Mats.Hex("2a4a6a"), Mats.Hex("7fc0ff"), 0.8f)].Box(lot * Matrix4x4.TRS(new Vector3(dx, fy + 0.92f, dz - 0.1f), Quaternion.Euler(-10, 0, 0), Vector3.one), new Vector3(0.4f, 0.27f, 0.02f), Vector2.one);
            // halı, tavan lambası, kapı paspası
            Piece(Mats.Lit(Mats.Hex("b5523b"), 0.1f), sofaX, 0.025f, sofaZ + 1.2f, 2.4f, 0.01f, 1.8f);
            Piece(Mats.Emissive(Color.white, Mats.Hex("fff1d6"), 1.2f), (xa + xb) / 2, fh - 0.12f, (za + zb) / 2, 0.6f, 0.06f, 0.6f);
            Piece(Mats.Lit(Mats.Hex("4a3b2a")), xa + 0.5f, 0.025f, (dz0 + dz1) / 2, 0.7f, 0.01f, 1.0f);
            InteriorLight(lot, new Vector3((xa + xb) / 2, fy + fh - 0.5f, (za + zb) / 2), 9f, 6f);

            // zemin kat: giriş saçağı, apartman tabelası, garaj kapısı
            b[mDark].Box(Local(lot, fA, y0 + 2.5f, z0 - 0.5f), new Vector3(2.0f, 0.1f, 1.0f), Vector2.one);
            b[Mats.Lit(Mats.Hex("1d2a36"), 0.85f)].Box(Local(lot, doorX0 - 0.05f + 0.06f, y0 + 1.15f, z0 + wallT + 0.55f), new Vector3(0.05f, 2.25f, 1.1f), Vector2.one); // açık cam kanat
            var signM = Neon(Mats.Hex("2f6fd6"), Mats.Hex("4f8fff"));
            b[signM].Box(Local(lot, fA, y0 + 2.85f, z0 - 0.06f), new Vector3(2.4f, 0.45f, 0.1f), Vector2.one);
            var label = Label(root, "NURİ BEY APT.", lot.MultiplyPoint3x4(new Vector3(fA, y0 + 2.85f, z0 - 0.13f)),
                Quaternion.LookRotation(lot.MultiplyVector(Vector3.forward)), 0.035f, Color.white);
            label.name = "EvTabela";
            float gx = (xs + xR) / 2 + 0.6f;
            b[mDark].Box(Local(lot, gx, y0 + 1.25f, z0 - 0.03f), new Vector3(3.6f, 2.5f, 0.06f), Vector2.one);
            for (int k = 1; k < 8; k++)
                b[mMetal].Box(Local(lot, gx, y0 + k * 0.31f, z0 - 0.07f), new Vector3(3.5f, 0.02f, 0.02f), Vector2.one);
            Label(root, "GARAJ", lot.MultiplyPoint3x4(new Vector3(gx, y0 + 2.72f, z0 - 0.08f)),
                Quaternion.LookRotation(lot.MultiplyVector(Vector3.forward)), 0.03f, Color.white);
            // ön avlu: taş döşeme ve saksılar
            b[mConcrete].Box(Local(lot, 0, 0.11f, setback / 2), new Vector3(bw + 1f, 0.04f, setback), Vector2.one);
            foreach (float sx in new[] { xL + 0.5f, xR - 0.5f })
            {
                b[mStone].Box(Local(lot, sx, 0.4f, 0.5f), new Vector3(0.7f, 0.6f, 0.7f), new Vector2(0.5f, 1f));
                b[mHedge].Blob(Local(lot, sx, 0.95f, 0.5f), new Vector3(0.45f, 0.4f, 0.45f), rnd.Next(), 0.2f);
            }

            data.homeInfo = new HomeInfo
            {
                interior = WorldRect(lot, xa, xb, za, zb),
                floorY = (rigidBase ?? 0f) + fy,
                door = WP(lot, fA, SidewalkTop, z0 - 1.2f),
                bed = WP(lot, bedX + 1.2f, fy, bedZ - 0.6f),
                fridge = WP(lot, xb - 1.45f, fy, frZ),
                laptop = WP(lot, dx, fy, dz + 0.95f),
                garageDoor = WP(lot, gx, SidewalkTop, z0 - 1.4f),
                flatDoor = WP(lot, xs - 0.75f, fy, (dz0 + dz1) / 2),
                stairStart = WP(lot, fA, y0, sz0 + 0.6f),
                stairDir = lot.MultiplyVector(Vector3.forward),
                flatDoorHinge = hinge,
                flatDoorCollider = dcol
            };
            EndRigid(ctx);
            var sp = AddDoor(ctx, lot, side, PointKind.Home);
            sp.position = WP(lot, fA, SidewalkTop, -1.6f);
            sp.name = "Evin";
            data.home = sp;
        }

        // ------------------------------------------------------------------ benzinlik süsleri

        /// <summary>Benzinliği doldurur: oto yıkama, hava-su, tüp kafesi, otomat, buz dolabı, ATM, park yerleri, saksılar.</summary>
        void GasDecor(Ctx ctx)
        {
            var c = ctx.c;
            var b = ctx.batch;
            var paint = Mats.Lit(Mats.Hex("f2f2f2"), 0.3f);
            // market önünde park yerleri ve bir araba
            for (int k = 0; k <= 4; k++)
                b[paint].Box(Matrix4x4.Translate(c + new Vector3(-1.5f + k * 2.8f, 0.125f, 8.2f)), new Vector3(0.1f, 0.01f, 4.0f), Vector2.one);
            BeginRigid(ctx, 0f);
            var carM = Matrix4x4.TRS(c + new Vector3(5.5f, 0.12f, 8.2f), Quaternion.identity, Vector3.one);
            Builders.CarStatic(b, carM, Mats.Hex("c0392b"), Builders.CarStyle.Sedan);
            AddCollider(ctx, carM, new Vector3(0, 0.8f, 0), new Vector3(1.9f, 1.6f, 4.3f));
            EndRigid(ctx);
            // yerde yön okları
            foreach (float x in new[] { -6f, 6f })
            {
                var ap = c + new Vector3(x, 0.125f, -19f);
                b[paint].Box(Matrix4x4.Translate(ap), new Vector3(0.25f, 0.01f, 2.2f), Vector2.one);
                b[paint].Box(Matrix4x4.TRS(ap + new Vector3(-0.35f, 0, 0.85f), Quaternion.Euler(0, 40, 0), Vector3.one), new Vector3(0.22f, 0.01f, 1.0f), Vector2.one);
                b[paint].Box(Matrix4x4.TRS(ap + new Vector3(0.35f, 0, 0.85f), Quaternion.Euler(0, -40, 0), Vector3.one), new Vector3(0.22f, 0.01f, 1.0f), Vector2.one);
            }

            // oto yıkama (doğu): çerçeve, çatı, yan paneller, fırçalar, tabela
            var w = c + new Vector3(18f, 0.12f, 1f);
            foreach (float sx in new[] { -3f, 3f })
            {
                b[mWhite].Box(Matrix4x4.Translate(w + new Vector3(sx, 2.0f, 0)), new Vector3(0.3f, 4f, 8f), Vector2.one);
                AddCollider(ctx, Matrix4x4.identity, w + new Vector3(sx, 2.0f, 0), new Vector3(0.3f, 4f, 8f));
                b[mBlue].Box(Matrix4x4.Translate(w + new Vector3(sx * 0.98f, 3.5f, 0)), new Vector3(0.34f, 0.5f, 8.05f), Vector2.one);
            }
            b[mWhite].Box(Matrix4x4.Translate(w + Vector3.up * 4.1f), new Vector3(6.6f, 0.25f, 8.4f), Vector2.one);
            var brush = Mats.Lit(Mats.Hex("3a7bd5"), 0.2f);
            foreach (float sx in new[] { -1.9f, 1.9f })
                b[brush].Cylinder(Matrix4x4.Translate(w + new Vector3(sx, 1.9f, 0.5f)), 0.55f, 3.4f, 10);
            b[mPole].Box(Matrix4x4.Translate(w + new Vector3(0, 3.7f, 0.5f)), new Vector3(4.2f, 0.25f, 0.4f), Vector2.one);
            var washSign = Neon(Mats.Hex("2e6fd6"), Mats.Hex("5fb0ff") * 0.6f);
            b[washSign].Box(Matrix4x4.Translate(w + new Vector3(0, 4.55f, -4.15f)), new Vector3(4.4f, 0.65f, 0.12f), Vector2.one);
            Builders.Label(root, "OTO YIKAMA", w + new Vector3(0, 4.55f, -4.23f), Quaternion.identity, 0.045f, Color.white);

            // hava-su istasyonu
            var air = c + new Vector3(11.5f, 0.12f, -5f);
            b[mBlue].Box(Matrix4x4.Translate(air + Vector3.up * 0.65f), new Vector3(0.5f, 1.3f, 0.4f), Vector2.one);
            b[mWhite].Box(Matrix4x4.Translate(air + new Vector3(0, 1.0f, -0.21f)), new Vector3(0.36f, 0.3f, 0.02f), Vector2.one);
            b[mDark].Cylinder(Matrix4x4.TRS(air + new Vector3(0.3f, 0.6f, 0), Quaternion.Euler(0, 0, 90), Vector3.one), 0.18f, 0.1f, 10, false);
            AddCollider(ctx, Matrix4x4.identity, air + Vector3.up * 0.65f, new Vector3(0.5f, 1.3f, 0.4f));
            Builders.Label(root, "HAVA  SU", air + new Vector3(0, 1.5f, -0.21f), Quaternion.identity, 0.018f, Mats.Hex("2e6fd6"));
            b[mDark].Box(Matrix4x4.Translate(air + new Vector3(0, 1.5f, -0.18f)), new Vector3(0.8f, 0.25f, 0.04f), Vector2.one);

            // tüp kafesi (batı)
            var cage = c + new Vector3(-15f, 0.12f, 8f);
            var tube = Mats.Lit(Mats.Hex("2e8b57"), 0.5f);
            for (int k = 0; k < 8; k++)
                b[tube].Cylinder(Matrix4x4.Translate(cage + new Vector3(-1.05f + (k % 4) * 0.7f, 0.5f, (k / 4) * 0.7f - 0.35f)), 0.22f, 1.0f, 8);
            for (int k = 0; k <= 8; k++)
            {
                b[mFence].Box(Matrix4x4.Translate(cage + new Vector3(-1.6f + k * 0.4f, 0.8f, -0.85f)), new Vector3(0.03f, 1.6f, 0.03f), Vector2.one);
                b[mFence].Box(Matrix4x4.Translate(cage + new Vector3(-1.6f + k * 0.4f, 0.8f, 0.85f)), new Vector3(0.03f, 1.6f, 0.03f), Vector2.one);
            }
            b[mFence].Box(Matrix4x4.Translate(cage + Vector3.up * 1.62f), new Vector3(3.3f, 0.05f, 1.8f), Vector2.one);
            AddCollider(ctx, Matrix4x4.identity, cage + Vector3.up * 0.8f, new Vector3(3.3f, 1.6f, 1.8f));
            Builders.Label(root, "TÜP", cage + new Vector3(0, 1.3f, -0.9f), Quaternion.identity, 0.03f, Mats.Hex("c0392b"));

            // market önü: buz dolabı, otomat, çöp kutuları, ATM, yağ rafı
            var front = c + new Vector3(0, 0.12f, 11.2f);
            b[mWhite].Box(Matrix4x4.Translate(front + new Vector3(2.5f, 0.5f, 0)), new Vector3(1.4f, 1.0f, 0.8f), Vector2.one);
            b[mBlue].Box(Matrix4x4.Translate(front + new Vector3(2.5f, 0.75f, -0.41f)), new Vector3(1.2f, 0.35f, 0.02f), Vector2.one);
            Builders.Label(root, "BUZ", front + new Vector3(2.5f, 0.75f, -0.43f), Quaternion.identity, 0.025f, Color.white);
            b[mRed].Box(Matrix4x4.Translate(front + new Vector3(4.6f, 0.95f, 0)), new Vector3(0.9f, 1.9f, 0.8f), Vector2.one);
            b[Mats.Emissive(Mats.Hex("d6f0ff"), Mats.Hex("bfe6ff"), 0.9f)].Box(Matrix4x4.Translate(front + new Vector3(4.45f, 1.15f, -0.41f)), new Vector3(0.55f, 1.3f, 0.02f), Vector2.one);
            b[mDark].Box(Matrix4x4.Translate(front + new Vector3(-7.6f, 1.0f, 0)), new Vector3(0.9f, 2.0f, 0.7f), Vector2.one);
            b[Mats.Emissive(Mats.Hex("1f4f7a"), Mats.Hex("5fb0ff"), 0.8f)].Box(Matrix4x4.Translate(front + new Vector3(-7.6f, 1.35f, -0.36f)), new Vector3(0.6f, 0.4f, 0.02f), Vector2.one);
            Builders.Label(root, "ATM", front + new Vector3(-7.6f, 1.82f, -0.37f), Quaternion.identity, 0.03f, Color.white);
            AddCollider(ctx, Matrix4x4.identity, front + new Vector3(2.5f, 0.5f, 0), new Vector3(1.4f, 1.0f, 0.8f));
            AddCollider(ctx, Matrix4x4.identity, front + new Vector3(4.6f, 0.95f, 0), new Vector3(0.9f, 1.9f, 0.8f));
            AddCollider(ctx, Matrix4x4.identity, front + new Vector3(-7.6f, 1.0f, 0), new Vector3(0.9f, 2.0f, 0.7f));
            var bin = Mats.Lit(Mats.Hex("2f6b3a"));
            foreach (var bp in new[] { front + new Vector3(6.2f, 0, 0), c + new Vector3(-9.5f, 0.12f, -2.5f), c + new Vector3(9.5f, 0.12f, -2.5f) })
                b[bin].Cylinder(Matrix4x4.Translate(bp + Vector3.up * 0.45f), 0.3f, 0.9f, 8);
            var oil = new[] { Mats.Hex("f1c40f"), Mats.Hex("2e86c1"), Mats.Hex("c0392b"), Mats.Hex("27ae60") };
            b[mMetal].Box(Matrix4x4.Translate(front + new Vector3(-2.6f, 0.6f, 0.1f)), new Vector3(1.6f, 1.2f, 0.45f), Vector2.one);
            for (int k = 0; k < 12; k++)
                b[Mats.Lit(oil[k % oil.Length], 0.5f)].Box(Matrix4x4.Translate(front + new Vector3(-3.2f + (k % 6) * 0.24f, 0.45f + (k / 6) * 0.45f, -0.18f)), new Vector3(0.18f, 0.3f, 0.12f), Vector2.one);

            // pompalarda yangın tüpleri, sundurma kenarında yanan bant
            foreach (float dx in new[] { -6f, 6f })
                b[mRed].Cylinder(Matrix4x4.Translate(c + new Vector3(dx, 0.62f, -10.2f)), 0.1f, 0.5f, 8);
            var band = Neon(Mats.Hex("c0392b"), Mats.Hex("ff3322") * 0.55f);
            b[band].Box(Matrix4x4.Translate(c + new Vector3(0, 5.4f, -8f - 5.62f)), new Vector3(18.2f, 0.3f, 0.06f), Vector2.one);
            b[band].Box(Matrix4x4.Translate(c + new Vector3(0, 5.4f, -8f + 5.62f)), new Vector3(18.2f, 0.3f, 0.06f), Vector2.one);

            // kenarlarda saksılar ve çim şeritleri
            foreach (float sx in new[] { -23f, 23f })
            {
                GroundPatch(ctx, mGrass, c + new Vector3(sx, 0.135f, 14f), new Vector2(2f, 18f), 0.03f, new Vector2(0.1f, 0.1f));
                for (int k = 0; k < 3; k++) Tree(ctx, c + new Vector3(sx, 0.12f, 8f + k * 6f), R(0.8f, 1.0f));
            }
            for (int k = 0; k < 4; k++)
            {
                var pp = c + new Vector3(-21f + k * 1.6f, 0.4f, -24.6f + 0.8f);
                b[mStone].Box(Matrix4x4.Translate(pp), new Vector3(0.8f, 0.55f, 0.8f), new Vector2(0.5f, 1f));
                b[mLeaves[rnd.Next(mLeaves.Length)]].Blob(Matrix4x4.Translate(pp + Vector3.up * 0.5f), new Vector3(0.45f, 0.45f, 0.45f), rnd.Next(), 0.2f);
            }
            // doğu girişinde ikinci tabela (marka direği)
            var tot = c + new Vector3(22f, 0.12f, -22f);
            b[mDark].Box(Matrix4x4.Translate(tot + Vector3.up * 3.2f), new Vector3(0.35f, 6.4f, 0.35f), Vector2.one);
            var totem = Neon(Mats.Hex("c0392b"), Mats.Hex("ff4433") * 0.7f);
            b[totem].Box(Matrix4x4.Translate(tot + Vector3.up * 6.2f), new Vector3(2.6f, 1.4f, 0.3f), Vector2.one);
            Builders.Label(root, "AKARYAKIT", tot + new Vector3(0, 6.2f, -0.17f), Quaternion.identity, 0.035f, Color.white);
            AddCollider(ctx, Matrix4x4.identity, tot + Vector3.up * 3.2f, new Vector3(0.4f, 6.4f, 0.4f));
        }
    }

    /// <summary>Daire kapısı: E ile açılır/kapanır (menteşe etrafında döner, çarpışması da döner).</summary>
    public class HomeDoor : MonoBehaviour
    {
        public bool Open { get; private set; }
        float angle, target;

        public void Toggle()
        {
            Open = !Open;
            target = Open ? 95f : 0f;
            AudioSynth.PlayUI(AudioSynth.Latch(), 0.35f, 0.1f);
        }

        void Update()
        {
            angle = Mathf.MoveTowards(angle, target, 220f * Time.deltaTime);
            transform.localRotation = baseRot * Quaternion.Euler(0, angle, 0);
        }

        Quaternion baseRot;
        void Awake() => baseRot = transform.localRotation;
    }
}
