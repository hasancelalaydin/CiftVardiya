using System;
using System.Collections;
using UnityEngine;

namespace Kurye
{
    /// <summary>
    /// Arcade motor sürüşü. Rigidbody yatıp devrilmez (X/Z dönüşü kilitli); hız doğrudan kontrol edilir,
    /// çarpışmalar hızı keser ve paket hasarı için olay yayınlar.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ScooterController : MonoBehaviour
    {
        [Header("Sürüş")]
        public float baseMaxSpeedKmh = 58f;
        public float baseAccel = 6f;
        public float brakeDecel = 16f;
        public float coastDecel = 2.4f;
        public float reverseMaxKmh = 14f;
        public float baseTurnRate = 110f;

        [Header("Boost / Yakıt")]
        public float boost = 100f;
        public float fuelPerKm = 0.25f;

        public ScooterParts parts;
        public bool inputEnabled = true;
        public event Action<float> Crashed;

        public float Speed => speed;
        public float SpeedKmh => Mathf.Abs(speed) * 3.6f;
        public float MaxSpeedKmh => baseMaxSpeedKmh * Mods.speedMul;
        public float BoostCapacity => 100f * Mods.boostCapMul;
        public bool Boosting { get; private set; }
        public float SteerInput { get; private set; }
        /// <summary>Motora binince kapalıdır; Q (marş) ile çalışır.</summary>
        public bool EngineOn { get; private set; }
        public bool Cranking { get; private set; }
        public bool Parked { get; private set; }

        Rigidbody rb;
        float speed;
        float lean;
        float wheelAngle;
        float resetCooldown;
        float lastCrashSound = -10f, lastHorn = -10f;
        EngineAudio engine;
        AudioSource sfx;
        Coroutine starter;

        Modifiers Mods => GameManager.I != null ? GameManager.I.mods : DefaultMods;
        static readonly Modifiers DefaultMods = new Modifiers();
        PlayerProfile Profile => GameManager.I != null ? GameManager.I.profile : null;

        public static ScooterController Create(Transform parent, Vector3 pos, float yaw)
        {
            var go = new GameObject("Oyuncu_Motor");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.layer = Layers.Player;

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 140f;
            rb.linearDamping = 0f;
            rb.angularDamping = 6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            var col = go.AddComponent<CapsuleCollider>();
            col.direction = 2;
            col.radius = 0.32f;
            col.height = 1.9f;
            col.center = new Vector3(0, 0.32f, 0); // alt yüzey tam y=0'da, tekerlekler yere değsin
            col.material = new PhysicsMaterial("Kaygan")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounciness = 0f,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            var upper = go.AddComponent<BoxCollider>();
            upper.center = new Vector3(0, 1.25f, -0.2f);
            upper.size = new Vector3(0.6f, 0.9f, 0.9f);
            upper.material = col.material;

            var s = go.AddComponent<ScooterController>();
            s.parts = Builders.Scooter(go.transform, Layers.Player);
            return s;
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            engine = EngineAudio.Create(transform);
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.spatialBlend = 0f;
            sfx.dopplerLevel = 0f;
            sfx.playOnAwake = false;
        }

        void Update()
        {
            if (inputEnabled && GameInput.HornPressed && Time.time - lastHorn > 0.35f)
            {
                lastHorn = Time.time;
                sfx.PlayOneShot(AudioSynth.Horn(), 0.45f);
            }
            resetCooldown -= Time.deltaTime;
            if (inputEnabled && GameInput.ResetPressed && resetCooldown <= 0) ResetToRoad();

            // görseller (park halinde yan sehpaya yaslanır)
            float k = Mathf.Clamp01(SpeedKmh / 50f);
            lean = Mathf.Lerp(lean, Parked ? 7f : -SteerInput * 16f * k, Time.deltaTime * 6f);
            if (parts != null)
            {
                parts.model.localRotation = Quaternion.Euler(0, 0, lean);
                wheelAngle += speed / 0.27f * Mathf.Rad2Deg * Time.deltaTime;
                parts.wheelRear.localRotation = Quaternion.Euler(wheelAngle, 0, 0);
                parts.wheelFront.localRotation = Quaternion.Euler(0, SteerInput * 18f * (1 - k * 0.6f), 0) * Quaternion.Euler(wheelAngle, 0, 0);
                if (parts.dash != null) parts.dash.text = EngineOn ? Mathf.RoundToInt(SpeedKmh).ToString() : Cranking ? "..." : "--";
            }
            engine.rpm = Mathf.Clamp01(SpeedKmh / (MaxSpeedKmh * 1.35f)) * 0.85f + (Boosting ? 0.15f : 0f);
            engine.throttle = inputEnabled && EngineOn ? Mathf.Abs(GameInput.Throttle) : 0f;
            engine.boosting = Boosting;
            engine.running = EngineOn;
            engine.cranking = Cranking;
        }

        /// <summary>Marşa bas: kısa marş sesi, sonra motor çalışır. Yakıt yoksa çalışmaz.</summary>
        public void PressStarter()
        {
            if (EngineOn || Cranking || !inputEnabled) return;
            if (starter != null) StopCoroutine(starter);
            starter = StartCoroutine(StarterRoutine());
        }

        System.Collections.IEnumerator StarterRoutine()
        {
            Cranking = true;
            yield return new WaitForSeconds(0.8f);
            Cranking = false;
            var p = Profile;
            if (p != null && p.fuel <= 0f)
            {
                GameEvents.RaiseNotice("Motor çalışmıyor: yakıt yok! Motoru benzinliğe it.", NoticeType.Bad);
                yield break;
            }
            EngineOn = true;
            engine.Blip();
        }

        public void StopEngine()
        {
            if (starter != null) StopCoroutine(starter);
            Cranking = false;
            EngineOn = false;
        }

        /// <summary>Test ve kayıt yükleme için: marşsız çalıştır.</summary>
        public void StartEngineInstant()
        {
            Cranking = false;
            EngineOn = true;
        }

        /// <summary>Motordan inince park et (kontak kapanır), binince kontrol geri gelir.</summary>
        public void Park(bool on)
        {
            Parked = on;
            inputEnabled = !on;
            if (on)
            {
                StopEngine();
                speed = 0;
            }
            parts?.SetRiderVisible(!on);
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            float throttle = inputEnabled ? GameInput.Throttle : 0f;
            float steer = inputEnabled ? GameInput.Steer : 0f;
            bool brake = inputEnabled && GameInput.Brake;
            SteerInput = Mathf.MoveTowards(SteerInput, steer, dt * 5f);

            var mods = Mods;
            var profile = Profile;
            bool hasFuel = profile == null || profile.fuel > 0f;
            if (EngineOn && !hasFuel)
            {
                StopEngine();
                GameEvents.RaiseNotice("Yakıt bitti, motor stop etti! Motoru benzinliğe it.", NoticeType.Bad);
            }
            // motor kapalıyken gaz yok; yakıt bittiyse yavaşça itebilirsin
            bool pushing = !EngineOn && !hasFuel;
            if (!EngineOn && !pushing) throttle = Mathf.Min(0f, throttle);

            // boost
            Boosting = EngineOn && inputEnabled && GameInput.Boost && throttle > 0.1f && boost > 1f;
            if (Boosting) boost = Mathf.Max(0, boost - 28f * dt);
            else boost = Mathf.Min(BoostCapacity, boost + 7f * dt);

            float max = MaxSpeedKmh / 3.6f * (Boosting ? 1.35f : 1f);
            if (pushing) max = 1.8f;
            float accel = baseAccel * mods.accelMul * (Boosting ? 1.6f : 1f);

            if (brake)
                speed = Mathf.MoveTowards(speed, 0, brakeDecel * 1.3f * dt);
            else if (throttle > 0.05f)
            {
                if (speed < -0.2f) speed = Mathf.MoveTowards(speed, 0, brakeDecel * dt);
                else
                {
                    float headroom = Mathf.Clamp01(1f - speed / Mathf.Max(0.1f, max));
                    speed = speed > max ? Mathf.MoveTowards(speed, max, coastDecel * 2f * dt)
                                        : speed + accel * throttle * (0.35f + 0.65f * headroom) * dt;
                }
            }
            else if (throttle < -0.05f)
            {
                if (speed > 0.3f) speed = Mathf.MoveTowards(speed, 0, brakeDecel * dt);
                else if (EngineOn || pushing) speed = Mathf.MoveTowards(speed, -reverseMaxKmh / 3.6f * (pushing ? 0.3f : 1f), accel * 0.5f * dt);
                else speed = Mathf.MoveTowards(speed, 0, coastDecel * dt);
            }
            else speed = Mathf.MoveTowards(speed, 0, coastDecel * dt);

            // dönüş: yavaşken keskin, hızlıyken geniş
            float v = Mathf.Abs(speed);
            float low = Mathf.Clamp01(v / 3f);
            float high = Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(v / 20f));
            float yawRate = SteerInput * baseTurnRate * mods.handlingMul * low * high * Mathf.Sign(speed == 0 ? 1 : speed);
            rb.MoveRotation(rb.rotation * Quaternion.Euler(0, yawRate * dt, 0));

            var vel = transform.forward * speed;
            vel.y = rb.linearVelocity.y;
            rb.linearVelocity = vel;
            rb.angularVelocity = Vector3.zero;

            // yakıt
            if (profile != null && hasFuel && EngineOn)
            {
                float km = v * dt / 1000f;
                profile.fuel = Mathf.Max(0, profile.fuel - km * fuelPerKm * mods.fuelUseMul * (Boosting ? 1.7f : 1f));
            }

            // haritadan düşerse geri al
            if (transform.position.y < -5f) ResetToRoad();
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.contactCount == 0) return;
            var n = c.GetContact(0).normal;
            if (n.y > 0.6f) return; // zemin
            n.y = 0;
            n.Normalize();
            float impact = Mathf.Abs(Vector3.Dot(c.relativeVelocity, n));
            if (impact > 2.5f)
            {
                speed *= 0.3f;
                Crashed?.Invoke(impact);
                // duvara sürtünürken art arda çarpma sesi çalmasın
                if (Time.time - lastCrashSound > 0.45f)
                {
                    lastCrashSound = Time.time;
                    sfx.PlayOneShot(AudioSynth.Crash(), Mathf.Lerp(0.25f, 0.6f, Mathf.Clamp01(impact / 12f)));
                }
            }
        }

        void OnCollisionStay(Collision c)
        {
            for (int i = 0; i < c.contactCount; i++)
            {
                var n = c.GetContact(i).normal;
                if (n.y > 0.6f) continue;
                n.y = 0;
                // duvara doğru itiyorsa hızı sıfırla (duvara tırmanma / titreme olmasın)
                if (Vector3.Dot(transform.forward * Mathf.Sign(speed), n.normalized) < -0.55f)
                    speed = Mathf.MoveTowards(speed, 0, 40f * Time.fixedDeltaTime);
            }
        }

        public void Teleport(Vector3 pos, float yaw)
        {
            rb.position = pos;
            rb.rotation = Quaternion.Euler(0, yaw, 0);
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            rb.linearVelocity = Vector3.zero;
            speed = 0;
        }

        public void Stop() => speed = 0;

        /// <summary>Takılınca/devrilince en yakın cadde şeridine koyar (R tuşu).</summary>
        public void ResetToRoad()
        {
            resetCooldown = 2f;
            var gm = GameManager.I;
            if (gm == null || gm.city == null) return;
            var p = gm.city.roads.NearestRoadPoint(transform.position);
            var fwd = transform.forward;
            float yaw = Mathf.Abs(fwd.x) > Mathf.Abs(fwd.z) ? (fwd.x > 0 ? 90 : -90) : (fwd.z > 0 ? 0 : 180);
            var right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            Teleport(p + right * RoadGraph.LaneOffset + Vector3.up * 0.2f, yaw);
            GameEvents.RaiseNotice("Motor yola alındı.");
        }

        public void SetPackageVisible(bool on)
        {
            if (parts?.packageVisual != null) parts.packageVisual.gameObject.SetActive(on);
        }

        public void SetHeadlight(float night)
        {
            // ters kare sönüm: ~10 m ilerideki yolu aydınlatmak için; kontak kapalıyken far sönük
            if (parts?.headlight != null) parts.headlight.intensity = EngineOn ? 110f * night : 0f;
        }
    }
}
