using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Strike3D
{
    /// <summary>First-person character controller, camera rig and damage handling.</summary>
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        public const float MaxHealthValue = 100f;
        public const float EyeHeight = 1.68f;
        public const float WalkSpeed = 7.25f;   // 3.02 cells/s
        public const float SprintSpeed = 9.1f;  // 3.79 cells/s
        public const float MouseSensitivity = 2.15f;

        public float Health { get; private set; } = MaxHealthValue;
        public float MaxHealth => MaxHealthValue;
        public bool IsDead => Health <= 0f;
        public bool Alive => !IsDead;
        public bool InputEnabled { get; set; } = true;
        public CharacterController Controller { get; private set; }
        public Transform CameraPivot { get; private set; }
        public Camera MainCamera { get; private set; }
        public Camera WeaponCamera { get; private set; }
        public WeaponController Weapon { get; private set; }
        public Transform CameraTransform => MainCamera != null ? MainCamera.transform : transform;
        public Vector3 AimPoint => transform.position + Vector3.up * 1.18f;
        public bool IsSprinting { get; private set; }
        public float CurrentSpeed { get; private set; }
        public float PlanarSpeed { get; private set; }
        public float Yaw => yaw;
        public float BobPhase => bobPhase;
        public Vector2 LookDelta { get; private set; }

        float yaw = 180f;
        float pitch;
        float verticalVelocity;
        float bobPhase;
        float bobAmount;
        float stepTimer;
        float deathTime;
        Vector2 moveInput;
        float strafeInput;

        // camera kick / shake
        float kickPitch, kickYaw;
        float shakeAmount, shakeTime, shakeDuration;
        Vector3 shakeOffset;

        public static PlayerController Create(Transform parent)
        {
            var go = new GameObject("Player");
            go.transform.SetParent(parent, false);
            go.layer = 11;
            return go.AddComponent<PlayerController>();
        }

        void Awake()
        {
            Instance = this;
            BuildRig();
            TeleportToStart();
        }

        void BuildRig()
        {
            Controller = gameObject.AddComponent<CharacterController>();
            Controller.radius = 0.38f;
            Controller.height = 1.8f;
            Controller.center = new Vector3(0f, 0.9f, 0f);
            Controller.stepOffset = 0.28f;
            Controller.slopeLimit = 46f;
            Controller.skinWidth = 0.035f;
            Controller.minMoveDistance = 0f;

            CameraPivot = new GameObject("Camera Pivot").transform;
            CameraPivot.SetParent(transform, false);
            CameraPivot.localPosition = new Vector3(0f, EyeHeight, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(CameraPivot, false);
            MainCamera = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            PostFxAndEnvironment.ConfigureCamera(MainCamera, false);
            MainCamera.cullingMask = ~((1 << 8) | (1 << 10) | (1 << 11));
            MainCamera.depth = 0;

            var weaponGo = new GameObject("Weapon Camera");
            weaponGo.transform.SetParent(camGo.transform, false);
            WeaponCamera = weaponGo.AddComponent<Camera>();
            PostFxAndEnvironment.ConfigureCamera(WeaponCamera, true);
            WeaponCamera.cullingMask = 1 << 8;
            WeaponCamera.depth = 1;
            WeaponCamera.allowHDR = true;

            var baseData = MainCamera.GetUniversalAdditionalCameraData();
            var weaponData = WeaponCamera.GetUniversalAdditionalCameraData();
            baseData.renderType = CameraRenderType.Base;
            weaponData.renderType = CameraRenderType.Overlay;
            if (!baseData.cameraStack.Contains(WeaponCamera))
                baseData.cameraStack.Add(WeaponCamera);

            Weapon = gameObject.AddComponent<WeaponController>();
            Weapon.Initialize(this, WeaponCamera.transform);
        }

        public void TeleportToStart()
        {
            Vector2Int start = MapData.StartCell;
            Vector3 pos = MapData.CellCenter(start.x, start.y, 0.06f);
            bool wasEnabled = Controller != null && Controller.enabled;
            if (wasEnabled) Controller.enabled = false;
            transform.position = pos;
            // The web original starts with yaw = -PI/2, facing north (-Z in Unity).
            yaw = 180f;
            pitch = 0f;
            kickPitch = kickYaw = 0f;
            verticalVelocity = 0f;
            deathTime = 0f;
            LookDelta = Vector2.zero;
            if (wasEnabled) Controller.enabled = true;
            if (CameraPivot != null)
            {
                CameraPivot.localPosition = new Vector3(0f, EyeHeight, 0f);
                CameraPivot.localRotation = Quaternion.identity;
            }
            if (MainCamera != null)
            {
                MainCamera.transform.localPosition = Vector3.zero;
                MainCamera.transform.localRotation = Quaternion.identity;
            }
            transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }

        public void ResetPlayer()
        {
            Health = MaxHealthValue;
            bobPhase = 0f;
            bobAmount = 0f;
            stepTimer = 0f;
            shakeTime = 0f;
            shakeAmount = 0f;
            deathTime = 0f;
            moveInput = Vector2.zero;
            strafeInput = 0f;
            LookDelta = Vector2.zero;
            PlanarSpeed = 0f;
            CurrentSpeed = 0f;
            IsSprinting = false;
            InputEnabled = true;
            TeleportToStart();
            if (Weapon != null) Weapon.ResetWeapon();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            bool playing = gm != null && gm.State == GameState.Playing && InputEnabled;
            if (!playing || IsDead)
            {
                moveInput = Vector2.zero;
                strafeInput = 0f;
                LookDelta = Vector2.zero;
                PlanarSpeed = 0f;
                CurrentSpeed = 0f;
                IsSprinting = false;
                bobAmount = Mathf.MoveTowards(bobAmount, 0f, Time.unscaledDeltaTime * 4f);
                if (IsDead)
                {
                    deathTime += Time.unscaledDeltaTime;
                    float k = Mathf.Clamp01(deathTime / 0.65f);
                    float e = k * k * (3f - 2f * k);
                    if (CameraPivot != null)
                    {
                        CameraPivot.localPosition = new Vector3(0.14f * e, Mathf.Lerp(EyeHeight, 0.42f, e), 0f);
                        CameraPivot.localRotation = Quaternion.Slerp(Quaternion.Euler(pitch, 0f, 0f), Quaternion.Euler(-18f, 16f, 24f), e);
                    }
                    if (MainCamera != null)
                    {
                        MainCamera.transform.localPosition = Vector3.zero;
                        MainCamera.transform.localRotation = Quaternion.identity;
                    }
                }
                else
                {
                    UpdateCameraBobAndShake(Time.unscaledDeltaTime);
                }
                return;
            }

            float dt = Time.deltaTime;

            // Look
            LookDelta = Vector2.zero;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                float mouseX = Input.GetAxisRaw("Mouse X") * MouseSensitivity;
                float mouseY = Input.GetAxisRaw("Mouse Y") * MouseSensitivity;
                yaw += mouseX;
                pitch = Mathf.Clamp(pitch - mouseY, -86f, 86f);
                LookDelta = new Vector2(mouseX, mouseY);
                if (Mathf.Abs(mouseX) > 0.0001f || Mathf.Abs(mouseY) > 0.0001f)
                    kickPitch = Mathf.Lerp(kickPitch, 0f, dt * 18f);
            }
            // Keyboard turning fallback, matching the original Q/E and arrows.
            float keyTurn = 0f;
            if (Input.GetKey(KeyCode.Q)) keyTurn -= 1f;
            if (Input.GetKey(KeyCode.E)) keyTurn += 1f;
            if (Mathf.Abs(keyTurn) > 0.001f) yaw += keyTurn * 105f * dt;
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            CameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            // Move
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            moveInput = new Vector2(h, v);
            if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();
            strafeInput = h;
            bool moving = moveInput.sqrMagnitude > 0.01f;
            bool wantsSprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            IsSprinting = wantsSprint && v > 0.1f && moving;
            float speed = IsSprinting ? SprintSpeed : WalkSpeed;
            CurrentSpeed = moving ? speed : 0f;

            Vector3 move = transform.forward * moveInput.y + transform.right * moveInput.x;
            if (Controller.isGrounded)
            {
                if (verticalVelocity < 0f) verticalVelocity = -2f;
            }
            else
            {
                verticalVelocity -= 22f * dt;
            }
            Controller.Move((move * speed + Vector3.up * verticalVelocity) * dt);
            Vector3 planarVel = Controller.velocity;
            planarVel.y = 0f;
            PlanarSpeed = planarVel.magnitude;

            // Head bob and footsteps
            if (Controller.isGrounded && moving)
            {
                float cadence = IsSprinting ? 13.5f : 10.4f;
                bobPhase += dt * cadence;
                bobAmount = Mathf.MoveTowards(bobAmount, 1f, dt * 7f);
                stepTimer -= dt * (IsSprinting ? 1.35f : 1f);
                if (stepTimer <= 0f)
                {
                    stepTimer = 0.43f;
                    if (GameAudio.Instance != null)
                        GameAudio.Instance.PlayAt(Sfx.Footstep, transform.position, IsSprinting ? 0.4f : 0.28f, 1f, 0.12f, 14f);
                }
            }
            else
            {
                bobAmount = Mathf.MoveTowards(bobAmount, 0f, dt * 6f);
                stepTimer = 0f;
            }

            UpdateCameraBobAndShake(dt);
        }

        void UpdateCameraBobAndShake(float dt)
        {
            float bobY = Mathf.Sin(bobPhase * 2f) * 0.032f * bobAmount;
            float bobX = Mathf.Cos(bobPhase) * 0.024f * bobAmount;
            if (CameraPivot != null)
            {
                CameraPivot.localPosition = new Vector3(bobX * 0.6f, EyeHeight + bobY, 0f);
            }

            // camera kick relaxes back to the aim point
            kickPitch = Mathf.Lerp(kickPitch, 0f, 1f - Mathf.Exp(-14f * dt));
            kickYaw = Mathf.Lerp(kickYaw, 0f, 1f - Mathf.Exp(-14f * dt));

            if (shakeTime > 0f)
            {
                shakeTime -= dt;
                float k = Mathf.Clamp01(shakeTime / Mathf.Max(0.01f, shakeDuration));
                float amp = shakeAmount * k;
                shakeOffset = new Vector3(
                    (Mathf.PerlinNoise(Time.unscaledTime * 37f, 1.3f) - 0.5f) * 2f * amp,
                    (Mathf.PerlinNoise(2.7f, Time.unscaledTime * 41f) - 0.5f) * 2f * amp,
                    0f);
            }
            else
            {
                shakeOffset = Vector3.zero;
            }

            if (MainCamera != null)
            {
                float roll = -strafeInput * 1.1f;
                float sx = (Mathf.PerlinNoise(Time.unscaledTime * 43f, 5.1f) - 0.5f) * 2f * shakeOffset.x * 8f;
                float sy = (Mathf.PerlinNoise(9.2f, Time.unscaledTime * 39f) - 0.5f) * 2f * shakeOffset.y * 8f;
                MainCamera.transform.localPosition = shakeOffset;
                MainCamera.transform.localRotation = Quaternion.Euler(kickPitch + sx, kickYaw + sy, roll + (Mathf.PerlinNoise(Time.unscaledTime * 31f, 7.7f) - 0.5f) * shakeOffset.x * 14f);
            }
        }

        public void AddRecoil(float pitchKick, float yawKick)
        {
            kickPitch -= pitchKick;
            kickYaw += yawKick;
        }

        public void AddCameraShake(float strength, float duration)
        {
            if (strength <= 0f) return;
            if (strength >= shakeAmount || shakeTime <= 0f)
            {
                shakeAmount = strength;
                shakeDuration = Mathf.Max(0.05f, duration);
                shakeTime = shakeDuration;
            }
        }

        public void ResetKick()
        {
            kickPitch = 0f;
            kickYaw = 0f;
        }

        public void TakeDamage(float amount, Vector3 sourcePosition)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing || IsDead) return;
            Health = Mathf.Max(0f, Health - amount);
            Vector3 toSource = (sourcePosition - transform.position);
            toSource.y = 0f;
            if (toSource.sqrMagnitude > 0.01f)
            {
                // small directional nudge for feedback
                kickYaw += Vector3.Dot(transform.right, toSource.normalized) * 2.2f;
                kickPitch += 1.8f;
            }
            if (GameAudio.Instance != null) GameAudio.Instance.Play(Sfx.Hurt, 0.85f, 1f, 0.05f);
            if (gm.Hud != null)
            {
                gm.Hud.FlashDamage(Mathf.Clamp01(amount / 26f) * 0.75f + 0.18f);
                gm.Hud.ShowDamageDirection(sourcePosition);
            }
            AddCameraShake(Mathf.Clamp(amount * 0.012f, 0.04f, 0.22f), 0.22f);
            if (Health <= 0f) gm.OnPlayerDied();
        }

        public int Heal(float amount)
        {
            float before = Health;
            Health = Mathf.Min(MaxHealthValue, Health + amount);
            return Mathf.RoundToInt(Health - before);
        }
    }
}
