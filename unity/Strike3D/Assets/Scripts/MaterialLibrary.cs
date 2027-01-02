using UnityEngine;
using UnityEngine.Rendering;

namespace Strike3D
{
    /// <summary>
    /// Central palette of runtime-created URP/Lit materials and particle materials.
    /// PBR textures are generated once in <see cref="Init"/>.
    /// </summary>
    public static class MaterialLibrary
    {
        public static bool Initialized { get; private set; }

        // World
        public static Material Floor, WallSteel, WallEnergy, WallIndustrial, Ceiling;
        public static Material Hazard, Crate, DarkMetal, Steel, RustMetal, BlackMetal;
        public static Material LampWarm, LampCool, GlowPurple, GlowAmber, GlowCyan, GlowRed;
        // Robots
        public static Material Gunmetal, GunmetalDark, Joint;
        public static Material GruntArmor, GruntArmorDark, GruntGlow;
        public static Material BruteArmor, BruteArmorDark, BruteGlow, BruteCore, BruteGlowDim;
        // Weapon
        public static Material WeaponBody, WeaponSteel, WeaponPolymer, WeaponGlow, WeaponSight;
        // Pickups
        public static Material PickupFrame, HealthGlow, AmmoGlow, HealthBody, AmmoBody, PickupCore;
        // FX
        public static Material ParticleAdd, ParticleSmoke, TracerMat, DecalMat, ScorchMat;
        public static Material PlasmaGruntMat, PlasmaBruteMat, PlasmaPlayerMat, MuzzleMat, PickupBurstMat;

        static Texture2D softCircle;
        static Texture2D bulletCrack;

        public static void Init()
        {
            // Floor is null when entering play mode again with domain reload disabled.
            if (Initialized && Floor != null) return;
            Initialized = true;

            softCircle = ProceduralTextures.SoftCircle(64);
            bulletCrack = ProceduralTextures.BulletCrack(64);

            // ---------------------------------------------------------------- world
            Floor = Pbr("Floor", ProceduralTextures.Floor(), Color.white);
            WallSteel = Pbr("WallSteel", ProceduralTextures.WallSteel(), Color.white);
            WallEnergy = Pbr("WallEnergy", ProceduralTextures.WallEnergy(), Color.white, 1f, 1f, 1f, Color.white, 4.2f);
            WallIndustrial = Pbr("WallIndustrial", ProceduralTextures.WallIndustrial(), Color.white);
            Ceiling = Pbr("Ceiling", ProceduralTextures.Ceiling(), Color.white);
            Hazard = Pbr("Hazard", ProceduralTextures.HazardStripes(), Color.white);
            Crate = Pbr("Crate", ProceduralTextures.Crate(), Color.white);
            DarkMetal = Pbr("DarkMetal", ProceduralTextures.BrushedMetal(new Color(0.11f, 0.12f, 0.14f), 0.8f, 0.42f, 3), Color.white);
            Steel = Pbr("Steel", ProceduralTextures.BrushedMetal(new Color(0.37f, 0.4f, 0.44f), 0.9f, 0.6f, 7), Color.white);
            RustMetal = Pbr("RustMetal", ProceduralTextures.BrushedMetal(new Color(0.3f, 0.18f, 0.1f), 0.55f, 0.3f, 11), Color.white);
            BlackMetal = Emissive("BlackMetal", new Color(0.035f, 0.04f, 0.045f), 0.75f, 0.48f, Color.black, 0f);
            LampWarm = Emissive("LampWarm", new Color(1f, 0.82f, 0.58f), 0.0f, 0.4f, new Color(1f, 0.72f, 0.4f), 4.5f);
            LampCool = Emissive("LampCool", new Color(0.6f, 0.85f, 1f), 0.0f, 0.4f, new Color(0.45f, 0.78f, 1f), 4.5f);
            GlowPurple = Emissive("GlowPurple", new Color(0.28f, 0.12f, 0.55f), 0f, 0.45f, new Color(0.62f, 0.28f, 1f), 5f);
            GlowAmber = Emissive("GlowAmber", new Color(0.5f, 0.25f, 0.05f), 0f, 0.45f, new Color(1f, 0.55f, 0.12f), 4.5f);
            GlowCyan = Emissive("GlowCyan", new Color(0.1f, 0.4f, 0.5f), 0f, 0.45f, new Color(0.25f, 0.85f, 1f), 4.5f);
            GlowRed = Emissive("GlowRed", new Color(0.45f, 0.05f, 0.04f), 0f, 0.4f, new Color(1f, 0.18f, 0.1f), 4.5f);

            // ---------------------------------------------------------------- robots
            Gunmetal = Pbr("Gunmetal", ProceduralTextures.BrushedMetal(new Color(0.22f, 0.25f, 0.3f), 0.88f, 0.58f, 23), Color.white);
            GunmetalDark = Pbr("GunmetalDark", ProceduralTextures.BrushedMetal(new Color(0.1f, 0.12f, 0.15f), 0.8f, 0.42f, 29), Color.white);
            Joint = Emissive("RobotJoint", new Color(0.055f, 0.06f, 0.07f), 0.7f, 0.45f, Color.black, 0f);

            GruntArmor = Pbr("GruntArmor", ProceduralTextures.Armor(new Color(0.36f, 0.4f, 0.45f), 31), Color.white);
            GruntArmorDark = Pbr("GruntArmorDark", ProceduralTextures.Armor(new Color(0.17f, 0.19f, 0.23f), 37), Color.white);
            GruntGlow = Emissive("GruntGlow", new Color(0.55f, 0.12f, 0.03f), 0f, 0.35f, new Color(1f, 0.3f, 0.06f), 7f);

            BruteArmor = Pbr("BruteArmor", ProceduralTextures.Armor(new Color(0.28f, 0.2f, 0.46f), 41), Color.white);
            BruteArmorDark = Pbr("BruteArmorDark", ProceduralTextures.Armor(new Color(0.11f, 0.09f, 0.17f), 43), Color.white);
            BruteGlow = Emissive("BruteGlow", new Color(0.5f, 0.08f, 0.5f), 0f, 0.35f, new Color(1f, 0.2f, 0.95f), 8f);
            BruteCore = Emissive("BruteCore", new Color(0.55f, 0.4f, 0.08f), 0f, 0.35f, new Color(1f, 0.78f, 0.2f), 6.5f);
            BruteGlowDim = Emissive("BruteGlowDim", new Color(0.16f, 0.06f, 0.2f), 0f, 0.35f, new Color(0.55f, 0.12f, 0.65f), 4f);

            // ---------------------------------------------------------------- weapon
            WeaponBody = Pbr("WeaponBody", ProceduralTextures.Armor(new Color(0.2f, 0.23f, 0.27f), 53), Color.white);
            WeaponSteel = Pbr("WeaponSteel", ProceduralTextures.BrushedMetal(new Color(0.3f, 0.33f, 0.37f), 0.92f, 0.62f, 59), Color.white);
            WeaponPolymer = Emissive("WeaponPolymer", new Color(0.045f, 0.05f, 0.06f), 0.1f, 0.34f, Color.black, 0f);
            WeaponGlow = Emissive("WeaponGlow", new Color(0.5f, 0.22f, 0.04f), 0f, 0.4f, new Color(1f, 0.5f, 0.12f), 5.5f);
            WeaponSight = Emissive("WeaponSight", new Color(0.1f, 0.5f, 0.5f), 0f, 0.4f, new Color(0.3f, 1f, 0.82f), 4f);

            // ---------------------------------------------------------------- pickups
            PickupFrame = Pbr("PickupFrame", ProceduralTextures.BrushedMetal(new Color(0.26f, 0.29f, 0.33f), 0.85f, 0.6f, 67), Color.white);
            HealthGlow = Emissive("HealthGlow", new Color(0.08f, 0.45f, 0.16f), 0f, 0.4f, new Color(0.25f, 1f, 0.42f), 5.5f);
            AmmoGlow = Emissive("AmmoGlow", new Color(0.08f, 0.34f, 0.46f), 0f, 0.4f, new Color(0.22f, 0.8f, 1f), 5.5f);
            HealthBody = Pbr("HealthBody", ProceduralTextures.Armor(new Color(0.16f, 0.42f, 0.22f), 71), Color.white);
            AmmoBody = Pbr("AmmoBody", ProceduralTextures.Armor(new Color(0.18f, 0.34f, 0.46f), 73), Color.white);
            PickupCore = Emissive("PickupCore", new Color(0.5f, 0.5f, 0.52f), 0.2f, 0.6f, new Color(0.8f, 0.95f, 1f), 3f);

            // ---------------------------------------------------------------- fx materials
            ParticleAdd = ParticleMaterial("ParticleAdd", softCircle, additive: true);
            ParticleSmoke = ParticleMaterial("ParticleSmoke", softCircle, additive: false);
            MuzzleMat = ParticleMaterial("MuzzleMat", softCircle, additive: true);
            PickupBurstMat = ParticleMaterial("PickupBurstMat", softCircle, additive: true);
            TracerMat = UnlitAdditive("TracerMat", softCircle, Color.white);
            DecalMat = UnlitAlpha("DecalMat", bulletCrack, new Color(0.02f, 0.02f, 0.025f, 0.95f));

            ScorchMat = UnlitAlpha("ScorchMat", softCircle, new Color(0.015f, 0.012f, 0.012f, 0.82f));

            PlasmaGruntMat = EmissiveAdditive("PlasmaGruntMat", new Color(1f, 0.28f, 0.05f), 5f);
            PlasmaBruteMat = EmissiveAdditive("PlasmaBruteMat", new Color(1f, 0.2f, 0.95f), 5.5f);
            PlasmaPlayerMat = EmissiveAdditive("PlasmaPlayerMat", new Color(1f, 0.6f, 0.18f), 5f);
        }

        static Material Pbr(string name, PbrTextureSet set, Color tint,
            float metallicScale = 1f, float smoothnessScale = 1f, float normalScale = 1f,
            Color? emissionTint = null, float emissionIntensity = 0f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { name = name };
            SetTex(m, "_BaseMap", set.Albedo, tint);
            m.SetColor("_BaseColor", tint);
            SetTex(m, "_BumpMap", set.Normal, Color.white);
            SetTex(m, "_MetallicGlossMap", set.Mask, Color.white);
            m.SetFloat("_Metallic", metallicScale);
            m.SetFloat("_Smoothness", smoothnessScale);
            m.SetFloat("_BumpScale", normalScale);
            m.EnableKeyword("_NORMALMAP");
            if (m.HasProperty("_MetallicGlossMap") && set.Mask != null)
            {
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (set.Emission != null && emissionIntensity > 0f)
            {
                m.SetTexture("_EmissionMap", set.Emission);
                var e = emissionTint ?? Color.white;
                m.SetColor("_EmissionColor", new Color(e.r, e.g, e.b) * emissionIntensity);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return m;
        }

        static void SetTex(Material m, string prop, Texture tex, Color tint)
        {
            m.SetTexture(prop, tex);
            if (prop == "_BaseMap") m.SetTextureScale("_BaseMap", Vector2.one);
        }

        public static Material Emissive(string name, Color baseColor, float metallic, float smoothness, Color emission, float intensity)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (intensity > 0f)
            {
                m.SetColor("_EmissionColor", new Color(emission.r, emission.g, emission.b) * intensity);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return m;
        }

        public static Material ParticleMaterial(string name, Texture tex, bool additive)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = name };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        public static Material UnlitAdditive(string name, Texture tex, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = name };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        static Material UnlitAlpha(string name, Texture tex, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = name };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent + 1;
            return m;
        }

        static Material EmissiveAdditive(string name, Color color, float intensity)
        {
            var m = UnlitAdditive(name, null, new Color(color.r, color.g, color.b, 1f));
            m.SetColor("_BaseColor", new Color(color.r * intensity, color.g * intensity, color.b * intensity, 1f));
            return m;
        }
    }
}
