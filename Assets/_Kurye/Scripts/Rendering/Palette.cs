using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Renk paleti: düz renkli (dokusuz, ışımasız) tüm geometri tek bir küçük dokudan rengini okur.
    /// Böylece bir bloktaki onlarca renkli parça tek mesh + tek malzeme olur: çizim çağrısı sayısı
    /// (zayıf ekran kartlarında asıl kare hızı düşüren şey) büyük ölçüde azalır.
    /// Her köşenin UV'si rengin piksel merkezini gösterir; doku nokta filtreli, mip'siz (renk taşması yok).
    /// </summary>
    public static class Palette
    {
        const int Size = 64; // 4096 renk
        static Texture2D tex;
        static bool dirty;
        static int next;
        static readonly Dictionary<Color32, Vector2> uvs = new Dictionary<Color32, Vector2>();
        static readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();

        public static Texture2D Texture
        {
            get
            {
                Ensure();
                return tex;
            }
        }

        static void Ensure()
        {
            if (tex != null) return;
            tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "Palet",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[Size * Size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply(false);
        }

        /// <summary>Rengin paletteki UV'si (gerekirse ekler). Palet dolarsa false.</summary>
        public static bool TryUV(Color c, out Vector2 uv)
        {
            Ensure();
            Color32 k = c;
            k.a = 255;
            if (uvs.TryGetValue(k, out uv)) return true;
            if (next >= Size * Size) return false;
            int x = next % Size, y = next / Size;
            next++;
            tex.SetPixel(x, y, k);
            dirty = true;
            uv = new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size);
            uvs[k] = uv;
            return true;
        }

        /// <summary>Yeni eklenen renkleri ekran kartına gönderir (Flush sonunda çağrılır).</summary>
        public static void Upload()
        {
            if (!dirty || tex == null) return;
            tex.Apply(false);
            dirty = false;
        }

        /// <summary>Yüzey türü başına bir palet malzemesi (parlaklık/metaliklik yuvarlanır).</summary>
        public static Material For(float smooth, float metal)
        {
            int s = Mathf.RoundToInt(smooth * 20f), m = Mathf.RoundToInt(metal * 10f);
            int key = s * 100 + m;
            if (mats.TryGetValue(key, out var mat)) return mat;
            mat = Mats.Textured(Texture, Color.white, null, s / 20f);
            Mats.SetMetallic(mat, m / 10f);
            mat.name = "Palet_" + key;
            mats[key] = mat;
            return mat;
        }

        /// <summary>build ile üretilen parçayı tek renge boyayıp dst'ye ekler (kişi gibi çok parçalı modeller için).</summary>
        public static void AddColored(MeshBuilder dst, Color c, System.Action<MeshBuilder> build)
        {
            var b = new MeshBuilder();
            build(b);
            if (!TryUV(c, out var uv)) uv = new Vector2(0.5f / Size, 0.5f / Size);
            for (int i = 0; i < b.uvs.Count; i++) b.uvs[i] = uv;
            dst.Append(b, Matrix4x4.identity);
        }
    }
}
