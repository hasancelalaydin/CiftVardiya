using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>Şehrin özel parçaları: yol ağı eklemeleri, dere ve köprüler, okul, inşaat, ara sokak, bulvar, park etmiş araçlar, duraklar.</summary>
    public partial class CityGenerator
    {
        Transform roadColliders;

        // ------------------------------------------------------------------ yol ağı

        void BuildGraphFeatures()
        {
            var g = data.roads;
            // doğuda çapraz bulvar: çarşının köşesinden (6,3) kıyıya (9,6)
            for (int k = 0; k < 3; k++)
                g.AddEdge(g.Id(6 + k, 3 + k), g.Id(7 + k, 4 + k), RoadWidth, RoadKind.Avenue);
            corridors.Add(new Corridor
            {
                a = new Vector2(6 * pitch + RoadWidth / 2, 3 * pitch + RoadWidth / 2),
                b = new Vector2(9 * pitch - RoadWidth / 2, 6 * pitch - RoadWidth / 2),
                half = RoadWidth / 2 + Walk + 4f
            });
            // kuzeybatıda ters yönlü ikinci bulvar: sanayinin içinden şehrin köşesine (3,6) -> (0,9)
            for (int k = 0; k < 3; k++)
                g.AddEdge(g.Id(3 - k, 6 + k), g.Id(2 - k, 7 + k), RoadWidth, RoadKind.Avenue);
            corridors.Add(new Corridor
            {
                a = new Vector2(3 * pitch - RoadWidth / 2, 6 * pitch + RoadWidth / 2),
                b = new Vector2(0 * pitch + RoadWidth / 2, 9 * pitch - RoadWidth / 2),
                half = RoadWidth / 2 + Walk + 4f
            });
            // blok ortasından geçen ara sokaklar: caddeyi ortasından bölen T kavşaklarına bağlanır
            foreach (var (x, z) in AlleyBlocks)
            {
                float cx = (x + 0.5f) * pitch;
                int e0 = g.FindEdge(g.Id(x, z), g.Id(x + 1, z)), e1 = g.FindEdge(g.Id(x, z + 1), g.Id(x + 1, z + 1));
                if (e0 < 0 || e1 < 0) continue;
                int s = g.SplitEdge(e0, new Vector3(cx, 0, z * pitch));
                int n = g.SplitEdge(e1, new Vector3(cx, 0, (z + 1) * pitch));
                g.AddEdge(s, n, AlleyWidth, RoadKind.Alley);
                corridors.Add(new Corridor { a = new Vector2(cx, z * pitch), b = new Vector2(cx, (z + 1) * pitch), half = AlleyWidth / 2 + 0.6f });
            }
            // güneyde şehri boydan boya geçen dere (batıdaki tepelerden denize)
            float maxX = bx * pitch;
            data.creekZ = (CreekRow + 0.5f) * pitch;
            data.creekHalf = CreekHalf;
            data.creekX0 = -600f;
            data.creekX1 = maxX + RoadWidth / 2 + 50f;
            corridors.Add(new Corridor { a = new Vector2(data.creekX0, data.creekZ), b = new Vector2(data.creekX1, data.creekZ), half = CreekHalf + CreekBank });
            // trafik ışıkları: dört yönlü cadde kavşakları (çarşı çevresinde hepsi, diğerlerinde bir kısmı)
            for (int j = 1; j < g.nz - 1; j++)
            for (int i = 1; i < g.nx - 1; i++)
            {
                int n = g.Id(i, j);
                var es = g.EdgesAt(n);
                if (es.Count != 4) continue;
                bool allStreet = true;
                foreach (int e in es) if (g.Edge(e).kind != RoadKind.Street) allStreet = false;
                if (!allStreet) continue;
                if (NearCarsi(i, j) || Chance(0.3f)) data.signalNodes.Add(n);
            }
        }

        // ------------------------------------------------------------------ okul önü yol işaretleri

        void SchoolRoadMarks(BatchSet batch, Vector3 s, Vector3 en, Vector3 dir, Vector3 left, float hw, float y)
        {
            if (roadColliders == null)
            {
                roadColliders = new GameObject("YolCarpisma").transform;
                roadColliders.SetParent(root, false);
            }
            var mid = (s + en) / 2;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            // kasis: yolun ortasında, enine
            var rot = Quaternion.Euler(0, yaw, 0);
            var bm = Matrix4x4.TRS(mid + Vector3.up * 0.04f, rot, Vector3.one);
            batch[mBumpStripes].Box(bm, new Vector3(hw * 2 - 0.6f, 0.08f, 0.7f), new Vector2(1f / (hw * 2), 1));
            // tetik bölgesi: motor kasise duvar gibi çarpmasın (eskiden yan yüzüne çarpıp ağır hasar alıyordu);
            // sarsıntı ve hız cezası ScooterController'da, hasar en fazla %5
            var go = new GameObject(SpeedBump.Name);
            go.transform.SetParent(roadColliders, false);
            go.transform.SetPositionAndRotation(CityTerrain.OnGround(mid, 0.5f), rot);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(hw * 2 - 0.6f, 1f, 0.9f);
            bc.isTrigger = true;
            go.AddComponent<SpeedBump>();
            // iki şeride "OKUL" yazısı (sürücüye doğru okunur)
            foreach (int sgn in new[] { 1, -1 })
            {
                var d = dir * sgn;
                var right = new Vector3(d.z, 0, -d.x);
                var p = mid - d * 9f + right * RoadGraph.LaneOffset;
                p = CityTerrain.OnGround(p, y + 0.03f);
                float tyaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                Builders.Label(root, "OKUL", p, Quaternion.Euler(90, tyaw, 0), 0.16f, Mats.Hex("f4f1e8"));
            }
        }

        // ------------------------------------------------------------------ dere

        void BuildCreek(float maxX)
        {
            var batch = new BatchSet();
            var cr = new GameObject("Dere").transform;
            cr.SetParent(root, false);
            var cols = new GameObject("DereCarpisma").transform;
            cols.SetParent(cr, false);
            var ctx = new Ctx { batch = batch, colliders = cols, zone = Zone.Park };
            float zc = data.creekZ, h = CreekHalf, wall = 0.45f, x0 = data.creekX0, x1 = data.creekX1;
            float floorY = -1.5f, waterY = -0.85f, top = SidewalkTop + 0.05f;
            float beach = maxX + RoadWidth / 2;

            // taban, su (denize yaklaşırken yükselip deniz seviyesine bağlanır)
            batch[mDirt].Quad(new Vector3(x0, floorY, zc - h + wall), new Vector3(x0, floorY, zc + h - wall), new Vector3(x1, floorY, zc + h - wall), new Vector3(x1, floorY, zc - h + wall),
                new Vector2(0, 0), new Vector2(0, 2), new Vector2((x1 - x0) / 4, 2), new Vector2((x1 - x0) / 4, 0));
            void Water(float xa, float xb, float ya, float yb)
            {
                batch[mWater].Quad(new Vector3(xa, ya, zc - h + wall), new Vector3(xa, ya, zc + h - wall), new Vector3(xb, yb, zc + h - wall), new Vector3(xb, yb, zc - h + wall));
            }
            Water(x0, beach, waterY, waterY);
            Water(beach, x1, waterY, -0.22f);
            // taş duvarlar (iki kıyı) ve üst kenar taşları. Köprülerde (cadde geçişleri) duvar yol yüzeyinin altında kalır,
            // kenar taşı çizilmez: eskiden boydan boya uzanıp yolun üstünde iki şerit gibi görünüyordu.
            var spans = new List<(float a, float b, bool road)>();
            float cur = x0;
            for (int i = 0; i <= bx; i++)
            {
                float ra = i * pitch - RoadWidth / 2, rb = i * pitch + RoadWidth / 2;
                if (ra > cur) spans.Add((cur, ra, false));
                spans.Add((ra, rb, true));
                cur = rb;
            }
            if (x1 > cur) spans.Add((cur, x1, false));
            foreach (float sgn in new[] { -1f, 1f })
            {
                float wz = zc + sgn * (h - wall / 2);
                foreach (var (a, b, road) in spans)
                {
                    float wt = road ? -0.03f : top;
                    batch[mStone].Box(Matrix4x4.Translate(new Vector3((a + b) / 2, (floorY + wt) / 2, wz)), new Vector3(b - a, wt - floorY, wall), new Vector2(0.5f, 1f));
                    if (!road)
                        batch[mConcrete].Box(Matrix4x4.Translate(new Vector3((a + b) / 2, top + 0.04f, zc + sgn * (h - 0.25f))), new Vector3(b - a, 0.08f, 0.6f), Vector2.one);
                }
            }

            // köprüler: her dikey caddede
            for (int i = 0; i <= bx; i++)
            {
                float x = i * pitch;
                batch[mStone].Box(Matrix4x4.Translate(new Vector3(x, -0.32f, zc)), new Vector3(RoadWidth, 0.62f, h * 2 + 0.3f), new Vector2(0.5f, 1f));
                foreach (float sx in new[] { -1f, 1f })
                {
                    var pc = new Vector3(x + sx * (RoadWidth / 2 + 0.2f), 0.45f, zc);
                    batch[mStone].Box(Matrix4x4.Translate(pc), new Vector3(0.4f, 0.9f, h * 2 + 1.2f), new Vector2(0.5f, 1f));
                    batch[mConcrete].Box(Matrix4x4.Translate(pc + Vector3.up * 0.48f), new Vector3(0.5f, 0.06f, h * 2 + 1.3f), Vector2.one);
                    var go = new GameObject("Korkuluk");
                    go.transform.SetParent(cols, false);
                    go.transform.position = pc;
                    go.AddComponent<BoxCollider>().size = new Vector3(0.4f, 1.2f, h * 2 + 1.2f);
                }
            }

            // kıyı korkulukları, lambalar ve ağaçlar (blok içleri)
            for (int i = 0; i < bx; i++)
            {
                float xa = i * pitch + RoadWidth / 2, xb = (i + 1) * pitch - RoadWidth / 2;
                float cx = (i + 0.5f) * pitch;
                bool park = IsPark(i, CreekRow);
                foreach (float sgn in new[] { -1f, 1f })
                {
                    float rz = zc + sgn * (h - 0.25f);
                    if (park)
                    {
                        Railing(batch, cols, new Vector3(xa, top, rz), new Vector3(cx - 1.7f, top, rz));
                        Railing(batch, cols, new Vector3(cx + 1.7f, top, rz), new Vector3(xb, top, rz));
                    }
                    else Railing(batch, cols, new Vector3(xa, top, rz), new Vector3(xb, top, rz));
                    if (ZoneOf(i, CreekRow) == Zone.Liman) continue;
                    for (float t = -21; t <= 21; t += 14)
                    {
                        if (park && Mathf.Abs(t) < 3) continue;
                        Lamp(ctx, new Vector3(cx + t, SidewalkTop, zc + sgn * (h + 0.7f)), sgn > 0 ? 180f : 0f);
                    }
                    if (!park)
                        for (int k = 0; k < 2; k++)
                        {
                            var tp = new Vector3(cx + R(-18, 18), SidewalkTop, zc + sgn * (h + 2.2f));
                            Tree(ctx, tp, R(0.8f, 1.1f));
                        }
                }
            }
            // şehir dışındaki yatağın kenarında sazlık / taşlar
            for (int k = 0; k < 40; k++)
            {
                float x = R(x0 + 20, -RoadWidth);
                float sgn = Chance(0.5f) ? 1 : -1;
                batch[mHedge].Blob(Matrix4x4.Translate(new Vector3(x, 0.3f, zc + sgn * (h + R(0.5f, 3f)))), new Vector3(R(0.6f, 1.4f), R(0.4f, 0.9f), R(0.6f, 1.4f)), rnd.Next(), 0.25f);
            }
            batch.Flush(cr, "Dere");
        }

        /// <summary>Direkli korkuluk ve boyunca bir çarpışma kutusu.</summary>
        void Railing(BatchSet batch, Transform cols, Vector3 a, Vector3 b, float height = 1.0f)
        {
            var d = b - a;
            float L = d.magnitude;
            if (L < 0.2f) return;
            var dir = d / L;
            var rot = Quaternion.LookRotation(dir);
            int posts = Mathf.Max(2, Mathf.CeilToInt(L / 2f) + 1);
            for (int i = 0; i < posts; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)(posts - 1));
                batch[mFence].Box(Matrix4x4.Translate(p + Vector3.up * height / 2), new Vector3(0.06f, height, 0.06f), Vector2.one);
            }
            var mid = (a + b) / 2;
            batch[mFence].Box(Matrix4x4.TRS(mid + Vector3.up * height, rot, Vector3.one), new Vector3(0.07f, 0.07f, L), Vector2.one);
            batch[mFence].Box(Matrix4x4.TRS(mid + Vector3.up * height * 0.5f, rot, Vector3.one), new Vector3(0.04f, 0.04f, L), Vector2.one);
            var go = new GameObject("Korkuluk");
            go.transform.SetParent(cols, false);
            go.transform.SetPositionAndRotation(CityTerrain.OnGround(mid, mid.y + height / 2), rot);
            go.AddComponent<BoxCollider>().size = new Vector3(0.2f, height + 0.2f, L);
        }

        /// <summary>Parkta dereyi geçen ahşap yaya köprüsü.</summary>
        void Footbridge(Ctx ctx, Vector3 c)
        {
            float zc = data.creekZ, len = CreekHalf * 2 + 2.4f;
            var deck = new Vector3(c.x, 0.16f, zc);
            ctx.batch[mBench].Box(Matrix4x4.Translate(deck), new Vector3(3.0f, 0.18f, len), new Vector2(0.5f, 0.5f));
            ctx.batch[mStone].Box(Matrix4x4.Translate(deck + Vector3.down * 0.5f), new Vector3(2.6f, 0.8f, CreekHalf * 2 - 1f), new Vector2(0.5f, 1f));
            foreach (float sx in new[] { -1.45f, 1.45f })
                Railing(ctx.batch, ctx.colliders, new Vector3(c.x + sx, 0.25f, zc - len / 2), new Vector3(c.x + sx, 0.25f, zc + len / 2), 0.95f);
        }

        // ------------------------------------------------------------------ okul

        void SchoolBlockBuild(Ctx ctx)
        {
            var c = ctx.c;
            GroundPatch(ctx, mConcrete, c + Vector3.up * 0.1f, new Vector2(Inner * 2, Inner * 2), 0.04f, new Vector2(0.1f, 0.1f));
            // ana bina kuzeyde, cephesi avluya (güneye); batı kanadı avluya (doğuya) bakar
            var mainLot = Matrix4x4.TRS(c + new Vector3(0, 0, Inner - 13f), Quaternion.identity, Vector3.one);
            SchoolWing(ctx, mainLot, 40f, 12f, 3);
            var westLot = Matrix4x4.TRS(c + new Vector3(-Inner + 13f, 0, -2f), Quaternion.Euler(0, -90, 0), Vector3.one);
            SchoolWing(ctx, westLot, 18f, 12f, 2);
            // giriş saçağı ve tabela
            BeginRigid(ctx, CityTerrain.Height(mainLot.MultiplyPoint3x4(Vector3.zero)));
            ctx.batch[mWhite].Box(Local(mainLot, 0, SidewalkTop + 3.4f, -1.4f), new Vector3(7f, 0.25f, 2.8f), Vector2.one);
            foreach (float sx in new[] { -3.2f, 3.2f })
                ctx.batch[mWhite].Cylinder(Local(mainLot, sx, SidewalkTop + 1.7f, -2.6f), 0.15f, 3.4f, 8);
            var sign = Mats.NewEmissive(Mats.Hex("1d3f8f"), Color.black);
            data.neonMats.Add(sign);
            data.neonColors.Add(Mats.Hex("4f8fff") * 0.5f);
            ctx.batch[sign].Box(Local(mainLot, 0, SidewalkTop + 4.6f, -0.08f), new Vector3(12f, 1.1f, 0.12f), Vector2.one);
            Label(root, "ÇINARLI İLKOKULU", mainLot.MultiplyPoint3x4(new Vector3(0, SidewalkTop + 4.6f, -0.16f)),
                Quaternion.LookRotation(mainLot.MultiplyVector(Vector3.forward)), 0.075f, Color.white);
            EndRigid(ctx);

            // bayrak direği
            var fp = c + new Vector3(4f, 0, 6f);
            ctx.batch[mWhite].Cylinder(Matrix4x4.Translate(fp + Vector3.up * 5f), 0.07f, 10f, 8);
            ctx.batch[mStone].Box(Matrix4x4.Translate(fp + Vector3.up * 0.3f), new Vector3(1.2f, 0.4f, 1.2f), new Vector2(0.5f, 1f));
            var flagMat = Mats.Textured(ProcTex.Flag(), Color.white, null, 0.2f);
            var fm = ctx.batch[flagMat];
            Vector3 f0 = fp + new Vector3(0.08f, 9.8f, 0), fw = new Vector3(2.1f, 0, 0), fh = new Vector3(0, -1.4f, 0);
            fm.Quad(f0 + fh, f0, f0 + fw, f0 + fw + fh, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
            fm.Quad(f0 + fw + fh, f0 + fw, f0, f0 + fh, new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, 0));
            AddCollider(ctx, Matrix4x4.identity, fp + Vector3.up * 1f, new Vector3(0.4f, 2f, 0.4f));

            // basketbol sahası ve potalar
            var court = c + new Vector3(9f, 0.13f, -9f);
            var courtMat = Mats.Textured(ProcTex.Court(), Color.white, null, 0.2f);
            ctx.batch[courtMat].Quad(court + new Vector3(-9, 0, -5), court + new Vector3(-9, 0, 5), court + new Vector3(9, 0, 5), court + new Vector3(9, 0, -5),
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
            foreach (float sx in new[] { -1f, 1f })
            {
                var hp = court + new Vector3(sx * 9.6f, 0, 0);
                ctx.batch[mFence].Cylinder(Matrix4x4.Translate(hp + Vector3.up * 1.6f), 0.08f, 3.2f, 6);
                ctx.batch[mWhite].Box(Matrix4x4.Translate(hp + new Vector3(-sx * 0.25f, 3.2f, 0)), new Vector3(0.06f, 1.0f, 1.6f), Vector2.one);
                ctx.batch[mOrange].Cylinder(Matrix4x4.Translate(hp + new Vector3(-sx * 0.55f, 2.95f, 0)), 0.24f, 0.03f, 10, false);
                AddCollider(ctx, Matrix4x4.identity, hp + Vector3.up * 1.6f, new Vector3(0.3f, 3.2f, 0.3f));
            }
            // avlu ağaçları ve banklar
            for (int i = 0; i < 6; i++)
            {
                var tp = c + new Vector3(R(-8, 20), 0.1f, R(-21, 2));
                if (Mathf.Abs(tp.x - court.x) < 11 && Mathf.Abs(tp.z - court.z) < 7) continue;
                Tree(ctx, tp, R(0.9f, 1.3f));
            }
            Bench(ctx.batch, c + new Vector3(-6, 0.1f, -10), 90);
            Bench(ctx.batch, c + new Vector3(-6, 0.1f, -4), 90);

            // çit ve kapı (güneyde ortada)
            float fz = Inner + 0.4f;
            for (int side = 0; side < 4; side++)
            {
                var rot = Quaternion.Euler(0, SideYaw[side], 0);
                Vector3 A = c + rot * new Vector3(-fz, SidewalkTop, -fz), B = c + rot * new Vector3(fz, SidewalkTop, -fz);
                if (side == 0)
                {
                    var g0 = c + rot * new Vector3(-2.6f, SidewalkTop, -fz);
                    var g1 = c + rot * new Vector3(2.6f, SidewalkTop, -fz);
                    SchoolFence(ctx, A, g0);
                    SchoolFence(ctx, g1, B);
                    foreach (var gp in new[] { g0, g1 })
                    {
                        ctx.batch[mStone].Box(Matrix4x4.Translate(gp + Vector3.up * 1.1f), new Vector3(0.7f, 2.2f, 0.7f), new Vector2(0.5f, 1f));
                        AddCollider(ctx, Matrix4x4.identity, gp + Vector3.up * 1.1f, new Vector3(0.7f, 2.2f, 0.7f));
                    }
                    Builders.Label(root, "OKUL", CityTerrain.OnGround(g1 + new Vector3(0, 2.0f, -0.37f), 2.0f + SidewalkTop), Quaternion.identity, 0.05f, Mats.Hex("1d3f8f"));
                    data.schoolGate = c + rot * new Vector3(0, SidewalkTop, -fz - 1.5f);
                }
                else SchoolFence(ctx, A, B);
            }
            // bölge tabelaları (sarı, dört yanda)
            for (int side = 0; side < 4; side++)
            {
                var rot = Quaternion.Euler(0, SideYaw[side], 0);
                var sp = c + rot * new Vector3(-Inner + 3f, SidewalkTop, -BlockSize / 2 + 0.6f);
                ctx.batch[mPole].Cylinder(Matrix4x4.Translate(sp + Vector3.up * 1.3f), 0.04f, 2.6f, 5);
                ctx.batch[mYellow].Box(Matrix4x4.TRS(sp + Vector3.up * 2.4f, rot, Vector3.one), new Vector3(0.9f, 0.6f, 0.04f), Vector2.one);
                Builders.Label(root, "OKUL\nBÖLGESİ", CityTerrain.OnGround(sp + rot * new Vector3(0, 2.4f, -0.04f), 2.4f + SidewalkTop),
                    rot, 0.018f, Mats.Hex("1b1b1b"));
            }
            data.schoolYard = new Rect(c.x - 8, c.z - Inner + 2, 30, 20);
            data.schoolZone = new Rect(c.x - BlockSize / 2 - RoadWidth, c.z - BlockSize / 2 - RoadWidth, BlockSize + RoadWidth * 2, BlockSize + RoadWidth * 2);
        }

        void SchoolWing(Ctx ctx, Matrix4x4 lot, float wdt, float depth, int floors)
        {
            const float floorH = 3.5f;
            float H = floors * floorH + 0.6f;
            BeginBuilding(ctx, lot, wdt, 0, depth);
            var facade = Facade(Mats.Hex("f2d6a2"), 2);
            ctx.batch[facade].Box(Local(lot, 0, SidewalkTop + H / 2, depth / 2), new Vector3(wdt, H, depth),
                new Vector2(1f / 12f, 1f / 14f), Vector2.zero, ctx.batch[mRoofFlat]);
            Parapet(ctx, lot, wdt, depth, SidewalkTop + H, Mats.Lit(Mats.Hex("c98e5a")));
            // kat bantları
            for (int f = 1; f < floors + 1; f++)
                ctx.batch[Mats.Lit(Mats.Hex("c98e5a"))].Box(Local(lot, 0, SidewalkTop + f * floorH - 0.1f, -0.05f), new Vector3(wdt + 0.1f, 0.22f, 0.12f), Vector2.one);
            AddDoorGeometry(ctx, lot, 0);
            AddCollider(ctx, lot, new Vector3(0, SidewalkTop + H / 2, depth / 2), new Vector3(wdt, H, depth));
            EndRigid(ctx);
        }

        void SchoolFence(Ctx ctx, Vector3 a, Vector3 b)
        {
            var d = b - a;
            float L = d.magnitude;
            var rot = Quaternion.LookRotation(d / L);
            var mid = (a + b) / 2;
            ctx.batch[mStone].Box(Matrix4x4.TRS(mid + Vector3.up * 0.3f, rot, Vector3.one), new Vector3(0.35f, 0.6f, L), new Vector2(0.5f, 1f));
            ctx.batch[mFence].Box(Matrix4x4.TRS(mid + Vector3.up * 1.75f, rot, Vector3.one), new Vector3(0.06f, 0.06f, L), Vector2.one);
            ctx.batch[mFence].Box(Matrix4x4.TRS(mid + Vector3.up * 1.2f, rot, Vector3.one), new Vector3(0.05f, 0.05f, L), Vector2.one);
            int n = Mathf.CeilToInt(L / 0.5f);
            for (int i = 0; i <= n; i++)
                ctx.batch[mFence].Box(Matrix4x4.Translate(Vector3.Lerp(a, b, i / (float)n) + Vector3.up * 1.25f), new Vector3(0.04f, 1.3f, 0.04f), Vector2.one);
            var go = new GameObject("C");
            go.transform.SetParent(ctx.colliders, false);
            go.transform.SetPositionAndRotation(CityTerrain.OnGround(mid, 1.0f), rot);
            go.AddComponent<BoxCollider>().size = new Vector3(0.4f, 2f, L);
        }

        // ------------------------------------------------------------------ inşaat

        void ConstructionBlock(Ctx ctx)
        {
            var c = ctx.c;
            GroundPatch(ctx, mDirt, c + Vector3.up * 0.1f, new Vector2(Inner * 2 + 2, Inner * 2 + 2), 0.05f, new Vector2(0.25f, 0.25f));
            // pano çit, kapı doğuda
            float fz = Inner + 0.6f;
            for (int side = 0; side < 4; side++)
            {
                var rot = Quaternion.Euler(0, SideYaw[side], 0);
                Vector3 A = c + rot * new Vector3(-fz, SidewalkTop, -fz), B = c + rot * new Vector3(fz, SidewalkTop, -fz);
                if (side == 3)
                {
                    Hoarding(ctx, A, c + rot * new Vector3(-4f, SidewalkTop, -fz));
                    Hoarding(ctx, c + rot * new Vector3(4f, SidewalkTop, -fz), B);
                }
                else Hoarding(ctx, A, B);
            }
            for (int side = 0; side < 4; side++)
            {
                var rot = Quaternion.Euler(0, SideYaw[side], 0);
                Label(root, "İNŞAAT ALANI\nGİRMEK YASAKTIR", c + rot * new Vector3(-10f, SidewalkTop + 1.5f, -fz - 0.12f), rot, 0.035f, Color.white);
            }
            // betonarme iskelet
            var bp = c + new Vector3(-4f, 0, 5f);
            float w = 20, d = 14, floorH = 3.2f;
            int floors = 5;
            for (int f = 0; f < floors; f++)
            {
                float y = SidewalkTop + f * floorH;
                for (int ix = 0; ix < 5; ix++)
                for (int iz = 0; iz < 4; iz++)
                {
                    if (f == floors - 1 && (ix + iz) % 2 == 1) continue;
                    var cp = bp + new Vector3(-w / 2 + ix * w / 4, y + floorH / 2, -d / 2 + iz * d / 3);
                    ctx.batch[mConcrete].Box(Matrix4x4.Translate(cp), new Vector3(0.45f, floorH, 0.45f), new Vector2(0.5f, 0.5f));
                    if (f == floors - 1)
                        for (int r = 0; r < 4; r++)
                            ctx.batch[mDark].Cylinder(Matrix4x4.Translate(cp + new Vector3((r % 2 - 0.5f) * 0.3f, floorH / 2 + 0.5f, (r / 2 - 0.5f) * 0.3f)), 0.015f, 1.0f, 4);
                }
                if (f < floors - 1)
                    ctx.batch[mConcrete].Box(Matrix4x4.Translate(bp + new Vector3(0, y + floorH, 0)), new Vector3(w + 0.6f, 0.25f, d + 0.6f), new Vector2(0.25f, 0.25f), default, null, true);
            }
            AddCollider(ctx, Matrix4x4.identity, bp + Vector3.up * (floorH * (floors - 1) / 2), new Vector3(w + 0.6f, floorH * (floors - 1), d + 0.6f));
            // iskele: güney cephesi
            for (int ix = 0; ix <= 10; ix++)
                ctx.batch[mMetal].Cylinder(Matrix4x4.Translate(bp + new Vector3(-w / 2 + ix * w / 10, floorH * 2.2f, -d / 2 - 1.3f)), 0.04f, floorH * 4.4f, 5);
            for (int f = 1; f <= 4; f++)
            {
                ctx.batch[mMetal].Box(Matrix4x4.Translate(bp + new Vector3(0, f * floorH, -d / 2 - 1.3f)), new Vector3(w, 0.05f, 0.05f), Vector2.one);
                ctx.batch[mBench].Box(Matrix4x4.Translate(bp + new Vector3(0, f * floorH - 0.05f, -d / 2 - 0.85f)), new Vector3(w, 0.05f, 0.9f), Vector2.one);
            }
            // kule vinç (kol yavaşça döner)
            var cp2 = c + new Vector3(14f, 0, -12f);
            float mastH = 30f;
            ctx.batch[mYellow].Box(Matrix4x4.Translate(cp2 + Vector3.up * mastH / 2), new Vector3(1.6f, mastH, 1.6f), Vector2.one);
            for (int k = 0; k < 10; k++)
                ctx.batch[mDark].Box(Matrix4x4.TRS(cp2 + Vector3.up * (k * 3f + 1.5f), Quaternion.Euler(0, 0, 45), Vector3.one), new Vector3(0.12f, 2.1f, 1.7f), Vector2.one);
            ctx.batch[mConcrete].Box(Matrix4x4.Translate(cp2 + Vector3.up * 0.5f), new Vector3(4f, 1f, 4f), Vector2.one);
            AddCollider(ctx, Matrix4x4.identity, cp2 + Vector3.up * mastH / 2, new Vector3(1.8f, mastH, 1.8f));
            var jib = new GameObject("VincKolu");
            jib.transform.SetParent(root, false);
            jib.transform.position = CityTerrain.OnGround(cp2, mastH + 0.8f);
            var jb = new MeshBuilder();
            jb.Box(Matrix4x4.Translate(new Vector3(0, 0, 13f)), new Vector3(1.2f, 1.2f, 30f), Vector2.one);
            jb.Box(Matrix4x4.Translate(new Vector3(0, 0, -6f)), new Vector3(1.2f, 1.0f, 10f), Vector2.one);
            jb.Box(Matrix4x4.Translate(new Vector3(0, 2.2f, 0)), new Vector3(0.5f, 3.2f, 0.5f), Vector2.one);
            jb.Box(Matrix4x4.Translate(new Vector3(0, -1.2f, 1.6f)), new Vector3(1.6f, 1.8f, 1.8f), Vector2.one);
            Builders.Part("Kol", jib.transform, jb.ToMesh("vinc_kol"), mYellow, Vector3.zero, Quaternion.identity, Layers.Default);
            var cw = new MeshBuilder();
            cw.Box(Matrix4x4.Translate(new Vector3(0, -0.6f, -10f)), new Vector3(2.2f, 2.4f, 2.2f), Vector2.one);
            cw.Box(Matrix4x4.Translate(new Vector3(0, -6f, 20f)), new Vector3(0.05f, 11f, 0.05f), Vector2.one);
            cw.Box(Matrix4x4.Translate(new Vector3(0, -11.5f, 20f)), new Vector3(0.6f, 0.4f, 0.6f), Vector2.one);
            Builders.Part("Agirlik", jib.transform, cw.ToMesh("vinc_agirlik"), mConcrete, Vector3.zero, Quaternion.identity, Layers.Default);
            var warn = Mats.NewEmissive(Mats.Hex("aa1111"), Color.black);
            data.neonMats.Add(warn);
            data.neonColors.Add(Mats.Hex("ff2a1a") * 2f);
            var wl = new MeshBuilder();
            wl.Box(Matrix4x4.Translate(new Vector3(0, 3.9f, 0)), new Vector3(0.35f, 0.35f, 0.35f), Vector2.one);
            wl.Box(Matrix4x4.Translate(new Vector3(0, 0.75f, 27.8f)), new Vector3(0.3f, 0.3f, 0.3f), Vector2.one);
            Builders.Part("Isik", jib.transform, wl.ToMesh("vinc_isik"), warn, Vector3.zero, Quaternion.identity, Layers.Default, false);
            jib.AddComponent<Spinner>().Init(7f, 25f);

            // malzeme yığınları ve araçlar
            ctx.batch[mSand].Cone(Matrix4x4.Translate(c + new Vector3(-16f, 0.1f, -14f)), 3.2f, 2.4f, 9);
            ctx.batch[Mats.Lit(Mats.Hex("7d7a74"))].Cone(Matrix4x4.Translate(c + new Vector3(-9f, 0.1f, -17f)), 2.4f, 1.6f, 8);
            AddCollider(ctx, Matrix4x4.identity, c + new Vector3(-16f, 1f, -14f), new Vector3(4f, 2f, 4f));
            for (int r = 0; r < 8; r++)
                ctx.batch[mDark].Box(Matrix4x4.Translate(c + new Vector3(2f, 0.15f + (r / 4) * 0.1f, -16f + (r % 4) * 0.12f)), new Vector3(9f, 0.06f, 0.06f), Vector2.one);
            BeginRigid(ctx, 0f);
            Builders.CarStatic(ctx.batch, Matrix4x4.TRS(c + new Vector3(16f, 0, 6f), Quaternion.Euler(0, 180, 0), Vector3.one), Mats.Hex("e8e4da"), Builders.CarStyle.Truck);
            EndRigid(ctx);
            ctx.batch[mWhite].Cylinder(Matrix4x4.TRS(c + new Vector3(16f, 2.3f, 4.6f), Quaternion.Euler(70, 0, 0), Vector3.one), 1.0f, 3.2f, 10, true, 0.6f);
            AddCollider(ctx, Matrix4x4.TRS(c + new Vector3(16f, 0, 6f), Quaternion.Euler(0, 180, 0), Vector3.one), new Vector3(0, 1.5f, 0), new Vector3(2.5f, 3f, 7.2f));
            // şantiye ofisi (konteyner) ve seyyar tuvaletler
            var office = Corrugated(Mats.Hex("dfe6ec"));
            ctx.batch[office].Box(Matrix4x4.Translate(c + new Vector3(-17f, 1.4f, 14f)), new Vector3(6f, 2.6f, 2.5f), new Vector2(0.5f, 0.5f));
            ctx.batch[mGlassClear].Box(Matrix4x4.Translate(c + new Vector3(-17f, 1.7f, 12.7f)), new Vector3(2.4f, 1.0f, 0.06f), Vector2.one);
            AddCollider(ctx, Matrix4x4.identity, c + new Vector3(-17f, 1.4f, 14f), new Vector3(6f, 2.6f, 2.5f));
            for (int i = 0; i < 2; i++)
            {
                var tp = c + new Vector3(-21f + i * 1.4f, 1.15f, 8f);
                ctx.batch[mBlue].Box(Matrix4x4.Translate(tp), new Vector3(1.2f, 2.3f, 1.2f), Vector2.one);
                AddCollider(ctx, Matrix4x4.identity, tp, new Vector3(1.2f, 2.3f, 1.2f));
            }
            // işçiler (gündüz)
            data.workerSpots.Add(c + new Vector3(-2f, SidewalkTop, -6f)); data.workerYaws.Add(10f);
            data.workerSpots.Add(c + new Vector3(-13f, SidewalkTop, -12f)); data.workerYaws.Add(220f);
            data.workerSpots.Add(c + new Vector3(10f, SidewalkTop, 2f)); data.workerYaws.Add(300f);
            data.workerSpots.Add(c + new Vector3(4f, SidewalkTop, -16f)); data.workerYaws.Add(90f);
        }

        /// <summary>İnşaat panosu (çit) ve çarpışması.</summary>
        void Hoarding(Ctx ctx, Vector3 a, Vector3 b)
        {
            var d = b - a;
            float L = d.magnitude;
            if (L < 0.3f) return;
            var rot = Quaternion.LookRotation(d / L) * Quaternion.Euler(0, 90, 0);
            var mid = (a + b) / 2;
            ctx.batch[mHoarding].Box(Matrix4x4.TRS(mid + Vector3.up * 1.25f, rot, Vector3.one), new Vector3(L, 2.4f, 0.08f), new Vector2(1f / 4f, 1f / 2.4f));
            int n = Mathf.CeilToInt(L / 3f);
            for (int i = 0; i <= n; i++)
                ctx.batch[mFence].Box(Matrix4x4.Translate(Vector3.Lerp(a, b, i / (float)n) + Vector3.up * 1.3f), new Vector3(0.1f, 2.6f, 0.1f), Vector2.one);
            var go = new GameObject("C");
            go.transform.SetParent(ctx.colliders, false);
            go.transform.SetPositionAndRotation(CityTerrain.OnGround(mid, 1.25f), rot);
            go.AddComponent<BoxCollider>().size = new Vector3(L, 2.5f, 0.3f);
        }

        /// <summary>Apartman sırasında tek parsellik inşaat: panolu çit, kazı, iskele başlangıcı.</summary>
        void ConstructionLot(Ctx ctx, Matrix4x4 lot, float wdt, float depth)
        {
            ctx.batch[mDirt].Box(Local(lot, 0, 0.11f, depth / 2), new Vector3(wdt, 0.05f, depth), new Vector2(0.25f, 0.25f));
            Vector3 P(float x, float z) => lot.MultiplyPoint3x4(new Vector3(x, SidewalkTop, z));
            Hoarding(ctx, P(-wdt / 2, -0.4f), P(wdt / 2 - 3.5f, -0.4f));
            Hoarding(ctx, P(-wdt / 2, -0.4f), P(-wdt / 2, depth));
            Hoarding(ctx, P(wdt / 2, -0.4f), P(wdt / 2, depth));
            for (int i = 0; i < 4; i++)
                ctx.batch[mConcrete].Box(Local(lot, -wdt / 3 + (i % 2) * wdt * 0.6f, 1.2f, 3 + (i / 2) * (depth - 6)), new Vector3(0.4f, 2.4f, 0.4f), Vector2.one);
            ctx.batch[mSand].Cone(Local(lot, wdt / 4, 0.1f, depth * 0.6f), 1.8f, 1.4f, 8);
            ctx.batch[mOrange].Box(Local(lot, wdt / 2 - 1.8f, 0.6f, -0.6f), new Vector3(1.4f, 1.0f, 0.12f), Vector2.one);
            Label(root, "İNŞAAT", lot.MultiplyPoint3x4(new Vector3(-wdt / 4, SidewalkTop + 1.6f, -0.5f)),
                Quaternion.LookRotation(lot.MultiplyVector(Vector3.forward)), 0.03f, Color.white);
        }

        // ------------------------------------------------------------------ ara sokak ve bulvar

        void AlleyDetails(Ctx ctx)
        {
            float cx = ctx.c.x;
            var bulbs = mLampBulb;
            // ipler sadece iki yanında bina olan kısımda (bloğun cadde tarafındaki bina sıraları, |dz| 11..23):
            // eskiden avlunun üstünden de geçiyordu ve ampuller havada asılı duruyordu
            float[] rows = { -19.5f, -13f, 13f, 19.5f };
            for (int k = 0; k < rows.Length; k++)
            {
                float z = ctx.c.z + rows[k];
                float y = 5.2f + (k % 2) * 0.4f;
                // ip ve ampuller
                ctx.batch[mDark].Box(Matrix4x4.Translate(new Vector3(cx, y, z)), new Vector3(AlleyWidth + 2f, 0.025f, 0.025f), Vector2.one);
                for (int b = 0; b < 6; b++)
                    ctx.batch[bulbs].Box(Matrix4x4.Translate(new Vector3(cx - AlleyWidth / 2 + 0.4f + b * (AlleyWidth - 0.8f) / 5f, y - 0.12f, z)), new Vector3(0.12f, 0.16f, 0.12f), Vector2.one);
                if (k == 1 || k == 2) data.lampHeads.Add(CityTerrain.OnGround(new Vector3(cx, 0, z), y - 0.4f));
                // çamaşır ipi (iki ip sırasının arasında)
                if ((k == 0 || k == 3) && Chance(0.7f))
                {
                    float wz = z + (k == 0 ? 3.2f : -3.2f), wy = 6.8f;
                    ctx.batch[mWhite].Box(Matrix4x4.Translate(new Vector3(cx, wy, wz)), new Vector3(AlleyWidth + 2f, 0.02f, 0.02f), Vector2.one);
                    for (int c = 0; c < 4; c++)
                    {
                        var cm = Mats.Lit(Builders.ClothColors[rnd.Next(Builders.ClothColors.Length)]);
                        ctx.batch[cm].Box(Matrix4x4.Translate(new Vector3(cx - 2f + c * 1.3f, wy - 0.35f, wz)), new Vector3(0.7f, 0.65f, 0.03f), Vector2.one);
                    }
                }
            }
            // saksılar
            for (int i = 0; i < 6; i++)
            {
                float sx = (i % 2 == 0 ? -1 : 1) * (AlleyWidth / 2 + 0.6f);
                var pp = new Vector3(cx + sx, SidewalkTop + 0.25f, ctx.c.z + R(-20, 20));
                ctx.batch[Mats.Lit(Mats.Hex("b5523b"))].Cylinder(Matrix4x4.Translate(pp), 0.3f, 0.5f, 8, true, 0.36f);
                ctx.batch[mLeaves[rnd.Next(mLeaves.Length)]].Blob(Matrix4x4.Translate(pp + Vector3.up * 0.55f), new Vector3(0.4f, 0.4f, 0.4f), rnd.Next(), 0.2f);
            }
        }

        void DiagonalDetails(Ctx ctx)
        {
            var c = ctx.c;
            float half = BlockSize / 2;
            float s2 = Mathf.Sqrt(2f);
            float a1 = (RoadWidth / 2 + Walk) * s2, a2 = a1 + 4f * s2;
            float sx = ctx.diagSign; // ters bulvarda x aynalanır
            // yeşil bantlar
            var lr = new List<Vector2> { V2(c, sx * (a1 - half), -half), V2(c, sx * (a2 - half), -half), V2(c, sx * half, half - a2), V2(c, sx * half, half - a1) };
            var ul = new List<Vector2> { V2(c, sx * -half, a1 - half), V2(c, sx * -half, a2 - half), V2(c, sx * (half - a2), half), V2(c, sx * (half - a1), half) };
            ctx.batch[mGrass].Prism(lr, SidewalkTop, SidewalkTop + 0.06f, new Vector2(0.1f, 0.1f));
            ctx.batch[mGrass].Prism(ul, SidewalkTop, SidewalkTop + 0.06f, new Vector2(0.1f, 0.1f));
            // ağaç, lamba ve bank sıraları
            var d = new Vector3(sx, 0, 1).normalized;
            var n = new Vector3(sx, 0, -1).normalized;
            for (float t = -36; t <= 36; t += 12)
            {
                foreach (int s in new[] { 1, -1 })
                {
                    var along = c + d * t;
                    var lp = along + n * s * (RoadWidth / 2 + 0.9f) + Vector3.up * SidewalkTop;
                    if (Mathf.Abs(lp.x - c.x) < half - 1 && Mathf.Abs(lp.z - c.z) < half - 1 && (Mathf.RoundToInt(t / 12) % 2 == 0))
                    {
                        var toRoad = -n * s;
                        Lamp(ctx, lp, Mathf.Atan2(toRoad.x, toRoad.z) * Mathf.Rad2Deg);
                    }
                    var tp = along + n * s * (RoadWidth / 2 + Walk + 2f) + Vector3.up * SidewalkTop;
                    if (Mathf.Abs(tp.x - c.x) < half - 2 && Mathf.Abs(tp.z - c.z) < half - 2) Tree(ctx, tp, R(0.85f, 1.1f));
                    var bp = along + d * 6f + n * s * (RoadWidth / 2 + 3.2f) + Vector3.up * SidewalkTop;
                    if (Chance(0.3f) && Mathf.Abs(bp.x - c.x) < half - 2 && Mathf.Abs(bp.z - c.z) < half - 2)
                        Bench(ctx.batch, bp, Mathf.Atan2(n.x * s, n.z * s) * Mathf.Rad2Deg);
                }
            }
        }

        // ------------------------------------------------------------------ park etmiş araçlar ve duraklar

        static readonly Color[] ParkedColors =
        {
            Mats.Hex("c0392b"), Mats.Hex("2e86c1"), Mats.Hex("f1f1f1"), Mats.Hex("2c3e50"), Mats.Hex("7f8c8d"),
            Mats.Hex("27ae60"), Mats.Hex("8e44ad"), Mats.Hex("d35400"), Mats.Hex("16213e"), Mats.Hex("a8a8a8")
        };

        bool NearServicePoint(Vector3 p, float r)
        {
            float r2 = r * r;
            bool Near(ServicePoint s) => s != null && (s.position - p).sqrMagnitude < r2;
            foreach (var s in data.restaurants) if (Near(s)) return true;
            foreach (var s in data.mechanics) if (Near(s)) return true;
            foreach (var m in data.markets) if ((m.door - p).sqrMagnitude < r2) return true;
            foreach (var b in data.busStops) if ((b - p).sqrMagnitude < r2 * 1.5f) return true;
            return Near(data.gasStation) || Near(data.home);
        }

        void BuildParkedCars()
        {
            var batch = new BatchSet();
            var pr = new GameObject("ParkEdenAraclar").transform;
            pr.SetParent(root, false);
            var g = data.roads;
            batch.SetRigid(0f);
            for (int ei = 0; ei < g.EdgeCount; ei++)
            {
                var e = g.Edge(ei);
                if (e.kind != RoadKind.Street || e.length < 50f) continue;
                Vector3 pa = g.Pos(e.a);
                pa.y = 0;
                var right = new Vector3(e.dir.z, 0, -e.dir.x);
                foreach (int s in new[] { 1, -1 })
                {
                    if (!Chance(0.3f)) continue;
                    int count = RI(1, 4);
                    var fd = s > 0 ? e.dir : -e.dir;
                    float yaw = Mathf.Atan2(fd.x, fd.z) * Mathf.Rad2Deg;
                    for (int k = 0; k < count; k++)
                    {
                        float along = e.length * 0.5f + (k - (count - 1) / 2f) * 6.2f;
                        var pos = pa + e.dir * along + right * s * 5.6f;
                        if (NearServicePoint(pos, 8f) || Blocked(pos, 0f)) continue;
                        float hgt = CityTerrain.Height(pos);
                        float pitchDeg = Mathf.Atan2(CityTerrain.Height(pos + fd * 2f) - CityTerrain.Height(pos - fd * 2f), 4f) * Mathf.Rad2Deg;
                        var rot = Quaternion.Euler(-pitchDeg, yaw, 0);
                        var style = Chance(0.12f) ? Builders.CarStyle.Van : Chance(0.1f) ? Builders.CarStyle.Taxi : Builders.CarStyle.Sedan;
                        var col = style == Builders.CarStyle.Taxi ? Mats.Hex("f4c20d") : Pick(ParkedColors);
                        var m = Matrix4x4.TRS(new Vector3(pos.x, hgt, pos.z), rot, Vector3.one);
                        Builders.CarStatic(batch, m, col, style);
                        var go = new GameObject("ParkAraba");
                        go.layer = Layers.Vehicle;
                        go.transform.SetParent(pr, false);
                        go.transform.SetPositionAndRotation(new Vector3(pos.x, hgt + 0.8f, pos.z), rot);
                        go.AddComponent<BoxCollider>().size = new Vector3(1.9f, 1.6f, Builders.CarLength(style));
                    }
                }
            }
            batch.Flush(pr, "Park");
        }

        void BuildBusStops()
        {
            var batch = new BatchSet();
            var br = new GameObject("Duraklar").transform;
            br.SetParent(root, false);
            var cols = new GameObject("DurakCarpisma").transform;
            cols.SetParent(br, false);
            var g = data.roads;
            var glass = mGlassClear;
            int placed = 0, tries = 0;
            while (placed < 7 && tries++ < 200)
            {
                var e = g.Edge(RI(0, g.EdgeCount));
                if (e.kind != RoadKind.Street || e.length < 50f) continue;
                Vector3 pa = g.Pos(e.a);
                pa.y = 0;
                var right = new Vector3(e.dir.z, 0, -e.dir.x);
                var pos = pa + e.dir * (e.length * 0.5f + 8f) + right * (RoadWidth / 2 + 1.7f);
                if (Blocked(pos, 1.5f) || NearServicePoint(pos, 9f) || CityTerrain.Height(pos) > 0.01f) continue;
                bool near = false;
                foreach (var b in data.busStops) if ((b - pos).sqrMagnitude < 120f * 120f) near = true;
                if (near) continue;
                // sığınak: arka cam, çatı, bank, yan panel; tabela direği
                var face = -right; // yola bakar
                var rot = Quaternion.LookRotation(face);
                var m = Matrix4x4.TRS(pos + Vector3.up * SidewalkTop, rot, Vector3.one);
                batch[glass].Box(m * Matrix4x4.Translate(new Vector3(0, 1.3f, -0.7f)), new Vector3(3.6f, 2.2f, 0.06f), Vector2.one);
                batch[mMetal].Box(m * Matrix4x4.Translate(new Vector3(0, 2.5f, -0.2f)), new Vector3(3.9f, 0.1f, 1.4f), Vector2.one);
                foreach (float sx in new[] { -1.85f, 1.85f })
                    batch[mMetal].Box(m * Matrix4x4.Translate(new Vector3(sx, 1.25f, -0.7f)), new Vector3(0.08f, 2.5f, 0.08f), Vector2.one);
                batch[glass].Box(m * Matrix4x4.Translate(new Vector3(1.85f, 1.3f, -0.2f)), new Vector3(0.05f, 2.0f, 1.0f), Vector2.one);
                batch[mBench].Box(m * Matrix4x4.Translate(new Vector3(0, 0.48f, -0.45f)), new Vector3(2.8f, 0.07f, 0.42f), Vector2.one);
                var ad = Mats.NewEmissive(Mats.Hex("f4f1e8"), Color.black);
                data.neonMats.Add(ad);
                data.neonColors.Add(Mats.Hex("fff2d6") * 0.6f);
                batch[ad].Box(m * Matrix4x4.Translate(new Vector3(-1.85f, 1.3f, -0.2f)), new Vector3(0.1f, 1.8f, 1.0f), Vector2.one);
                batch[mPole].Cylinder(m * Matrix4x4.Translate(new Vector3(2.4f, 1.4f, 0.3f)), 0.04f, 2.8f, 5);
                batch[mBlue].Box(m * Matrix4x4.Translate(new Vector3(2.4f, 2.7f, 0.3f)), new Vector3(0.6f, 0.45f, 0.04f), Vector2.one);
                Builders.Label(br, "DURAK", m.MultiplyPoint3x4(new Vector3(2.4f, 2.7f, 0.33f)), rot * Quaternion.Euler(0, 180, 0), 0.02f, Color.white);
                var go = new GameObject("C");
                go.transform.SetParent(cols, false);
                go.transform.SetPositionAndRotation(m.MultiplyPoint3x4(new Vector3(0, 1.3f, -0.7f)), rot);
                go.AddComponent<BoxCollider>().size = new Vector3(3.8f, 2.6f, 0.3f);
                data.busStops.Add(m.MultiplyPoint3x4(new Vector3(0, 0, -0.45f)));
                data.busStopYaws.Add(Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg);
                placed++;
            }
            batch.Flush(br, "Durak");
        }
    }

    /// <summary>Kasis tetik bölgesi (işaret bileşeni). Etkisi <see cref="ScooterController"/> içinde.</summary>
    public class SpeedBump : MonoBehaviour
    {
        public const string Name = "Kasis";
    }

    /// <summary>Nesneyi yavaşça döndürür, ara sıra yön değiştirir (inşaat vinci).</summary>
    public class Spinner : MonoBehaviour
    {
        float speed, range, t;

        public void Init(float degPerSec, float swing)
        {
            speed = degPerSec;
            range = swing;
            t = Random.value * 100f;
        }

        void Update()
        {
            t += Time.deltaTime;
            float yaw = Mathf.Sin(t * speed * Mathf.Deg2Rad / Mathf.Max(1f, range) * 4f) * range + t * speed * 0.15f;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
        }
    }
}
