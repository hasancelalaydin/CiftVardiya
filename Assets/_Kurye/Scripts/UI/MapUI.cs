using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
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
            if (city.schoolYard.width > 0) Fill(city.schoolYard, Mats.Hex("b9a98a"));
            foreach (var f in city.footprints) Fill(f, building);
            // dere
            Fill(Rect.MinMaxRect(city.creekX0, city.creekZ - city.creekHalf, city.creekX1, city.creekZ + city.creekHalf), Mats.Hex("3f9fd0"));

            // yollar: her kenar kalın bir çizgi (çapraz bulvar, ara sokak dahil)
            void Line(Vector3 a, Vector3 b, float width, Color32 c)
            {
                float hw = width / 2;
                int x0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.x, b.x) - hw - minX) * ppm), 0, px - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(a.x, b.x) + hw - minX) * ppm), 0, px - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.z, b.z) - hw - minZ) * ppm), 0, px - 1);
                int y1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(a.z, b.z) + hw - minZ) * ppm), 0, px - 1);
                var A = new Vector2(a.x, a.z);
                var AB = new Vector2(b.x - a.x, b.z - a.z);
                float len2 = Mathf.Max(1e-4f, AB.sqrMagnitude);
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var P = new Vector2(minX + (x + 0.5f) / ppm, minZ + (y + 0.5f) / ppm);
                    float t = Mathf.Clamp01(Vector2.Dot(P - A, AB) / len2);
                    if ((P - (A + AB * t)).sqrMagnitude <= hw * hw) buf[y * px + x] = c;
                }
            }
            var g = city.roads;
            Color32 alley = Mats.Hex("8c857a");
            for (int e = 0; e < g.EdgeCount; e++)
            {
                var ed = g.Edge(e);
                if (ed.kind == RoadKind.Alley) Line(g.Pos(ed.a), g.Pos(ed.b), ed.width, alley);
            }
            for (int e = 0; e < g.EdgeCount; e++)
            {
                var ed = g.Edge(e);
                if (ed.kind != RoadKind.Alley) Line(g.Pos(ed.a), g.Pos(ed.b), ed.width, road);
            }
            for (int n = 0; n < g.Count; n++)
            {
                if (!g.IsGrid(n)) continue;
                var p = g.Pos(n);
                Fill(new Rect(p.x - half, p.z - half, half * 2, half * 2), road);
            }

            // tepe gölgelendirmesi: kuzeybatıdan gelen ışık, eğime göre aydınlık/gölge
            var inf = CityTerrain.Influence;
            var light = new Vector3(-0.5f, 0.75f, 0.45f).normalized;
            int ix0 = Mathf.Clamp(Mathf.FloorToInt((inf.xMin - minX) * ppm), 0, px), ix1 = Mathf.Clamp(Mathf.CeilToInt((inf.xMax - minX) * ppm), 0, px);
            int iy0 = Mathf.Clamp(Mathf.FloorToInt((inf.yMin - minZ) * ppm), 0, px), iy1 = Mathf.Clamp(Mathf.CeilToInt((inf.yMax - minZ) * ppm), 0, px);
            for (int y = iy0; y < iy1; y++)
            for (int x = ix0; x < ix1; x++)
            {
                float wx = minX + (x + 0.5f) / ppm, wz = minZ + (y + 0.5f) / ppm;
                var nrm = CityTerrain.Normal(wx, wz);
                if (nrm.y > 0.9995f) continue;
                float shade = Mathf.Clamp(Vector3.Dot(nrm, light) / Vector3.Dot(Vector3.up, light), 0.75f, 1.2f);
                var c = (Color)buf[y * px + x];
                buf[y * px + x] = new Color(Mathf.Clamp01(c.r * shade), Mathf.Clamp01(c.g * shade), Mathf.Clamp01(c.b * shade), 1);
            }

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

        /// <summary>Renkli daire üstünde beyaz simge (ev, benzinlik, tamirci...): renkleri benzeşen noktalar karışmasın.</summary>
        public void Badge(Sprite disc, Sprite icon, Color color, float size, Vector2 pos, Quaternion rot)
        {
            var b = Get(disc, color, size);
            b.rectTransform.anchoredPosition = pos;
            b.rectTransform.localRotation = rot;
            var i = Get(icon, Color.white, size * 0.66f);
            i.rectTransform.anchoredPosition = pos;
            i.rectTransform.localRotation = rot;
        }

        public void End()
        {
            for (int i = used; i < items.Count; i++) items[i].gameObject.SetActive(false);
        }
    }

    /// <summary>Harita renkleri: büyük harita, mini harita ve lejant aynı paleti kullanır.</summary>
    public static class MapColors
    {
        public static readonly Color Home = Mats.Hex("2f7dff");
        public static readonly Color Restaurant = Mats.Hex("ff8a1f");
        public static readonly Color Gas = Mats.Hex("e8402f");
        public static readonly Color Market = Mats.Hex("a35cf0");
        public static readonly Color Mechanic = Mats.Hex("e0a800");
        public static readonly Color Customer = Mats.Hex("2ee676");
        public static readonly Color Depot = Mats.Hex("5b2d91");
        public static readonly Color ShadyDrop = Mats.Hex("ff3b5c");
        public static readonly Color Police = Mats.Hex("6f8cff");
        public static readonly Color Station = Mats.Hex("1d3f8f");
        public static readonly Color Waypoint = Mats.Hex("ffd43b");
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
            var routeColor = gm.gps.IsWaypoint ? MapColors.Waypoint : gm.gps.IsShady ? Mats.Hex("c06bff") : Mats.Hex("3fa9ff");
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
            bool Visible(Vector3 world, bool clampEdge, out Vector2 lp)
            {
                lp = Local(world, p, ppm);
                if (lp.magnitude <= Size / 2 - 8) return true;
                if (!clampEdge) return false;
                lp = lp.normalized * (Size / 2 - 12);
                return true;
            }
            void Icon(Vector3 world, Color c, float size, bool clampEdge)
            {
                if (!Visible(world, clampEdge, out var lp)) return;
                var img = icons.Get(dot, c, size);
                img.rectTransform.anchoredPosition = lp;
                img.rectTransform.localRotation = counter;
            }
            void Badge(Vector3 world, Sprite icon, Color c, float size, bool clampEdge)
            {
                if (Visible(world, clampEdge, out var lp)) icons.Badge(dot, icon, c, size, lp, counter);
            }
            foreach (var rest in gm.city.restaurants) Icon(rest.position, MapColors.Restaurant * new Color(1, 1, 1, 0.85f), 9, false);
            foreach (var m in gm.city.markets)
            {
                if (m.walkIn) Badge(m.door, Icons.Basket(), MapColors.Market, 17, false);
                else Icon(m.door, MapColors.Market, 8, false);
            }
            // tamirci: motor hasarlıyken kenarda da görünür
            foreach (var mc in gm.city.mechanics) Badge(mc.position, Icons.Wrench(), MapColors.Mechanic, 18, gm.player.Health < 30f);
            if (gm.city.home != null) Badge(gm.city.home.position, Icons.Home(), MapColors.Home, 20, true);
            if (gm.city.policeStation != null) Badge(gm.city.policeStation.entrance, Icons.Shield(), MapColors.Station, 17, false);
            if (gm.Waypoint != null) Badge(gm.Waypoint.position, Icons.Flag(), Mats.Hex("d9a400"), 20, true);
            if (gm.city.gasStation != null) Badge(gm.city.gasStation.position, Icons.Fuel(), MapColors.Gas, 18, gm.profile.fuel < gm.mods.tankLiters * 0.2f);
            foreach (var car in gm.police.Cars)
                if (car != null) Icon(car.transform.position, (Time.time * 4f) % 2 < 1 ? Mats.Hex("ff3b3b") : MapColors.Police, 11, false);
            foreach (var j in gm.jobs.active)
            {
                var c = j.IsShady ? (j.stage == JobStage.ToPickup ? Mats.Hex("9b59ff") : MapColors.ShadyDrop)
                                  : (j.stage == JobStage.ToPickup ? MapColors.Restaurant : MapColors.Customer);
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
            raw.raycastTarget = true;
            img.gameObject.AddComponent<MapClick>().Init(gm, img, Size);
            mapRect = img;
            route = new IconPool(UIKit.Rect(img, "Rota"));
            icons = new IconPool(UIKit.Rect(img, "Ikonlar"));

            var legend = UIKit.Image(root, "Lejant", UIKit.PanelSolid, null, 18);
            legend.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(Size / 2 - 120, 0), new Vector2(380, Size + 24));
            var list = UIKit.Rect(legend.transform, "Liste").Fill(24, 24, 24, 24);
            UIKit.VList(list, 12);
            void Row(string text, Color c, Sprite icon = null)
            {
                var row = UIKit.Rect(list, "Satir");
                UIKit.Height(row, 34);
                var d = UIKit.Image(row, "Nokta", c, ProcTex.Circle(32));
                d.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), icon != null ? new Vector2(-3, 0) : Vector2.zero, icon != null ? new Vector2(28, 28) : new Vector2(22, 22));
                if (icon != null) UIKit.Icon(d.transform, icon, Color.white, 19, Vector2.zero, new Vector2(0.5f, 0.5f));
                var t = UIKit.Text(row, "Yazi", text, 24, Color.white);
                t.rectTransform.Fill(36, 0, 0, 0);
            }
            var title = UIKit.Text(list, "Baslik", "HARİTA", 40, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Height(title, 56);
            Row("Sen", Color.white);
            Row("Evin", MapColors.Home, Icons.Home());
            Row("Restoranlar", MapColors.Restaurant, Icons.Food());
            Row("Benzinlik", MapColors.Gas, Icons.Fuel());
            Row("Market (içine girilen)", MapColors.Market, Icons.Basket());
            Row("Motor tamircisi", MapColors.Mechanic, Icons.Wrench());
            Row("Müşteri / Teslim", MapColors.Customer);
            Row("Gece: Depo", MapColors.Depot, Icons.Ghost());
            Row("Gece: Teslim", MapColors.ShadyDrop);
            Row("Polis", MapColors.Police);
            Row("Karakol", MapColors.Station, Icons.Shield());
            Row("İşaret: sol tık koy, sağ tık kaldır", Mats.Hex("d9a400"), Icons.Flag());
            var hint = UIKit.Text(list, "Ipucu", "Mahalleler: Çarşı (merkez), Lale (güneybatı), Sanayi (kuzeybatı), Bağlar tepesi (kuzeydoğu), Sahil (doğu: plaj, yüksek binalar), Liman (güneydoğu), Çınarlı.\nHaritaya tıkla: GPS işarete rota çizer.\n\n[M] veya [ESC] ile kapat", 18, UIKit.Soft);
            UIKit.Height(hint, 170);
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
                var seg = route.Get(square, gm.gps.IsWaypoint ? MapColors.Waypoint : gm.gps.IsShady ? Mats.Hex("c06bff") : Mats.Hex("3fa9ff"), 1);
                var d = b - a;
                seg.rectTransform.anchoredPosition = (a + b) / 2;
                seg.rectTransform.sizeDelta = new Vector2(d.magnitude + 4, 5);
                seg.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            route.End();

            icons.Begin();
            void Icon(Vector3 w, Color c, float s) { var i = icons.Get(dot, c, s); i.rectTransform.anchoredPosition = ToPx(w); }
            void Badge(Vector3 w, Sprite icon, Color c, float s) => icons.Badge(dot, icon, c, s, ToPx(w), Quaternion.identity);
            foreach (var r in gm.city.restaurants) Badge(r.position, Icons.Food(), MapColors.Restaurant, 19);
            foreach (var m in gm.city.markets)
            {
                if (m.walkIn) Badge(m.door, Icons.Basket(), MapColors.Market, 22);
                else Icon(m.door, MapColors.Market, 9);
            }
            foreach (var mc in gm.city.mechanics) Badge(mc.position, Icons.Wrench(), MapColors.Mechanic, 24);
            if (gm.time.CurrentShift == Shift.Night && gm.profile.shadyUnlocked)
                foreach (var d in gm.city.depots) Badge(d.position, Icons.Ghost(), MapColors.Depot, 18);
            if (gm.city.gasStation != null) Badge(gm.city.gasStation.position, Icons.Fuel(), MapColors.Gas, 24);
            if (gm.city.home != null) Badge(gm.city.home.position, Icons.Home(), MapColors.Home, 28);
            if (gm.city.policeStation != null) Badge(gm.city.policeStation.entrance, Icons.Shield(), MapColors.Station, 24);
            if (gm.Waypoint != null) Badge(gm.Waypoint.position, Icons.Flag(), Mats.Hex("d9a400"), 32);
            foreach (var car in gm.police.Cars) if (car != null) Icon(car.transform.position, MapColors.Police, 10);
            foreach (var j in gm.jobs.active)
                Badge(j.Target.position, Icons.Pin(), j.IsShady ? (j.stage == JobStage.ToPickup ? Mats.Hex("9b59ff") : MapColors.ShadyDrop) : (j.stage == JobStage.ToPickup ? MapColors.Restaurant : MapColors.Customer), 30);
            var me = icons.Get(arrow, Color.white, 26);
            me.rectTransform.anchoredPosition = ToPx(gm.PlayerPos);
            me.rectTransform.localRotation = Quaternion.Euler(0, 0, -gm.PlayerTransform.eulerAngles.y);
            icons.End();
        }
    }

    /// <summary>Büyük haritaya sol tık: o noktaya işaret koy (GPS rota çizer). Sağ tık ya da işaretin üstüne tık: kaldır.</summary>
    public class MapClick : MonoBehaviour, IPointerClickHandler
    {
        GameManager gm;
        RectTransform rect;
        float size;

        public void Init(GameManager g, RectTransform r, float mapSize)
        {
            gm = g;
            rect = r;
            size = mapSize;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (gm == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var local)) return;
            var uv = local / size + new Vector2(0.5f, 0.5f);
            var w = MapTexture.World;
            var world = new Vector3(w.xMin + uv.x * w.width, 0, w.yMin + uv.y * w.height);
            var b = gm.city.bounds;
            world.x = Mathf.Clamp(world.x, b.min.x + 20f, b.max.x + 20f);
            world.z = Mathf.Clamp(world.z, b.min.z + 20f, b.max.z - 20f);
            bool onPin = gm.Waypoint != null && new Vector2(world.x - gm.Waypoint.position.x, world.z - gm.Waypoint.position.z).magnitude < 25f;
            if (e.button == PointerEventData.InputButton.Right || onPin)
            {
                if (gm.Waypoint != null) GameEvents.RaiseNotice("İşaret kaldırıldı.", NoticeType.Info);
                gm.ClearWaypoint();
                return;
            }
            gm.SetWaypoint(world);
            GameEvents.RaiseNotice(gm.jobs.Focus != null ? "İşaret koyuldu (aktif iş bitince GPS işarete gider)." : "İşaret koyuldu: GPS rotayı gösteriyor.", NoticeType.Info);
        }
    }
}
