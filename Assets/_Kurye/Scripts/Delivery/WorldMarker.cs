using UnityEngine;

namespace Kurye
{
    /// <summary>Hedef noktası işareti: ışık sütunu, yerde halka, zıplayan ok ve isim.</summary>
    public class WorldMarker : MonoBehaviour
    {
        Transform icon, labelT;
        TextMesh label;
        float t;

        static Mesh beamMesh, ringMesh, coneMesh;

        static void EnsureMeshes()
        {
            if (beamMesh != null) return;
            var b = new MeshBuilder();
            b.Cylinder(Matrix4x4.Translate(Vector3.up * 15f), 0.55f, 30f, 10, false);
            beamMesh = b.ToMesh("isaret_sutun");
            b = new MeshBuilder();
            b.Cylinder(Matrix4x4.identity, 2.2f, 0.04f, 18);
            ringMesh = b.ToMesh("isaret_halka");
            b = new MeshBuilder();
            b.Cone(Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(180, 0, 0), Vector3.one), 0.5f, 0.9f, 6);
            coneMesh = b.ToMesh("isaret_ok");
        }

        public static WorldMarker Create(Transform parent, Vector3 pos, Color color, string text, bool beam = true)
        {
            EnsureMeshes();
            var go = new GameObject("Isaret_" + text);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var m = go.AddComponent<WorldMarker>();

            var glow = Mats.Emissive(color * 0.8f, color, 0.55f);
            if (beam)
            {
                var beamC = color;
                beamC.a = 0.13f;
                Builders.Part("Sutun", go.transform, beamMesh, Mats.Transparent(beamC, 0f), Vector3.zero, Quaternion.identity, Layers.IgnoreRaycast, false);
                Builders.Part("Halka", go.transform, ringMesh, glow, Vector3.up * 0.1f, Quaternion.identity, Layers.IgnoreRaycast, false);
                m.icon = Builders.Part("Ok", go.transform, coneMesh, glow, Vector3.up * 3.6f, Quaternion.identity, Layers.IgnoreRaycast, false).transform;
                m.label = Builders.Label(go.transform, text, Vector3.up * 5f, Quaternion.identity, 0.09f, Color.white);
                m.label.gameObject.layer = Layers.IgnoreRaycast;
                m.labelT = m.label.transform;
            }
            return m;
        }

        void Update()
        {
            t += Time.deltaTime;
            if (icon != null)
            {
                icon.localPosition = Vector3.up * (3.6f + Mathf.Sin(t * 3f) * 0.25f);
                icon.localRotation = Quaternion.Euler(0, t * 90f, 0);
            }
            var cam = Camera.main;
            if (labelT != null && cam != null)
            {
                var d = labelT.position - cam.transform.position;
                labelT.rotation = Quaternion.LookRotation(d, Vector3.up);
                float dist = d.magnitude;
                labelT.localScale = Vector3.one * Mathf.Clamp(dist / 25f, 0.6f, 3f);
            }
        }
    }
}
