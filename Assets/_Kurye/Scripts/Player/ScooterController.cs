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
        /// <summary>Nitro bitince azami hızın üstündeki fazlanın erime hızı (m/s²): 80→58 km/h ~5.5 sn.</summary>
        const float OverspeedDecel = 1.1f;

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
        /// <summary>Motor sağlamlığı (0-100).</summary>
        public float Health => Profile != null ? Profile.scooterHealth : 100f;
        public bool Broken => Health <= 0f;
        /// <summary>Motor çalışmıyor ve yakıt yok ya da arızalı: yavaşça itilir.</summary>
        public bool Pushing { get; private set; }

        Rigidbody rb;
        float speed;
        float lean, pitch;
        float stallTimer = 25f;
        float wheelAngle;
        float resetCooldown;
        float lastCrashSound = -10f, lastHorn = -10f;
        float bumpT = -1f, lastBump = -10f;
        const float BumpTime = 0.4f;
        /// <summary>Kasisten geçişte motor hasarı üst sınırı (yüzde).</summary>
        public const float MaxBumpDamage = 5f;
        EngineAudio engine;
        AudioSource sfx;
        Coroutine starter;
        /// <summary>Motor itilirken yanında yürüyen kurye (sürücü modeli gizlenir).</summary>
        PersonRig pusher;
        bool pusherShown;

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

            // görseller (park halinde yan sehpaya yaslanır; yokuşta burun eğime uyar)
            float k = Mathf.Clamp01(SpeedKmh / 50f);
            lean = Mathf.Lerp(lean, Parked ? 7f : -SteerInput * 16f * k, Time.deltaTime * 6f);
            var flat = transform.forward;
            flat.y = 0;
            flat.Normalize();
            var pos = transform.position;
            float slope = CityTerrain.Height(pos + flat * 0.6f) - CityTerrain.Height(pos - flat * 0.6f);
            pitch = Mathf.Lerp(pitch, -Mathf.Atan2(slope, 1.2f) * Mathf.Rad2Deg, Time.deltaTime * 8f);
            // kasis sarsıntısı: kısa bir zıplama ve burun kalkması
            float bump = 0f;
            if (bumpT >= 0f)
            {
                bumpT += Time.deltaTime;
                float u = bumpT / BumpTime;
                bump = u < 1f ? Mathf.Sin(u * Mathf.PI) * (1f - u * 0.5f) : 0f;
                if (u >= 1f) bumpT = -1f;
            }
            UpdatePusher();
            if (parts != null)
            {
                parts.model.localPosition = Vector3.up * (bump * 0.09f);
                parts.model.localRotation = Quaternion.Euler(pitch - bump * 4f, 0, lean);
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
            float h = Health;
            // hasarlı motorda marş uzun sürer
            yield return new WaitForSeconds(h < 10f ? 2.6f : h < 30f ? 1.3f : 0.8f);
            Cranking = false;
            var p = Profile;
            if (p != null && p.fuel <= 0f)
            {
                GameEvents.RaiseNotice("Motor çalışmıyor: yakıt yok! Motoru benzinliğe it.", NoticeType.Bad);
                yield break;
            }
            if (h <= 0f)
            {
                GameEvents.RaiseNotice("Motor arızalı, çalışmıyor! Motoru tamirciye it (haritada sarı anahtar simgesi).", NoticeType.Bad);
                yield break;
            }
            if (h < 10f && UnityEngine.Random.value < 0.35f)
            {
                GameEvents.RaiseNotice("Marş tutmadı... Motor çok hasarlı. Tekrar dene (Q).", NoticeType.Bad);
                yield break;
            }
            EngineOn = true;
            stallTimer = UnityEngine.Random.Range(15f, 35f);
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
            if (EngineOn && Broken)
            {
                StopEngine();
                GameEvents.RaiseNotice("Motor arızalandı ve durdu! Tamirciye itmen gerek.", NoticeType.Bad);
            }
            // çok hasarlı motor ara sıra stop eder
            if (EngineOn && Health < 10f)
            {
                stallTimer -= dt;
                if (stallTimer <= 0f)
                {
                    stallTimer = UnityEngine.Random.Range(18f, 40f);
                    StopEngine();
                    GameEvents.RaiseNotice("Motor stop etti! (Q) ile tekrar marşa bas.", NoticeType.Bad);
                }
            }
            // motor kapalıyken gaz yok; yakıt bittiyse veya motor arızalıysa yavaşça itebilirsin
            bool pushing = !EngineOn && (!hasFuel || Broken);
            Pushing = pushing;
            if (!EngineOn && !pushing) throttle = Mathf.Min(0f, throttle);

            // boost
            Boosting = EngineOn && inputEnabled && GameInput.Boost && throttle > 0.1f && boost > 1f;
            if (Boosting) boost = Mathf.Max(0, boost - 28f * dt);
            else boost = Mathf.Min(BoostCapacity, boost + 7f * dt);

            float needs = GameManager.I != null && GameManager.I.needs != null ? GameManager.I.needs.SpeedFactor : 1f;
            float max = MaxSpeedKmh / 3.6f * (Boosting ? 1.35f : 1f) * needs;
            if (pushing) max = 2.0f * needs;
            float accel = baseAccel * mods.accelMul * (Boosting ? 1.6f : 1f);

            if (brake)
                speed = Mathf.MoveTowards(speed, 0, brakeDecel * 1.3f * dt);
            else if (throttle > 0.05f)
            {
                if (speed < -0.2f) speed = Mathf.MoveTowards(speed, 0, brakeDecel * dt);
                else
                {
                    float headroom = Mathf.Clamp01(1f - speed / Mathf.Max(0.1f, max));
                    // nitro bitince hız azami hıza yavaş yavaş iner (~4 km/h her saniye), birden düşmez
                    speed = speed > max ? Mathf.MoveTowards(speed, max, OverspeedDecel * dt)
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
            // sert çarpma X/Z kilidini aşıp motoru yatırabiliyor; her adımda sadece yön açısını koruyup dik tut
            var flatFwd = rb.rotation * Vector3.forward;
            flatFwd.y = 0;
            float yaw = flatFwd.sqrMagnitude > 1e-4f ? Mathf.Atan2(flatFwd.x, flatFwd.z) * Mathf.Rad2Deg : rb.rotation.eulerAngles.y;
            rb.MoveRotation(Quaternion.Euler(0, yaw + yawRate * dt, 0));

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

            // haritadan düşerse veya tepede zeminin altına kaçarsa geri al
            var tp = transform.position;
            if (tp.y < -5f || tp.y < CityTerrain.Height(tp) - 1.2f) ResetToRoad();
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
                // neye çarpıldığı oyun kaydına (Player.log) yazılır: görünmez engel bildirimlerini bulmak için
                var hitT = c.collider.transform;
                Debug.Log($"[Carpma] {hitT.name} / {(hitT.parent != null ? hitT.parent.name : "-")} katman {LayerMask.LayerToName(c.collider.gameObject.layer)} konum {transform.position} darbe {impact:0.0}");
                // motor hasarı: hızlı çarpma daha çok yıpratır (36 km/h ~ %16)
                var p = Profile;
                if (p != null)
                {
                    float before = p.scooterHealth;
                    p.scooterHealth = Mathf.Max(0f, p.scooterHealth - (impact - 2.5f) * 2.2f);
                    if ((before > 30f && p.scooterHealth <= 30f) || (before > 10f && p.scooterHealth <= 10f) || (before > 0f && p.scooterHealth <= 0f)
                        || impact > 9f)
                        GameEvents.RaiseNotice(p.scooterHealth <= 0f ? "Motor kullanılamaz hale geldi! Tamirciye itmen gerek."
                            : p.scooterHealth <= 10f ? $"Motor ağır hasarlı: %{Mathf.CeilToInt(p.scooterHealth)}. Stop edebilir, tamirciye git!"
                            : $"Motor hasar aldı: %{Mathf.CeilToInt(p.scooterHealth)}", NoticeType.Bad);
                    GameEvents.RaiseStatsChanged();
                }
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

        /// <summary>
        /// Kasis: duvar gibi çarpışma yok (tetik bölgesi). Yavaş geçişte sadece hafif sarsıntı; hızlı geçişte
        /// hız biraz düşer ve motor en fazla %5 hasar alır (eskiden yan yüzüne çarpıp %20-30 gidiyordu).
        /// </summary>
        void OnTriggerEnter(Collider other)
        {
            if (Parked || other.GetComponent<SpeedBump>() == null) return;
            if (Time.time - lastBump < 0.6f) return;
            lastBump = Time.time;
            float kmh = SpeedKmh;
            if (kmh < 4f) return;
            bumpT = 0f;
            sfx.PlayOneShot(AudioSynth.Crash(), Mathf.Lerp(0.08f, 0.3f, Mathf.Clamp01(kmh / 60f)));
            if (kmh <= 25f) return;
            speed *= 0.8f;
            float dmg = Mathf.Min(MaxBumpDamage, (kmh - 25f) / 5f);
            var p = Profile;
            if (p == null || dmg < 0.5f) return;
            p.scooterHealth = Mathf.Max(0f, p.scooterHealth - dmg);
            GameEvents.RaiseNotice($"Kasise hızlı girdin! Motor -%{Mathf.CeilToInt(dmg)} (okul önünde yavaşla)", NoticeType.Bad);
            GameEvents.RaiseStatsChanged();
        }

        /// <summary>İtme sırasında sürücü motordan iner ve gidonu tutup yanında yürür.</summary>
        void UpdatePusher()
        {
            bool show = Pushing && !Parked && inputEnabled;
            if (show && pusher == null)
            {
                pusher = Builders.Courier(transform, Layers.Player, out var pkg);
                pkg.gameObject.SetActive(false);
                pusher.pushing = true;
                pusher.transform.localPosition = new Vector3(-0.85f, 0f, 0.05f);
                pusher.transform.localRotation = Quaternion.Euler(0, 10f, 0);
            }
            if (show != pusherShown)
            {
                pusherShown = show;
                if (pusher != null) pusher.gameObject.SetActive(show);
                if (!Parked) parts?.SetRiderVisible(!show);
            }
            if (!show || pusher == null) return;
            float v = Mathf.Abs(speed);
            if (v > 0.2f) pusher.Walk(v / 1.4f, Time.deltaTime);
            else pusher.Idle(Time.deltaTime);
        }

        public void Teleport(Vector3 pos, float yaw)
        {
            pos.y = Mathf.Max(pos.y, CityTerrain.Height(pos) + 0.2f);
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
            var router = gm.city.roads.Router;
            var ep = router.Locate(transform.position, transform.forward);
            var p = router.PointOf(ep);
            var d = router.DirOf(ep);
            if (Vector3.Dot(d, transform.forward) < 0) d = -d;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            var right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            float lane = Mathf.Min(RoadGraph.LaneOffset, gm.city.roads.Edge(ep.edge).width / 2 - 1f);
            Teleport(p + right * lane + Vector3.up * 0.2f, yaw);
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
