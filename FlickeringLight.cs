using UnityEngine;

namespace LiminalEscape
{
    public sealed class FlickeringLight : MonoBehaviour
    {
        public Light targetLight;
        public Renderer fixtureRenderer;
        public float baseIntensity = .4f;
        public float flickerSpeed = 9f;
        public float blackoutChance = .12f;
        public Color onEmission = new Color(.85f, .82f, .62f);

        float seed;
        float blackoutUntil;
        Material fixtureMat;

        void OnEnable()
        {
            if (!targetLight) targetLight = GetComponent<Light>();
            seed = Mathf.Abs(transform.position.x * 13.37f + transform.position.z * 7.91f) % 100f;
            if (fixtureRenderer) fixtureMat = fixtureRenderer.material;
        }

        void Update()
        {
            if (!targetLight) return;

            if (Time.time < blackoutUntil)
            {
                targetLight.intensity = baseIntensity * .05f;
                ApplyFixtureEmission(.05f);
                return;
            }

            float n = Mathf.PerlinNoise(seed, Time.time * flickerSpeed);
            if (n < blackoutChance && Mathf.PerlinNoise(seed + 17f, Time.time * 23f) < .35f)
            {
                blackoutUntil = Time.time + .08f + (n * 1.4f);
                return;
            }

            float factor = Mathf.Lerp(.35f, 1.15f, n);
            targetLight.intensity = baseIntensity * factor;
            ApplyFixtureEmission(factor);
        }

        void ApplyFixtureEmission(float factor)
        {
            if (!fixtureMat) return;
            fixtureMat.color = Color.Lerp(new Color(.12f, .12f, .1f), onEmission, Mathf.Clamp01(factor));
        }
    }
}
