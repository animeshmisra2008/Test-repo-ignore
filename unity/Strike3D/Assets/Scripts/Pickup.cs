using UnityEngine;
using UnityEngine.Rendering;

namespace Strike3D
{
    public enum PickupType { Health, Ammo }

    /// <summary>Floating health / ammo pickup with emissive model and light.</summary>
    public class Pickup : MonoBehaviour
    {
        public PickupType Type { get; private set; }

        Transform spinner;
        float phase;
        float baseSpinY = 0.9f;
        bool collected;
        Light beacon;

        public static Pickup Spawn(PickupType type, Vector3 worldPos, Transform parent)
        {
            var go = new GameObject(type == PickupType.Health ? "HealthPickup" : "AmmoPickup");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(worldPos.x, 0f, worldPos.z);
            var p = go.AddComponent<Pickup>();
            p.Type = type;
            p.phase = Random.value * Mathf.PI * 2f;
            p.Build();
            return p;
        }

        void Build()
        {
            Material glow = Type == PickupType.Health ? MaterialLibrary.HealthGlow : MaterialLibrary.AmmoGlow;
            Color c = Type == PickupType.Health ? new Color(0.25f, 1f, 0.5f) : new Color(0.25f, 0.8f, 1f);

            // Base pedestal and glowing ring.
            Part("Base", PrimitiveType.Cylinder, transform, new Vector3(0f, 0.03f, 0f), Vector3.zero, new Vector3(0.8f, 0.03f, 0.8f), MaterialLibrary.PickupFrame);
            Part("BaseRing", PrimitiveType.Cylinder, transform, new Vector3(0f, 0.062f, 0f), Vector3.zero, new Vector3(0.66f, 0.012f, 0.66f), glow);
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                Part("BaseClamp", PrimitiveType.Cube, transform,
                    new Vector3(Mathf.Cos(a) * 0.43f, 0.08f, Mathf.Sin(a) * 0.43f),
                    new Vector3(0f, -i * 90f - 45f, 0f), new Vector3(0.14f, 0.1f, 0.1f), MaterialLibrary.DarkMetal);
            }

            var sgo = new GameObject("Spinner");
            spinner = sgo.transform;
            spinner.SetParent(transform, false);
            spinner.localPosition = new Vector3(0f, baseSpinY, 0f);

            if (Type == PickupType.Health)
            {
                Part("Canister", PrimitiveType.Capsule, spinner, Vector3.zero, Vector3.zero, new Vector3(0.34f, 0.28f, 0.34f), MaterialLibrary.HealthBody);
                Part("TopCap", PrimitiveType.Cylinder, spinner, new Vector3(0f, 0.31f, 0f), Vector3.zero, new Vector3(0.2f, 0.04f, 0.2f), MaterialLibrary.PickupFrame);
                Part("BottomCap", PrimitiveType.Cylinder, spinner, new Vector3(0f, -0.31f, 0f), Vector3.zero, new Vector3(0.2f, 0.04f, 0.2f), MaterialLibrary.PickupFrame);
                Part("BandTop", PrimitiveType.Cylinder, spinner, new Vector3(0f, 0.13f, 0f), Vector3.zero, new Vector3(0.37f, 0.022f, 0.37f), glow);
                Part("BandBottom", PrimitiveType.Cylinder, spinner, new Vector3(0f, -0.13f, 0f), Vector3.zero, new Vector3(0.37f, 0.022f, 0.37f), glow);
                // Glowing medical cross on both faces.
                for (int s = -1; s <= 1; s += 2)
                {
                    float z = 0.175f * s;
                    Part("CrossH", PrimitiveType.Cube, spinner, new Vector3(0f, 0f, z), Vector3.zero, new Vector3(0.24f, 0.075f, 0.025f), glow);
                    Part("CrossV", PrimitiveType.Cube, spinner, new Vector3(0f, 0f, z), Vector3.zero, new Vector3(0.075f, 0.24f, 0.025f), glow);
                }
            }
            else
            {
                Part("CellBody", PrimitiveType.Cube, spinner, Vector3.zero, Vector3.zero, new Vector3(0.36f, 0.3f, 0.26f), MaterialLibrary.AmmoBody);
                Part("CellBandTop", PrimitiveType.Cube, spinner, new Vector3(0f, 0.145f, 0f), Vector3.zero, new Vector3(0.385f, 0.035f, 0.285f), glow);
                Part("CellBandBottom", PrimitiveType.Cube, spinner, new Vector3(0f, -0.145f, 0f), Vector3.zero, new Vector3(0.385f, 0.035f, 0.285f), glow);
                Part("CellBandL", PrimitiveType.Cube, spinner, new Vector3(-0.182f, 0f, 0f), Vector3.zero, new Vector3(0.03f, 0.25f, 0.18f), glow);
                Part("CellBandR", PrimitiveType.Cube, spinner, new Vector3(0.182f, 0f, 0f), Vector3.zero, new Vector3(0.03f, 0.25f, 0.18f), glow);
                Part("TerminalTop", PrimitiveType.Cylinder, spinner, new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(0.16f, 0.04f, 0.16f), MaterialLibrary.PickupFrame);
                for (int i = -1; i <= 1; i++)
                {
                    Part("CellBullet", PrimitiveType.Cylinder, spinner, new Vector3(i * 0.1f, 0.29f, 0f), Vector3.zero, new Vector3(0.07f, 0.08f, 0.07f), glow);
                    Part("CellBulletTip", PrimitiveType.Sphere, spinner, new Vector3(i * 0.1f, 0.375f, 0f), Vector3.zero, new Vector3(0.07f, 0.07f, 0.07f), MaterialLibrary.PickupCore);
                }
            }

            var lgo = new GameObject("PickupLight");
            lgo.transform.SetParent(transform, false);
            lgo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            beacon = lgo.AddComponent<Light>();
            beacon.type = LightType.Point;
            beacon.color = c;
            beacon.intensity = 1.5f;
            beacon.range = 3.4f;
            beacon.shadows = LightShadows.None;

            gameObject.layer = 0;
        }

        static Transform Part(string name, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 euler, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go.transform;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || collected) return;
            if (gm.State != GameState.Playing) return;

            if (spinner != null)
            {
                spinner.localPosition = new Vector3(0f, baseSpinY + Mathf.Sin(Time.time * 2.2f + phase) * 0.09f, 0f);
                spinner.localRotation = Quaternion.Euler(8f, Time.time * 75f + phase * Mathf.Rad2Deg, 0f);
            }
            if (beacon != null)
                beacon.intensity = 1.35f + Mathf.Sin(Time.time * 3f + phase) * 0.35f;

            var player = gm.Player;
            if (player == null || !player.Alive) return;
            Vector3 diff = player.transform.position - transform.position;
            diff.y = 0f;
            if (diff.sqrMagnitude > 1.3f * 1.3f) return;

            if (Type == PickupType.Health)
            {
                if (player.Health >= player.MaxHealth - 0.01f) return;
                int healed = player.Heal(25f);
                if (healed <= 0) return;
                Collect(gm, "+" + healed + " HEALTH");
            }
            else
            {
                if (player.Weapon == null || player.Weapon.AmmoAmount >= WeaponController.MaxAmmo - 0.5f) return;
                player.Weapon.AddAmmo(15f);
                Collect(gm, "+15 AMMO");
            }
        }

        void Collect(GameManager gm, string notice)
        {
            collected = true;
            Color c = Type == PickupType.Health ? new Color(0.25f, 1f, 0.5f) : new Color(0.25f, 0.8f, 1f);
            if (GameAudio.Instance != null)
                GameAudio.Instance.Play(Type == PickupType.Health ? Sfx.PickupHealth : Sfx.PickupAmmo, 0.85f, 1f, 0.03f);
            if (EffectsManager.Instance != null)
                EffectsManager.Instance.SpawnPickupBurst(transform.position + Vector3.up * 0.9f, c);
            gm.ShowNotice(notice, c, 1.4f);
            gm.RemovePickup(this);
            Destroy(gameObject);
        }
    }
}
