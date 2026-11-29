using System.Collections;
using UnityEngine;

namespace LiminalEscape
{
    /// <summary>
    /// Called when any enemy (EnemyPatrolChase or ClownWeepingStalker) dies.
    /// Blasts a large burst of dark-red liquid particles that splatter and drip,
    /// leaves a blood pool on the floor. The enemy body is removed by its controller.
    /// </summary>
    public static class EnemyDeathFx
    {
        // ── Material cache ───────────────────────────────────────────────────────
        static Material _bloodParticleMat;
        static Material _poolMat;
        static Material _dropletMat;

        static Material BloodParticleMat()
        {
            if (_bloodParticleMat) return _bloodParticleMat;
            var shader = Shader.Find("Particles/Standard Unlit")
                      ?? Shader.Find("Particles/Alpha Blended")
                      ?? Shader.Find("Standard");
            _bloodParticleMat = new Material(shader);
            _bloodParticleMat.color = new Color(.55f, .01f, .02f, .92f);
            return _bloodParticleMat;
        }

        static Material PoolMat()
        {
            if (_poolMat) return _poolMat;
            _poolMat = new Material(Shader.Find("Standard"));
            _poolMat.color = new Color(.12f, .004f, .008f, 1f);
            _poolMat.SetFloat("_Metallic", 0f);
            _poolMat.SetFloat("_Glossiness", .55f);   // slightly wet sheen
            return _poolMat;
        }

        static Material DropletMat()
        {
            if (_dropletMat) return _dropletMat;
            _dropletMat = new Material(Shader.Find("Standard"));
            _dropletMat.color = new Color(.28f, .007f, .012f, 1f);
            _dropletMat.SetFloat("_Metallic", 0f);
            _dropletMat.SetFloat("_Glossiness", .6f);
            return _dropletMat;
        }

        // ── Entry point ──────────────────────────────────────────────────────────
        public static void Spawn(Vector3 position)
        {
            var root = new GameObject("BloodBurst");
            root.transform.position = position + Vector3.up * 0.9f;

            // 1. Main burst — large, fast, outward spray
            CreateBurst(root.transform, position + Vector3.up * 0.9f,
                count: 120, minSpeed: 3f, maxSpeed: 9f,
                minSize: 0.06f, maxSize: 0.22f,
                radius: 0.35f, lifetime: 0.9f, gravity: 1.2f);

            // 2. Fine mist — smaller lingering droplets
            CreateBurst(root.transform, position + Vector3.up * 1.1f,
                count: 80, minSpeed: 1.2f, maxSpeed: 4f,
                minSize: 0.02f, maxSize: 0.09f,
                radius: 0.2f, lifetime: 1.5f, gravity: 0.5f);

            // 3. Upward geyser squirt
            CreateDirectionalBurst(root.transform, position + Vector3.up * 0.8f,
                direction: Vector3.up, spread: 35f,
                count: 40, minSpeed: 4f, maxSpeed: 11f,
                minSize: 0.05f, maxSize: 0.18f,
                lifetime: 1.1f, gravity: 1.8f);

            // 4. Floor splash ring — flat outward at ground level
            CreateDirectionalBurst(root.transform, position + Vector3.up * 0.05f,
                direction: Vector3.up * 0.1f + Vector3.forward, spread: 85f,
                count: 55, minSpeed: 1.5f, maxSpeed: 5f,
                minSize: 0.04f, maxSize: 0.14f,
                lifetime: 0.65f, gravity: 2.2f);

            // 5. Blood pool decal on floor
            SpawnBloodPool(position);

            // Short-lived physics droplets give the liquid blast weight.
            ScatterDroplets(position, 18);

            Object.Destroy(root, 4f);
        }

        // ── Particle helpers ─────────────────────────────────────────────────────
        static void CreateBurst(Transform parent, Vector3 worldPos,
            int count, float minSpeed, float maxSpeed,
            float minSize, float maxSize,
            float radius, float lifetime, float gravity)
        {
            var go = new GameObject("PS_burst");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.4f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.50f, .012f, .020f, .95f),
                new Color(.65f, .006f, .010f, .88f));
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;

            // Blood drips downward and slows: size shrinks over lifetime
            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.65f), new Keyframe(1f, 0.3f)));

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.material = BloodParticleMat();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            ps.Play();
        }

        static void CreateDirectionalBurst(Transform parent, Vector3 worldPos,
            Vector3 direction, float spread,
            int count, float minSpeed, float maxSpeed,
            float minSize, float maxSize,
            float lifetime, float gravity)
        {
            var go = new GameObject("PS_directional");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.LookRotation(direction == Vector3.zero ? Vector3.up : direction);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.4f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.5f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.48f, .010f, .016f, .90f),
                new Color(.62f, .005f, .008f, .80f));
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = spread;
            shape.radius = 0.1f;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.material = BloodParticleMat();

            ps.Play();
        }

        // ── Blood pool ───────────────────────────────────────────────────────────
        static void SpawnBloodPool(Vector3 position)
        {
            // Cast downward to stick to actual floor geometry
            Vector3 poolPos = position;
            if (Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out var hit, 2f))
                poolPos = hit.point + Vector3.up * 0.008f;

            // Main pool
            var pool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pool.name = "BloodPool";
            pool.transform.position = poolPos;
            pool.transform.localScale = new Vector3(1.2f, 0.006f, 1.2f);
            pool.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            pool.GetComponent<Renderer>().sharedMaterial = PoolMat();
            pool.GetComponent<Collider>().enabled = false;
            Object.Destroy(pool.GetComponent<Collider>());

            // Smaller satellite splatter patches
            for (int i = 0; i < 4; i++)
            {
                Vector2 offset2D = Random.insideUnitCircle * 0.75f;
                Vector3 splatPos = poolPos + new Vector3(offset2D.x, 0f, offset2D.y);
                float r = Random.Range(0.18f, 0.55f);
                var splat = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                splat.name = "BloodSplat";
                splat.transform.position = splatPos;
                splat.transform.localScale = new Vector3(r, 0.004f, r);
                splat.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                splat.GetComponent<Renderer>().sharedMaterial = PoolMat();
                splat.GetComponent<Collider>().enabled = false;
                Object.Destroy(splat.GetComponent<Collider>());
            }
        }

        // ── Rigidbody blood droplets ─────────────────────────────────────────────
        static void ScatterDroplets(Vector3 position, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = "Droplet";
                sphere.transform.position = position + Vector3.up * 0.9f;
                float s = Random.Range(0.04f, 0.14f);
                sphere.transform.localScale = Vector3.one * s;
                sphere.GetComponent<Renderer>().sharedMaterial = DropletMat();

                var rb = sphere.AddComponent<Rigidbody>();
                rb.mass = 0.01f;
                rb.linearDamping = 0.4f;
                Vector3 impulse = Random.insideUnitSphere.normalized
                    * Random.Range(1.5f, 7f)
                    + Vector3.up * Random.Range(1f, 5f);
                rb.AddForce(impulse, ForceMode.Impulse);

                // After landing, convert to a small decal
                var tracker = sphere.AddComponent<DropletTracker>();
                tracker.poolMat = PoolMat();

                Object.Destroy(sphere, 2f);
            }
        }
    }

    /// <summary>
    /// Attached to each physics droplet. Detects when it hits the floor
    /// and swaps to a flat splatter decal.
    /// </summary>
    public sealed class DropletTracker : MonoBehaviour
    {
        public Material poolMat;
        bool landed;

        void OnCollisionEnter(Collision col)
        {
            if (landed) return;
            landed = true;

            // Flatten into a floor-stain
            var rb = GetComponent<Rigidbody>();
            if (rb)
            {
                rb.linearVelocity = Vector3.zero;
                rb.isKinematic = true;
            }

            var c = GetComponent<Collider>();
            if (c) c.enabled = false;

            float r = Random.Range(0.08f, 0.26f);
            transform.localScale = new Vector3(r, 0.004f, r);
            transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            transform.position = col.GetContact(0).point + Vector3.up * 0.004f;
            GetComponent<Renderer>().sharedMaterial = poolMat;

            // Self-destruct after a while
            Destroy(this);
            Destroy(gameObject, 2f);
        }
    }
}
