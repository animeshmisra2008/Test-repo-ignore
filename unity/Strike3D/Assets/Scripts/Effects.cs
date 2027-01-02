using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strike3D
{
    /// <summary>Runtime VFX factory: tracers, impacts, muzzle flashes, explosions, decals and debris.</summary>
    public class EffectsManager : MonoBehaviour
    {
        public static EffectsManager Instance { get; private set; }

        public static EffectsManager Create(Transform parent)
        {
            var go = new GameObject("Effects");
            go.transform.SetParent(parent, false);
            return go.AddComponent<EffectsManager>();
        }

        void Awake()
        {
            Instance = this;
        }

        // ------------------------------------------------------------------ tracer
        public void SpawnTracer(Vector3 from, Vector3 to, Color color, float width = 0.035f, float lifetime = 0.075f)
        {
            var go = new GameObject("Tracer");
            go.transform.position = from;
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startWidth = width;
            line.endWidth = width * 0.35f;
            line.numCapVertices = 2;
            line.useWorldSpace = true;
            line.sharedMaterial = MaterialLibrary.TracerMat;
            line.startColor = color;
            line.endColor = color;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            StartCoroutine(FadeAndDestroy(line, color, lifetime));
        }

        IEnumerator FadeAndDestroy(LineRenderer line, Color color, float lifetime)
        {
            float t = 0f;
            while (t < lifetime && line != null)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Clamp01(t / lifetime);
                Color c = color * k;
                c.a = k;
                line.startColor = c;
                line.endColor = c;
                yield return null;
            }
            if (line != null) Destroy(line.gameObject);
        }

        // ------------------------------------------------------------------ muzzle
        public void SpawnMuzzleFlash(Transform muzzle, Color color, float scale = 1f)
        {
            if (muzzle == null) return;
            Vector3 pos = muzzle.position;
            Quaternion rot = muzzle.rotation;

            var flash = CreateBurst(transform, pos, rot, MaterialLibrary.MuzzleMat, color, 7,
                0.04f, 0.09f, 1.5f, 4.5f, 0.12f, 0.32f, 0f, 0.02f, 16f, true);
            flash.transform.localScale = Vector3.one * scale;

            var sparks = CreateBurst(transform, pos, rot, MaterialLibrary.ParticleAdd,
                new Color(1f, 0.72f, 0.3f), 8, 0.1f, 0.25f, 3f, 9f, 0.025f, 0.055f, 0.6f, 0.02f, 22f, true);
            sparks.transform.localScale = Vector3.one * scale;

            SpawnFlashLight(pos + rot * Vector3.forward * 0.15f, color, 2.6f * scale, 8f, 0.07f);
        }

        // ------------------------------------------------------------------ impact
        public void SpawnImpact(Vector3 point, Vector3 normal, Color color, float scale = 1f, bool decal = true, bool enemyHit = false)
        {
            Quaternion rot = normal.sqrMagnitude > 0.001f ? Quaternion.LookRotation(normal) : Quaternion.identity;

            CreateBurst(transform, point + normal * 0.03f, rot, MaterialLibrary.ParticleAdd, color, enemyHit ? 14 : 10,
                0.12f, 0.34f, 2.2f, 8.5f, 0.035f, 0.085f, 1.2f, 0.03f, 38f, true);

            CreateBurst(transform, point + normal * 0.05f, rot, MaterialLibrary.ParticleSmoke,
                new Color(0.32f, 0.33f, 0.36f, 0.55f), 5, 0.3f, 0.65f, 0.25f, 0.9f, 0.16f, 0.36f, -0.04f, 0.05f, 55f, true);

            SpawnFlashLight(point + normal * 0.12f, color, enemyHit ? 1.6f : 1.1f, 4.5f, 0.06f);

            if (decal && !enemyHit)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                var col = quad.GetComponent<Collider>();
                if (col != null) Destroy(col);
                quad.name = "Impact Decal";
                quad.transform.position = point + normal * 0.012f;
                quad.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                float s = Random.Range(0.16f, 0.27f) * scale;
                quad.transform.localScale = new Vector3(s, s, 1f);
                var mr = quad.GetComponent<MeshRenderer>();
                mr.sharedMaterial = Random.value > 0.35f ? MaterialLibrary.DecalMat : MaterialLibrary.ScorchMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                Destroy(quad, 12f);
            }
        }

        // ------------------------------------------------------------------ explosion
        public void SpawnExplosion(Vector3 pos, Color color, float scale = 1f, bool heavy = false)
        {
            int sparksCount = heavy ? 34 : 24;
            CreateBurst(transform, pos, Quaternion.Euler(-90f, 0f, 0f), MaterialLibrary.ParticleAdd, color, sparksCount,
                0.3f, 0.8f, 3f, heavy ? 12f : 9f, 0.06f, 0.15f, 1.15f, 0.12f, 180f, false);

            CreateBurst(transform, pos, Quaternion.Euler(-90f, 0f, 0f), MaterialLibrary.ParticleAdd,
                new Color(1f, 0.9f, 0.72f, 1f), heavy ? 12 : 8, 0.1f, 0.22f, 1f, 3.2f, 0.35f, 0.7f, 0f, 0.1f, 180f, false);

            CreateBurst(transform, pos + Vector3.up * 0.2f, Quaternion.Euler(-90f, 0f, 0f), MaterialLibrary.ParticleSmoke,
                new Color(0.16f, 0.16f, 0.18f, 0.72f), heavy ? 16 : 11, 0.65f, 1.55f, 0.4f, 1.7f, 0.45f, 1.0f, -0.05f, 0.3f, 180f, false);

            // Shockwave ring of low sparks.
            CreateBurst(transform, pos + Vector3.up * 0.15f, Quaternion.identity, MaterialLibrary.ParticleAdd, color * 0.9f, heavy ? 22 : 14,
                0.25f, 0.5f, 5f, heavy ? 11f : 8f, 0.05f, 0.09f, 0.3f, 0.4f, 180f, false);

            SpawnFlashLight(pos + Vector3.up * 0.5f, color, heavy ? 6f : 4f, heavy ? 12f : 9f, 0.14f);

            // Physical debris chunks.
            int chunks = heavy ? 7 : 4;
            Material chunkMat = heavy ? MaterialLibrary.BruteArmorDark : MaterialLibrary.GunmetalDark;
            for (int i = 0; i < chunks; i++)
            {
                var chunk = GameObject.CreatePrimitive(Random.value > 0.5f ? PrimitiveType.Cube : PrimitiveType.Sphere);
                chunk.name = "Debris";
                chunk.transform.position = pos + Vector3.up * Random.Range(0.3f, 1.1f) + Random.insideUnitSphere * 0.2f;
                float s = Random.Range(0.07f, 0.17f) * scale;
                chunk.transform.localScale = new Vector3(s, s * Random.Range(0.6f, 1.4f), s);
                chunk.GetComponent<MeshRenderer>().sharedMaterial = chunkMat;
                var rb = chunk.AddComponent<Rigidbody>();
                rb.mass = 0.25f;
                Vector3 dir = (Vector3.up * 0.9f + Random.insideUnitSphere * 0.8f).normalized;
                rb.velocity = dir * Random.Range(3f, 7f) * scale;
                rb.angularVelocity = Random.insideUnitSphere * 14f;
                Destroy(chunk, 3.2f);
            }

            StartCoroutine(ShakeNearPlayer(pos, heavy ? 0.35f : 0.2f, heavy ? 0.35f : 0.22f));
        }

        IEnumerator ShakeNearPlayer(Vector3 pos, float strength, float duration)
        {
            var player = PlayerController.Instance;
            if (player == null || player.CameraTransform == null) yield break;
            float dist = Vector3.Distance(player.transform.position, pos);
            float falloff = Mathf.Clamp01(1f - dist / 22f);
            if (falloff <= 0f) yield break;
            player.AddCameraShake(strength * falloff, duration);
        }

        // ------------------------------------------------------------------ pickups / spawn
        public void SpawnPickupBurst(Vector3 pos, Color color)
        {
            CreateBurst(transform, pos, Quaternion.identity, MaterialLibrary.PickupBurstMat, color, 16,
                0.25f, 0.6f, 1.2f, 3.8f, 0.05f, 0.13f, -0.15f, 0.2f, 180f, false);
            SpawnFlashLight(pos, color, 1.8f, 5f, 0.16f);
        }

        public void SpawnSpawnPuff(Vector3 pos, Color color)
        {
            CreateBurst(transform, pos + Vector3.up * 0.15f, Quaternion.Euler(-90f, 0f, 0f), MaterialLibrary.ParticleSmoke,
                new Color(color.r * 0.4f, color.g * 0.4f, color.b * 0.4f, 0.7f), 12, 0.45f, 1.0f, 0.8f, 2.4f, 0.4f, 0.9f, -0.03f, 0.4f, 180f, false);
            CreateBurst(transform, pos + Vector3.up * 0.2f, Quaternion.identity, MaterialLibrary.ParticleAdd, color, 14,
                0.2f, 0.55f, 1.6f, 4.8f, 0.05f, 0.11f, 0.2f, 0.35f, 180f, false);
            SpawnFlashLight(pos + Vector3.up * 0.6f, color, 2.6f, 6.5f, 0.22f);
        }

        public void SpawnSteam(Vector3 pos, Vector3 dir)
        {
            var go = new GameObject("Steam");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 0.6f, 0.72f, 0.24f), new Color(0.6f, 0.68f, 0.78f, 0.12f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;
            main.gravityModifier = -0.03f;
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 4.5f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.03f;
            shape.rotation = Quaternion.LookRotation(dir).eulerAngles;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = MaterialLibrary.ParticleSmoke;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ------------------------------------------------------------------ helpers
        ParticleSystem CreateBurst(Transform parent, Vector3 pos, Quaternion rot, Material mat, Color color, int count,
            float lifeMin, float lifeMax, float speedMin, float speedMax, float sizeMin, float sizeMax,
            float gravity, float radius, float angle, bool cone)
        {
            var go = new GameObject("Burst");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.12f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(color, color * 0.85f);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(64, count + 8);
            main.stopAction = ParticleSystemStopAction.None;

            var em = ps.emission;
            em.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = cone ? ParticleSystemShapeType.Cone : ParticleSystemShapeType.Sphere;
            shape.angle = angle;
            shape.radius = radius;
            if (cone) shape.length = 5f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            Color c0 = color;
            Color c1 = color * 0.65f;
            c1.a = color.a * 0.65f;
            grad.SetKeys(
                new[] { new GradientColorKey(c0, 0f), new GradientColorKey(c1, 0.55f), new GradientColorKey(new Color(0.2f, 0.2f, 0.2f), 1f) },
                new[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(color.a * 0.75f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.6f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.15f)));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingFudge = 2f;

            ps.Play();
            ps.Emit(count);
            Destroy(go, lifeMax + 0.5f);
            return ps;
        }

        public void SpawnFlashLight(Vector3 pos, Color color, float intensity, float range, float duration)
        {
            var go = new GameObject("Flash Light");
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            var fader = go.AddComponent<FlashLightFade>();
            fader.Setup(light, intensity, duration);
        }
    }

    public class FlashLightFade : MonoBehaviour
    {
        Light lightSource;
        float startIntensity;
        float duration;
        float elapsed;

        public void Setup(Light l, float intensity, float dur)
        {
            lightSource = l;
            startIntensity = intensity;
            duration = Mathf.Max(0.01f, dur);
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float k = 1f - Mathf.Clamp01(elapsed / duration);
            if (lightSource != null) lightSource.intensity = startIntensity * k * k;
            if (elapsed >= duration) Destroy(gameObject);
        }
    }
}
