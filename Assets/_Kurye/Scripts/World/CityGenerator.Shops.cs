using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>Dükkânlar (vitrin, tente, dış eşyalar), restoran masaları ve içine girilen marketler.</summary>
    public partial class CityGenerator
    {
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

        static readonly (string name, Color color, string kind)[] ShopDefs =
        {
            ("MARKET", Mats.Hex("2e86c1"), "market"), ("ECZANE", Mats.Hex("c0392b"), "eczane"), ("BERBER", Mats.Hex("34495e"), "berber"),
            ("FIRIN", Mats.Hex("b9770e"), "firin"), ("KIRTASİYE", Mats.Hex("16a085"), "kirtasiye"), ("TELEFONCU", Mats.Hex("2c3e50"), "telefon"),
            ("ÇİÇEKÇİ", Mats.Hex("b03a6a"), "cicek"), ("MANAV", Mats.Hex("27ae60"), "manav"), ("KUAFÖR", Mats.Hex("8e44ad"), "kuafor"),
            ("BÜFE", Mats.Hex("d4ac0d"), "bufe"), ("KASAP", Mats.Hex("922b21"), "kasap"), ("OPTİK", Mats.Hex("1f618d"), "optik")
        };

        /// <summary>Kapıdan alışveriş yapılabilen dükkânların reyonları.</summary>
        static string[] CounterCategories(string kind)
        {
            switch (kind)
            {
                case "market": return new[] { "Unlu Mamüller", "Atıştırmalık", "Hazır Yemek", "İçecekler" };
                case "bufe": return new[] { "Atıştırmalık", "İçecekler" };
                case "firin": return new[] { "Unlu Mamüller" };
                case "manav": return new[] { "Meyve" };
                default: return null;
            }
        }

        readonly Dictionary<string, Material> interiorMats = new Dictionary<string, Material>();

        Material Interior(string kind)
        {
            if (interiorMats.TryGetValue(kind, out var m)) return m;
            var tex = ProcTex.ShopInterior(kind);
            m = Mats.Textured(tex, Color.white, tex, 0.6f);
            m.name = "Vitrin_" + kind;
            interiorMats[kind] = m;
            data.windowMats.Add(m); // gece içerisi yanar
            return m;
        }

        readonly Dictionary<Color, Material> awningMats = new Dictionary<Color, Material>();

        Material Awning(Color c)
        {
            if (awningMats.TryGetValue(c, out var m)) return m;
            m = Mats.Textured(ProcTex.Stripes(c), Color.white, null, 0.3f);
            awningMats[c] = m;
            return m;
        }

        void BuildShops()
        {
            var batch = new BatchSet();
            var shopRoot = new GameObject("Dukkanlar").transform;
            shopRoot.SetParent(root, false);
            var shopCols = new GameObject("DukkanCarpisma").transform;
            shopCols.SetParent(shopRoot, false);
            var ctx = new Ctx { batch = batch, colliders = shopCols };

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
                string title, kind;
                Color color;
                BeginRigid(ctx, sf.baseY);
                var front = sf.m.MultiplyPoint3x4(new Vector3(0, SidewalkTop, -1.8f));
                front.y += sf.baseY;
                if (isRest)
                {
                    var def = RestaurantDefs[r++ % RestaurantDefs.Length];
                    title = def.name;
                    color = def.color;
                    kind = def.name.Contains("Kahve") || def.name.Contains("Tatlı") ? "kafe" : "restoran";
                    data.restaurants.Add(new ServicePoint
                    {
                        kind = PointKind.Restaurant, name = def.name, menu = def.menu, brand = def.color, zone = sf.zone,
                        position = front, facing = sf.m.MultiplyVector(Vector3.back), street = sf.street, number = sf.number
                    });
                    RestaurantSeating(ctx, sf, color);
                }
                else
                {
                    var def = Pick(ShopDefs);
                    title = def.name;
                    color = def.color;
                    kind = def.kind;
                    ShopProps(ctx, sf, kind, color);
                    var cats = CounterCategories(kind);
                    if (cats != null)
                    {
                        var mi = new MarketInfo { name = def.name, brand = color, walkIn = false, door = front };
                        mi.categories.AddRange(cats);
                        data.markets.Add(mi);
                    }
                }
                ShopWindow(ctx, sf, kind, color, isRest);

                // tabela (gece neon)
                var signMat = Neon(color, color * (isRest ? 0.8f : 0.55f)); // beyaza yakın parlarsa beyaz yazı okunmuyordu
                batch[signMat].Box(sf.m * Matrix4x4.Translate(new Vector3(0, SidewalkTop + 3.72f, -0.12f)),
                    new Vector3(sf.width * (isRest ? 0.8f : 0.6f), 0.7f, 0.14f), Vector2.one);
                var pos = sf.m.MultiplyPoint3x4(new Vector3(0, SidewalkTop + 3.72f, -0.2f));
                var rot = Quaternion.LookRotation(-sf.m.MultiplyVector(Vector3.back));
                float size = Mathf.Min(0.07f, sf.width * 0.8f / Mathf.Max(4, title.Length) * 0.16f);
                Label(shopRoot, UpperTR(title), pos, rot, size, Color.white);
                EndRigid(ctx);
            }
            batch.Flush(shopRoot, "Dukkan");
        }

        /// <summary>Vitrin: dükkânın içini gösteren cam, çerçeveler, kapı, çizgili tente.</summary>
        void ShopWindow(Ctx ctx, Storefront sf, string kind, Color color, bool isRest)
        {
            var b = ctx.batch;
            float w = sf.width;
            float gw = w * 0.84f;
            // içeriyi gösteren cam (doku camın ön yüzüne bir kez gerilir)
            b[Interior(kind)].Box(sf.m * Matrix4x4.Translate(new Vector3(0, SidewalkTop + 1.55f, -0.04f)), new Vector3(gw, 2.7f, 0.1f), new Vector2(1f / gw, 1f / 2.7f));
            // çerçeveler: üst/alt kayıt, dikmeler; solda kapı
            var frame = mDark;
            b[frame].Box(sf.m * Matrix4x4.Translate(new Vector3(0, SidewalkTop + 2.92f, -0.1f)), new Vector3(gw + 0.1f, 0.12f, 0.1f), Vector2.one);
            b[frame].Box(sf.m * Matrix4x4.Translate(new Vector3(0, SidewalkTop + 0.22f, -0.1f)), new Vector3(gw + 0.1f, 0.44f, 0.12f), Vector2.one);
            int panes = Mathf.Max(2, Mathf.RoundToInt(gw / 1.6f));
            for (int i = 0; i <= panes; i++)
                b[frame].Box(sf.m * Matrix4x4.Translate(new Vector3(-gw / 2 + i * gw / panes, SidewalkTop + 1.55f, -0.1f)), new Vector3(0.07f, 2.7f, 0.08f), Vector2.one);
            float doorX = -gw / 2 + gw / panes * 0.5f;
            b[Mats.Lit(Mats.Hex("1d2a36"), 0.8f)].Box(sf.m * Matrix4x4.Translate(new Vector3(doorX, SidewalkTop + 1.15f, -0.11f)), new Vector3(gw / panes * 0.82f, 2.2f, 0.04f), Vector2.one);
            b[mMetal].Box(sf.m * Matrix4x4.Translate(new Vector3(doorX + gw / panes * 0.3f, SidewalkTop + 1.1f, -0.16f)), new Vector3(0.05f, 0.5f, 0.05f), Vector2.one);
            // tente (marka renginde çizgili)
            b[Awning(color)].Box(sf.m * Matrix4x4.TRS(new Vector3(0, SidewalkTop + 3.0f, -0.75f), Quaternion.Euler(-14, 0, 0), Vector3.one),
                new Vector3(w * 0.92f, 0.08f, 1.5f), new Vector2(1f / (w * 0.92f), 1f));
            b[Awning(color)].Box(sf.m * Matrix4x4.Translate(new Vector3(0, SidewalkTop + 2.72f, -1.47f)), new Vector3(w * 0.92f, 0.3f, 0.04f), new Vector2(1f / (w * 0.92f), 1f));
        }

        void RestaurantSeating(Ctx ctx, Storefront sf, Color brand)
        {
            var b = ctx.batch;
            int tables = sf.width > 12f ? 3 : 2;
            var wood = mBench;
            var chairMat = Mats.Lit(Mats.Hex("3a2a1a"));
            var cloth = Mats.Lit(Mats.Hex("f2ece0"));
            bool umbrellas = Chance(0.5f);
            for (int t = 0; t < tables; t++)
            {
                float x = (t - (tables - 1) / 2f) * (sf.width * 0.62f / Mathf.Max(1, tables - 1));
                if (tables == 1) x = 0;
                float z = -1.25f;
                var tp = sf.m.MultiplyPoint3x4(new Vector3(x, SidewalkTop, z));
                b[cloth].Cylinder(Matrix4x4.Translate(tp + Vector3.up * 0.76f), 0.42f, 0.04f, 12);
                b[mPole].Cylinder(Matrix4x4.Translate(tp + Vector3.up * 0.37f), 0.04f, 0.74f, 5);
                b[mPole].Cylinder(Matrix4x4.Translate(tp + Vector3.up * 0.02f), 0.22f, 0.04f, 8);
                // iki sandalye: masanın sağında ve solunda, masaya dönük
                foreach (float sx in new[] { -0.72f, 0.72f })
                {
                    var cl = new Vector3(x + sx, SidewalkTop, z);
                    var cp = sf.m.MultiplyPoint3x4(cl);
                    var toTable = (tp - cp);
                    toTable.y = 0;
                    var crot = Quaternion.LookRotation(toTable.normalized);
                    var cm = Matrix4x4.TRS(cp, crot, Vector3.one);
                    b[chairMat].Box(cm * Matrix4x4.Translate(new Vector3(0, 0.45f, 0)), new Vector3(0.42f, 0.05f, 0.42f), Vector2.one);
                    b[chairMat].Box(cm * Matrix4x4.Translate(new Vector3(0, 0.72f, -0.19f)), new Vector3(0.42f, 0.5f, 0.04f), Vector2.one);
                    foreach (var lx in new[] { -0.18f, 0.18f })
                    foreach (var lz in new[] { -0.18f, 0.18f })
                        b[chairMat].Box(cm * Matrix4x4.Translate(new Vector3(lx, 0.22f, lz)), new Vector3(0.035f, 0.44f, 0.035f), Vector2.one);
                    var seat = cp;
                    seat.y = sf.baseY + SidewalkTop + 0.47f;
                    data.seats.Add(new SeatSpot { position = seat, yaw = crot.eulerAngles.y, zone = sf.zone });
                }
                if (umbrellas)
                {
                    b[mPole].Cylinder(Matrix4x4.Translate(tp + Vector3.up * 1.3f), 0.03f, 2.6f, 5);
                    b[Awning(brand)].Cone(Matrix4x4.Translate(tp + Vector3.up * 2.3f), 1.25f, 0.45f, 8);
                }
            }
            // menü panosu ve saksılar
            var mb = sf.m * Matrix4x4.Translate(new Vector3(sf.width / 2 - 0.6f, SidewalkTop, -2.0f));
            b[mDark].Box(mb * Matrix4x4.TRS(new Vector3(0, 0.5f, 0.15f), Quaternion.Euler(-12, 0, 0), Vector3.one), new Vector3(0.6f, 1.0f, 0.04f), Vector2.one);
            b[mDark].Box(mb * Matrix4x4.TRS(new Vector3(0, 0.5f, -0.15f), Quaternion.Euler(12, 0, 0), Vector3.one), new Vector3(0.6f, 1.0f, 0.04f), Vector2.one);
            b[Mats.Lit(Mats.Hex("f0e6d0"))].Box(mb * Matrix4x4.TRS(new Vector3(0, 0.55f, -0.18f), Quaternion.Euler(12, 0, 0), Vector3.one), new Vector3(0.5f, 0.7f, 0.01f), Vector2.one);
            foreach (float sx in new[] { -sf.width / 2 + 0.5f, sf.width / 2 - 0.3f })
            {
                var pp = sf.m.MultiplyPoint3x4(new Vector3(sx, SidewalkTop + 0.3f, -0.45f));
                b[mStone].Box(Matrix4x4.Translate(pp), new Vector3(0.6f, 0.6f, 0.6f), new Vector2(0.5f, 1f));
                b[mLeaves[rnd.Next(mLeaves.Length)]].Blob(Matrix4x4.Translate(pp + Vector3.up * 0.55f), new Vector3(0.45f, 0.5f, 0.45f), rnd.Next(), 0.2f);
            }
        }

        void ShopProps(Ctx ctx, Storefront sf, string kind, Color color)
        {
            var b = ctx.batch;
            Matrix4x4 L(float x, float y, float z) => sf.m * Matrix4x4.Translate(new Vector3(x, SidewalkTop + y, z));
            float w = sf.width;
            switch (kind)
            {
                case "market":
                case "bufe":
                {
                    // içecek dolabı (önü ışıklı) ve su kasaları
                    b[mWhite].Box(L(w / 2 - 0.7f, 0.95f, -0.45f), new Vector3(0.8f, 1.9f, 0.6f), Vector2.one);
                    b[Mats.Emissive(Mats.Hex("d6f0ff"), Mats.Hex("bfe6ff"), 0.9f)].Box(L(w / 2 - 0.7f, 1.05f, -0.76f), new Vector3(0.66f, 1.5f, 0.03f), Vector2.one);
                    for (int i = 0; i < 3; i++)
                        b[Mats.Lit(Mats.Hex("4fa3e0"), 0.6f)].Box(L(-w / 2 + 0.8f, 0.18f + i * 0.34f, -0.5f), new Vector3(0.7f, 0.32f, 0.45f), Vector2.one);
                    if (kind == "bufe")
                    {
                        b[mDark].Box(L(-w / 2 + 2f, 0.8f, -0.4f) * Matrix4x4.Rotate(Quaternion.Euler(-15, 0, 0)), new Vector3(1.0f, 1.2f, 0.1f), Vector2.one);
                        for (int i = 0; i < 6; i++)
                            b[Mats.Lit(Builders.ClothColors[rnd.Next(Builders.ClothColors.Length)])].Box(L(-w / 2 + 1.65f + (i % 3) * 0.33f, 0.55f + (i / 3) * 0.45f, -0.5f), new Vector3(0.28f, 0.38f, 0.02f), Vector2.one);
                    }
                    break;
                }
                case "manav":
                {
                    Color[] fruit = { Mats.Hex("f0a020"), Mats.Hex("d94a2b"), Mats.Hex("6aa63a"), Mats.Hex("f2d12e"), Mats.Hex("8e2b5a") };
                    for (int s = 0; s < 3; s++)
                    {
                        float x = (s - 1) * (w * 0.28f);
                        b[mBench].Box(L(x, 0.55f, -0.6f) * Matrix4x4.Rotate(Quaternion.Euler(18, 0, 0)), new Vector3(1.1f, 0.12f, 0.7f), Vector2.one);
                        b[mBench].Box(L(x, 0.27f, -0.4f), new Vector3(1.0f, 0.54f, 0.3f), Vector2.one);
                        var fm = Mats.Lit(fruit[rnd.Next(fruit.Length)], 0.4f);
                        for (int k = 0; k < 8; k++)
                            b[fm].Blob(L(x - 0.4f + (k % 4) * 0.27f, 0.7f, -0.45f - (k / 4) * 0.25f), new Vector3(0.1f, 0.1f, 0.1f), rnd.Next(), 0.1f);
                    }
                    break;
                }
                case "cicek":
                    for (int s = 0; s < 5; s++)
                    {
                        float x = -w / 2 + 1f + s * 0.7f;
                        b[mMetal].Cylinder(L(x, 0.22f, -0.55f), 0.22f, 0.44f, 8, true, 0.26f);
                        b[mHedge].Blob(L(x, 0.55f, -0.55f), new Vector3(0.22f, 0.25f, 0.22f), rnd.Next(), 0.2f);
                        b[Mats.Lit(Builders.ClothColors[rnd.Next(Builders.ClothColors.Length)], 0.4f)].Blob(L(x, 0.72f, -0.55f), new Vector3(0.18f, 0.12f, 0.18f), rnd.Next(), 0.3f);
                    }
                    break;
                case "firin":
                    b[mBench].Box(L(w / 2 - 1.2f, 0.45f, -0.6f), new Vector3(1.4f, 0.9f, 0.6f), Vector2.one);
                    for (int k = 0; k < 8; k++)
                        b[Mats.Lit(Mats.Hex("d9a35a"), 0.3f)].Blob(L(w / 2 - 1.75f + (k % 4) * 0.36f, 0.98f, -0.45f - (k / 4) * 0.28f), new Vector3(0.16f, 0.08f, 0.1f), rnd.Next(), 0.1f);
                    break;
                case "eczane":
                {
                    // yeşil haç tabelası (duvara dik, gece yanar)
                    var green = Mats.NewEmissive(Mats.Hex("1fa35a"), Color.black);
                    data.neonMats.Add(green);
                    data.neonColors.Add(Mats.Hex("3fff8a") * 1.2f);
                    var cm = L(w / 2 - 0.4f, 3.3f, -0.7f) * Matrix4x4.Rotate(Quaternion.Euler(0, 90, 0));
                    b[green].Box(cm, new Vector3(0.8f, 0.25f, 0.14f), Vector2.one);
                    b[green].Box(cm, new Vector3(0.25f, 0.8f, 0.14f), Vector2.one);
                    b[mMetal].Box(L(w / 2 - 0.4f, 3.3f, -0.3f), new Vector3(0.05f, 0.05f, 0.6f), Vector2.one);
                    break;
                }
                case "berber":
                case "kuafor":
                {
                    var pole = Mats.Textured(ProcTex.Stripes(Mats.Hex("c0392b")), Color.white, null, 0.5f);
                    b[pole].Cylinder(L(-w / 2 + 0.35f, 1.9f, -0.2f), 0.1f, 0.9f, 10);
                    b[mMetal].Cylinder(L(-w / 2 + 0.35f, 2.4f, -0.2f), 0.12f, 0.1f, 10);
                    b[mMetal].Cylinder(L(-w / 2 + 0.35f, 1.4f, -0.2f), 0.12f, 0.1f, 10);
                    break;
                }
                default:
                {
                    // A tipi tabela
                    var mb = L(w / 2 - 0.7f, 0, -1.6f);
                    b[mWhite].Box(mb * Matrix4x4.TRS(new Vector3(0, 0.5f, 0.15f), Quaternion.Euler(-12, 0, 0), Vector3.one), new Vector3(0.6f, 1.0f, 0.04f), Vector2.one);
                    b[mWhite].Box(mb * Matrix4x4.TRS(new Vector3(0, 0.5f, -0.15f), Quaternion.Euler(12, 0, 0), Vector3.one), new Vector3(0.6f, 1.0f, 0.04f), Vector2.one);
                    b[Mats.Lit(color)].Box(mb * Matrix4x4.TRS(new Vector3(0, 0.75f, -0.18f), Quaternion.Euler(12, 0, 0), Vector3.one), new Vector3(0.5f, 0.25f, 0.01f), Vector2.one);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ içine girilen yapılar

        static readonly string[] AisleCategories = { "Unlu Mamüller", "Atıştırmalık", "Hazır Yemek", "Meyve" };

        Rect WorldRect(Matrix4x4 lot, float x0, float x1, float z0, float z1)
        {
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var p in new[] { new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), new Vector3(x0, 0, z1), new Vector3(x1, 0, z1) })
            {
                var w = lot.MultiplyPoint3x4(p);
                minX = Mathf.Min(minX, w.x); maxX = Mathf.Max(maxX, w.x);
                minZ = Mathf.Min(minZ, w.z); maxZ = Mathf.Max(maxZ, w.z);
            }
            return Rect.MinMaxRect(minX, minZ, maxX, maxZ);
        }

        Vector3 WP(Matrix4x4 lot, float x, float y, float z)
        {
            var p = lot.MultiplyPoint3x4(new Vector3(x, y, z));
            p.y += Lift(p);
            return p;
        }

        /// <summary>Kapı ağzında motoru durduran, yürüyen kuryeyi geçiren engel (CourierController çarpışmayı yoksayar).</summary>
        void VehicleBarrier(Ctx ctx, Matrix4x4 lot, float x, float z, float width)
        {
            var go = new GameObject("KapiEngeli");
            go.transform.SetParent(ctx.colliders, false);
            go.transform.SetPositionAndRotation(WP(lot, x, 0.7f, z), lot.rotation);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(width, 1.4f, 0.3f);
            data.vehicleBarriers.Add(bc);
        }

        void InteriorLight(Matrix4x4 lot, Vector3 local, float range, float intensity)
        {
            var go = new GameObject("IcIsik");
            go.transform.SetParent(root, false);
            go.transform.position = WP(lot, local.x, local.y, local.z);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.color = Mats.Hex("fff1dc");
            l.shadows = LightShadows.None;
            l.enabled = false;
            go.AddComponent<InteriorLight>().Init(l, intensity);
        }

        /// <summary>
        /// İçine yürüyerek girilen market: camlı ön cephe, raf koridorları, içecek dolapları, kasa ve kasiyer.
        /// Lot çerçevesi: ön yüz -z (yol), derinlik +z.
        /// </summary>
        void WalkInMarket(Ctx ctx, Matrix4x4 lot, float wdt, float depth, string name, Color brand, int side)
        {
            BeginBuilding(ctx, lot, wdt, 0, depth);
            var b = ctx.batch;
            const float H = 3.9f, wallT = 0.25f, step = 0.22f;
            float fy = SidewalkTop + step;
            var wallMat = Mats.Lit(Mats.Hex("ece6da"));
            var floorMat = Mats.Textured(ProcTex.Tiles(Mats.Hex("ebe8e1"), Mats.Hex("d4d0c6"), "tiles_market"), Color.white, null, 0.35f);

            // zemin, duvarlar
            b[floorMat].Box(Local(lot, 0, SidewalkTop + step / 2, depth / 2), new Vector3(wdt, step, depth), new Vector2(0.5f, 0.5f));
            b[wallMat].Box(Local(lot, 0, SidewalkTop + H / 2, depth - wallT / 2), new Vector3(wdt, H, wallT), Vector2.one);
            b[wallMat].Box(Local(lot, -wdt / 2 + wallT / 2, SidewalkTop + H / 2, depth / 2), new Vector3(wallT, H, depth), Vector2.one);
            b[wallMat].Box(Local(lot, wdt / 2 - wallT / 2, SidewalkTop + H / 2, depth / 2), new Vector3(wallT, H, depth), Vector2.one);
            AddCollider(ctx, lot, new Vector3(0, SidewalkTop + H / 2, depth - wallT / 2), new Vector3(wdt, H, wallT));
            AddCollider(ctx, lot, new Vector3(-wdt / 2 + wallT / 2, SidewalkTop + H / 2, depth / 2), new Vector3(wallT, H, depth));
            AddCollider(ctx, lot, new Vector3(wdt / 2 - wallT / 2, SidewalkTop + H / 2, depth / 2), new Vector3(wallT, H, depth));
            AddCollider(ctx, lot, new Vector3(0, fy / 2, depth / 2), new Vector3(wdt, fy, depth)); // iç zemin (eşik basamağı)

            // ön cephe: sol tarafta kapı, kalanı cam
            float doorX = -wdt / 2 + 2.2f, doorW = 1.8f;
            void FrontSeg(float xa, float xb)
            {
                float w = xb - xa;
                if (w < 0.05f) return;
                float cx = (xa + xb) / 2;
                b[wallMat].Box(Local(lot, cx, SidewalkTop + 0.35f, wallT / 2), new Vector3(w, 0.7f, wallT), Vector2.one);
                b[mGlassClear].Box(Local(lot, cx, SidewalkTop + 0.7f + 1.1f, wallT / 2), new Vector3(w, 2.2f, 0.06f), Vector2.one);
                int n = Mathf.Max(1, Mathf.RoundToInt(w / 1.8f));
                for (int i = 0; i <= n; i++)
                    b[mDark].Box(Local(lot, xa + i * w / n, SidewalkTop + 1.8f, wallT / 2), new Vector3(0.07f, 2.2f, 0.1f), Vector2.one);
                AddCollider(ctx, lot, new Vector3(cx, SidewalkTop + 1.45f, wallT / 2), new Vector3(w, 2.9f, wallT));
            }
            FrontSeg(-wdt / 2, doorX - doorW / 2);
            FrontSeg(doorX + doorW / 2, wdt / 2);
            b[wallMat].Box(Local(lot, 0, SidewalkTop + 2.9f + (H - 2.9f) / 2, wallT / 2), new Vector3(wdt, H - 2.9f, wallT), Vector2.one);
            b[mDark].Box(Local(lot, doorX - doorW / 2, SidewalkTop + 1.45f, wallT / 2), new Vector3(0.1f, 2.9f, 0.3f), Vector2.one);
            b[mDark].Box(Local(lot, doorX + doorW / 2, SidewalkTop + 1.45f, wallT / 2), new Vector3(0.1f, 2.9f, 0.3f), Vector2.one);
            // açık sürgü kapı kanatları
            b[mGlassClear].Box(Local(lot, doorX - doorW / 2 - 0.5f, SidewalkTop + 1.45f, wallT + 0.05f), new Vector3(0.9f, 2.6f, 0.04f), Vector2.one);
            VehicleBarrier(ctx, lot, doorX, -0.35f, doorW + 0.3f);

            // çatı, tavan (alt yüzü içeriden görünür), korkuluk, tabela
            b[mRoofFlat].Box(Local(lot, 0, SidewalkTop + H + 0.15f, depth / 2), new Vector3(wdt, 0.3f, depth), Vector2.one);
            b[mCeiling].Box(Local(lot, 0, SidewalkTop + H - 0.05f, depth / 2), new Vector3(wdt - 0.5f, 0.1f, depth - 0.5f), Vector2.one, default, null, true);
            Parapet(ctx, lot, wdt, depth, SidewalkTop + H + 0.3f, wallMat);
            var signMat = Neon(brand, brand * 0.75f);
            b[signMat].Box(Local(lot, 0, SidewalkTop + H - 0.45f, -0.1f), new Vector3(wdt * 0.85f, 0.75f, 0.14f), Vector2.one);
            Label(root, name, lot.MultiplyPoint3x4(new Vector3(0, SidewalkTop + H - 0.45f, -0.18f)),
                Quaternion.LookRotation(lot.MultiplyVector(Vector3.forward)), Mathf.Min(0.07f, wdt * 0.8f / Mathf.Max(6, name.Length) * 0.16f), Color.white);
            b[Awning(brand)].Box(lot * Matrix4x4.TRS(new Vector3(doorX, SidewalkTop + 3.0f, -0.6f), Quaternion.Euler(-14, 0, 0), Vector3.one), new Vector3(2.6f, 0.08f, 1.2f), new Vector2(1f / 2.6f, 1f));

            // tavan ışıkları
            var panel = Mats.Emissive(Color.white, Mats.Hex("fff8ea"), 1.4f);
            for (float x = -wdt / 2 + 2f; x < wdt / 2 - 1f; x += 3f)
            for (float z = 2f; z < depth - 1f; z += 3f)
                b[panel].Box(Local(lot, x, SidewalkTop + H - 0.12f, z), new Vector3(1.2f, 0.04f, 0.45f), Vector2.one);
            InteriorLight(lot, new Vector3(0, SidewalkTop + H - 0.6f, depth / 2), Mathf.Max(wdt, depth) * 0.95f, 9f);

            // raf koridorları
            float W = wdt - wallT * 2;
            float zA = 3.8f, zB = depth - 2.3f, Lz = zB - zA;
            var info = new MarketInfo { name = name, brand = brand, walkIn = true };
            Color[] palette =
            {
                Mats.Hex("c0392b"), Mats.Hex("e8b923"), Mats.Hex("2c6fb0"), Mats.Hex("27ae60"), Mats.Hex("e67e22"), Mats.Hex("8e44ad"),
                Mats.Hex("f2ece0"), Mats.Hex("7b4a2d"), Mats.Hex("1f3a5f"), Mats.Hex("e05a8a"), Mats.Hex("5dade2"), Mats.Hex("2f4f2f")
            };
            var prodMats = new Material[palette.Length];
            for (int i = 0; i < palette.Length; i++) prodMats[i] = Mats.Lit(palette[i], 0.45f);
            var tagMat = Mats.Lit(Mats.Hex("ffe45c"), 0.3f);

            // Rafa ürün diz: gerçek marketteki gibi aynı üründen 3-6'lık "yüzler"; karton kutu (önünde etiket),
            // şişe (boyunlu, etiket bantlı), üst üste kutu içecek, cips paketi. x: rafın ürün ekseni, sd: koridora bakan yön.
            void ShelfProducts(float x, float sd, float y, float z0, float z1)
            {
                float pz = z0;
                while (pz < z1 - 0.12f)
                {
                    int kind = rnd.Next(4);
                    var m = prodMats[rnd.Next(prodMats.Length)];
                    var label = rnd.Next(3) == 0 ? mDark : mWhite;
                    float h = kind switch { 0 => R(0.18f, 0.32f), 1 => R(0.22f, 0.32f), 2 => 0.24f, _ => R(0.16f, 0.24f) };
                    float wz = kind switch { 0 => R(0.13f, 0.22f), 1 => 0.085f, 2 => 0.072f, _ => 0.17f };
                    int n = rnd.Next(3, 7);
                    for (int i = 0; i < n && pz + wz < z1; i++, pz += wz + 0.015f)
                    {
                        float cz = pz + wz / 2;
                        switch (kind)
                        {
                            case 0:
                                b[m].Box(Local(lot, x, y + h / 2, cz), new Vector3(0.26f, h, wz), Vector2.one);
                                b[label].Box(Local(lot, x + sd * 0.132f, y + h * 0.58f, cz), new Vector3(0.006f, h * 0.32f, wz * 0.78f), Vector2.one);
                                break;
                            case 1:
                                b[m].Cylinder(Local(lot, x, y + h * 0.36f, cz), 0.04f, h * 0.72f, 6, true, 0.036f);
                                b[m].Cylinder(Local(lot, x, y + h * 0.84f, cz), 0.017f, h * 0.24f, 5);
                                b[label].Cylinder(Local(lot, x, y + h * 0.34f, cz), 0.0415f, h * 0.26f, 6, false);
                                break;
                            case 2:
                                b[m].Cylinder(Local(lot, x, y + 0.06f, cz), 0.034f, 0.12f, 6);
                                b[m].Cylinder(Local(lot, x, y + 0.18f, cz), 0.034f, 0.12f, 6);
                                break;
                            default:
                                b[m].Box(Local(lot, x, y + h / 2, cz) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, sd * 9f)), new Vector3(0.08f, h, wz), Vector2.one);
                                b[label].Box(Local(lot, x + sd * 0.05f, y + h * 0.55f, cz), new Vector3(0.006f, h * 0.28f, wz * 0.6f), Vector2.one);
                                break;
                        }
                    }
                    pz += R(0.02f, 0.06f);
                }
            }
            int units = Mathf.Max(1, Mathf.FloorToInt((W - 3.2f + 1.7f) / 2.6f));
            float span = (units - 1) * 2.6f;
            int cat = 0;
            if (Lz > 2f)
                for (int u = 0; u < units; u++)
                {
                    float ux = -span / 2 + u * 2.6f + 0.4f;
                    b[mDark].Box(Local(lot, ux, fy + 0.06f, zA + Lz / 2), new Vector3(0.9f, 0.12f, Lz), Vector2.one);
                    b[mMetal].Box(Local(lot, ux, fy + 0.95f, zA + Lz / 2), new Vector3(0.06f, 1.9f, Lz), Vector2.one);
                    foreach (float sd in new[] { -1f, 1f })
                    {
                        foreach (float hy in new[] { 0.4f, 0.85f, 1.3f, 1.75f })
                        {
                            b[mMetal].Box(Local(lot, ux + sd * 0.24f, fy + hy, zA + Lz / 2), new Vector3(0.4f, 0.04f, Lz), Vector2.one);
                            b[tagMat].Box(Local(lot, ux + sd * 0.445f, fy + hy - 0.005f, zA + Lz / 2), new Vector3(0.012f, 0.045f, Lz - 0.1f), Vector2.one); // fiyat etiketi bandı
                            ShelfProducts(ux + sd * 0.26f, sd, fy + hy + 0.02f, zA + 0.1f, zB - 0.08f);
                        }
                        info.shelves.Add(new ShelfInfo
                        {
                            position = WP(lot, ux + sd * 1.15f, fy, zA + Lz / 2),
                            facing = lot.MultiplyVector(new Vector3(sd, 0, 0)),
                            category = AisleCategories[cat++ % AisleCategories.Length]
                        });
                    }
                    AddCollider(ctx, lot, new Vector3(ux, fy + 1.0f, zA + Lz / 2), new Vector3(0.95f, 2.0f, Lz));
                }
            // içecek dolapları (arka duvar)
            float fz = depth - wallT - 0.42f;
            b[mWhite].Box(Local(lot, 0, fy + 1.05f, fz), new Vector3(W - 1.2f, 2.1f, 0.8f), Vector2.one);
            b[Mats.Emissive(Mats.Hex("e8f6ff"), Mats.Hex("cfeeff"), 1.0f)].Box(Local(lot, 0, fy + 1.1f, fz + 0.1f), new Vector3(W - 1.5f, 1.7f, 0.05f), Vector2.one);
            for (float x = -W / 2 + 1f; x < W / 2 - 0.9f; x += 0.22f)
            for (int row = 0; row < 3; row++)
                b[prodMats[rnd.Next(prodMats.Length)]].Cylinder(Local(lot, x, fy + 0.5f + row * 0.55f, fz - 0.1f), 0.05f, 0.28f, 6);
            b[mGlassClear].Box(Local(lot, 0, fy + 1.1f, fz - 0.42f), new Vector3(W - 1.3f, 1.8f, 0.04f), Vector2.one);
            AddCollider(ctx, lot, new Vector3(0, fy + 1.05f, fz), new Vector3(W - 1.2f, 2.1f, 0.85f));
            info.shelves.Add(new ShelfInfo { position = WP(lot, 0, fy, fz - 1.35f), facing = lot.MultiplyVector(Vector3.back), category = "İçecekler" });

            // kasa: kapının sağında, tezgâhın arkasında kasiyer
            float cx = Mathf.Min(doorX + doorW / 2 + 2.2f, W / 2 - 1.6f);
            b[Mats.Lit(Mats.Hex("6d4c41"))].Box(Local(lot, cx, fy + 0.5f, 1.9f), new Vector3(2.6f, 1.0f, 0.8f), Vector2.one);
            b[Mats.Lit(Mats.Hex("d8c3a0"))].Box(Local(lot, cx, fy + 1.02f, 1.9f), new Vector3(2.7f, 0.05f, 0.9f), Vector2.one);
            b[mDark].Box(Local(lot, cx + 0.6f, fy + 1.2f, 1.75f), new Vector3(0.45f, 0.32f, 0.4f), Vector2.one);
            b[Mats.Emissive(Mats.Hex("2a6e4a"), Mats.Hex("4fff9f"), 0.6f)].Box(Local(lot, cx + 0.6f, fy + 1.45f, 1.95f), new Vector3(0.32f, 0.2f, 0.03f), Vector2.one);
            for (int k = 0; k < 6; k++)
                b[prodMats[rnd.Next(prodMats.Length)]].Box(Local(lot, cx - 1.0f + (k % 3) * 0.22f, fy + 1.12f + (k / 3) * 0.16f, 2.15f), new Vector3(0.18f, 0.14f, 0.1f), Vector2.one);
            AddCollider(ctx, lot, new Vector3(cx, fy + 0.5f, 1.9f), new Vector3(2.6f, 1.0f, 0.8f));
            info.cashierPos = WP(lot, cx, fy, 0.95f);
            info.cashierYaw = Quaternion.LookRotation(lot.MultiplyVector(Vector3.forward)).eulerAngles.y;
            info.cashierSpot = WP(lot, cx, fy, 3.0f);
            info.door = WP(lot, doorX, SidewalkTop, -1.3f);
            info.interior = WorldRect(lot, -wdt / 2 + wallT, wdt / 2 - wallT, wallT, depth - wallT);
            info.floorY = (rigidBase ?? 0f) + fy;
            data.markets.Add(info);
            EndRigid(ctx);
        }
    }

    /// <summary>İç mekân ışığı: sadece oyuncu yakındayken yanar (performans).</summary>
    public class InteriorLight : MonoBehaviour
    {
        Light l;
        float intensity, timer;

        public void Init(Light light, float maxIntensity)
        {
            l = light;
            intensity = maxIntensity;
        }

        void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0 || l == null) return;
            timer = 0.4f;
            var gm = GameManager.I;
            bool near = gm != null && gm.player != null && (gm.PlayerPos - transform.position).sqrMagnitude < 32f * 32f;
            l.enabled = near;
            l.intensity = intensity;
        }
    }
}
