using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>İnsan figürünün hareketli parçaları; basit yürüme ve el sallama animasyonu.</summary>
    public class PersonRig : MonoBehaviour
    {
        public Transform legL, legR, armL, armR, upper;
        /// <summary>Kollar önde, paket taşıma pozu.</summary>
        public bool carrying;
        float phase;
        float waveT = -1;

        public void Walk(float speed, float dt)
        {
            phase += speed * dt * 4.2f;
            float k = Mathf.Clamp01(speed);
            float s = Mathf.Sin(phase) * 32f * k;
            legL.localRotation = Quaternion.Euler(s, 0, 0);
            legR.localRotation = Quaternion.Euler(-s, 0, 0);
            if (carrying) CarryPose();
            else if (waveT < 0)
            {
                armL.localRotation = Quaternion.Euler(-s * 0.8f, 0, 4);
                armR.localRotation = Quaternion.Euler(s * 0.8f, 0, -4);
            }
            upper.localPosition = new Vector3(0, Mathf.Abs(Mathf.Cos(phase)) * 0.035f * k, 0);
        }

        public void Idle(float dt)
        {
            phase += dt;
            legL.localRotation = legR.localRotation = Quaternion.identity;
            upper.localPosition = new Vector3(0, Mathf.Sin(phase * 1.6f) * 0.008f, 0);
            if (carrying) CarryPose();
            else if (waveT < 0)
            {
                armL.localRotation = Quaternion.Euler(0, 0, 4);
                armR.localRotation = Quaternion.Euler(0, 0, -4);
            }
        }

        void CarryPose()
        {
            armL.localRotation = Quaternion.Euler(-72f, 0, -10f);
            armR.localRotation = Quaternion.Euler(-72f, 0, 10f);
        }

        public void SetWaving(bool on) => waveT = on ? 0 : -1;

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

        static Mesh M(string key, Action<MeshBuilder> build)
        {
            if (meshes.TryGetValue(key, out var m)) return m;
            var b = new MeshBuilder();
            build(b);
            m = b.ToMesh(key);
            meshes[key] = m;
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

        public static PersonRig Person(Transform parent, Vector3 pos, float yaw, System.Random rnd, Color? shirtOverride = null,
            bool hat = false, Color? hatColor = null)
        {
            Color shirt = shirtOverride ?? ClothColors[rnd.Next(ClothColors.Length)];
            Color pants = ClothColors[rnd.Next(ClothColors.Length)] * 0.7f;
            pants.a = 1;
            Color skin = SkinTones[rnd.Next(SkinTones.Length)];
            Color hair = HairColors[rnd.Next(HairColors.Length)];

            var root = new GameObject("Kisi").transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0, yaw, 0);
            var rig = root.gameObject.AddComponent<PersonRig>();

            var upper = new GameObject("Ust").transform;
            upper.SetParent(root, false);
            rig.upper = upper;

            var legMesh = M("p_leg", b => b.Box(T(0, -0.42f, 0), new Vector3(0.17f, 0.84f, 0.19f), Vector2.one));
            var shoeMesh = M("p_shoe", b => b.Box(T(0, -0.85f, 0.05f), new Vector3(0.18f, 0.1f, 0.28f), Vector2.one));
            var torsoMesh = M("p_torso", b =>
            {
                b.Box(T(0, 1.18f, 0), new Vector3(0.44f, 0.62f, 0.25f), Vector2.one);
                b.Box(T(0, 0.9f, 0), new Vector3(0.4f, 0.12f, 0.23f), Vector2.one);
            });
            var armMesh = M("p_arm", b => b.Box(T(0, -0.27f, 0), new Vector3(0.12f, 0.56f, 0.13f), Vector2.one));
            var handMesh = M("p_hand", b => b.Box(T(0, -0.6f, 0), new Vector3(0.1f, 0.12f, 0.11f), Vector2.one));
            var headMesh = M("p_head", b =>
            {
                b.Blob(T(0, 1.64f, 0), new Vector3(0.14f, 0.16f, 0.15f), 3, 0.05f);
                b.Box(T(0, 1.5f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector2.one);
            });
            var hairMesh = M("p_hair", b => b.Blob(T(0, 1.71f, -0.02f), new Vector3(0.155f, 0.1f, 0.165f), 9, 0.08f));
            var eyeMesh = M("p_eyes", b =>
            {
                b.Box(T(-0.05f, 1.66f, 0.142f), new Vector3(0.03f, 0.035f, 0.01f), Vector2.one);
                b.Box(T(0.05f, 1.66f, 0.142f), new Vector3(0.03f, 0.035f, 0.01f), Vector2.one);
            });
            var hatMesh = M("p_hat", b =>
            {
                b.Cylinder(T(0, 1.77f, 0), 0.165f, 0.1f, 10);
                b.Box(T(0, 1.735f, 0.15f), new Vector3(0.26f, 0.025f, 0.16f), Vector2.one);
            });

            Material shirtM = Mats.Lit(shirt), pantsM = Mats.Lit(pants), skinM = Mats.Lit(skin, 0.25f);
            Material shoeM = Mats.Lit(Mats.Hex("2a2522")), hairM = Mats.Lit(hair), eyeM = Mats.Lit(Color.black);
            int layer = Layers.Default;

            Part("Govde", upper, torsoMesh, shirtM, Vector3.zero, Quaternion.identity, layer);
            Part("Kafa", upper, headMesh, skinM, Vector3.zero, Quaternion.identity, layer);
            Part("Goz", upper, eyeMesh, eyeM, Vector3.zero, Quaternion.identity, layer, false);
            if (hat) Part("Sapka", upper, hatMesh, Mats.Lit(hatColor ?? shirt), Vector3.zero, Quaternion.identity, layer);
            else Part("Sac", upper, hairMesh, hairM, Vector3.zero, Quaternion.identity, layer);

            rig.legL = Part("BacakL", root, legMesh, pantsM, new Vector3(-0.1f, 0.88f, 0), Quaternion.identity, layer).transform;
            rig.legR = Part("BacakR", root, legMesh, pantsM, new Vector3(0.1f, 0.88f, 0), Quaternion.identity, layer).transform;
            Part("Ayakkabi", rig.legL, shoeMesh, shoeM, Vector3.zero, Quaternion.identity, layer);
            Part("Ayakkabi", rig.legR, shoeMesh, shoeM, Vector3.zero, Quaternion.identity, layer);
            rig.armL = Part("KolL", upper, armMesh, shirtM, new Vector3(-0.29f, 1.45f, 0), Quaternion.identity, layer).transform;
            rig.armR = Part("KolR", upper, armMesh, shirtM, new Vector3(0.29f, 1.45f, 0), Quaternion.identity, layer).transform;
            Part("El", rig.armL, handMesh, skinM, Vector3.zero, Quaternion.identity, layer);
            Part("El", rig.armR, handMesh, skinM, Vector3.zero, Quaternion.identity, layer);
            return rig;
        }

        // ------------------------------------------------------------------ Araba

        public enum CarStyle { Sedan, Taxi, Police, Van }

        public static CarParts Car(Transform parent, Color bodyColor, CarStyle style, int layer)
        {
            var parts = new CarParts();
            var root = new GameObject(style == CarStyle.Police ? "Polis" : "Araba").transform;
            root.SetParent(parent, false);
            parts.root = root;

            bool van = style == CarStyle.Van;
            float len = van ? 4.8f : 4.2f;
            var bodyMesh = M(van ? "c_body_van" : "c_body", b =>
            {
                if (van)
                {
                    b.Box(T(0, 0.65f, 0), new Vector3(1.9f, 0.7f, len), Vector2.one);
                    b.Box(T(0, 1.45f, -0.45f), new Vector3(1.88f, 0.95f, 3.7f), Vector2.one);
                }
                else
                {
                    b.Box(T(0, 0.62f, 0), new Vector3(1.8f, 0.6f, len), Vector2.one);
                    b.Box(T(0, 0.96f, 0.05f), new Vector3(1.74f, 0.14f, 4.0f), Vector2.one);
                    b.Box(T(0, 1.63f, -0.3f), new Vector3(1.58f, 0.07f, 2.0f), Vector2.one);
                }
            });
            var glassMesh = M(van ? "c_glass_van" : "c_glass", b =>
            {
                if (van) b.Box(TR(0, 1.45f, 1.45f, 18, 0, 0), new Vector3(1.8f, 0.8f, 0.2f), Vector2.one);
                else b.Box(T(0, 1.32f, -0.3f), new Vector3(1.56f, 0.58f, 2.1f), Vector2.one);
            });
            var darkMesh = M(van ? "c_dark_van" : "c_dark", b =>
            {
                float wz = van ? 1.6f : 1.32f;
                foreach (var sx in new[] { -0.86f, 0.86f })
                foreach (var sz in new[] { -wz, wz })
                    b.Cylinder(TR(sx, 0.36f, sz, 0, 0, 90), 0.36f, 0.26f, 10);
                b.Box(T(0, 0.42f, len / 2 + 0.04f), new Vector3(1.84f, 0.22f, 0.16f), Vector2.one);
                b.Box(T(0, 0.42f, -len / 2 - 0.04f), new Vector3(1.84f, 0.22f, 0.16f), Vector2.one);
                b.Box(T(0, 0.66f, len / 2 + 0.01f), new Vector3(0.8f, 0.16f, 0.04f), Vector2.one);
            });
            var frontLightMesh = M(van ? "c_fl_van" : "c_fl", b =>
            {
                b.Box(T(-0.62f, 0.8f, len / 2 + 0.01f), new Vector3(0.36f, 0.13f, 0.05f), Vector2.one);
                b.Box(T(0.62f, 0.8f, len / 2 + 0.01f), new Vector3(0.36f, 0.13f, 0.05f), Vector2.one);
            });
            var rearLightMesh = M(van ? "c_rl_van" : "c_rl", b =>
            {
                b.Box(T(-0.64f, 0.82f, -len / 2 - 0.01f), new Vector3(0.34f, 0.13f, 0.05f), Vector2.one);
                b.Box(T(0.64f, 0.82f, -len / 2 - 0.01f), new Vector3(0.34f, 0.13f, 0.05f), Vector2.one);
            });
            var plateMesh = M(van ? "c_plate_van" : "c_plate", b =>
            {
                b.Box(T(0, 0.45f, len / 2 + 0.13f), new Vector3(0.5f, 0.12f, 0.02f), Vector2.one);
                b.Box(T(0, 0.45f, -len / 2 - 0.13f), new Vector3(0.5f, 0.12f, 0.02f), Vector2.one);
            });

            var rs = new List<Renderer>();
            rs.Add(Part("Kasa", root, bodyMesh, Mats.Lit(bodyColor, 0.55f, 0.1f), Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());
            rs.Add(Part("Cam", root, glassMesh, Mats.Lit(Mats.Hex("1c2733"), 0.9f), Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());
            rs.Add(Part("Lastik", root, darkMesh, Mats.Lit(Mats.Hex("1e1e1e")), Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());
            rs.Add(Part("OnFar", root, frontLightMesh, Mats.Emissive(Color.white, Mats.Hex("fff4d6"), 1.5f), Vector3.zero, Quaternion.identity, layer, false).GetComponent<Renderer>());
            rs.Add(Part("ArkaFar", root, rearLightMesh, Mats.Emissive(Mats.Hex("b0201a"), Mats.Hex("ff2a1a"), 1.2f), Vector3.zero, Quaternion.identity, layer, false).GetComponent<Renderer>());
            rs.Add(Part("Plaka", root, plateMesh, Mats.Lit(Color.white), Vector3.zero, Quaternion.identity, layer, false).GetComponent<Renderer>());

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
            else if (style == CarStyle.Taxi)
            {
                var sign = M("c_taxi_sign", b => b.Box(T(0, 1.76f, -0.3f), new Vector3(0.7f, 0.2f, 0.3f), Vector2.one));
                rs.Add(Part("Tabela", root, sign, Mats.Emissive(Mats.Hex("ffe9a0"), Mats.Hex("ffd966"), 0.6f), Vector3.zero, Quaternion.identity, layer).GetComponent<Renderer>());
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
            var boxM = Mats.Lit(Mats.Hex("a51d16"), 0.35f);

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
            var logo1 = Label(box, "PAKETÇİ", new Vector3(0.265f, 0.3f, 0), Quaternion.Euler(0, -90, 0), 0.025f, Color.white);
            logo1.gameObject.layer = layer;
            var logo2 = Label(box, "PAKETÇİ", new Vector3(-0.265f, 0.3f, 0), Quaternion.Euler(0, 90, 0), 0.025f, Color.white);
            logo2.gameObject.layer = layer;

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
            var head = M("r_head", b => b.Blob(T(0, 1.68f, -0.2f), new Vector3(0.14f, 0.15f, 0.15f), 3, 0.04f));
            var helm = M("r_helmet", b => b.Blob(T(0, 1.73f, -0.22f), new Vector3(0.19f, 0.17f, 0.2f), 5, 0.03f));
            var vis = M("r_visor", b => b.Box(TR(0, 1.7f, -0.04f, 10, 0, 0), new Vector3(0.26f, 0.09f, 0.05f), Vector2.one));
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
            var rig = Person(parent, Vector3.zero, 0, new System.Random(42), Mats.Hex("4e5b3a"));
            var helmet = M("c_helmet", b =>
            {
                b.Blob(T(0, 1.71f, -0.01f), new Vector3(0.19f, 0.17f, 0.2f), 5, 0.03f);
            });
            var visor = M("c_visor", b => b.Box(T(0, 1.67f, 0.17f), new Vector3(0.26f, 0.09f, 0.05f), Vector2.one));
            Part("Kask", rig.upper, helmet, Mats.Lit(Mats.Hex("2f6fd6"), 0.7f, 0.1f), Vector3.zero, Quaternion.identity, layer);
            Part("Vizor", rig.upper, visor, Mats.Lit(Mats.Hex("15181c"), 0.9f), Vector3.zero, Quaternion.identity, layer);
            // saç kaskın içinde kalsın
            var hair = rig.upper.Find("Sac");
            if (hair != null) hair.gameObject.SetActive(false);
            var pkgMesh = M("c_pkg", b => b.Box(T(0, 0, 0), new Vector3(0.38f, 0.24f, 0.38f), Vector2.one));
            package = Part("ElPaketi", rig.upper, pkgMesh, Mats.Lit(Mats.Hex("c89b5a")), new Vector3(0, 1.1f, 0.42f), Quaternion.identity, layer).transform;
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
