using UnityEngine;
using UnityEngine.Rendering;

namespace Strike3D
{
    /// <summary>Enemy plasma projectile with a light, glow core and particle trail.</summary>
    public class PlasmaBolt : MonoBehaviour
    {
        public const float LifeTime = 2.4f;

        Vector3 velocity;
        float damage;
        float life;
        Color glowColor;
        bool heavy;

        public static PlasmaBolt Spawn(Vector3 origin, Vector3 direction, float speed, float damage, Color color, bool heavy)
        {
            var go = new GameObject(heavy ? "BruteBolt" : "PlasmaBolt");
            var gm = GameManager.Instance;
            if (gm != null && gm.ProjectileRoot != null)
                go.transform.SetParent(gm.ProjectileRoot, false);
            go.transform.position = origin;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector3.forward;
            go.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            var bolt = go.AddComponent<PlasmaBolt>();
            bolt.velocity = direction.normalized * speed;
            bolt.damage = damage;
            bolt.life = LifeTime;
            bolt.glowColor = color;
            bolt.heavy = heavy;
            bolt.BuildVisual();
            return bolt;
        }

        void BuildVisual()
        {
            Material mat = heavy ? MaterialLibrary.PlasmaBruteMat : MaterialLibrary.PlasmaGruntMat;
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Core";
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(transform, false);
            core.transform.localScale = new Vector3(heavy ? 0.22f : 0.16f, heavy ? 0.22f : 0.16f, heavy ? 0.44f : 0.32f);
            var mr = core.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.14f;
            trail.startWidth = heavy ? 0.26f : 0.18f;
            trail.endWidth = 0.01f;
            trail.minVertexDistance = 0.06f;
            trail.sharedMaterial = mat;
            trail.startColor = new Color(glowColor.r * 1.6f, glowColor.g * 1.6f, glowColor.b * 1.6f, 0.85f);
            trail.endColor = new Color(glowColor.r, glowColor.g, glowColor.b, 0f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.textureMode = LineTextureMode.Stretch;
            trail.alignment = LineAlignment.View;

            var lightGo = new GameObject("BoltLight");
            lightGo.transform.SetParent(transform, false);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = glowColor;
            l.intensity = heavy ? 3.2f : 2.3f;
            l.range = heavy ? 4.5f : 3.4f;
            l.shadows = LightShadows.None;
        }

        void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return;

            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0f)
            {
                Impact(transform.position, -velocity.normalized, null);
                return;
            }

            Vector3 pos = transform.position;
            float step = velocity.magnitude * dt;
            if (step <= 0.0001f) return;
            Vector3 dir = velocity / velocity.magnitude;
            int mask = (1 << 0) | (1 << 11);
            RaycastHit hit;
            if (Physics.SphereCast(pos, heavy ? 0.12f : 0.08f, dir, out hit, step, mask, QueryTriggerInteraction.Ignore))
            {
                var pc = hit.collider.GetComponentInParent<PlayerController>();
                Transform t = transform;
                t.position = hit.point;
                Impact(hit.point, hit.normal, pc);
                return;
            }

            transform.position = pos + dir * step;
        }

        void Impact(Vector3 point, Vector3 normal, PlayerController hitPlayer)
        {
            if (hitPlayer != null && hitPlayer.Alive)
            {
                hitPlayer.TakeDamage(damage, transform.position - velocity.normalized);
            }

            if (EffectsManager.Instance != null)
            {
                EffectsManager.Instance.SpawnImpact(point, normal.sqrMagnitude > 0.01f ? normal : Vector3.up, glowColor, heavy ? 1.5f : 1.1f, false, false);
                EffectsManager.Instance.SpawnFlashLight(point + normal * 0.2f, glowColor, heavy ? 2.8f : 2f, 5f, 0.12f);
            }
            if (GameAudio.Instance != null)
                GameAudio.Instance.PlayAt(Sfx.Hit, point, heavy ? 0.5f : 0.35f, heavy ? 0.65f : 0.85f, 0.1f, 28f);

            Destroy(gameObject);
        }
    }
}
