using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Kurye
{
    /// <summary>Üçüncü şahıs (takip) ve birinci şahıs (gidon görünümü) kamera. V ile geçiş, sağ tık ile etrafa bakma.</summary>
    public class CameraRig : MonoBehaviour
    {
        public ScooterController target;
        public bool firstPerson;
        public float distance = 5.2f, height = 2.3f;
        public Camera cam;

        float yawOffset, pitchOffset;
        Vector3 smoothPos;
        float shake;
        float fov = 62f;
        bool initialized;

        public static CameraRig Create(ScooterController target)
        {
            var go = new GameObject("AnaKamera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.06f;
            cam.farClipPlane = 2600f;
            cam.fieldOfView = 62f;
            cam.cullingMask = ~(1 << Layers.Minimap);
            go.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }
            var rig = go.AddComponent<CameraRig>();
            rig.cam = cam;
            rig.target = target;
            target.Crashed += impact => rig.Shake(Mathf.Clamp01(impact / 10f) * 0.35f);
            return rig;
        }

        public void Shake(float amount) => shake = Mathf.Max(shake, amount);

        public void SetFirstPerson(bool on)
        {
            firstPerson = on;
            if (target?.parts == null) return;
            foreach (var r in target.parts.riderBody)
                r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        }

        public bool menuMode;
        CourierAvatar avatar;

        /// <summary>Motordan inince kamera yürüyen kuryeyi takip eder.</summary>
        public void FollowAvatar(CourierAvatar a)
        {
            avatar = a;
            initialized = false;
        }

        public void FollowScooter()
        {
            avatar = null;
            initialized = false;
        }

        void LateUpdate()
        {
            if (target == null || menuMode) return;
            float dt = Time.unscaledDeltaTime;
            var gm = GameManager.I;
            bool uiBlocking = gm != null && gm.UIBlocking;
            bool walking = avatar != null;
            var follow = walking ? avatar.transform : target.transform;

            if (!uiBlocking && !walking && GameInput.CameraTogglePressed) SetFirstPerson(!firstPerson);
            if (!uiBlocking && GameInput.RightMouseHeld)
            {
                var d = GameInput.MouseDelta * GameSettings.MouseSensitivity;
                yawOffset = Mathf.Clamp(yawOffset + d.x * 3f, firstPerson ? -110f : -180f, firstPerson ? 110f : 180f);
                pitchOffset = Mathf.Clamp(pitchOffset - d.y * 3f, -50f, 60f);
            }
            else
            {
                yawOffset = Mathf.Lerp(yawOffset, 0, dt * 2.5f);
                pitchOffset = Mathf.Lerp(pitchOffset, 0, dt * 2.5f);
            }
            if (!uiBlocking && !firstPerson)
                distance = Mathf.Clamp(distance - GameInput.Scroll * 0.6f, 3.2f, 10f);

            float speedK = walking ? 0f : Mathf.Clamp01(target.SpeedKmh / 80f);
            float baseFov = walking ? 58f : firstPerson ? 70f : 60f;
            fov = Mathf.Lerp(fov, baseFov + speedK * 12f + (!walking && target.Boosting ? 7f : 0f), dt * 3f);
            cam.fieldOfView = fov;

            Vector3 shakeOffset = Vector3.zero;
            if (shake > 0)
            {
                shakeOffset = Random.insideUnitSphere * shake;
                shake = Mathf.MoveTowards(shake, 0, dt * 1.2f);
            }

            if (firstPerson && !walking && target.parts != null)
            {
                var anchor = target.parts.fpAnchor;
                float bob = Mathf.Sin(Time.time * 9f) * 0.012f * speedK;
                transform.position = anchor.position + Vector3.up * bob + shakeOffset * 0.3f;
                transform.rotation = Quaternion.Euler(8f + pitchOffset, target.transform.eulerAngles.y + yawOffset, Mathf.DeltaAngle(0f, target.parts.model.localEulerAngles.z) * 0.5f); // 355° → -5°, yoksa kamera ters döner
                initialized = false;
                return;
            }

            var pivot = follow.position + Vector3.up * (walking ? 1.45f : 1.5f);
            var rot = Quaternion.Euler(12f + pitchOffset, follow.eulerAngles.y + yawOffset, 0);
            var desired = pivot + rot * (walking ? new Vector3(0, 0.35f, -3.4f) : new Vector3(0, height - 1.5f + 0.6f, -distance));
            if (!initialized)
            {
                smoothPos = desired;
                initialized = true;
            }
            smoothPos = Vector3.Lerp(smoothPos, desired, 1f - Mathf.Exp(-dt * 9f));
            // duvar ve araç (arkada duran polis vb.) içine girmesin
            var dir = smoothPos - pivot;
            float len = dir.magnitude;
            var finalPos = smoothPos;
            if (len > 0.01f && Physics.SphereCast(pivot, 0.3f, dir / len, out var hit, len, (1 << Layers.Default) | (1 << Layers.Vehicle), QueryTriggerInteraction.Ignore))
                finalPos = pivot + dir / len * Mathf.Max(0.8f, hit.distance - 0.1f);
            if (finalPos.y < 0.4f) finalPos.y = 0.4f;

            transform.position = finalPos + shakeOffset;
            var look = pivot + follow.forward * (walking ? 1f : 1.5f + speedK * 2f);
            transform.rotation = Quaternion.LookRotation(look - transform.position, Vector3.up);
        }

        /// <summary>Ana menüde şehrin üstünde yavaşça dönen kamera.</summary>
        public void MenuOrbit(Vector3 center, float time)
        {
            float a = time * 0.05f;
            transform.position = center + new Vector3(Mathf.Cos(a) * 260f, 140f, Mathf.Sin(a) * 260f);
            transform.rotation = Quaternion.LookRotation(center + Vector3.up * 10 - transform.position);
            initialized = false;
        }
    }
}
