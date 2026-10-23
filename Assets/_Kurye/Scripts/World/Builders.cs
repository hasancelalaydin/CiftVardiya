using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>İnsan figürünün hareketli parçaları; basit yürüme ve el sallama animasyonu.</summary>
    public class PersonRig : MonoBehaviour
    {
        public Transform legL, legR, armL, armR, upper;
        /// <summary>Paket sağ elde, bacağın yanında sallanır (sol kol serbest).</summary>
        public bool carrying;
        /// <summary>Motoru itme pozu: iki kol öne, gidonda.</summary>
        public bool pushing;
        float phase;
        float waveT = -1;

        public void Walk(float speed, float dt)
        {
            phase += speed * dt * 4.2f;
            float k = Mathf.Clamp01(speed);
            float s = Mathf.Sin(phase) * 32f * k;
            legL.localRotation = Quaternion.Euler(s, 0, 0);
            legR.localRotation = Quaternion.Euler(-s, 0, 0);
            Arms(s);
            upper.localPosition = new Vector3(0, Mathf.Abs(Mathf.Cos(phase)) * 0.035f * k, 0);
        }

        public void Idle(float dt)
        {
            phase += dt;
            legL.localRotation = legR.localRotation = Quaternion.identity;
            upper.localPosition = new Vector3(0, Mathf.Sin(phase * 1.6f) * 0.008f, 0);
            Arms(0f);
        }

        /// <summary>Kol pozu; s: yürüme salınımı (derece).</summary>
        void Arms(float s)
        {
            if (pushing)
            {
                // motor sağda: eller öne ve sağa, gidona uzanır (z+ eli +x'e götürür)
                armL.localRotation = Quaternion.Euler(-60f, 0, 20f);
                armR.localRotation = Quaternion.Euler(-54f, 0, 10f);
                return;
            }
            if (waveT >= 0) return;
            armL.localRotation = Quaternion.Euler(-s * 0.8f, 0, 4);
            // paketi taşıyan kol aşağıda, hafif dışa açık (paket bacağa değmesin) ve az sallanır
            armR.localRotation = carrying ? Quaternion.Euler(s * 0.2f, 0, 9f) : Quaternion.Euler(s * 0.8f, 0, -4);
        }

        /// <summary>El sallamayı aç/kapa. Her karede çağrılabilir: sadece durum değişince sıfırlar (yoksa kol havada donuyordu).</summary>
        public void SetWaving(bool on)
        {
            if (on == waveT >= 0) return;
            waveT = on ? 0 : -1;
        }

        /// <summary>Sandalyede oturma: bacaklar öne, kollar masada.</summary>
        public void Sit(float dt)
        {
            phase += dt;
            legL.localRotation = legR.localRotation = Quaternion.Euler(-82f, 0, 0);
            upper.localPosition = new Vector3(0, Mathf.Sin(phase * 1.3f) * 0.006f, 0);
            if (waveT < 0)
            {
                armL.localRotation = Quaternion.Euler(-55f + Mathf.Sin(phase * 0.7f) * 6f, 0, 6);
                armR.localRotation = Quaternion.Euler(-48f, 0, -6);
            }
        }

        /// <summary>Pompacı / kasiyer: kolu uzatıp iş yapıyor gibi.</summary>
        public void Work(float dt)
        {
            phase += dt;
            legL.localRotation = legR.localRotation = Quaternion.identity;
            upper.localPosition = Vector3.zero;
            armR.localRotation = Quaternion.Euler(-70f + Mathf.Sin(phase * 2.4f) * 8f, 0, -8f);
            armL.localRotation = Quaternion.Euler(-20f, 0, 6f);
        }

        void LateUpdate()
        {
            if (waveT < 0) return;
            waveT += Time.deltaTime;
            armR.localRotation = Quaternion.Euler(0, 0, 150 + Mathf.Sin(waveT * 9f) * 18f);
        }
    }

    public class CarParts
    {
        public Transform root;
        public Material sirenRed, sirenBlue;
        public Light sirenLight;
        public Renderer[] renderers;
    }

    public class ScooterParts
    {
        public Transform model, wheelFront, wheelRear, lid, fpAnchor, packageVisual;
        public Light headlight;
        public TextMesh dash;
        public readonly List<Renderer> riderBody = new List<Renderer>();
        public readonly List<Renderer> riderArms = new List<Renderer>();

        /// <summary>Motordan inince sürücü modeli gizlenir (yerine yürüyen kurye çıkar).</summary>
        public void SetRiderVisible(bool on)
        {
            foreach (var r in riderBody) r.enabled = on;
            foreach (var r in riderArms) r.enabled = on;
        }
    }

    /// <summary>Kodla low-poly insan, araba ve motor üretimi. Mesh'ler önbelleğe alınır, renkler malzemeyle değişir.</summary>
    public static class Builders
    {
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, MeshBuilder> sources = new Dictionary<string, MeshBuilder>();

        static Mesh M(string key, Action<MeshBuilder> build)
        {
            if (meshes.TryGetValue(key, out var m)) return m;
            var b = new MeshBuilder();
            build(b);
            m = b.ToMesh(key);
            meshes[key] = m;
            sources[key] = b;
            return m;
        }

        public static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, int layer, bool shadows = true)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Matrix4x4 T(float x, float y, float z) => Matrix4x4.Translate(new Vector3(x, y, z));
        static Matrix4x4 TR(float x, float y, float z, float rx, float ry, float rz) =>
            Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(rx, ry, rz), Vector3.one);

        // ------------------------------------------------------------------ İnsan

        public static readonly Color[] SkinTones =
        {
            Mats.Hex("f1c9a5"), Mats.Hex("e0ac7e"), Mats.Hex("c68b5e"), Mats.Hex("9c6a43"), Mats.Hex("f6d7bd")
        };

        public static readonly Color[] ClothColors =
        {
            Mats.Hex("c0392b"), Mats.Hex("2e86c1"), Mats.Hex("27ae60"), Mats.Hex("8e44ad"), Mats.Hex("f39c12"),
            Mats.Hex("2c3e50"), Mats.Hex("7f8c8d"), Mats.Hex("d35400"), Mats.Hex("16a085"), Mats.Hex("ecf0f1"),
            Mats.Hex("34495e"), Mats.Hex("b03a6a")
        };

        public static readonly Color[] HairColors =
        {
            Mats.Hex("2b1d14"), Mats.Hex("4a3020"), Mats.Hex("111111"), Mats.Hex("8a6a3a"), Mats.Hex("9a9a9a")
        };

        // Kafa: pürüzsüz elipsoit (merkez 1.64, yarıçap 0.135 x 0.155 x 0.145). Saç ayrı bir kabuk: kafadan her yerde
        // ~%12 dışarıda, yüzün üstünde biter. Eskiden ikisi de pürüzlü küreydi ve yüzeyler iç içe geçiyordu:
        // saç kafanın içine giriyor, yer yer titreşiyordu (z-fighting), gözler kafaya gömülüyordu.
        const float HeadY = 1.64f;
        static readonly Vector3 HeadR = new Vector3(0.135f, 0.155f, 0.145f);

        // Kurye kaskı: pürüzsüz elipsoit; vizör aynı elipsoidin %3.5 büyüğü üzerinde düz kenarlı ön bant (kaskı sarar)
        static readonly Vector3 HelmetR = new Vector3(0.19f, 0.18f, 0.2f);
        static void Visor(MeshBuilder b, Matrix4x4 m) => b.EllipsoidBand(m, HelmetR * 1.035f, -68f, 68f, -24f, 12f, 16, 4);

        /// <summary>Kafa elipsoidinin (x, y) noktasındaki ön yüz derinliği; y kafa merkezine göre.</summary>
        static float FaceZ(float x, float y) =>
            HeadR.z * Mathf.Sqrt(Mathf.Max(0f, 1f - (x / HeadR.x) * (x / HeadR.x) - (y / HeadR.y) * (y / HeadR.y)));

        /// <summary>Yüze yarı gömülü küçük kutu (göz, kaş, ağız): ön yüzü elipsoidin ~4 mm önünde.</summary>
        static void FaceBox(MeshBuilder b, float x, float y, Vector3 size)
        {
            float z = FaceZ(x, y) - size.z * 0.5f + 0.004f;
            // yüzün eğimine göre hafif döndür ki yanlardaki göz kenarı havada kalmasın
            float yaw = Mathf.Asin(Mathf.Clamp(x / HeadR.x, -1f, 1f)) * Mathf.Rad2Deg * 0.6f;
            b.Box(Matrix4x4.TRS(new Vector3(x, HeadY + y, z), Quaternion.Euler(0, yaw, 0), Vector3.one), size, Vector2.one);
        }

        /// <summary>Saç stilleri: 0 kısa, 1 uzun (enseye iner), 2 topuz, 3 kel.</summary>
        static void HairShape(MeshBuilder b, int style)
        {
            var r = new Vector3(HeadR.x * 1.12f, HeadR.y * 1.1f, HeadR.z * 1.12f);
            var m = T(0, HeadY + 0.012f, -0.006f);
            switch (style)
            {
                case 1:
                    b.PartialBlob(m, r, v => v.y > 0.22f || (v.z < -0.1f && v.y > -0.85f) || (Mathf.Abs(v.x) > 0.75f && v.y > -0.6f && v.z < 0.25f));
                    break;
                case 2:
                    b.PartialBlob(m, r, v => v.y > 0.25f || (v.z < -0.3f && v.y > -0.4f));
                    b.Blob(T(0, HeadY + 0.13f, -0.13f), new Vector3(0.07f, 0.065f, 0.07f), 4, 0f, 2);
                    break;
                default:
                    b.PartialBlob(m, r, v => v.y > 0.25f || (v.z < -0.35f && v.y > -0.45f) || (Mathf.Abs(v.x) > 0.8f && v.y > 0f && v.z < 0f));
                    break;
            }
        }

        static string CK(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <param name="noHair">Saç çizilmez (kask takan kurye).</param>
        public static PersonRig Person(Transform parent, Vector3 pos, float yaw, System.Random rnd, Color? shirtOverride = null,
            bool hat = false, Color? hatColor = null, float scale = 1f, bool cull = true, bool noHair = false)
        {
            Color shirt = shirtOverride ?? ClothColors[rnd.Next(ClothColors.Length)];
            Color pants = ClothColors[rnd.Next(ClothColors.Length)] * 0.7f;
            pants.a = 1;
            Color skin = SkinTones[rnd.Next(SkinTones.Length)];
            Color hair = HairColors[rnd.Next(HairColors.Length)];
            int hairStyle = rnd.Next(10) switch { < 5 => 0, < 7 => 1, < 9 => 2, _ => 3 };

            var root = new GameObject("Kisi").transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0, yaw, 0);
            root.localScale = Vector3.one * scale;
            var rig = root.gameObject.AddComponent<PersonRig>();

            var upper = new GameObject("Ust").transform;
            upper.SetParent(root, false);
            rig.upper = upper;

            // Kişi 5 parça: üst gövde (gövde+kafa+yüz+saç/şapka), iki bacak (+ayakkabı), iki kol (+el).
            // Renkler palet dokusundan gelir: hepsi tek malzeme. Eskiden 12 ayrı parça/malzemeydi; kalabalık
            // akşamlarda yüzlerce çizim çağrısı yapıyordu (zayıf ekran kartlarında kare hızını en çok düşüren şey).
            Color shoe = Mats.Hex("2a2522"), eye = Mats.Hex("1b1410");
            Color hatC = hatColor ?? shirt;
            bool drawHair = !hat && !noHair && hairStyle != 3;
            string upperKey = $"pu_{CK(shirt)}_{CK(skin)}_{(hat ? "h" + CK(hatC) : drawHair ? "s" + hairStyle + CK(hair) : "-")}";
            var upperMesh = M(upperKey, b =>
            {
                Palette.AddColored(b, shirt, s =>
                {
                    s.Box(T(0, 1.18f, 0), new Vector3(0.44f, 0.62f, 0.25f), Vector2.one);
                    s.Box(T(0, 0.9f, 0), new Vector3(0.4f, 0.12f, 0.23f), Vector2.one);
                });
                Palette.AddColored(b, skin, s =>
                {
                    s.Blob(T(0, HeadY, 0), HeadR, 3, 0f, 2);
                    s.Cylinder(T(0, 1.5f, -0.01f), 0.055f, 0.14f, 8);                                    // boyun
                    s.Box(T(0, HeadY - 0.02f, FaceZ(0, -0.02f) + 0.01f), new Vector3(0.03f, 0.045f, 0.035f), Vector2.one); // burun
                    s.Box(T(-HeadR.x, HeadY, 0), new Vector3(0.03f, 0.05f, 0.04f), Vector2.one);              // kulaklar
                    s.Box(T(HeadR.x, HeadY, 0), new Vector3(0.03f, 0.05f, 0.04f), Vector2.one);
                });
                // gözler, kaşlar ve ağız yüz yüzeyine yarı gömülü: her biri kendi noktasındaki yüz derinliğine oturur
                Palette.AddColored(b, eye, s =>
                {
                    FaceBox(s, -0.048f, 0.025f, new Vector3(0.028f, 0.032f, 0.012f));
                    FaceBox(s, 0.048f, 0.025f, new Vector3(0.028f, 0.032f, 0.012f));
                    FaceBox(s, -0.048f, 0.064f, new Vector3(0.042f, 0.01f, 0.012f));
                    FaceBox(s, 0.048f, 0.064f, new Vector3(0.042f, 0.01f, 0.012f));
                    FaceBox(s, 0f, -0.075f, new Vector3(0.05f, 0.01f, 0.012f)); // ağız
                });
                if (hat)
                    Palette.AddColored(b, hatC, s =>
                    {
                        s.Cylinder(T(0, HeadY + 0.125f, -0.005f), HeadR.x * 1.18f, 0.11f, 12, true, HeadR.x * 1.08f);
                        s.Cylinder(T(0, HeadY + 0.07f, -0.005f), HeadR.z * 1.12f, 0.02f, 12);
                        s.Box(T(0, HeadY + 0.08f, HeadR.z + 0.06f), new Vector3(0.24f, 0.022f, 0.14f), Vector2.one);
                    });
                else if (drawHair) Palette.AddColored(b, hair, s => HairShape(s, hairStyle));
            });
            var legMesh = M($"pl_{CK(pants)}", b =>
            {
                Palette.AddColored(b, pants, s => s.Box(T(0, -0.42f, 0), new Vector3(0.17f, 0.84f, 0.19f), Vector2.one));
                Palette.AddColored(b, shoe, s => s.Box(T(0, -0.85f, 0.05f), new Vector3(0.18f, 0.1f, 0.28f), Vector2.one));
            });
            var armMesh = M($"pa_{CK(shirt)}_{CK(skin)}", b =>
            {
                Palette.AddColored(b, shirt, s => s.Box(T(0, -0.27f, 0), new Vector3(0.12f, 0.56f, 0.13f), Vector2.one));
                Palette.AddColored(b, skin, s => s.Box(T(0, -0.6f, 0), new Vector3(0.1f, 0.12f, 0.11f), Vector2.one));
            });
            Palette.Upload();

            var mat = Palette.For(0.15f, 0f);
            // Detail katmanı: grafik kalitesine göre uzaktan çizilmez (kamera katman mesafesi)
            int layer = Layers.Detail;
            // kollar gölge düşürmez (gövdenin gölgesi yeterli; yüzlerce kişide gölge geçişi ciddi yük)
            Part("Ust", upper, upperMesh, mat, Vector3.zero, Quaternion.identity, layer);
            rig.legL = Part("BacakL", root, legMesh, mat, new Vector3(-0.1f, 0.88f, 0), Quaternion.identity, layer).transform;
            rig.legR = Part("BacakR", root, legMesh, mat, new Vector3(0.1f, 0.88f, 0), Quaternion.identity, layer).transform;
            rig.armL = Part("KolL", upper, armMesh, mat, new Vector3(-0.29f, 1.45f, 0), Quaternion.identity, layer, false).transform;
            rig.armR = Part("KolR", upper, armMesh, mat, new Vector3(0.29f, 1.45f, 0), Quaternion.identity, layer, false).transform;

            // uzaktaki kişileri çizme (~110 m): kalabalık akşamlarda yüzlerce parça kare hızını düşürüyordu
            if (cull)
            {
                var lod = root.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.015f, root.GetComponentsInChildren<Renderer>(true)) });
                lod.RecalculateBounds();
            }
            return rig;
        }

        // ------------------------------------------------------------------ Araba

        public enum CarStyle { Sedan, Taxi, Police, Van, Bus, Truck, Motorbike, CourierBike, Pickup, Minibus, ParkedBike }

        /// <summary>ParkedBike: sürücüsüz, park etmiş motosiklet (tamirhane, kaldırım).</summary>
        public static bool IsBike(CarStyle s) => s == CarStyle.Motorbike || s == CarStyle.CourierBike || s == CarStyle.ParkedBike;

        /// <summary>Araç boyu (çarpışma kutusu ve trafik aralığı için).</summary>
        public static float CarLength(CarStyle s) => s switch
        {
            CarStyle.Bus => 10.5f, CarStyle.Truck => 7.2f, CarStyle.Minibus => 6.2f, CarStyle.Van => 4.8f, CarStyle.Pickup => 4.9f,
            CarStyle.Motorbike or CarStyle.CourierBike or CarStyle.ParkedBike => 2.1f, _ => 4.2f
        };
        public static float CarHeight(CarStyle s) => s switch
        {
            CarStyle.Bus => 3.1f, CarStyle.Truck => 3.0f, CarStyle.Minibus => 2.5f, CarStyle.Van => 2.0f, CarStyle.Pickup => 1.9f,
            CarStyle.Motorbike or CarStyle.CourierBike or CarStyle.ParkedBike => 1.9f, _ => 1.65f
        };
        public static float CarWidth(CarStyle s) => s switch
        {
            CarStyle.Bus or CarStyle.Truck => 2.4f, CarStyle.Minibus => 2.0f, CarStyle.Motorbike or CarStyle.CourierBike or CarStyle.ParkedBike => 0.7f, _ => 1.8f
        };

        struct Piece { public string key; public Mesh mesh; public Material mat; public bool shadow; public string name; }

        /// <summary>Aracın parçaları (paylaşılan mesh + malzeme). Hem hareketli araçlar hem birleştirilmiş park etmiş araçlar kullanır.</summary>
        static List<Piece> CarPieces(Color bodyColor, CarStyle style)
        {
            var list = new List<Piece>();
            void Add(string name, string key, Action<MeshBuilder> build, Material mat, bool shadow = true) =>
                list.Add(new Piece { name = name, key = key, mesh = M(key, build), mat = mat, shadow = shadow });

            var glass = Mats.Lit(Mats.Hex("1c2733"), 0.9f);
            var dark = Mats.Lit(Mats.Hex("1e1e1e"));
            var head = Mats.Emissive(Color.white, Mats.Hex("fff4d6"), 1.5f);
            var rear = Mats.Emissive(Mats.Hex("b0201a"), Mats.Hex("ff2a1a"), 1.2f);
            var body = Mats.Lit(bodyColor, 0.55f, 0.1f);

            if (IsBike(style))
            {
                // motosiklet ve sürücüsü; kurye motorunda arkada renkli paket çantası
                bool courier = style == CarStyle.CourierBike;
                Add("Kasa", "c_body_moto", b =>
                {
                    b.Box(T(0, 0.58f, -0.1f), new Vector3(0.34f, 0.3f, 1.15f), Vector2.one);
                    b.Box(TR(0, 0.78f, 0.52f, -20, 0, 0), new Vector3(0.36f, 0.42f, 0.12f), Vector2.one);
                    b.Box(TR(0, 0.5f, 0.74f, -30, 0, 0), new Vector3(0.16f, 0.08f, 0.36f), Vector2.one);
                }, body);
                Add("Lastik", "c_dark_moto", b =>
                {
                    b.Cylinder(TR(0, 0.3f, 0.7f, 0, 0, 90), 0.3f, 0.12f, 10);
                    b.Cylinder(TR(0, 0.3f, -0.7f, 0, 0, 90), 0.3f, 0.12f, 10);
                    b.Cylinder(TR(0, 0.72f, 0.62f, -22, 0, 0), 0.03f, 0.75f, 5);
                    b.Cylinder(TR(0, 1.08f, 0.5f, 0, 0, 90), 0.022f, 0.68f, 5);
                    b.Box(TR(0, 0.84f, -0.32f, -4, 0, 0), new Vector3(0.3f, 0.09f, 0.6f), Vector2.one);
                    b.Box(T(0, 0.4f, -0.55f), new Vector3(0.12f, 0.12f, 0.5f), Vector2.one);
                }, dark);
                if (style == CarStyle.ParkedBike)
                {
                    Add("ArkaFar", "c_rl_moto", b => b.Box(T(0, 0.62f, -0.72f), new Vector3(0.14f, 0.06f, 0.03f), Vector2.one), rear, false);
                    return list;
                }
                // sürücü: koyu mont, kot, kask (gövde renginde)
                Add("Surucu", "c_rider_moto", b =>
                {
                    b.Box(TR(0, 1.24f, -0.3f, 16, 0, 0), new Vector3(0.44f, 0.6f, 0.27f), Vector2.one);
                    b.Box(TR(-0.27f, 1.26f, 0.08f, -62, -7, 0), new Vector3(0.11f, 0.7f, 0.12f), Vector2.one);
                    b.Box(TR(0.27f, 1.26f, 0.08f, -62, 7, 0), new Vector3(0.11f, 0.7f, 0.12f), Vector2.one);
                }, Mats.Lit(Mats.Hex("2f3540")));
                Add("Bacak", "c_legs_moto", b =>
                {
                    b.Box(TR(-0.13f, 0.95f, -0.1f, 80, 0, 0), new Vector3(0.16f, 0.48f, 0.18f), Vector2.one);
                    b.Box(TR(0.13f, 0.95f, -0.1f, 80, 0, 0), new Vector3(0.16f, 0.48f, 0.18f), Vector2.one);
                    b.Box(TR(-0.16f, 0.62f, 0.14f, 10, 0, 0), new Vector3(0.14f, 0.48f, 0.16f), Vector2.one);
                    b.Box(TR(0.16f, 0.62f, 0.14f, 10, 0, 0), new Vector3(0.14f, 0.48f, 0.16f), Vector2.one);
                }, Mats.Lit(Mats.Hex("2d3b6b")));
                Add("Kask", "c_helmet_moto", b => b.Blob(T(0, 1.69f, -0.2f), new Vector3(0.18f, 0.17f, 0.19f), 5, 0f, 2), body);
                if (courier)
                    Add("Canta", "c_box_moto", b =>
                    {
                        b.Box(T(0, 1.15f, -0.76f), new Vector3(0.48f, 0.44f, 0.46f), Vector2.one);
                        b.Box(T(0, 0.88f, -0.58f), new Vector3(0.12f, 0.12f, 0.26f), Vector2.one);
                    }, body);
                Add("OnFar", "c_fl_moto", b => b.Box(T(0, 0.98f, 0.6f), new Vector3(0.14f, 0.1f, 0.03f), Vector2.one), head, false);
                Add("ArkaFar", "c_rl_moto", b => b.Box(T(0, 0.62f, -0.72f), new Vector3(0.14f, 0.06f, 0.03f), Vector2.one), rear, false);
                return list;
            }

            if (style == CarStyle.Minibus)
            {
                float lm = CarLength(style);
                Add("Kasa", "c_body_minibus", b =>
                {
                    b.Box(T(0, 0.75f, 0), new Vector3(2.0f, 0.9f, lm), Vector2.one);
                    b.Box(T(0, 1.75f, -0.2f), new Vector3(1.96f, 1.1f, lm - 0.4f), Vector2.one);
                }, body);
                Add("Cam", "c_glass_minibus", b =>
                {
                    b.Box(T(0, 1.75f, -0.1f), new Vector3(2.0f, 0.6f, lm - 1.4f), Vector2.one);
                    b.Box(TR(0, 1.7f, lm / 2 - 0.35f, 12, 0, 0), new Vector3(1.8f, 0.8f, 0.1f), Vector2.one);
                }, glass);
                Add("Lastik", "c_dark_minibus", b =>
                {
                    float wz = lm / 2 - 1.1f;
                    foreach (var sx in new[] { -0.92f, 0.92f })
                    foreach (var sz in new[] { -wz, wz })
                        b.Cylinder(TR(sx, 0.4f, sz, 0, 0, 90), 0.4f, 0.28f, 10);
                    b.Box(T(0, 0.42f, lm / 2 + 0.04f), new Vector3(2.04f, 0.24f, 0.16f), Vector2.one);
                    b.Box(T(0, 0.42f, -lm / 2 - 0.04f), new Vector3(2.04f, 0.24f, 0.16f), Vector2.one);
                }, dark);
                Add("Serit", "c_stripe_minibus", b => b.Box(T(0, 1.15f, 0), new Vector3(2.02f, 0.18f, lm - 0.2f), Vector2.one), Mats.Lit(Mats.Hex("2b2d31")));
                Add("OnFar", "c_fl_minibus", b =>
                {
                    b.Box(T(-0.7f, 0.85f, lm / 2 + 0.01f), new Vector3(0.36f, 0.14f, 0.05f), Vector2.one);
                    b.Box(T(0.7f, 0.85f, lm / 2 + 0.01f), new Vector3(0.36f, 0.14f, 0.05f), Vector2.one);
                }, head, false);
                Add("ArkaFar", "c_rl_minibus", b =>
                {
                    b.Box(T(-0.75f, 0.9f, -lm / 2 - 0.01f), new Vector3(0.3f, 0.16f, 0.05f), Vector2.one);
                    b.Box(T(0.75f, 0.9f, -lm / 2 - 0.01f), new Vector3(0.3f, 0.16f, 0.05f), Vector2.one);
                }, rear, false);
                Add("Tabela", "c_minibus_sign", b => b.Box(T(0, 2.4f, lm / 2 - 0.8f), new Vector3(1.1f, 0.22f, 0.3f), Vector2.one),
                    Mats.Emissive(Mats.Hex("ffe9a0"), Mats.Hex("ffd966"), 0.6f));
                return list;
            }

            if (style == CarStyle.Pickup)
            {
                float lp = CarLength(style);
                Add("Kasa", "c_body_pickup", b =>
                {
                    b.Box(T(0, 0.66f, 0), new Vector3(1.86f, 0.6f, lp), Vector2.one);
                    b.Box(T(0, 1.32f, 0.6f), new Vector3(1.8f, 0.74f, 1.6f), Vector2.one);
                    b.Box(T(-0.9f, 1.13f, -1.2f), new Vector3(0.08f, 0.36f, 2.3f), Vector2.one);
                    b.Box(T(0.9f, 1.13f, -1.2f), new Vector3(0.08f, 0.36f, 2.3f), Vector2.one);
                    b.Box(T(0, 1.13f, -2.38f), new Vector3(1.86f, 0.36f, 0.08f), Vector2.one);
                    b.Box(T(0, 1.13f, -0.16f), new Vector3(1.86f, 0.36f, 0.08f), Vector2.one);
                }, body);
                Add("Cam", "c_glass_pickup", b =>
                {
                    b.Box(TR(0, 1.38f, 1.38f, 18, 0, 0), new Vector3(1.66f, 0.62f, 0.08f), Vector2.one);
                    b.Box(T(0, 1.4f, 0.6f), new Vector3(1.82f, 0.5f, 1.3f), Vector2.one);
                }, glass);
                Add("Yuk", "c_cargo_pickup", b =>
                {
                    b.Box(T(-0.4f, 1.25f, -1.0f), new Vector3(0.7f, 0.6f, 0.7f), Vector2.one);
                    b.Box(T(0.35f, 1.15f, -1.7f), new Vector3(0.8f, 0.4f, 0.6f), Vector2.one);
                }, Mats.Lit(Mats.Hex("8a5a35")));
                Add("Lastik", "c_dark_pickup", b =>
                {
                    foreach (var sx in new[] { -0.88f, 0.88f })
                    foreach (var sz in new[] { -1.6f, 1.6f })
                        b.Cylinder(TR(sx, 0.38f, sz, 0, 0, 90), 0.38f, 0.28f, 10);
                    b.Box(T(0, 0.42f, lp / 2 + 0.04f), new Vector3(1.9f, 0.22f, 0.16f), Vector2.one);
                    b.Box(T(0, 0.42f, -lp / 2 - 0.04f), new Vector3(1.9f, 0.22f, 0.16f), Vector2.one);
                }, dark);
                Add("OnFar", "c_fl_pickup", b =>
                {
                    b.Box(T(-0.64f, 0.82f, lp / 2 + 0.01f), new Vector3(0.36f, 0.13f, 0.05f), Vector2.one);
                    b.Box(T(0.64f, 0.82f, lp / 2 + 0.01f), new Vector3(0.36f, 0.13f, 0.05f), Vector2.one);
                }, head, false);
                Add("ArkaFar", "c_rl_pickup", b =>
                {
                    b.Box(T(-0.7f, 0.85f, -lp / 2 - 0.01f), new Vector3(0.2f, 0.22f, 0.05f), Vector2.one);
                    b.Box(T(0.7f, 0.85f, -lp / 2 - 0.01f), new Vector3(0.2f, 0.22f, 0.05f), Vector2.one);
                }, rear, false);
                return list;
            }

            if (style == CarStyle.Bus || style == CarStyle.Truck)
            {
                bool bus = style == CarStyle.Bus;
                float len = CarLength(style), hgt = CarHeight(style);
                string k = bus ? "bus" : "truck";
                Add("Kasa", "c_body_" + k, b =>
                {
                    if (bus)
                    {
                        b.Box(T(0, 0.55f + (hgt - 0.55f) / 2, 0), new Vector3(2.5f, hgt - 0.55f, len), Vector2.one);
                    }
                    else
                    {
                        b.Box(T(0, 1.35f, len / 2 - 1.1f), new Vector3(2.3f, 1.9f, 2.0f), Vector2.one);       // kabin
                        b.Box(T(0, 0.75f, 0), new Vector3(2.2f, 0.4f, len - 0.2f), Vector2.one);             // şasi
                    }
                }, body);
                if (!bus)
                    Add("Yuk", "c_cargo_truck", b => b.Box(T(0, 1.75f, -0.9f), new Vector3(2.45f, 2.5f, len - 2.4f), new Vector2(0.25f, 0.25f)),
                        Mats.Lit(Mats.Hex("e8e4da"), 0.3f));
                Add("Cam", "c_glass_" + k, b =>
                {
                    if (bus)
                    {
                        b.Box(T(0, 2.1f, 0.2f), new Vector3(2.54f, 0.95f, len - 1.4f), Vector2.one);            // yan cam bandı
                        b.Box(T(0, 1.9f, len / 2 + 0.01f), new Vector3(2.3f, 1.3f, 0.06f), Vector2.one);       // ön cam
                    }
                    else b.Box(TR(0, 1.75f, len / 2 - 0.1f, 8, 0, 0), new Vector3(2.1f, 0.85f, 0.1f), Vector2.one);
                }, glass);
                Add("Lastik", "c_dark_" + k, b =>
                {
                    float wz = len / 2 - 1.3f;
                    foreach (var sx in new[] { -1.1f, 1.1f })
                    foreach (var sz in new[] { -wz, wz })
                        b.Cylinder(TR(sx, 0.48f, sz, 0, 0, 90), 0.48f, 0.34f, 10);
                    b.Box(T(0, 0.45f, len / 2 + 0.05f), new Vector3(2.4f, 0.3f, 0.14f), Vector2.one);
                    b.Box(T(0, 0.45f, -len / 2 - 0.05f), new Vector3(2.4f, 0.3f, 0.14f), Vector2.one);
                }, dark);
                Add("OnFar", "c_fl_" + k, b =>
                {
                    b.Box(T(-0.85f, 0.85f, len / 2 + 0.03f), new Vector3(0.36f, 0.16f, 0.05f), Vector2.one);
                    b.Box(T(0.85f, 0.85f, len / 2 + 0.03f), new Vector3(0.36f, 0.16f, 0.05f), Vector2.one);
                }, head, false);
                Add("ArkaFar", "c_rl_" + k, b =>
                {
                    b.Box(T(-0.95f, 0.9f, -len / 2 - 0.03f), new Vector3(0.3f, 0.2f, 0.05f), Vector2.one);
                    b.Box(T(0.95f, 0.9f, -len / 2 - 0.03f), new Vector3(0.3f, 0.2f, 0.05f), Vector2.one);
                }, rear, false);
                if (bus)
                    Add("Serit", "c_stripe_bus", b => b.Box(T(0, 1.2f, 0), new Vector3(2.52f, 0.25f, len - 0.4f), Vector2.one), Mats.Lit(Mats.Hex("2e86c1")));
                return list;
            }

            bool van = style == CarStyle.Van;
            float l = CarLength(style);
            Add("Kasa", van ? "c_body_van" : "c_body", b =>
            {
                if (van)
                {
                    b.Box(T(0, 0.65f, 0), new Vector3(1.9f, 0.7f, l), Vector2.one);
                    b.Box(T(0, 1.45f, -0.45f), new Vector3(1.88f, 0.95f, 3.7f), Vector2.one);
                }
                else
                {
                    b.Box(T(0, 0.62f, 0), new Vector3(1.8f, 0.6f, l), Vector2.one);
                    b.Box(T(0, 0.96f, 0.05f), new Vector3(1.74f, 0.14f, 4.0f), Vector2.one);
                    b.Box(T(0, 1.63f, -0.3f), new Vector3(1.58f, 0.07f, 2.0f), Vector2.one);
                }
            }, body);
            Add("Cam", van ? "c_glass_van" : "c_glass", b =>
            {
                if (van) b.Box(TR(0, 1.45f, 1.45f, 18, 0, 0), new Vector3(1.8f, 0.8f, 0.2f), Vector2.one);
                else b.Box(T(0, 1.32f, -0.3f), new Vector3(1.56f, 0.58f, 2.1f), Vector2.one);
            }, glass);
            Add("Lastik", van ? "c_dark_van" : "c_dark", b =>
            {
                float wz = van ? 1.6f : 1.32f;
                foreach (var sx in new[] { -0.86f, 0.86f })
                foreach (var sz in new[] { -wz, wz })
                    b.Cylinder(TR(sx, 0.36f, sz, 0, 0, 90), 0.36f, 0.26f, 10);
                b.Box(T(0, 0.42f, l / 2 + 0.04f), new Vector3(1.84f, 0.22f, 0.16f), Vector2.one);
                b.Box(T(0, 0.42f, -l / 2 - 0.04f), new Vector3(1.84f, 0.22f, 0.16f), Vector2.one);
                b.Box(T(0, 0.66f, l / 2 + 0.01f), new Vector3(0.8f, 0.16f, 0.04f), Vector2.one);
            }, dark);
            Add("OnFar", van ? "c_fl_van" : "c_fl", b =>
            {
                b.Box(T(-0.62f, 0.8f, l / 2 + 0.01f), new Vector3(0.36f, 0.13f, 0.05f), Vector2.one);
                b.Box(T(0.62f, 0.8f, l / 2 + 0.01f), new Vector3(0.36f, 0.13f, 0.05f), Vector2.one);
            }, head, false);
            Add("ArkaFar", van ? "c_rl_van" : "c_rl", b =>
            {
                b.Box(T(-0.64f, 0.82f, -l / 2 - 0.01f), new Vector3(0.34f, 0.13f, 0.05f), Vector2.one);
                b.Box(T(0.64f, 0.82f, -l / 2 - 0.01f), new Vector3(0.34f, 0.13f, 0.05f), Vector2.one);
            }, rear, false);
            Add("Plaka", van ? "c_plate_van" : "c_plate", b =>
            {
                b.Box(T(0, 0.45f, l / 2 + 0.13f), new Vector3(0.5f, 0.12f, 0.02f), Vector2.one);
                b.Box(T(0, 0.45f, -l / 2 - 0.13f), new Vector3(0.5f, 0.12f, 0.02f), Vector2.one);
            }, Mats.Lit(Color.white), false);
            if (style == CarStyle.Taxi)
                Add("Tabela", "c_taxi_sign", b => b.Box(T(0, 1.76f, -0.3f), new Vector3(0.7f, 0.2f, 0.3f), Vector2.one),
                    Mats.Emissive(Mats.Hex("ffe9a0"), Mats.Hex("ffd966"), 0.6f));
            return list;
        }

        /// <summary>Park etmiş araç: parçaları şehir mesh'ine birleştirir (tek tek nesne yok, draw call artmaz).</summary>
        public static void CarStatic(BatchSet batch, Matrix4x4 m, Color bodyColor, CarStyle style)
        {
            foreach (var p in CarPieces(bodyColor, style))
                batch[p.mat].Append(sources[p.key], m);
        }

        public static CarParts Car(Transform parent, Color bodyColor, CarStyle style, int layer)
        {
            var parts = new CarParts();
            var root = new GameObject(style == CarStyle.Police ? "Polis" : "Araba").transform;
            root.SetParent(parent, false);
            parts.root = root;

            // düz renkli parçalar (kasa, cam, lastik, plaka) palet malzemesinde birleşir: araç başına ~3 çizim
            // (eskiden ~7); ışıklar ve tabela emission'lı olduğu için ayrı kalır
            var rs = new List<Renderer>();
            var groups = new Dictionary<Material, List<(Piece piece, Color color)>>();
            var groupOrder = new List<Material>();
            foreach (var p in CarPieces(bodyColor, style))
            {
                if (Mats.TryGetSolid(p.mat, out var col, out float sm, out float me) && sources.ContainsKey(p.key))
                {
                    var pm = Palette.For(sm, me);
                    if (!groups.TryGetValue(pm, out var list))
                    {
                        groups[pm] = list = new List<(Piece, Color)>();
                        groupOrder.Add(pm);
                    }
                    list.Add((p, col));
                    continue;
                }
                rs.Add(Part(p.name, root, p.mesh, p.mat, Vector3.zero, Quaternion.identity, layer, p.shadow).GetComponent<Renderer>());
            }
            foreach (var pm in groupOrder)
            {
                var list = groups[pm];
                var key = "cm_" + pm.name;
                bool shadow = false;
                foreach (var (piece, color) in list)
                {
                    key += "_" + piece.key + CK(color);
                    shadow |= piece.shadow;
                }
                var mesh = M(key, b =>
                {
                    foreach (var (piece, color) in list) Palette.AddColored(b, color, s => s.Append(sources[piece.key], Matrix4x4.identity));
                });
                rs.Add(Part("Govde_" + pm.name, root, mesh, pm, Vector3.zero, Quaternion.identity, layer, shadow).GetComponent<Renderer>());
            }
            Palette.Upload();

            if (style == CarStyle.Police)
            {
                var stripe = M("c_police_stripe", b =>
                {
                    b.Box(T(0, 0.72f, 0), new Vector3(1.82f, 0.16f, 3.2f), Vector2.one);
                    b.Box(T(0, 1.7f, -0.3f), new Vector3(1.2f, 0.08f, 0.34f), Vector2.one);
                });
                rs.Add(Part("Serit", root, stripe, Mats.Lit(Mats.Hex("1d3f8f")), Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());
                var redMesh = M("c_siren_r", b => b.Box(T(-0.3f, 1.8f, -0.3f), new Vector3(0.5f, 0.14f, 0.3f), Vector2.one));
                var blueMesh = M("c_siren_b", b => b.Box(T(0.3f, 1.8f, -0.3f), new Vector3(0.5f, 0.14f, 0.3f), Vector2.one));
                parts.sirenRed = Mats.NewEmissive(Mats.Hex("8a1010"), Color.black);
                parts.sirenBlue = Mats.NewEmissive(Mats.Hex("10308a"), Color.black);
                rs.Add(Part("SirenK", root, redMesh, parts.sirenRed, Vector3.zero, Quaternion.identity, layer, false).GetComponent<Renderer>());
                rs.Add(Part("SirenM", root, blueMesh, parts.sirenBlue, Vector3.zero, Quaternion.identity, layer, false).GetComponent<Renderer>());
                var lg = new GameObject("SirenIsik");
                lg.transform.SetParent(root, false);
                lg.transform.localPosition = new Vector3(0, 2.2f, -0.3f);
                parts.sirenLight = lg.AddComponent<Light>();
                parts.sirenLight.type = LightType.Point;
                parts.sirenLight.range = 14f;
                parts.sirenLight.intensity = 0f;
                parts.sirenLight.shadows = LightShadows.None;

                var text = Label(root, "POLİS", new Vector3(0.93f, 0.95f, 0.2f), Quaternion.Euler(0, -90, 0), 0.045f, Color.white);
                text.gameObject.layer = layer;
                var text2 = Label(root, "POLİS", new Vector3(-0.93f, 0.95f, 0.2f), Quaternion.Euler(0, 90, 0), 0.045f, Color.white);
                text2.gameObject.layer = layer;
            }
            parts.renderers = rs.ToArray();
            return parts;
        }

        // ------------------------------------------------------------------ Motor (oyuncu)

        public static ScooterParts Scooter(Transform parent, int layer)
        {
            var p = new ScooterParts();
            var model = new GameObject("Model").transform;
            model.SetParent(parent, false);
            p.model = model;

            Color bodyC = Mats.Hex("6f7780");
            var bodyM = Mats.Lit(bodyC, 0.6f, 0.2f);
            var darkM = Mats.Lit(Mats.Hex("1f2124"), 0.3f);
            var chromeM = Mats.Lit(Mats.Hex("c9ced4"), 0.85f, 0.9f);
            var seatM = Mats.Lit(Mats.Hex("2a1f1a"), 0.35f);
            // çanta Paketçi turuncusu (telefondaki uygulamayla aynı marka rengi)
            var boxM = Mats.Lit(Mats.Hex("ff7a1a"), 0.4f);

            var bodyMesh = M("s_body", b =>
            {
                b.Box(T(0, 0.33f, 0.02f), new Vector3(0.42f, 0.12f, 0.95f), Vector2.one);           // basamak
                b.Box(TR(0, 0.58f, -0.42f, -8, 0, 0), new Vector3(0.5f, 0.42f, 0.78f), Vector2.one); // arka gövde
                b.Box(TR(0, 0.68f, 0.46f, -16, 0, 0), new Vector3(0.48f, 0.62f, 0.12f), Vector2.one); // ön kalkan
                b.Box(TR(0, 0.42f, 0.66f, -30, 0, 0), new Vector3(0.22f, 0.12f, 0.4f), Vector2.one);  // çamurluk
                b.Box(T(0, 1.05f, 0.5f), new Vector3(0.26f, 0.16f, 0.16f), Vector2.one);              // far yuvası
            });
            var darkMesh = M("s_dark", b =>
            {
                b.Cylinder(TR(0, 0.86f, 0.52f, -18, 0, 0), 0.035f, 0.55f, 6);                          // direksiyon mili
                b.Cylinder(TR(0, 1.08f, 0.46f, 0, 0, 90), 0.025f, 0.72f, 6);                           // gidon
                b.Cylinder(TR(-0.33f, 1.08f, 0.46f, 0, 0, 90), 0.033f, 0.14f, 6);                      // elcik
                b.Cylinder(TR(0.33f, 1.08f, 0.46f, 0, 0, 90), 0.033f, 0.14f, 6);
                b.Box(TR(0, 1.12f, 0.43f, -25, 0, 0), new Vector3(0.24f, 0.16f, 0.05f), Vector2.one);  // gösterge
                b.Cylinder(TR(-0.27f, 1.22f, 0.45f, 0, 0, 25), 0.012f, 0.3f, 5);                       // ayna kolları
                b.Cylinder(TR(0.27f, 1.22f, 0.45f, 0, 0, -25), 0.012f, 0.3f, 5);
                b.Box(T(0, 0.98f, -0.45f), new Vector3(0.12f, 0.12f, 0.22f), Vector2.one);              // çanta taşıyıcı
                b.Box(T(0, 0.48f, -0.86f), new Vector3(0.2f, 0.08f, 0.12f), Vector2.one);               // stop yuvası
            });
            var seatMesh = M("s_seat", b => b.Box(TR(0, 0.84f, -0.32f, -4, 0, 0), new Vector3(0.34f, 0.1f, 0.62f), Vector2.one));
            var mirrorMesh = M("s_mirror", b =>
            {
                b.Box(TR(-0.35f, 1.38f, 0.45f, 0, -10, 0), new Vector3(0.16f, 0.1f, 0.02f), Vector2.one);
                b.Box(TR(0.35f, 1.38f, 0.45f, 0, 10, 0), new Vector3(0.16f, 0.1f, 0.02f), Vector2.one);
            });
            var wheelMesh = M("s_wheel", b =>
            {
                b.Cylinder(TR(0, 0, 0, 0, 0, 90), 0.27f, 0.13f, 12);
            });
            var hubMesh = M("s_hub", b => b.Cylinder(TR(0, 0, 0, 0, 0, 90), 0.13f, 0.145f, 8));
            var boxMesh = M("s_box", b => b.Box(T(0, 0.27f, 0), new Vector3(0.52f, 0.46f, 0.52f), Vector2.one));
            var lidMesh = M("s_lid", b => b.Box(T(0, 0.03f, 0.26f), new Vector3(0.54f, 0.06f, 0.54f), Vector2.one));
            var pkgMesh = M("s_pkg", b => b.Box(T(0, 0.12f, 0), new Vector3(0.36f, 0.22f, 0.36f), Vector2.one));
            var headLMesh = M("s_hl", b => b.Box(T(0, 1.05f, 0.585f), new Vector3(0.16f, 0.1f, 0.02f), Vector2.one));
            var tailLMesh = M("s_tl", b => b.Box(T(0, 0.5f, -0.93f), new Vector3(0.16f, 0.06f, 0.02f), Vector2.one));

            Part("Govde", model, bodyMesh, bodyM, Vector3.zero, Quaternion.identity, layer);
            Part("Siyah", model, darkMesh, darkM, Vector3.zero, Quaternion.identity, layer);
            Part("Sele", model, seatMesh, seatM, Vector3.zero, Quaternion.identity, layer);
            Part("Ayna", model, mirrorMesh, chromeM, Vector3.zero, Quaternion.identity, layer, false);
            Part("Far", model, headLMesh, Mats.Emissive(Color.white, Mats.Hex("fff6dd"), 2f), Vector3.zero, Quaternion.identity, layer, false);
            Part("Stop", model, tailLMesh, Mats.Emissive(Mats.Hex("aa1111"), Mats.Hex("ff2222"), 1.5f), Vector3.zero, Quaternion.identity, layer, false);

            p.wheelFront = Part("TekerOn", model, wheelMesh, darkM, new Vector3(0, 0.27f, 0.62f), Quaternion.identity, layer).transform;
            p.wheelRear = Part("TekerArka", model, wheelMesh, darkM, new Vector3(0, 0.27f, -0.58f), Quaternion.identity, layer).transform;
            Part("Jant", p.wheelFront, hubMesh, chromeM, Vector3.zero, Quaternion.identity, layer, false);
            Part("Jant", p.wheelRear, hubMesh, chromeM, Vector3.zero, Quaternion.identity, layer, false);

            // Paket çantası ve açılır kapağı
            var box = Part("Canta", model, boxMesh, boxM, new Vector3(0, 1.04f, -0.55f), Quaternion.identity, layer).transform;
            var lidPivot = new GameObject("KapakMenteşe").transform;
            lidPivot.SetParent(box, false);
            lidPivot.localPosition = new Vector3(0, 0.5f, -0.26f);
            Part("Kapak", lidPivot, lidMesh, boxM, Vector3.zero, Quaternion.identity, layer);
            p.lid = lidPivot;
            p.packageVisual = Part("Paket", box, pkgMesh, Mats.Lit(Mats.Hex("c89b5a")), new Vector3(0, 0.08f, 0), Quaternion.identity, layer).transform;
            p.packageVisual.gameObject.SetActive(false);
            BoxBranding(box, layer);

            // Gösterge ekranı (birinci şahıs kamerada görünür)
            p.dash = Label(model, "0", new Vector3(0, 1.197f, 0.394f), Quaternion.Euler(65, 0, 0), 0.012f, Mats.Hex("e8f4ff"));
            p.dash.gameObject.layer = layer;

            // Far ışığı
            var hl = new GameObject("FarIsik");
            hl.transform.SetParent(model, false);
            hl.transform.localPosition = new Vector3(0, 1.05f, 0.62f);
            hl.transform.localRotation = Quaternion.Euler(12, 0, 0);
            p.headlight = hl.AddComponent<Light>();
            p.headlight.type = LightType.Spot;
            p.headlight.range = 34f;
            p.headlight.spotAngle = 65f;
            p.headlight.innerSpotAngle = 30f;
            p.headlight.intensity = 0f;
            p.headlight.color = Mats.Hex("fff1d6");
            p.headlight.shadows = LightShadows.None;

            BuildRider(p, model, layer);
            return p;
        }

        /// <summary>
        /// Çanta markası: alt kenarda koyu bant; arka ve iki yan yüzde beyaz yuvarlak rozet içinde turuncu motor
        /// logosu (yazısız; eskiden düz büyük harf "PAKETÇİ" yazısı vardı).
        /// </summary>
        static void BoxBranding(Transform box, int layer)
        {
            var dark = Mats.Lit(Mats.Hex("2b2d31"), 0.3f);
            var band = M("s_box_band", b => b.Box(T(0, 0.07f, 0), new Vector3(0.53f, 0.09f, 0.53f), Vector2.one));
            Part("Bant", box, band, dark, Vector3.zero, Quaternion.identity, layer, false);
            var disc = M("s_logo_disc", b => b.Cylinder(TR(0, 0, -0.004f, 90, 0, 0), 0.15f, 0.008f, 24));
            var glyph = M("s_logo_glyph", b =>
            {
                const float s = 0.115f, z = -0.0095f;
                b.Quad(new Vector3(-s, -s, z), new Vector3(-s, s, z), new Vector3(s, s, z), new Vector3(s, -s, z),
                    new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
            });
            var white = Mats.Lit(Color.white, 0.4f);
            var logoMat = Mats.TransparentTextured(Icons.Scooter().texture, Mats.Hex("ff7a1a"));
            foreach (var n in new[] { Vector3.back, Vector3.left, Vector3.right })
            {
                var face = new GameObject("Logo").transform;
                face.SetParent(box, false);
                face.localPosition = n * 0.262f + Vector3.up * 0.3f;
                face.localRotation = Quaternion.LookRotation(-n); // yerel -z dışarı bakar (yazı da öyle okunur)
                Part("Rozet", face, disc, white, new Vector3(0, 0.02f, 0), Quaternion.identity, layer, false);
                Part("Simge", face, glyph, logoMat, new Vector3(0, 0.02f, 0), Quaternion.identity, layer, false);
            }
        }

        static void BuildRider(ScooterParts p, Transform model, int layer)
        {
            var jacket = Mats.Lit(Mats.Hex("4e5b3a"));
            var pants = Mats.Lit(Mats.Hex("2d3b6b"));
            var glove = Mats.Lit(Mats.Hex("3a3f2c"), 0.3f);
            var skin = Mats.Lit(SkinTones[1], 0.25f);
            var helmet = Mats.Lit(Mats.Hex("2f6fd6"), 0.7f, 0.1f);
            var visor = Mats.Lit(Mats.Hex("15181c"), 0.9f);

            var rider = new GameObject("Kurye").transform;
            rider.SetParent(model, false);

            var torso = M("r_torso", b =>
            {
                b.Box(TR(0, 1.22f, -0.3f, 18, 0, 0), new Vector3(0.46f, 0.62f, 0.28f), Vector2.one);
            });
            var thighs = M("r_thigh", b =>
            {
                b.Box(TR(-0.13f, 0.95f, -0.1f, 80, 0, 0), new Vector3(0.17f, 0.5f, 0.19f), Vector2.one);
                b.Box(TR(0.13f, 0.95f, -0.1f, 80, 0, 0), new Vector3(0.17f, 0.5f, 0.19f), Vector2.one);
                b.Box(TR(-0.14f, 0.62f, 0.14f, 10, 0, 0), new Vector3(0.15f, 0.5f, 0.17f), Vector2.one);
                b.Box(TR(0.14f, 0.62f, 0.14f, 10, 0, 0), new Vector3(0.15f, 0.5f, 0.17f), Vector2.one);
            });
            var arms = M("r_arms", b =>
            {
                // omuzdan (±0.25, 1.45, -0.27) gidondaki ele (±0.33, 1.1, 0.44)
                b.Box(TR(-0.29f, 1.27f, 0.08f, -63, -6.5f, 0), new Vector3(0.12f, 0.76f, 0.13f), Vector2.one);
                b.Box(TR(0.29f, 1.27f, 0.08f, -63, 6.5f, 0), new Vector3(0.12f, 0.76f, 0.13f), Vector2.one);
            });
            var hands = M("r_hands", b =>
            {
                b.Box(T(-0.33f, 1.1f, 0.44f), new Vector3(0.11f, 0.11f, 0.13f), Vector2.one);
                b.Box(T(0.33f, 1.1f, 0.44f), new Vector3(0.11f, 0.11f, 0.13f), Vector2.one);
            });
            var head = M("r_head2", b => b.Blob(T(0, 1.68f, -0.2f), new Vector3(0.14f, 0.15f, 0.15f), 3, 0f, 2));
            var helm = M("r_helmet2", b => b.Blob(T(0, 1.71f, -0.2f), HelmetR, 5, 0f, 2));
            var vis = M("r_visor3", b => Visor(b, T(0, 1.71f, -0.2f)));
            var shoes = M("r_shoes", b =>
            {
                b.Box(T(-0.15f, 0.42f, 0.22f), new Vector3(0.15f, 0.1f, 0.26f), Vector2.one);
                b.Box(T(0.15f, 0.42f, 0.22f), new Vector3(0.15f, 0.1f, 0.26f), Vector2.one);
            });

            p.riderBody.Add(Part("Govde", rider, torso, jacket, Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());
            p.riderBody.Add(Part("Bacak", rider, thighs, pants, Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());
            p.riderBody.Add(Part("Kafa", rider, head, skin, Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());
            p.riderBody.Add(Part("Kask", rider, helm, helmet, Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());
            p.riderBody.Add(Part("Vizor", rider, vis, visor, Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());
            p.riderBody.Add(Part("Ayakkabi", rider, shoes, Mats.Lit(Mats.Hex("2a2522")), Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());
            // Kollar ve eldivenler birinci şahısta da görünür (referanstaki gibi)
            p.riderArms.Add(Part("Kollar", rider, arms, jacket, Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());
            p.riderArms.Add(Part("Eldiven", rider, hands, glove, Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());

            var fp = new GameObject("FPKamera").transform;
            fp.SetParent(model, false);
            fp.localPosition = new Vector3(0, 1.72f, -0.12f);
            p.fpAnchor = fp;
        }

        // ------------------------------------------------------------------ Yürüyen kurye

        /// <summary>Motordaki sürücüyle aynı kıyafette yürüyen kurye (kask, yeşil mont, eldiven) ve elindeki paket.</summary>
        public static PersonRig Courier(Transform parent, int layer, out Transform package)
        {
            var rig = Person(parent, Vector3.zero, 0, new System.Random(42), Mats.Hex("4e5b3a"), cull: false, noHair: true);
            // kask yüzü tamamen örter (burun ve çene kabuktan taşmasın diye merkezi biraz önde ve aşağıda)
            var helmet = M("c_helmet2", b => b.Blob(T(0, 1.69f, 0.01f), HelmetR, 5, 0f, 2));
            var visor = M("c_visor3", b => Visor(b, T(0, 1.69f, 0.01f)));
            Part("Kask", rig.upper, helmet, Mats.Lit(Mats.Hex("2f6fd6"), 0.7f, 0.1f), Vector3.zero, Quaternion.identity, layer);
            Part("Vizor", rig.upper, visor, Mats.Lit(Mats.Hex("15181c"), 0.9f), Vector3.zero, Quaternion.identity, layer);
            // paket çantası sağ elde, bacağın yanında: kol ile birlikte sallanır (kol uzayında el y -0.6'da)
            var pkgMesh = M("c_bag2", b =>
            {
                Palette.AddColored(b, Mats.Hex("c89b5a"), s => s.Box(T(0.03f, -0.87f, 0), new Vector3(0.17f, 0.3f, 0.34f), Vector2.one));
                Palette.AddColored(b, Mats.Hex("ff7a1a"), s => s.Box(T(0.03f, -0.83f, 0), new Vector3(0.176f, 0.07f, 0.346f), Vector2.one));
                Palette.AddColored(b, Mats.Hex("2b2d31"), s =>
                {
                    s.Box(T(0.03f, -0.67f, 0.07f), new Vector3(0.03f, 0.12f, 0.03f), Vector2.one);
                    s.Box(T(0.03f, -0.67f, -0.07f), new Vector3(0.03f, 0.12f, 0.03f), Vector2.one);
                });
            });
            Palette.Upload();
            package = Part("ElPaketi", rig.armR, pkgMesh, Palette.For(0.15f, 0f), Vector3.zero, Quaternion.identity, layer, false).transform;
            package.gameObject.SetActive(false);
            foreach (var t in rig.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            return rig;
        }

        // ------------------------------------------------------------------ Yazı

        public static TextMesh Label(Transform parent, string text, Vector3 localPos, Quaternion localRot, float charSize, Color color, int fontSize = 64)
        {
            var go = new GameObject("Yazi");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var tm = go.AddComponent<TextMesh>();
            var font = Mats.WorldFont;
            tm.font = font;
            // tek boyut: font dokusu gereksiz yere büyüyüp yeniden kurulmasın
            tm.characterSize = charSize * 64f / Mathf.Max(1, fontSize);
            tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.text = text;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Mats.WorldTextMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Mats.RegisterLabel(tm);
            return tm;
        }
    }
}
