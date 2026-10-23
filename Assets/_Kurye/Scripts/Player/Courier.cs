using System.Collections.Generic;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Yürüyen kurye. Motor kontrolüne benzer: W/S ileri-geri, A/D dön, SHIFT koş.
    /// CharacterController kaldırım kenarlarını çıkar, binalardan geçmez.
    /// </summary>
    public class CourierAvatar : MonoBehaviour
    {
        public const float WalkSpeed = 3.2f, RunSpeed = 6f, TurnRate = 150f;

        public PersonRig rig;
        public Transform package;
        public float SpeedKmh { get; private set; }
        public bool controlEnabled = true;

        CharacterController cc;
        float vy;

        public static CourierAvatar Create(Transform parent)
        {
            var root = new GameObject("Kurye_Yaya");
            root.transform.SetParent(parent, false);
            root.layer = Layers.Player;
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 50f;
            var a = root.AddComponent<CourierAvatar>();
            a.cc = cc;
            a.rig = Builders.Courier(root.transform, Layers.Player, out a.package);
            a.rig.transform.localPosition = Vector3.zero;
            return a;
        }

        public void Teleport(Vector3 pos, float yaw)
        {
            pos.y = Mathf.Max(pos.y, CityTerrain.Height(pos) + 0.05f);
            cc.enabled = false;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            cc.enabled = true;
            vy = 0;
        }

        public void SetCarrying(bool on)
        {
            rig.carrying = on;
            package.gameObject.SetActive(on);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            float fwd = controlEnabled ? GameInput.Throttle : 0f;
            float turn = controlEnabled ? GameInput.Steer : 0f;
            transform.Rotate(0, turn * TurnRate * dt, 0);
            float needs = GameManager.I != null && GameManager.I.needs != null ? GameManager.I.needs.SpeedFactor : 1f;
            float speed = (GameInput.Run && fwd > 0 ? RunSpeed : WalkSpeed) * (fwd < 0 ? 0.6f : 1f) * needs;
            var move = transform.forward * (fwd * speed);
            vy = cc.isGrounded ? -2f : vy - 20f * dt;
            cc.Move((move + Vector3.up * vy) * dt);
            float v = Mathf.Abs(fwd) * speed;
            SpeedKmh = v * 3.6f;
            if (v > 0.1f) rig.Walk(v / 1.4f, dt);
            else if (Mathf.Abs(turn) > 0.1f) rig.Walk(0.5f, dt);
            else rig.Idle(dt);
            var tp = transform.position;
            if (tp.y < -5f || tp.y < CityTerrain.Height(tp) - 1.2f) Teleport(tp + Vector3.up * 8f, transform.eulerAngles.y);
        }

        /// <summary>Kapı engelleri (motor girmesin diye) yürüyen kuryeyi durdurmaz.</summary>
        public void IgnoreBarriers(IEnumerable<Collider> barriers)
        {
            foreach (var b in barriers) if (b != null) Physics.IgnoreCollision(cc, b, true);
        }
    }

    /// <summary>
    /// Motordan inme/binme (F), marş (Q) ve motorun arkasındaki paket sepeti.
    /// Paket akışı: restoranda E ile paketi eline al → motora dön, sepeti aç, paketi koy →
    /// müşteride motordan in, sepeti aç, paketi al → müşteriye yürü, E ile teslim et.
    /// </summary>
    public class CourierController : MonoBehaviour
    {
        public bool OnFoot { get; private set; }
        public bool BoxOpen { get; private set; }
        public CourierAvatar avatar;

        GameManager gm;
        float lidAngle;

        public Transform Active => OnFoot ? avatar.transform : gm.player.transform;
        public float ActiveSpeedKmh => OnFoot ? avatar.SpeedKmh : gm.player.SpeedKmh;

        /// <summary>Sepetin önünde durulacak nokta (motorun hemen arkası).</summary>
        public Vector3 BoxStandPoint => gm.player.transform.TransformPoint(new Vector3(0, 0, -1.35f));

        public void Init(GameManager g)
        {
            gm = g;
            avatar = CourierAvatar.Create(null);
            avatar.IgnoreBarriers(g.city.vehicleBarriers);
            avatar.gameObject.SetActive(false);
        }

        /// <summary>Bayılma vb.: kontrolsüz motora bindir (paket elde olsa bile).</summary>
        public void ForceMount()
        {
            if (!OnFoot) return;
            OnFoot = false;
            SetBoxOpen(false);
            avatar.gameObject.SetActive(false);
            gm.player.Park(false);
            gm.camRig.FollowScooter();
        }

        /// <summary>Karakol vb.: motoru park edip kuryeyi verilen yere yaya olarak koyar.</summary>
        public void PlaceOnFoot(Vector3 pos, float yaw)
        {
            if (!OnFoot)
            {
                OnFoot = true;
                gm.player.Park(true);
                avatar.gameObject.SetActive(true);
                avatar.IgnoreBarriers(gm.city.vehicleBarriers);
            }
            SetBoxOpen(false);
            avatar.Teleport(pos, yaw);
            avatar.SetCarrying(gm.jobs.HandsJob != null);
            gm.camRig.FollowAvatar(avatar);
        }

        void Update()
        {
            if (gm == null || !gm.Started) return;
            bool blocked = gm.menu.IsModalOpen || gm.menu.MainMenuOpen || Time.timeScale == 0f;
            avatar.controlEnabled = OnFoot && !blocked && !gm.phone.IsOpen;
            if (!blocked)
            {
                if (GameInput.MountPressed)
                {
                    if (OnFoot) TryMount();
                    else TryDismount();
                }
                if (!OnFoot && GameInput.StarterPressed) gm.player.PressStarter();
            }

            // sepetten uzaklaşınca kapak kendiliğinden kapanır
            if (BoxOpen && (!OnFoot || Vector3.Distance(avatar.transform.position, BoxStandPoint) > 5f)) SetBoxOpen(false);
            float target = BoxOpen ? -105f : 0f;
            lidAngle = Mathf.MoveTowards(lidAngle, target, 300f * Time.unscaledDeltaTime);
            if (gm.player.parts?.lid != null) gm.player.parts.lid.localRotation = Quaternion.Euler(lidAngle, 0, 0);
        }

        public bool TryDismount()
        {
            if (OnFoot) return false;
            if (gm.player.SpeedKmh > 6f)
            {
                GameEvents.RaiseNotice("İnmek için önce dur.", NoticeType.Info);
                return false;
            }
            OnFoot = true;
            gm.player.Park(true);
            var s = gm.player.transform;
            // sol tarafa in; orada duvar varsa sağa
            var left = s.TransformPoint(new Vector3(-0.95f, 0.1f, -0.1f));
            var right = s.TransformPoint(new Vector3(0.95f, 0.1f, -0.1f));
            bool leftBlocked = Physics.CheckCapsule(left + Vector3.up * 0.4f, left + Vector3.up * 1.5f, 0.28f, 1 << Layers.Default, QueryTriggerInteraction.Ignore);
            avatar.gameObject.SetActive(true);
            // Unity nesne yeniden açılınca çarpışma yoksaymayı sıfırlar: her inişte tekrar uygula
            avatar.IgnoreBarriers(gm.city.vehicleBarriers);
            avatar.Teleport(leftBlocked ? right : left, s.eulerAngles.y);
            avatar.SetCarrying(gm.jobs.HandsJob != null);
            gm.camRig.FollowAvatar(avatar);
            GameEvents.RaiseNotice("Motordan indin. (F) ile tekrar bin.", NoticeType.Info);
            return true;
        }

        public bool TryMount()
        {
            if (!OnFoot) return false;
            if (Vector3.Distance(avatar.transform.position, gm.player.transform.position) > 2.8f)
            {
                GameEvents.RaiseNotice("Motora yaklaş.", NoticeType.Info);
                return false;
            }
            if (gm.jobs.HandsJob != null)
            {
                GameEvents.RaiseNotice("Önce paketi sepete koy.", NoticeType.Bad);
                return false;
            }
            OnFoot = false;
            SetBoxOpen(false);
            avatar.gameObject.SetActive(false);
            gm.player.Park(false);
            gm.camRig.FollowScooter();
            return true;
        }

        public void SetBoxOpen(bool open)
        {
            if (BoxOpen == open) return;
            BoxOpen = open;
            if (open) AudioSynth.PlayUI(AudioSynth.Latch(), 0.35f, 0.1f);
        }

        /// <summary>Elindeki paketi göster/gizle (iş durumu değişince JobManager çağırır).</summary>
        public void RefreshCarry() => avatar.SetCarrying(gm.jobs.HandsJob != null);
    }
}
