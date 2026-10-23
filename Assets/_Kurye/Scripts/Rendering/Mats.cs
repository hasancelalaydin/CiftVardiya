using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Koddan malzeme üretimi. Editör kurulumu Resources/KuryeBase altına URP taban malzemeleri koyar;
    /// böylece build'de shader'lar ve gerekli varyantlar (emission, transparan) dahil olur.
    /// Taban malzeme bulunamazsa Shader.Find ile yedek yola düşer.
    /// </summary>
    public static class Mats
    {
        static Material litBase, emissiveBase, unlitBase, transparentBase;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static bool ready;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        static readonly int Glossiness = Shader.PropertyToID("_Glossiness");
        static readonly int Metallic = Shader.PropertyToID("_Metallic");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int MainTex = Shader.PropertyToID("_MainTex");
        static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");

        static void Init()
        {
            if (ready) return;
            ready = true;
            litBase = Resources.Load<Material>("KuryeBase/KuryeLit");
            emissiveBase = Resources.Load<Material>("KuryeBase/KuryeLitEmissive");
            unlitBase = Resources.Load<Material>("KuryeBase/KuryeUnlit");
            transparentBase = Resources.Load<Material>("KuryeBase/KuryeTransparent");

            var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (litBase == null) litBase = new Material(lit);
            if (emissiveBase == null)
            {
                emissiveBase = new Material(lit);
                emissiveBase.EnableKeyword("_EMISSION");
                emissiveBase.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (unlitBase == null) unlitBase = new Material(unlit);
            if (transparentBase == null)
            {
                transparentBase = new Material(lit);
                MakeTransparent(transparentBase);
            }
        }

        public static Material Lit(Color c, float smooth = 0.12f, float metal = 0f)
        {
            Init();
            string key = "L" + ColorKey(c) + smooth.ToString("0.00") + metal.ToString("0.00");
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(litBase) { name = key };
            SetColor(m, c);
            SetSurface(m, smooth, metal);
            cache[key] = m;
            solid[m] = (c, smooth, metal);
            return m;
        }

        // Lit() ile üretilen düz renkli malzemeler: BatchSet bunları renk paletinde tek malzemede birleştirir
        static readonly Dictionary<Material, (Color color, float smooth, float metal)> solid =
            new Dictionary<Material, (Color, float, float)>();

        public static bool TryGetSolid(Material m, out Color color, out float smooth, out float metal)
        {
            if (m != null && solid.TryGetValue(m, out var s))
            {
                color = s.color;
                smooth = s.smooth;
                metal = s.metal;
                return true;
            }
            color = Color.white;
            smooth = metal = 0;
            return false;
        }

        public static void SetMetallic(Material m, float v)
        {
            if (m.HasProperty(Metallic)) m.SetFloat(Metallic, v);
        }

        public static Material Emissive(Color c, Color emission, float intensity = 1f)
        {
            Init();
            string key = "E" + ColorKey(c) + ColorKey(emission) + intensity.ToString("0.00");
            if (cache.TryGetValue(key, out var m)) return m;
            m = NewEmissive(c, emission * intensity);
            m.name = key;
            cache[key] = m;
            return m;
        }

        /// <summary>Paylaşılmayan, emission'ı sonradan değişecek malzeme (lambalar, tabelalar, sirenler).</summary>
        public static Material NewEmissive(Color c, Color emission)
        {
            Init();
            var m = new Material(emissiveBase);
            SetColor(m, c);
            SetSurface(m, 0.3f, 0f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor(EmissionColor, emission);
            return m;
        }

        public static Material Unlit(Color c)
        {
            Init();
            string key = "U" + ColorKey(c);
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(unlitBase) { name = key };
            SetColor(m, c);
            cache[key] = m;
            return m;
        }

        public static Material Transparent(Color c, float smooth = 0.8f)
        {
            Init();
            string key = "T" + ColorKey(c) + smooth.ToString("0.00");
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(transparentBase) { name = key };
            SetColor(m, c);
            SetSurface(m, smooth, 0f);
            cache[key] = m;
            return m;
        }

        /// <summary>Saydam zeminli doku (logo, çıkartma): alfa kanalı kesilir.</summary>
        public static Material TransparentTextured(Texture tex, Color tint, float smooth = 0.3f)
        {
            Init();
            var m = new Material(transparentBase);
            SetColor(m, tint);
            SetSurface(m, smooth, 0f);
            if (m.HasProperty(BaseMap)) m.SetTexture(BaseMap, tex);
            if (m.HasProperty(MainTex)) m.SetTexture(MainTex, tex);
            return m;
        }

        /// <summary>Dokulu malzeme; isteğe bağlı emission haritasıyla (bina pencereleri gece yanar).</summary>
        public static Material Textured(Texture tex, Color tint, Texture emissionMap = null, float smooth = 0.1f)
        {
            Init();
            var m = new Material(emissionMap != null ? emissiveBase : litBase);
            SetColor(m, tint);
            SetSurface(m, smooth, 0f);
            if (m.HasProperty(BaseMap)) m.SetTexture(BaseMap, tex);
            if (m.HasProperty(MainTex)) m.SetTexture(MainTex, tex);
            if (emissionMap != null)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetTexture(EmissionMap, emissionMap);
                m.SetColor(EmissionColor, Color.black);
            }
            return m;
        }

        public static void SetColor(Material m, Color c)
        {
            if (m.HasProperty(BaseColor)) m.SetColor(BaseColor, c);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, c);
        }

        public static void SetEmission(Material m, Color e)
        {
            if (m != null) m.SetColor(EmissionColor, e);
        }

        static void SetSurface(Material m, float smooth, float metal)
        {
            if (m.HasProperty(Smoothness)) m.SetFloat(Smoothness, smooth);
            if (m.HasProperty(Glossiness)) m.SetFloat(Glossiness, smooth);
            if (m.HasProperty(Metallic)) m.SetFloat(Metallic, metal);
        }

        /// <summary>URP Lit'i saydam moda alır (editör kurulumunda da aynısı kullanılır).</summary>
        public static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        static string ColorKey(Color c) =>
            ((int)(c.r * 255)).ToString("X2") + ((int)(c.g * 255)).ToString("X2") +
            ((int)(c.b * 255)).ToString("X2") + ((int)(c.a * 255)).ToString("X2");

        /// <summary>Türkçe harfleri destekleyen yerleşik yazı tipi.</summary>
        public static Font UIFont
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }
        static Font font;

        /// <summary>
        /// 3D yazılar (tabelalar, etiketler) için ayrı dinamik yazı tipi. UI ile aynı fontu paylaşınca
        /// font dokusu yeniden kurulduğunda TextMesh'ler bozuk harf gösteriyordu; burada hem ayrı doku
        /// kullanılıyor hem de yeniden kurulumda tüm etiketler tazeleniyor.
        /// </summary>
        public static Font WorldFont
        {
            get
            {
                if (worldFont != null) return worldFont;
                try { worldFont = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI", "Tahoma" }, 64); }
                catch { worldFont = null; }
                if (worldFont == null) worldFont = UIFont;
                worldFont.RequestCharactersInTexture(
                    "ABCÇDEFGĞHIİJKLMNOÖPRSŞTUÜVYZQWXabcçdefgğhıijklmnoöprsştuüvyzqwx0123456789 .,:;!?'\"-+&%/()", 64);
                Font.textureRebuilt += OnFontRebuilt;
                return worldFont;
            }
        }
        static Font worldFont;
        static Material worldTextMat;
        static readonly List<TextMesh> labels = new List<TextMesh>();

        /// <summary>Derinlik testli yazı malzemesi (Kurye/Text3D) + 3D font dokusu.</summary>
        public static Material WorldTextMaterial
        {
            get
            {
                if (worldTextMat != null) return worldTextMat;
                var font = WorldFont;
                var baseMat = Resources.Load<Material>("KuryeBase/KuryeText");
                var shader = Shader.Find("Kurye/Text3D");
                if (baseMat != null) worldTextMat = new Material(baseMat);
                else if (shader != null) worldTextMat = new Material(shader);
                else worldTextMat = new Material(font.material);
                worldTextMat.mainTexture = font.material.mainTexture;
                return worldTextMat;
            }
        }

        public static void RegisterLabel(TextMesh tm) => labels.Add(tm);

        static void OnFontRebuilt(Font f)
        {
            if (f != worldFont) return;
            if (worldTextMat != null) worldTextMat.mainTexture = f.material.mainTexture;
            labels.RemoveAll(l => l == null);
            foreach (var l in labels)
            {
                var t = l.text;
                l.text = "";
                l.text = t;
            }
        }

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c);
            return c;
        }
    }
}
