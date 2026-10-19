using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Kurye
{
    /// <summary>Şehrin 2D harita dokusu; bir kez çizilir, mini harita ve büyük harita bunu kullanır.</summary>
    public static class MapTexture
    {
        public static Texture2D Texture { get; private set; }
        public static Rect World { get; private set; }

        public static Vector2 ToUV(Vector3 p) => new Vector2((p.x - World.xMin) / World.width, (p.z - World.yMin) / World.height);

        public static void Build(CityData city)
        {
            float maxX = city.blocksX * city.pitch, maxZ = city.blocksZ * city.pitch;
            float minX = -70, minZ = -70;
            float size = Mathf.Max(maxX + 160 - minX, maxZ + 70 - minZ);
            World = new Rect(minX, minZ, size, size);
            const int px = 1024;
            var tex = new Texture2D(px, px, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var buf = new Color32[px * px];
            float ppm = px / size;

            void Fill(Rect r, Color32 c)
            {
                int x0 = Mathf.Clamp(Mathf.FloorToInt((r.xMin - minX) * ppm), 0, px), x1 = Mathf.Clamp(Mathf.CeilToInt((r.xMax - minX) * ppm), 0, px);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((r.yMin - minZ) * ppm), 0, px), y1 = Mathf.Clamp(Mathf.CeilToInt((r.yMax - minZ) * ppm), 0, px);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                    buf[y * px + x] = c;
            }

            Color32 grass = Mats.Hex("4c7a43"), road = Mats.Hex("454a52"), walk = Mats.Hex("9a978f"), building = Mats.Hex("d7cfc0");
            for (int i = 0; i < buf.Length; i++) buf[i] = grass;
            float half = CityGenerator.RoadWidth / 2f;
            // deniz ve kumsal
            Fill(new Rect(maxX + half, minZ, 50, size), Mats.Hex("dcc78f"));
            Fill(new Rect(maxX + half + 50, minZ, size, size), Mats.Hex("2f6f9f"));
            // bloklar
            for (int x = 0; x < city.blocksX; x++)
            for (int z = 0; z < city.blocksZ; z++)
            {
                var c = city.BlockCenter(x, z);
                float b = CityGenerator.BlockSize / 2;
                Fill(new Rect(c.x - b, c.z - b, b * 2, b * 2), walk);
                float inner = b - CityGenerator.Walk;
                Fill(new Rect(c.x - inner, c.z - inner, inner * 2, inner * 2), Mats.Hex("8e9a80"));
            }
            foreach (var p in city.parkAreas) Fill(p, Mats.Hex("5fa052"));
            foreach (var f in city.footprints) Fill(f, building);
            // caddeler
            for (int i = 0; i <= city.blocksX; i++) Fill(new Rect(i * city.pitch - half, -half, half * 2, maxZ + half * 2), road);
            for (int j = 0; j <= city.blocksZ; j++) Fill(new Rect(-half, j * city.pitch - half, maxX + half * 2, half * 2), road);

            tex.SetPixels32(buf);
            tex.Apply(true);
            Texture = tex;
        }
    }

    /// <summary>Simge havuzu: her karede baştan konumlanan Image'lar (çöp üretmez).</summary>
    public class IconPool
    {
        readonly RectTransform parent;
        readonly List<Image> items = new List<Image>();
        int used;

        public IconPool(RectTransform p) => parent = p;

        public void Begin() => used = 0;

        public Image Get(Sprite sprite, Color color, float size)
        {
            Image img;
            if (used < items.Count) img = items[used];
            else
            {
                img = UIKit.Image(parent, "Ikon", Color.white, sprite);
                items.Add(img);
            }
            used++;
            img.gameObject.SetActive(true);
            img.sprite = sprite;
            img.type = UnityEngine.UI.Image.Type.Simple;
            img.color = color;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.rectTransform.localRotation = Quaternion.identity;
            return img;
        }

        public void End()
        {
            for (int i = used; i < items.Count; i++) items[i].gameObject.SetActive(false);
        }
    }

    /// <summary>Sol alttaki yuvarlak, oyuncuyla dönen mini harita.</summary>
    public class MinimapUI : MonoBehaviour
    {
        public float viewMeters = 200f;
        const float Size = 290f;

        GameManager gm;
        RectTransform rotator, mapRect, northLabel;
        RawImage map;
        IconPool icons, route;
        Sprite dot, arrow, square;

        public void Build(GameManager g, Transform canvas)
        {
            gm = g;
            dot = ProcTex.Circle(32);
            arrow = ProcTex.Arrow(64);
            square = ProcTex.RoundedRect(4);
            var root = UIKit.Rect(canvas, "MiniHarita").Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 28), new Vector2(Size + 16, Size + 16));
            var border = UIKit.Image(root, "Cerceve", new Color(0.05f, 0.06f, 0.08f, 0.9f), ProcTex.Circle(256));
            border.rectTransform.Fill();
            var maskImg = UIKit.Image(root, "Maske", Color.white, ProcTex.Circle(256));
            maskImg.rectTransform.Fill(8, 8, 8, 8);
            maskImg.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            rotator = UIKit.Rect(maskImg.transform, "Donen").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Size, Size));
            var mapGo = UIKit.Rect(rotator, "Harita");
            map = mapGo.gameObject.AddComponent<RawImage>();
            map.raycastTarget = false;
            map.texture = MapTexture.Texture;
            mapRect = mapGo;
            route = new IconPool(UIKit.Rect(rotator, "Rota"));
            icons = new IconPool(UIKit.Rect(rotator, "Ikonlar"));
            // oyuncu oku (her zaman yukarı bakar)
            var me = UIKit.Image(maskImg.transform, "Oyuncu", Color.white, arrow);
            me.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26, 26));
            var ring = UIKit.Image(root, "Halka", new Color(1, 1, 1, 0.25f), ProcTex.Ring(256, 0.03f));
            ring.rectTransform.Fill(6, 6, 6, 6);
            var n = UIKit.Text(root, "K", "K", 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            northLabel = n.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 30));
        }

        void LateUpdate()
        {
            if (gm == null || gm.player == null) return;
            var p = gm.PlayerPos;
            float yaw = gm.PlayerTransform.eulerAngles.y;
            float ppm = Size / viewMeters;
            var w = MapTexture.World;
            mapRect.anchorMin = mapRect.anchorMax = new Vector2(0.5f, 0.5f);
            mapRect.pivot = new Vector2(0.5f, 0.5f);
            mapRect.sizeDelta = new Vector2(w.width * ppm, w.height * ppm);
            mapRect.anchoredPosition = new Vector2((w.center.x - p.x) * ppm, (w.center.y - p.z) * ppm);
            rotator.localRotation = Quaternion.Euler(0, 0, yaw);
            float r = Size / 2 + 4;
            var nDir = Quaternion.Euler(0, 0, yaw) * Vector3.up;
            northLabel.anchoredPosition = new Vector2(nDir.x, nDir.y) * r;

            // rota
            route.Begin();
            var pts = gm.gps.Points;
            var routeColor = gm.gps.IsShady ? Mats.Hex("c06bff") : Mats.Hex("3fa9ff");
            for (int i = 1; i < pts.Count; i++)
            {
                Vector2 a = Local(pts[i - 1], p, ppm), b = Local(pts[i], p, ppm);
                var seg = route.Get(square, routeColor, 1);
                var d = b - a;
                seg.rectTransform.anchoredPosition = (a + b) / 2;
                seg.rectTransform.sizeDelta = new Vector2(d.magnitude + 6, 7);
                seg.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            route.End();

            // ikonlar
            icons.Begin();
            var counter = Quaternion.Euler(0, 0, -yaw);
            void Icon(Vector3 world, Color c, float size, bool clampEdge)
            {
                var lp = Local(world, p, ppm);
                if (lp.magnitude > Size / 2 - 8)
                {
                    if (!clampEdge) return;
                    lp = lp.normalized * (Size / 2 - 10);
                }
                var img = icons.Get(dot, c, size);
                img.rectTransform.anchoredPosition = lp;
                img.rectTransform.localRotation = counter;
            }
            foreach (var rest in gm.city.restaurants) Icon(rest.position, new Color(1f, 0.6f, 0.15f, 0.8f), 9, false);
            if (gm.city.home != null) Icon(gm.city.home.position, Mats.Hex("4f8fff"), 16, true);
            if (gm.city.gasStation != null) Icon(gm.city.gasStation.position, Mats.Hex("ff4433"), 13, false);
            foreach (var car in gm.police.Cars)
                if (car != null) Icon(car.transform.position, (Time.time * 4f) % 2 < 1 ? Mats.Hex("ff3b3b") : Mats.Hex("3b6bff"), 11, false);
            foreach (var j in gm.jobs.active)
            {
                var c = j.IsShady ? (j.stage == JobStage.ToPickup ? Mats.Hex("9b59ff") : Mats.Hex("ff3b5c"))
                                  : (j.stage == JobStage.ToPickup ? Mats.Hex("ff9a1f") : Mats.Hex("2ee676"));
                Icon(j.Target.position, c, 18, true);
            }
            icons.End();
        }

        static Vector2 Local(Vector3 world, Vector3 player, float ppm) => new Vector2(world.x - player.x, world.z - player.z) * ppm;
    }

    /// <summary>Tam ekran şehir haritası (M tuşu veya telefondan Harita).</summary>
    public class MapScreen : MonoBehaviour
    {
        const float Size = 880f;
        GameManager gm;
        RectTransform root, mapRect;
        IconPool icons, route;
        Sprite dot, arrow, square;
        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Build(GameManager g, Transform canvas)
        {
            gm = g;
            dot = ProcTex.Circle(32);
            arrow = ProcTex.Arrow(64);
            square = ProcTex.RoundedRect(4);
            var bg = UIKit.Image(canvas, "BuyukHarita", new Color(0, 0, 0, 0.75f), null, 0);
            bg.raycastTarget = true;
            root = bg.rectTransform;
            root.Fill();
            var frame = UIKit.Image(root, "Cerceve", UIKit.PanelSolid, null, 18);
            frame.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-150, 0), new Vector2(Size + 24, Size + 24));
            var img = UIKit.Rect(frame.transform, "Harita").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Size, Size));
            var raw = img.gameObject.AddComponent<RawImage>();
            raw.texture = MapTexture.Texture;
            raw.raycastTarget = false;
            mapRect = img;
            route = new IconPool(UIKit.Rect(img, "Rota"));
            icons = new IconPool(UIKit.Rect(img, "Ikonlar"));

            var legend = UIKit.Image(root, "Lejant", UIKit.PanelSolid, null, 18);
            legend.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(Size / 2 - 120, 0), new Vector2(380, Size + 24));
            var list = UIKit.Rect(legend.transform, "Liste").Fill(24, 24, 24, 24);
            UIKit.VList(list, 12);
            void Row(string text, Color c)
            {
                var row = UIKit.Rect(list, "Satir");
                UIKit.Height(row, 34);
                var d = UIKit.Image(row, "Nokta", c, ProcTex.Circle(32));
                d.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(22, 22));
                var t = UIKit.Text(row, "Yazi", text, 24, Color.white);
                t.rectTransform.Fill(36, 0, 0, 0);
            }
            var title = UIKit.Text(list, "Baslik", "HARİTA", 40, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Height(title, 56);
            Row("Sen", Color.white);
            Row("Evin", Mats.Hex("4f8fff"));
            Row("Restoranlar", Mats.Hex("ff9a1f"));
            Row("Benzinlik", Mats.Hex("ff4433"));
            Row("Müşteri / Teslim", Mats.Hex("2ee676"));
            Row("Gece: Depo", Mats.Hex("9b59ff"));
            Row("Gece: Teslim", Mats.Hex("ff3b5c"));
            Row("Polis", Mats.Hex("3b6bff"));
            var hint = UIKit.Text(list, "Ipucu", "\nMahalleler:\nÇarşı (merkez)  ·  Lale (güneybatı)\nSanayi (kuzeybatı)  ·  Bağlar (kuzeydoğu)\nLiman (güneydoğu)  ·  Çınarlı\n\n[M] veya [ESC] ile kapat", 20, UIKit.Muted);
            UIKit.Height(hint, 240);
            root.gameObject.SetActive(false);
        }

        public void Toggle(bool on)
        {
            root.gameObject.SetActive(on);
            if (on) root.SetAsLastSibling();
        }

        void LateUpdate()
        {
            if (!IsOpen) return;
            Vector2 ToPx(Vector3 w) { var uv = MapTexture.ToUV(w); return (uv - new Vector2(0.5f, 0.5f)) * Size; }
            route.Begin();
            var pts = gm.gps.Points;
            for (int i = 1; i < pts.Count; i++)
            {
                Vector2 a = ToPx(pts[i - 1]), b = ToPx(pts[i]);
                var seg = route.Get(square, gm.gps.IsShady ? Mats.Hex("c06bff") : Mats.Hex("3fa9ff"), 1);
                var d = b - a;
                seg.rectTransform.anchoredPosition = (a + b) / 2;
                seg.rectTransform.sizeDelta = new Vector2(d.magnitude + 4, 5);
                seg.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            route.End();

            icons.Begin();
            void Icon(Vector3 w, Color c, float s) { var i = icons.Get(dot, c, s); i.rectTransform.anchoredPosition = ToPx(w); }
            foreach (var r in gm.city.restaurants) Icon(r.position, Mats.Hex("ff9a1f"), 11);
            if (gm.time.CurrentShift == Shift.Night && gm.profile.shadyUnlocked)
                foreach (var d in gm.city.depots) Icon(d.position, Mats.Hex("9b59ff"), 11);
            if (gm.city.gasStation != null) Icon(gm.city.gasStation.position, Mats.Hex("ff4433"), 16);
            if (gm.city.home != null) Icon(gm.city.home.position, Mats.Hex("4f8fff"), 20);
            foreach (var car in gm.police.Cars) if (car != null) Icon(car.transform.position, Mats.Hex("3b6bff"), 10);
            foreach (var j in gm.jobs.active)
                Icon(j.Target.position, j.IsShady ? (j.stage == JobStage.ToPickup ? Mats.Hex("9b59ff") : Mats.Hex("ff3b5c")) : (j.stage == JobStage.ToPickup ? Mats.Hex("ff9a1f") : Mats.Hex("2ee676")), 22);
            var me = icons.Get(arrow, Color.white, 26);
            me.rectTransform.anchoredPosition = ToPx(gm.PlayerPos);
            me.rectTransform.localRotation = Quaternion.Euler(0, 0, -gm.PlayerTransform.eulerAngles.y);
            icons.End();
        }
    }
}
