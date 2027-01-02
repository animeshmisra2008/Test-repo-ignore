using System.Collections.Generic;
using UnityEngine;

namespace Strike3D
{
    public enum EnemyKind { Grunt, Brute }

    /// <summary>
    /// Procedurally modelled combat robot. Grunts are fast orange-accented bipeds;
    /// brutes are slow magenta-accented heavy units with layered armour and a core.
    /// Movement follows the shared flow field with local avoidance and line-of-sight
    /// pursuit, matching the wave-based combat of the web original.
    /// </summary>
    public class Enemy : MonoBehaviour
    {
        public const int Layer = 9;

        public EnemyKind Kind { get; private set; }
        public bool IsDead { get; private set; }
        public bool Alive => !IsDead;
        public float Health { get; private set; }
        public float MaxHealth { get; private set; }
        public int ScoreValue { get; private set; }
        public Color GlowColor { get; private set; }
        public float RadiusCells { get; private set; }
        public float BodyHeight { get; private set; }

        bool isBrute;
        float speedWorld;
        float meleeDamage;
        float meleeRangeWorld;
        float meleeCooldown;
        float rangedMinWorld;
        float rangedMaxWorld;
        float attackCd;
        float spawnT;
        float hurtT;
        float hitFlash;
        float flinch;
        float animPhase;
        float moveBlend;
        float attackAnim;
        float stepPhase;
        float waveAtSpawn;
        float chestHeight;
        float sepRadiusCells;
        Vector3 lastPos;
        float boltSpeedWorld;
        float boltDamage;

        Transform visual;
        Transform bodyRoot;
        Transform head;
        Transform armL, armR, legL, legR;
        Material armorMat, darkMat, jointMat, glowMat, coreMat;
        readonly List<Material> flashMats = new List<Material>();
        readonly List<Color> baseEmissions = new List<Color>();
        CapsuleCollider capsule;
        float spawnDuration = 0.55f;

        public static Enemy Spawn(EnemyKind kind, Vector3 worldPos, int wave, Transform parent, bool announce = true)
        {
            var go = new GameObject(kind == EnemyKind.Brute ? "Brute" : "Grunt");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(worldPos.x, 0f, worldPos.z);
            go.layer = Layer;
            var enemy = go.AddComponent<Enemy>();
            enemy.Init(kind, wave, announce);
            return enemy;
        }

        void Init(EnemyKind kind, int wave, bool announce)
        {
            Kind = kind;
            isBrute = kind == EnemyKind.Brute;
            waveAtSpawn = wave;
            IsDead = false;

            if (isBrute)
            {
                MaxHealth = 130f + wave * 10f;
                ScoreValue = 250;
                speedWorld = 1.15f * MapData.Cell;
                RadiusCells = 0.3f;
                sepRadiusCells = 0.56f;
                meleeDamage = 16f;
                meleeRangeWorld = 1.3f * MapData.Cell;
                rangedMinWorld = 1.4f * MapData.Cell;
                rangedMaxWorld = 8f * MapData.Cell;
                boltSpeedWorld = 4.0f * MapData.Cell;
                boltDamage = 14f;
                BodyHeight = 2.3f;
                chestHeight = 1.55f;
                GlowColor = new Color(1f, 0.22f, 0.92f, 1f);
            }
            else
            {
                MaxHealth = 60f + wave * 4f;
                ScoreValue = 100;
                speedWorld = (1.75f + Mathf.Min(wave * 0.04f, 0.3f)) * MapData.Cell;
                RadiusCells = 0.23f;
                sepRadiusCells = 0.48f;
                meleeDamage = 8f;
                meleeRangeWorld = 1.3f * MapData.Cell;
                rangedMinWorld = 1.4f * MapData.Cell;
                rangedMaxWorld = 8f * MapData.Cell;
                boltSpeedWorld = 4.8f * MapData.Cell;
                boltDamage = 9f;
                BodyHeight = 1.72f;
                chestHeight = 1.22f;
                GlowColor = new Color(1f, 0.33f, 0.07f, 1f);
            }
            Health = MaxHealth;
            meleeCooldown = isBrute ? 1.15f : 0.95f;
            attackCd = 0.9f + Random.Range(0f, 1.2f);
            spawnT = spawnDuration;
            hurtT = 0f;
            hitFlash = 0f;
            animPhase = Random.Range(0f, Mathf.PI * 2f);
            lastPos = transform.position;

            capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.radius = isBrute ? 0.62f : 0.36f;
            capsule.height = isBrute ? 2.25f : 1.7f;
            capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
            capsule.direction = 1;

            if (isBrute) BuildBrute(); else BuildGrunt();
            SetLayerRecursive(gameObject, Layer);

            if (visual != null) visual.localScale = Vector3.one * 0.05f;

            var gm = GameManager.Instance;
            if (gm != null)
            {
                var fx = EffectsManager.Instance;
                if (fx != null)
                {
                    fx.SpawnSpawnPuff(transform.position + Vector3.up * chestHeight, GlowColor);
                    if (announce) fx.SpawnFlashLight(transform.position + Vector3.up * 1.2f, GlowColor, 2.6f, 5.5f, 0.25f);
                }
                if (announce && GameAudio.Instance != null)
                    GameAudio.Instance.PlayAt(Sfx.Spawn, transform.position + Vector3.up, 0.55f, isBrute ? 0.72f : 1f, 0.08f, 38f);
            }
        }

        // ------------------------------------------------------------------ materials
        Material MakeFlashable(Material src)
        {
            var m = new Material(src);
            m.EnableKeyword("_EMISSION");
            Color baseEmission = src.HasProperty("_EmissionColor") ? src.GetColor("_EmissionColor") : Color.black;
            if (baseEmission.maxColorComponent < 1f && !src.IsKeywordEnabled("_EMISSION")) baseEmission = Color.black;
            m.SetColor("_EmissionColor", baseEmission);
            flashMats.Add(m);
            baseEmissions.Add(baseEmission);
            return m;
        }

        void ApplyFlash(float amount, Color flashColor)
        {
            for (int i = 0; i < flashMats.Count; i++)
            {
                Color e = baseEmissions[i] + flashColor * (amount * 5.5f);
                flashMats[i].SetColor("_EmissionColor", e);
            }
        }

        // ------------------------------------------------------------------ grunt model
        GameObject Cube(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        GameObject Sphere(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        GameObject Cyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        void BuildGrunt()
        {
            armorMat = MakeFlashable(MaterialLibrary.GruntArmor);
            darkMat = MakeFlashable(MaterialLibrary.GruntArmorDark);
            jointMat = MakeFlashable(MaterialLibrary.Joint);
            glowMat = MakeFlashable(MaterialLibrary.GruntGlow);

            var vis = new GameObject("Visual").transform;
            visual = vis;
            vis.SetParent(transform, false);
            vis.localPosition = Vector3.zero;

            bodyRoot = new GameObject("Body").transform;
            bodyRoot.SetParent(vis, false);
            Transform b = bodyRoot;

            // Pelvis / waist
            Cube(b, "Pelvis", new Vector3(0f, 0.84f, 0f), new Vector3(0.34f, 0.2f, 0.26f), darkMat);
            Cyl(b, "Waist", new Vector3(0f, 0.97f, 0f), new Vector3(0.15f, 0.07f, 0.15f), jointMat);
            Cube(b, "BeltGlow", new Vector3(0f, 0.84f, 0.135f), new Vector3(0.14f, 0.07f, 0.02f), glowMat);

            // Chest / torso
            Cube(b, "Torso", new Vector3(0f, 1.22f, 0f), new Vector3(0.52f, 0.44f, 0.34f), armorMat);
            Cube(b, "ChestPlate", new Vector3(0f, 1.26f, 0.185f), new Vector3(0.4f, 0.27f, 0.08f), darkMat, new Vector3(-6f, 0f, 0f));
            Cube(b, "ChestGlow", new Vector3(0f, 1.27f, 0.232f), new Vector3(0.15f, 0.11f, 0.035f), glowMat, new Vector3(-6f, 0f, 0f));
            Cube(b, "ChestGlowBarL", new Vector3(-0.12f, 1.3f, 0.23f), new Vector3(0.018f, 0.14f, 0.02f), glowMat, new Vector3(-6f, 0f, 0f));
            Cube(b, "ChestGlowBarR", new Vector3(0.12f, 1.3f, 0.23f), new Vector3(0.018f, 0.14f, 0.02f), glowMat, new Vector3(-6f, 0f, 0f));
            Cube(b, "TorsoLower", new Vector3(0f, 1.03f, 0f), new Vector3(0.38f, 0.16f, 0.28f), darkMat);

            // Backpack
            Cube(b, "Backpack", new Vector3(0f, 1.28f, -0.2f), new Vector3(0.34f, 0.36f, 0.16f), darkMat);
            Cube(b, "BackVentL", new Vector3(-0.09f, 1.22f, -0.292f), new Vector3(0.07f, 0.2f, 0.025f), glowMat);
            Cube(b, "BackVentR", new Vector3(0.09f, 1.22f, -0.292f), new Vector3(0.07f, 0.2f, 0.025f), glowMat);

            // Head / sensors
            Cyl(b, "Neck", new Vector3(0f, 1.49f, 0f), new Vector3(0.1f, 0.05f, 0.1f), jointMat);
            head = new GameObject("Head").transform;
            head.SetParent(b, false);
            head.localPosition = new Vector3(0f, 1.63f, 0f);
            Cube(head, "Skull", Vector3.zero, new Vector3(0.3f, 0.25f, 0.3f), armorMat);
            Cube(head, "FacePlate", new Vector3(0f, -0.01f, 0.17f), new Vector3(0.24f, 0.17f, 0.06f), darkMat);
            Cube(head, "Visor", new Vector3(0f, 0.02f, 0.207f), new Vector3(0.19f, 0.045f, 0.022f), glowMat);
            Cube(head, "Brow", new Vector3(0f, 0.095f, 0.15f), new Vector3(0.32f, 0.055f, 0.15f), darkMat);
            Cube(head, "EarL", new Vector3(-0.165f, 0f, 0f), new Vector3(0.04f, 0.12f, 0.14f), jointMat);
            Cube(head, "EarR", new Vector3(0.165f, 0f, 0f), new Vector3(0.04f, 0.12f, 0.14f), jointMat);
            Cyl(head, "Antenna", new Vector3(0.11f, 0.19f, -0.03f), new Vector3(0.018f, 0.1f, 0.018f), darkMat, new Vector3(-8f, 0f, -16f));

            // Shoulders and arms
            Transform armLp = new GameObject("ArmL").transform;
            armLp.SetParent(b, false);
            armLp.localPosition = new Vector3(-0.35f, 1.36f, 0f);
            armL = armLp;
            Sphere(armLp, "ShoulderL", Vector3.zero, new Vector3(0.21f, 0.19f, 0.21f), darkMat);
            Cube(armLp, "PauldronL", new Vector3(-0.06f, 0.06f, 0f), new Vector3(0.16f, 0.17f, 0.27f), armorMat, new Vector3(0f, 0f, -14f));
            Cube(armLp, "UpperArmL", new Vector3(0f, -0.2f, 0f), new Vector3(0.14f, 0.3f, 0.15f), darkMat);
            Sphere(armLp, "ElbowL", new Vector3(0f, -0.37f, 0f), new Vector3(0.16f, 0.15f, 0.16f), jointMat);
            Cube(armLp, "ForearmL", new Vector3(0f, -0.55f, 0.02f), new Vector3(0.16f, 0.32f, 0.18f), armorMat);
            Cube(armLp, "WristGlowL", new Vector3(0f, -0.72f, 0.04f), new Vector3(0.11f, 0.05f, 0.14f), glowMat);
            Cube(armLp, "ForearmStripeL", new Vector3(-0.085f, -0.55f, 0.02f), new Vector3(0.02f, 0.2f, 0.055f), glowMat);

            Transform armRp = new GameObject("ArmR").transform;
            armRp.SetParent(b, false);
            armRp.localPosition = new Vector3(0.35f, 1.36f, 0f);
            armR = armRp;
            Sphere(armRp, "ShoulderR", Vector3.zero, new Vector3(0.21f, 0.19f, 0.21f), darkMat);
            Cube(armRp, "PauldronR", new Vector3(0.06f, 0.06f, 0f), new Vector3(0.16f, 0.17f, 0.27f), armorMat, new Vector3(0f, 0f, 14f));
            Cube(armRp, "UpperArmR", new Vector3(0f, -0.2f, 0f), new Vector3(0.14f, 0.3f, 0.15f), darkMat);
            Sphere(armRp, "ElbowR", new Vector3(0f, -0.37f, 0f), new Vector3(0.16f, 0.15f, 0.16f), jointMat);
            Cube(armRp, "ForearmR", new Vector3(0f, -0.55f, 0.02f), new Vector3(0.16f, 0.32f, 0.18f), armorMat);
            Cube(armRp, "WristGlowR", new Vector3(0f, -0.72f, 0.04f), new Vector3(0.11f, 0.05f, 0.14f), glowMat);
            Cube(armRp, "ForearmStripeR", new Vector3(0.085f, -0.55f, 0.02f), new Vector3(0.02f, 0.2f, 0.055f), glowMat);

            BuildLegs(b, false);
        }

        // ------------------------------------------------------------------ brute model
        void BuildBrute()
        {
            armorMat = MakeFlashable(MaterialLibrary.BruteArmor);
            darkMat = MakeFlashable(MaterialLibrary.BruteArmorDark);
            jointMat = MakeFlashable(MaterialLibrary.Joint);
            glowMat = MakeFlashable(MaterialLibrary.BruteGlow);
            coreMat = MakeFlashable(MaterialLibrary.BruteCore);

            var vis = new GameObject("Visual").transform;
            visual = vis;
            vis.SetParent(transform, false);
            vis.localPosition = Vector3.zero;

            bodyRoot = new GameObject("Body").transform;
            bodyRoot.SetParent(vis, false);
            Transform b = bodyRoot;

            // Pelvis and heavy legs
            Cube(b, "Pelvis", new Vector3(0f, 1.04f, 0f), new Vector3(0.62f, 0.28f, 0.44f), darkMat);
            Cube(b, "PelvisFront", new Vector3(0f, 1.02f, 0.24f), new Vector3(0.36f, 0.2f, 0.08f), armorMat);
            Cube(b, "BeltGlow", new Vector3(0f, 1.07f, 0.29f), new Vector3(0.22f, 0.06f, 0.02f), coreMat);

            // Main torso
            Cube(b, "Torso", new Vector3(0f, 1.54f, 0f), new Vector3(0.98f, 0.66f, 0.64f), armorMat);
            Cube(b, "ChestPlate", new Vector3(0f, 1.56f, 0.35f), new Vector3(0.78f, 0.48f, 0.1f), darkMat, new Vector3(-4f, 0f, 0f));
            Cube(b, "ChestPlateUpper", new Vector3(0f, 1.82f, 0.3f), new Vector3(0.88f, 0.16f, 0.18f), armorMat, new Vector3(-12f, 0f, 0f));

            // Reactor core
            Cyl(b, "CoreRing", new Vector3(0f, 1.54f, 0.4f), new Vector3(0.4f, 0.045f, 0.4f), jointMat, new Vector3(90f, 0f, 0f));
            Cyl(b, "CoreGlow", new Vector3(0f, 1.54f, 0.445f), new Vector3(0.26f, 0.024f, 0.26f), coreMat, new Vector3(90f, 0f, 0f));
            Cube(b, "CoreBarL", new Vector3(-0.26f, 1.54f, 0.408f), new Vector3(0.035f, 0.36f, 0.025f), glowMat, new Vector3(-4f, 0f, 0f));
            Cube(b, "CoreBarR", new Vector3(0.26f, 1.54f, 0.408f), new Vector3(0.035f, 0.36f, 0.025f), glowMat, new Vector3(-4f, 0f, 0f));
            Cube(b, "ChestBarTop", new Vector3(0f, 1.79f, 0.4f), new Vector3(0.4f, 0.035f, 0.025f), glowMat);

            // Back engine block
            Cube(b, "BackEngine", new Vector3(0f, 1.62f, -0.4f), new Vector3(0.76f, 0.56f, 0.26f), darkMat);
            Cube(b, "BackGlowL", new Vector3(-0.22f, 1.66f, -0.54f), new Vector3(0.1f, 0.3f, 0.03f), glowMat);
            Cube(b, "BackGlowR", new Vector3(0.22f, 1.66f, -0.54f), new Vector3(0.1f, 0.3f, 0.03f), glowMat);
            Cyl(b, "ExhaustL", new Vector3(-0.25f, 1.95f, -0.37f), new Vector3(0.14f, 0.13f, 0.14f), jointMat);
            Cyl(b, "ExhaustR", new Vector3(0.25f, 1.95f, -0.37f), new Vector3(0.14f, 0.13f, 0.14f), jointMat);

            // Head
            head = new GameObject("Head").transform;
            head.SetParent(b, false);
            head.localPosition = new Vector3(0f, 2.06f, 0.14f);
            Cube(head, "Skull", Vector3.zero, new Vector3(0.36f, 0.25f, 0.36f), armorMat);
            Cube(head, "FacePlate", new Vector3(0f, -0.01f, 0.2f), new Vector3(0.3f, 0.18f, 0.07f), darkMat);
            Cube(head, "Visor", new Vector3(0f, 0.02f, 0.242f), new Vector3(0.25f, 0.06f, 0.025f), glowMat);
            Cube(head, "VisorSlitL", new Vector3(-0.1f, -0.045f, 0.238f), new Vector3(0.03f, 0.05f, 0.02f), coreMat);
            Cube(head, "VisorSlitR", new Vector3(0.1f, -0.045f, 0.238f), new Vector3(0.03f, 0.05f, 0.02f), coreMat);
            Cube(head, "HeadCrest", new Vector3(0f, 0.14f, 0.03f), new Vector3(0.22f, 0.06f, 0.34f), armorMat);
            Cyl(head, "HornL", new Vector3(-0.19f, 0.12f, 0f), new Vector3(0.05f, 0.1f, 0.05f), jointMat, new Vector3(0f, 0f, 18f));
            Cyl(head, "HornR", new Vector3(0.19f, 0.12f, 0f), new Vector3(0.05f, 0.1f, 0.05f), jointMat, new Vector3(0f, 0f, -18f));

            // Massive shoulders and arms
            Transform armLp = new GameObject("ArmL").transform;
            armLp.SetParent(b, false);
            armLp.localPosition = new Vector3(-0.72f, 1.82f, 0f);
            armL = armLp;
            Sphere(armLp, "ShoulderL", Vector3.zero, new Vector3(0.44f, 0.4f, 0.46f), darkMat);
            Cube(armLp, "PauldronL", new Vector3(-0.1f, 0.12f, 0f), new Vector3(0.36f, 0.22f, 0.56f), armorMat, new Vector3(0f, 0f, -16f));
            Cube(armLp, "PauldronGlowL", new Vector3(-0.2f, 0.13f, 0.12f), new Vector3(0.06f, 0.1f, 0.28f), glowMat, new Vector3(0f, 0f, -16f));
            Cube(armLp, "UpperArmL", new Vector3(-0.02f, -0.28f, 0f), new Vector3(0.26f, 0.44f, 0.28f), darkMat);
            Sphere(armLp, "ElbowL", new Vector3(-0.02f, -0.52f, 0f), new Vector3(0.28f, 0.25f, 0.28f), jointMat);
            Cube(armLp, "ForearmL", new Vector3(-0.02f, -0.76f, 0.04f), new Vector3(0.34f, 0.48f, 0.38f), armorMat);
            Cube(armLp, "ForearmGlowL", new Vector3(-0.195f, -0.76f, 0.05f), new Vector3(0.025f, 0.28f, 0.1f), glowMat);
            Cyl(armLp, "CannonL", new Vector3(-0.02f, -0.86f, 0.36f), new Vector3(0.18f, 0.19f, 0.18f), jointMat, new Vector3(90f, 0f, 0f));
            Cube(armLp, "CannonMuzzleL", new Vector3(-0.02f, -0.86f, 0.58f), new Vector3(0.14f, 0.14f, 0.06f), coreMat);

            Transform armRp = new GameObject("ArmR").transform;
            armRp.SetParent(b, false);
            armRp.localPosition = new Vector3(0.72f, 1.82f, 0f);
            armR = armRp;
            Sphere(armRp, "ShoulderR", Vector3.zero, new Vector3(0.44f, 0.4f, 0.46f), darkMat);
            Cube(armRp, "PauldronR", new Vector3(0.1f, 0.12f, 0f), new Vector3(0.36f, 0.22f, 0.56f), armorMat, new Vector3(0f, 0f, 16f));
            Cube(armRp, "PauldronGlowR", new Vector3(0.2f, 0.13f, 0.12f), new Vector3(0.06f, 0.1f, 0.28f), glowMat, new Vector3(0f, 0f, 16f));
            Cube(armRp, "UpperArmR", new Vector3(0.02f, -0.28f, 0f), new Vector3(0.26f, 0.44f, 0.28f), darkMat);
            Sphere(armRp, "ElbowR", new Vector3(0.02f, -0.52f, 0f), new Vector3(0.28f, 0.25f, 0.28f), jointMat);
            Cube(armRp, "ForearmR", new Vector3(0.02f, -0.76f, 0.04f), new Vector3(0.34f, 0.48f, 0.38f), armorMat);
            Cube(armRp, "ForearmGlowR", new Vector3(0.195f, -0.76f, 0.05f), new Vector3(0.025f, 0.28f, 0.1f), glowMat);
            Cyl(armRp, "CannonR", new Vector3(0.02f, -0.86f, 0.36f), new Vector3(0.18f, 0.19f, 0.18f), jointMat, new Vector3(90f, 0f, 0f));
            Cube(armRp, "CannonMuzzleR", new Vector3(0.02f, -0.86f, 0.58f), new Vector3(0.14f, 0.14f, 0.06f), coreMat);

            BuildLegs(b, true);

            var glowLightGo = new GameObject("CoreLight");
            glowLightGo.transform.SetParent(bodyRoot, false);
            glowLightGo.transform.localPosition = new Vector3(0f, 1.55f, 0.55f);
            var l = glowLightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = GlowColor;
            l.intensity = 1.6f;
            l.range = 3.6f;
            l.shadows = LightShadows.None;
        }

        void BuildLegs(Transform b, bool heavy)
        {
            float pivotY = heavy ? 1.06f : 0.9f;
            float xOff = heavy ? 0.3f : 0.16f;

            Transform legLp = new GameObject("LegL").transform;
            legLp.SetParent(b, false);
            legLp.localPosition = new Vector3(-xOff, pivotY, 0f);
            legL = legLp;
            Transform legRp = new GameObject("LegR").transform;
            legRp.SetParent(b, false);
            legRp.localPosition = new Vector3(xOff, pivotY, 0f);
            legR = legRp;

            if (heavy)
            {
                BuildHeavyLeg(legLp, -1);
                BuildHeavyLeg(legRp, 1);
            }
            else
            {
                BuildLightLeg(legLp, -1);
                BuildLightLeg(legRp, 1);
            }
        }

        void BuildLightLeg(Transform p, int side)
        {
            Cube(p, "Thigh", new Vector3(0f, -0.2f, 0f), new Vector3(0.18f, 0.38f, 0.2f), darkMat);
            Cube(p, "ThighPlate", new Vector3(side * 0.01f, -0.18f, 0.09f), new Vector3(0.15f, 0.26f, 0.06f), armorMat);
            Sphere(p, "Knee", new Vector3(0f, -0.41f, 0.01f), new Vector3(0.17f, 0.16f, 0.18f), jointMat);
            Cube(p, "Shin", new Vector3(0f, -0.6f, 0f), new Vector3(0.17f, 0.34f, 0.19f), armorMat);
            Cube(p, "ShinGlow", new Vector3(0f, -0.57f, 0.098f), new Vector3(0.055f, 0.07f, 0.018f), glowMat);
            Cube(p, "Foot", new Vector3(0f, -0.84f, 0.06f), new Vector3(0.22f, 0.12f, 0.38f), darkMat);
            Cube(p, "Toe", new Vector3(0f, -0.83f, 0.23f), new Vector3(0.2f, 0.1f, 0.1f), armorMat);
        }

        void BuildHeavyLeg(Transform p, int side)
        {
            Cube(p, "Thigh", new Vector3(0f, -0.25f, 0f), new Vector3(0.32f, 0.48f, 0.38f), darkMat);
            Cube(p, "ThighPlate", new Vector3(0f, -0.22f, 0.18f), new Vector3(0.28f, 0.34f, 0.1f), armorMat);
            Sphere(p, "Knee", new Vector3(0f, -0.53f, 0.04f), new Vector3(0.27f, 0.24f, 0.3f), jointMat);
            Cube(p, "KneeCap", new Vector3(0f, -0.53f, 0.18f), new Vector3(0.22f, 0.2f, 0.08f), armorMat);
            Cube(p, "Shin", new Vector3(0f, -0.78f, 0f), new Vector3(0.34f, 0.48f, 0.38f), armorMat);
            Cube(p, "ShinGlow", new Vector3(side * 0.176f, -0.78f, 0.02f), new Vector3(0.02f, 0.24f, 0.12f), glowMat);
            Cube(p, "Foot", new Vector3(0f, -1.0f, 0.1f), new Vector3(0.44f, 0.16f, 0.64f), darkMat);
            Cube(p, "Toe", new Vector3(0f, -0.99f, 0.38f), new Vector3(0.4f, 0.13f, 0.16f), armorMat);
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
        }

        // ------------------------------------------------------------------ combat
        public bool TakeDamage(float amount, Vector3 direction, Vector3 hitPoint)
        {
            if (IsDead) return false;
            Health -= amount;
            hitFlash = 0.14f;
            flinch = 1f;
            ApplyFlash(1f, Color.white);
            if (Health <= 0f)
            {
                Die(direction);
                return true;
            }
            return false;
        }

        void Die(Vector3 direction)
        {
            if (IsDead) return;
            IsDead = true;
            if (capsule != null) capsule.enabled = false;
            Vector3 center = transform.position + Vector3.up * (chestHeight * 0.75f);
            if (EffectsManager.Instance != null)
                EffectsManager.Instance.SpawnExplosion(center, GlowColor, isBrute ? 1.45f : 1f, isBrute);
            if (GameAudio.Instance != null)
                GameAudio.Instance.PlayAt(Sfx.Kill, center, isBrute ? 0.95f : 0.75f, isBrute ? 0.78f : 1f, 0.06f, 50f);
            var gm = GameManager.Instance;
            if (gm != null) gm.OnEnemyKilled(this, center);
            Destroy(gameObject);
        }

        void FireBolt(PlayerController player)
        {
            Vector3 origin = transform.position + Vector3.up * chestHeight + transform.forward * (isBrute ? 0.85f : 0.45f);
            Vector3 aim = player.AimPoint;
            Vector3 dir = (aim - origin).normalized;
            float spread = (Random.value - 0.5f) * 0.12f;
            Quaternion rot = Quaternion.AngleAxis(spread * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis((Random.value - 0.5f) * 0.05f * Mathf.Rad2Deg, transform.right);
            dir = rot * dir;

            PlasmaBolt.Spawn(origin, dir, boltSpeedWorld, boltDamage, GlowColor, isBrute);

            if (EffectsManager.Instance != null)
                EffectsManager.Instance.SpawnFlashLight(origin + dir * 0.25f, GlowColor, isBrute ? 3f : 2.2f, 5f, 0.12f);
            if (GameAudio.Instance != null)
                GameAudio.Instance.PlayAt(Sfx.EnemyShoot, origin, 0.7f, isBrute ? 0.72f : 1.05f, 0.08f, 40f);
            attackAnim = 0.36f;
        }

        // ------------------------------------------------------------------ update
        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            float dt = Time.deltaTime;

            // hit flash decay
            if (hitFlash > 0f)
            {
                hitFlash -= dt;
                float k = Mathf.Clamp01(hitFlash / 0.14f);
                ApplyFlash(k, Color.white);
                if (hitFlash <= 0f) ApplyFlash(0f, Color.white);
            }
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 6f);

            // Spawn animation
            if (spawnT > 0f)
            {
                spawnT -= dt;
                float t = 1f - Mathf.Clamp01(spawnT / spawnDuration);
                float s = EaseOutBack(t);
                if (visual != null)
                {
                    visual.localScale = Vector3.one * Mathf.Max(0.01f, s);
                    visual.localPosition = new Vector3(0f, 0f, 0f);
                }
                if (spawnT <= 0f && visual != null) visual.localScale = Vector3.one;
                return;
            }

            if (gm.State != GameState.Playing)
            {
                AnimateIdle(dt);
                return;
            }
            var player = gm.Player;
            if (player == null || !player.Alive)
            {
                AnimateIdle(dt);
                return;
            }

            attackCd = Mathf.Max(0f, attackCd - dt);
            if (attackAnim > 0f) attackAnim -= dt;

            Vector3 pos = transform.position;
            Vector2 cellPos = MapData.WorldToCell(pos);
            Vector2 playerCell = MapData.WorldToCell(player.transform.position);
            Vector2 toPlayerCell = playerCell - cellPos;
            float distCells = toPlayerCell.magnitude;
            bool los = MapData.HasLineOfSight(cellPos.x, cellPos.y, playerCell.x, playerCell.y);

            Vector3 desiredDir = Vector3.zero;
            if (distCells > 1.05f)
            {
                Vector2 stepDir;
                if (los && distCells < 3.5f)
                {
                    stepDir = toPlayerCell.normalized;
                }
                else
                {
                    stepDir = gm.Flow.GetDirection(cellPos.x, cellPos.y);
                    if (stepDir.sqrMagnitude < 0.001f) stepDir = toPlayerCell.normalized;
                }
                desiredDir = new Vector3(stepDir.x, 0f, stepDir.y).normalized;
            }

            // Move with axis-separated grid collision (slide along walls).
            float stepDist = speedWorld * dt;
            float moved = 0f;
            if (desiredDir.sqrMagnitude > 0.001f)
            {
                Vector3 startPos = transform.position;
                TryMove(desiredDir * stepDist);
                moved = Vector3.Distance(startPos, transform.position) / Mathf.Max(dt, 0.0001f);
            }

            // Local separation so the horde doesn't stack on one point.
            if (gm.Enemies != null)
            {
                for (int i = 0; i < gm.Enemies.Count; i++)
                {
                    Enemy other = gm.Enemies[i];
                    if (other == null || other == this || other.IsDead) continue;
                    Vector3 delta = transform.position - other.transform.position;
                    delta.y = 0f;
                    float d = delta.magnitude;
                    float minCells = sepRadiusCells + other.sepRadiusCells + 0.12f;
                    float minWorld = minCells * MapData.Cell;
                    if (d > 0.0001f && d < minWorld)
                    {
                        float push = (minWorld - d) * 0.5f;
                        Vector3 pushVec = delta / d * push;
                        TryMove(pushVec);
                    }
                }
            }

            // Keep a minimum distance from the player so sprites/bodies do not interpenetrate.
            Vector3 toPlayerWorld = player.transform.position - transform.position;
            toPlayerWorld.y = 0f;
            float playerDistWorld = toPlayerWorld.magnitude;

            // Attacks
            if (playerDistWorld > 0.0001f)
            {
                if (los && distCells < 1.3f && attackCd <= 0f && player.Alive)
                {
                    attackCd = meleeCooldown;
                    attackAnim = 0.34f;
                    player.TakeDamage(meleeDamage, transform.position + Vector3.up * chestHeight);
                }
                else if (los && distCells >= 1.4f && distCells < 8f && attackCd <= 0f && player.Alive)
                {
                    attackCd = (isBrute ? 1.9f : 2.5f) + Random.Range(0f, 0.8f);
                    FireBolt(player);
                }
            }

            // Face movement direction, or the player when close / attacking.
            Vector3 faceDir = desiredDir;
            if (attackAnim > 0f || distCells < 2.4f || faceDir.sqrMagnitude < 0.001f)
            {
                faceDir = toPlayerWorld.sqrMagnitude > 0.0001f ? toPlayerWorld.normalized : transform.forward;
            }
            if (faceDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(faceDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-(isBrute ? 5f : 8f) * dt));
            }

            float targetMoveBlend = moved > 0.25f ? 1f : 0f;
            moveBlend = Mathf.MoveTowards(moveBlend, targetMoveBlend, dt * 5f);
            animPhase += dt * (isBrute ? 5.2f : 9.5f) * (0.35f + moveBlend * 0.65f);

            if (moveBlend > 0.4f)
            {
                stepPhase += dt * (isBrute ? 2.6f : 4.6f);
                if (stepPhase >= 1f)
                {
                    stepPhase -= 1f;
                    if (GameAudio.Instance != null)
                        GameAudio.Instance.PlayAt(isBrute ? Sfx.BruteStep : Sfx.Footstep, transform.position, isBrute ? 0.6f : 0.35f, isBrute ? 0.75f : 1.12f, 0.12f, 26f);
                }
            }

            Animate(dt);
        }

        void AnimateIdle(float dt)
        {
            moveBlend = Mathf.MoveTowards(moveBlend, 0f, dt * 4f);
            if (attackAnim > 0f) attackAnim -= dt;
            animPhase += dt * 2f;
            Animate(dt);
        }

        void Animate(float dt)
        {
            if (visual == null || bodyRoot == null) return;
            float swing = Mathf.Sin(animPhase) * moveBlend;
            float attackSwing = 0f;
            if (attackAnim > 0f)
            {
                float k = 1f - Mathf.Clamp01(attackAnim / 0.36f);
                attackSwing = Mathf.Sin(k * Mathf.PI);
            }
            float amp = isBrute ? 17f : 26f;
            if (legL != null) legL.localRotation = Quaternion.Euler(swing * amp, 0f, 0f);
            if (legR != null) legR.localRotation = Quaternion.Euler(-swing * amp, 0f, 0f);
            if (armL != null) armL.localRotation = Quaternion.Euler(-swing * amp * 0.55f - attackSwing * 18f, 0f, isBrute ? -4f : -5f);
            if (armR != null) armR.localRotation = Quaternion.Euler(swing * amp * 0.55f - attackSwing * (isBrute ? 58f : 72f), 0f, isBrute ? 4f : 5f);
            if (head != null)
            {
                head.localRotation = Quaternion.Euler(Mathf.Sin(animPhase * 0.5f) * 3f - attackSwing * 6f, 0f, 0f);
            }

            float bob = Mathf.Abs(Mathf.Sin(animPhase)) * (isBrute ? 0.05f : 0.035f) * moveBlend;
            float lunge = attackSwing * (isBrute ? 0.18f : 0.12f);
            bodyRoot.localPosition = new Vector3(Mathf.Sin(animPhase * 0.5f) * 0.03f * moveBlend, bob - lunge * 0.15f, lunge + flinch * 0.05f);
            bodyRoot.localRotation = Quaternion.Euler(attackSwing * (isBrute ? 8f : 11f) - flinch * 4f, 0f, Mathf.Sin(animPhase) * 2.2f * moveBlend);
        }

        void TryMove(Vector3 delta)
        {
            if (delta.sqrMagnitude < 0.0000001f) return;
            Vector3 p = transform.position;
            Vector3 nx = new Vector3(p.x + delta.x, p.y, p.z);
            if (CanOccupyWorld(nx)) transform.position = nx;
            Vector3 nz = new Vector3(transform.position.x, p.y, transform.position.z + delta.z);
            if (CanOccupyWorld(nz)) transform.position = nz;
        }

        bool CanOccupyWorld(Vector3 world)
        {
            Vector2 c = MapData.WorldToCell(world);
            return MapData.CanOccupy(c.x, c.y, RadiusCells);
        }

        static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float s = 1.70158f;
            float u = t - 1f;
            return 1f + (s + 1f) * u * u * u + s * u * u;
        }

        public Vector3 Center => transform.position + Vector3.up * (BodyHeight * 0.5f);
    }
}
