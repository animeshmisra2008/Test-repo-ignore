using UnityEngine;
using UnityEngine.Rendering;

namespace Strike3D
{
    /// <summary>
    /// Hitscan pulse rifle rendered on a dedicated overlay camera so it never clips
    /// into walls. Handles firing, ammo regeneration, recoil, sway and hit detection.
    /// </summary>
    public class WeaponController : MonoBehaviour
    {
        public const int Layer = 8;
        public const int MaxAmmo = 40;
        public const float Damage = 40f;
        public const float FireInterval = 0.155f;
        public const float RegenRate = 7f;
        public const float RegenDelay = 0.55f;

        public int Ammo => Mathf.FloorToInt(ammo + 0.0001f);
        public float AmmoAmount => ammo;
        public float AmmoFraction => Mathf.Clamp01(ammo / MaxAmmo);
        public bool IsRegenerating => ammo < MaxAmmo && Time.time - lastShotTime > RegenDelay;
        public float KickAmount => Mathf.Clamp01(kick / 1.15f);

        PlayerController player;
        Transform viewParent;
        Transform viewModel;
        Transform muzzle;
        readonly Vector3 basePos = new Vector3(0.235f, -0.215f, 0.43f);

        float ammo = MaxAmmo;
        float lastShotTime = -10f;
        float cooldown;
        float kick;
        Vector2 sway;
        float bobBlend;

        public void Init(PlayerController owner, Camera overlayCamera)
        {
            Initialize(owner, overlayCamera != null ? overlayCamera.transform : null);
        }

        public void Initialize(PlayerController owner, Transform overlayCameraTransform)
        {
            player = owner;
            viewParent = overlayCameraTransform;
            BuildViewModel();
            ResetWeapon();
        }

        public void AddAmmo(float amount)
        {
            ammo = Mathf.Clamp(ammo + amount, 0f, MaxAmmo);
        }

        public void ResetWeapon()
        {
            ammo = MaxAmmo;
            lastShotTime = -10f;
            cooldown = 0.35f;
            kick = 0f;
            sway = Vector2.zero;
            bobBlend = 0f;
            if (viewModel != null)
            {
                viewModel.localPosition = basePos;
                viewModel.localRotation = Quaternion.identity;
            }
        }

        void BuildViewModel()
        {
            var rootGo = new GameObject("ViewModel");
            viewModel = rootGo.transform;
            viewModel.SetParent(viewParent, false);
            viewModel.localPosition = basePos;
            viewModel.localRotation = Quaternion.identity;

            // Receiver group
            Part("Receiver", viewModel, new Vector3(0f, 0f, 0.05f), new Vector3(0.085f, 0.1f, 0.42f), MaterialLibrary.WeaponBody, Vector3.zero);
            Part("UpperShroud", viewModel, new Vector3(0f, 0.058f, 0.125f), new Vector3(0.07f, 0.045f, 0.3f), MaterialLibrary.WeaponSteel, Vector3.zero);
            Part("Stock", viewModel, new Vector3(0f, -0.018f, -0.225f), new Vector3(0.062f, 0.095f, 0.22f), MaterialLibrary.WeaponPolymer, Vector3.zero);
            Part("StockPad", viewModel, new Vector3(0f, -0.025f, -0.345f), new Vector3(0.075f, 0.125f, 0.04f), MaterialLibrary.WeaponPolymer, Vector3.zero);
            Part("CheekRest", viewModel, new Vector3(0f, 0.045f, -0.18f), new Vector3(0.06f, 0.04f, 0.17f), MaterialLibrary.WeaponBody, Vector3.zero);

            // Barrel and muzzle
            PartCylinder("Barrel", viewModel, new Vector3(0f, 0.014f, 0.36f), new Vector3(0.03f, 0.22f, 0.03f), MaterialLibrary.WeaponSteel, new Vector3(90f, 0f, 0f));
            PartCylinder("MuzzleBrake", viewModel, new Vector3(0f, 0.014f, 0.575f), new Vector3(0.047f, 0.05f, 0.047f), MaterialLibrary.WeaponPolymer, new Vector3(90f, 0f, 0f));
            PartCylinder("MuzzleRing", viewModel, new Vector3(0f, 0.014f, 0.603f), new Vector3(0.031f, 0.012f, 0.031f), MaterialLibrary.WeaponGlow, new Vector3(90f, 0f, 0f));

            // Handguard with rails and heat vents
            Part("Handguard", viewModel, new Vector3(0f, 0f, 0.27f), new Vector3(0.074f, 0.076f, 0.22f), MaterialLibrary.WeaponBody, Vector3.zero);
            Part("TopRail", viewModel, new Vector3(0f, 0.063f, 0.22f), new Vector3(0.04f, 0.02f, 0.36f), MaterialLibrary.WeaponSteel, Vector3.zero);
            Part("VentL", viewModel, new Vector3(-0.0385f, 0.004f, 0.28f), new Vector3(0.008f, 0.02f, 0.14f), MaterialLibrary.WeaponGlow, Vector3.zero);
            Part("VentR", viewModel, new Vector3(0.0385f, 0.004f, 0.28f), new Vector3(0.008f, 0.02f, 0.14f), MaterialLibrary.WeaponGlow, Vector3.zero);
            PartCylinder("ForeGrip", viewModel, new Vector3(0f, -0.065f, 0.3f), new Vector3(0.026f, 0.065f, 0.026f), MaterialLibrary.WeaponPolymer, new Vector3(12f, 0f, 0f));

            // Magazine and grip
            Part("Magazine", viewModel, new Vector3(0f, -0.118f, 0.025f), new Vector3(0.054f, 0.185f, 0.085f), MaterialLibrary.WeaponPolymer, new Vector3(16f, 0f, 0f));
            Part("MagBand", viewModel, new Vector3(0f, -0.155f, 0.052f), new Vector3(0.058f, 0.02f, 0.092f), MaterialLibrary.WeaponGlow, new Vector3(16f, 0f, 0f));
            Part("Grip", viewModel, new Vector3(0f, -0.1f, -0.12f), new Vector3(0.05f, 0.145f, 0.062f), MaterialLibrary.WeaponPolymer, new Vector3(20f, 0f, 0f));
            Part("TriggerGuard", viewModel, new Vector3(0f, -0.06f, -0.045f), new Vector3(0.022f, 0.012f, 0.105f), MaterialLibrary.WeaponSteel, Vector3.zero);
            Part("Trigger", viewModel, new Vector3(0f, -0.048f, -0.055f), new Vector3(0.012f, 0.03f, 0.012f), MaterialLibrary.WeaponSteel, new Vector3(18f, 0f, 0f));

            // Holographic sight
            Part("SightBase", viewModel, new Vector3(0f, 0.089f, 0.015f), new Vector3(0.058f, 0.022f, 0.11f), MaterialLibrary.WeaponPolymer, Vector3.zero);
            Part("SightPostL", viewModel, new Vector3(-0.026f, 0.122f, 0.015f), new Vector3(0.008f, 0.052f, 0.036f), MaterialLibrary.WeaponPolymer, Vector3.zero);
            Part("SightPostR", viewModel, new Vector3(0.026f, 0.122f, 0.015f), new Vector3(0.008f, 0.052f, 0.036f), MaterialLibrary.WeaponPolymer, Vector3.zero);
            Part("SightTop", viewModel, new Vector3(0f, 0.148f, 0.015f), new Vector3(0.06f, 0.008f, 0.036f), MaterialLibrary.WeaponPolymer, Vector3.zero);
            Part("SightDot", viewModel, new Vector3(0f, 0.125f, 0.035f), new Vector3(0.007f, 0.007f, 0.006f), MaterialLibrary.WeaponSight, Vector3.zero);
            Part("SightGlow", viewModel, new Vector3(0f, 0.119f, -0.028f), new Vector3(0.03f, 0.008f, 0.012f), MaterialLibrary.WeaponSight, Vector3.zero);

            // Glowing energy cell on the left side of the receiver
            Part("CellHousing", viewModel, new Vector3(-0.046f, 0.012f, 0.04f), new Vector3(0.012f, 0.052f, 0.15f), MaterialLibrary.WeaponPolymer, Vector3.zero);
            Part("CellGlow", viewModel, new Vector3(-0.053f, 0.012f, 0.04f), new Vector3(0.006f, 0.03f, 0.11f), MaterialLibrary.WeaponGlow, Vector3.zero);

            // Small details to break up the silhouette
            Part("EjectionPort", viewModel, new Vector3(0.0435f, 0.03f, 0.03f), new Vector3(0.006f, 0.032f, 0.085f), MaterialLibrary.BlackMetal, Vector3.zero);
            Part("BackupSight", viewModel, new Vector3(0f, 0.072f, -0.13f), new Vector3(0.032f, 0.022f, 0.024f), MaterialLibrary.WeaponSteel, Vector3.zero);

            var muzzleGo = new GameObject("Muzzle");
            muzzleGo.transform.SetParent(viewModel, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0.014f, 0.615f);
            muzzle = muzzleGo.transform;

            SetLayerRecursive(rootGo, Layer);
        }

        static GameObject Part(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Vector3 localEuler)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        static GameObject PartCylinder(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Vector3 localEuler)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            bool playing = gm.State == GameState.Playing && player != null && player.InputEnabled && player.Alive;
            float dt = Time.deltaTime;

            if (playing)
            {
                if (ammo < MaxAmmo && Time.time - lastShotTime > RegenDelay)
                    ammo = Mathf.Min(MaxAmmo, ammo + RegenRate * dt);
                if (cooldown > 0f) cooldown -= dt;

                // Do not fire with the click that just captured the mouse.
                bool wantFire = Cursor.lockState == CursorLockMode.Locked && gm.CursorLockedFrame != Time.frameCount &&
                                (Input.GetMouseButton(0) || Input.GetKey(KeyCode.Space));
                if (wantFire && cooldown <= 0f)
                {
                    if (ammo >= 1f) Fire(gm);
                    else
                    {
                        cooldown = 0.25f;
                        if (GameAudio.Instance != null) GameAudio.Instance.Play(Sfx.Empty, 0.8f, 1f, 0.02f);
                    }
                }
            }

            UpdateVisuals(dt, playing);
        }

        void Fire(GameManager gm)
        {
            cooldown = FireInterval;
            ammo -= 1f;
            lastShotTime = Time.time;
            kick = Mathf.Min(1.15f, kick + 0.9f);

            if (GameAudio.Instance != null) GameAudio.Instance.Play(Sfx.Shoot, 0.72f, 1f, 0.05f);
            player.AddRecoil(0.62f, Random.Range(-0.22f, 0.22f));

            Transform cam = player.CameraTransform;
            Vector3 origin = cam.position;
            Vector3 dir = cam.forward;
            Vector3 end = origin + dir * 65f;

            if (EffectsManager.Instance != null)
                EffectsManager.Instance.SpawnMuzzleFlash(muzzle, new Color(1f, 0.62f, 0.24f, 1f), 1f);

            // Everything except weapon, minimap and player layers (world + enemies).
            int mask = ~((1 << 8) | (1 << 10) | (1 << 11));
            if (Physics.Raycast(origin, dir, out RaycastHit hit, 65f, mask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                Enemy enemy = hit.collider.GetComponentInParent<Enemy>();
                if (enemy != null && enemy.Alive)
                {
                    bool killed = enemy.TakeDamage(Damage, dir, hit.point);
                    gm.NotifyEnemyHit(killed);
                    if (!killed && GameAudio.Instance != null)
                        GameAudio.Instance.Play(Sfx.Hit, 0.55f, 1f, 0.07f);
                    if (EffectsManager.Instance != null)
                    {
                        Color fx = enemy.GlowColor;
                        EffectsManager.Instance.SpawnImpact(hit.point, hit.normal, fx, 1f, false, true);
                    }
                }
                else if (EffectsManager.Instance != null)
                {
                    EffectsManager.Instance.SpawnImpact(hit.point, hit.normal, new Color(1f, 0.78f, 0.42f, 1f), 1f, true, false);
                }
            }

            if (EffectsManager.Instance != null)
            {
                Vector3 start = muzzle != null ? muzzle.position : origin + dir * 0.6f;
                EffectsManager.Instance.SpawnTracer(start, end, new Color(1f, 0.68f, 0.28f, 0.95f), 0.035f, 0.07f);
            }
        }

        void UpdateVisuals(float dt, bool playing)
        {
            if (viewModel == null) return;
            if (!playing)
            {
                sway = Vector2.Lerp(sway, Vector2.zero, 1f - Mathf.Exp(-8f * dt));
                kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-12f * dt));
                bobBlend = Mathf.MoveTowards(bobBlend, 0f, dt * 5f);
            }
            else
            {
                kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-15f * dt));
                Vector2 target = new Vector2(
                    Mathf.Clamp(-player.LookDelta.x * 0.0012f, -0.025f, 0.025f),
                    Mathf.Clamp(-player.LookDelta.y * 0.0012f, -0.025f, 0.025f));
                // LookDelta is per-frame; apply directly to sway and let it relax quickly.
                sway = Vector2.Lerp(sway, target, 0.35f);
                sway = Vector2.Lerp(sway, Vector2.zero, 1f - Mathf.Exp(-6f * dt));
                float targetBob = player.PlanarSpeed > 0.6f ? Mathf.Clamp01(player.PlanarSpeed / (3.05f * MapData.Cell)) : 0f;
                bobBlend = Mathf.MoveTowards(bobBlend, targetBob, dt * 6f);
            }

            if (player != null)
            {
                float sprinting = Mathf.Clamp01((player.PlanarSpeed - 7.32f) / 1.8f);
                float bobScale = 1f + sprinting * 0.8f;
                float bx = Mathf.Cos(player.BobPhase) * 0.0085f * bobBlend * bobScale;
                float by = Mathf.Abs(Mathf.Sin(player.BobPhase)) * 0.0075f * bobBlend * bobScale;
                float breathing = Mathf.Sin(Time.unscaledTime * 1.5f) * 0.0022f;

                Vector3 pos = basePos + new Vector3(bx + sway.x, by + sway.y + breathing, -kick * 0.062f);
                Quaternion rot = Quaternion.Euler(-kick * 5.2f + sway.y * 90f, sway.x * 130f, -sway.x * 110f + bx * 60f);
                viewModel.localPosition = pos;
                viewModel.localRotation = rot;
            }
        }
    }
}
