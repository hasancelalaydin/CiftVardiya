using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kurye.EditorTools
{
    /// <summary>
    /// Proje ilk açıldığında sahneyi ve taban malzemeleri kurar. "Kurye" menüsünden build ve otomatik test.
    /// Toplu mod: Unity.exe -batchmode -projectPath ... -executeMethod Kurye.EditorTools.KuryeSetup.BatchBuild
    /// </summary>
    [InitializeOnLoad]
    public static class KuryeSetup
    {
        public const string ScenePath = "Assets/_Kurye/Scenes/Main.unity";
        const string BaseDir = "Assets/_Kurye/Resources/KuryeBase";
        const string BuildPath = "Builds/Windows/CiftVardiya.exe";
        public const string AutoTestMarker = "Temp/kurye_autotest";

        static KuryeSetup()
        {
            ConfigureMcp();
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(ScenePath) || !File.Exists(BaseDir + "/KuryeLit.mat")) Setup(true);
            };
        }

        /// <summary>
        /// MCP for Unity: editör açılınca HTTP sunucusunu (localhost:8080) kendiliğinden başlatsın;
        /// Claude Code projedeki .mcp.json ile bağlanır. Kurulum sihirbazı zaten tamamlandı sayılır.
        /// </summary>
        static void ConfigureMcp()
        {
            const string configured = "Kurye.McpConfigured";
            if (EditorPrefs.GetBool(configured, false)) return;
            EditorPrefs.SetBool("MCPForUnity.UseHttpTransport", true);
            EditorPrefs.SetBool("MCPForUnity.AutoStartOnLoad", true);
            EditorPrefs.SetBool("MCPForUnity.SetupCompleted", true);
            EditorPrefs.SetBool(configured, true);
        }

        [MenuItem("Kurye/Projeyi Kur (sahne + malzemeler)", priority = 0)]
        public static void SetupMenu() => Setup(true);

        public static void Setup(bool openScene)
        {
            CreateBaseMaterials();
            AddAlwaysIncludedShaders();
            ConfigurePlayer();
            CreateScene(openScene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Kurye] Proje kurulumu tamam: " + ScenePath);
        }

        static void CreateBaseMaterials()
        {
            Directory.CreateDirectory(BaseDir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (lit == null || unlit == null)
            {
                Debug.LogError("[Kurye] URP shader'ları bulunamadı. Render Pipeline URP olmalı.");
                return;
            }
            Make("KuryeLit", lit, m => { });
            Make("KuryeLitEmissive", lit, m =>
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.white);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            });
            Make("KuryeUnlit", unlit, m => { });
            Make("KuryeTransparent", lit, Mats.MakeTransparent);
            var text = Shader.Find("Kurye/Text3D");
            if (text != null) Make("KuryeText", text, m => { });
            else Debug.LogError("[Kurye] Kurye/Text3D shader'ı bulunamadı.");
            AssetDatabase.Refresh();
        }

        static void Make(string name, Shader shader, Action<Material> setup)
        {
            string path = $"{BaseDir}/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var m = new Material(shader) { name = name };
            setup(m);
            AssetDatabase.CreateAsset(m, path);
        }

        static void AddAlwaysIncludedShaders()
        {
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs == null || gs.Length == 0) return;
            var so = new SerializedObject(gs[0]);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null) return;
            // Not: "GUI/Text Shader" varsayılan kaynaklarda (unity default resources); buraya eklenirse
            // build unity_builtin_extra dosyasını yazamıyor. Player'da zaten mevcut.
            foreach (var name in new[] { "Skybox/Procedural", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit" })
            {
                var sh = Shader.Find(name);
                if (sh == null) continue;
                bool found = false;
                for (int i = 0; i < arr.arraySize; i++)
                    if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) found = true;
                if (found) continue;
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            }
            so.ApplyModifiedProperties();
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.productName = "Çift Vardiya";
            PlayerSettings.companyName = "KuryeStudio";
            PlayerSettings.runInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            // otomatik testte CPU/GPU kare sürelerini ölçebilmek için
            PlayerSettings.enableFrameTimingStats = true;
        }

        static void CreateScene(bool open)
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("KuryeOyunu").AddComponent<GameManager>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            else if (open && SceneManager.GetActiveScene().path != ScenePath)
                EditorSceneManager.OpenScene(ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        [MenuItem("Kurye/Windows Build Al", priority = 20)]
        public static void BuildMenu()
        {
            Setup(false);
            if (Build()) EditorUtility.RevealInFinder(BuildPath);
        }

        static bool Build(string path = BuildPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            Debug.Log($"[Kurye] Build sonucu: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} hata");
            return report.summary.result == BuildResult.Succeeded;
        }

        [MenuItem("Kurye/Otomatik Test (Play)", priority = 40)]
        public static void AutoTestPlay()
        {
            Setup(true);
            File.WriteAllText(AutoTestMarker, "1");
            EditorApplication.isPlaying = true;
        }

        // ---- toplu mod girişleri
        public static void BatchSetup()
        {
            Setup(false);
            EditorApplication.Exit(0);
        }

        public static void BatchBuild()
        {
            Setup(false);
            EditorApplication.Exit(Build() ? 0 : 1);
        }

        /// <summary>Test build'i ayrı klasöre (oyuncunun açık oyunu kilitliyse bile derlenir).</summary>
        public static void BatchBuildTest()
        {
            Setup(false);
            EditorApplication.Exit(Build("Builds/Test/CiftVardiya.exe") ? 0 : 1);
        }
    }
}
