using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Single-system pooled 2D particle atmosphere controller strictly using Art Bible §3 palette colors:
    /// - Ambient drifting motes tailored per biome (spores, rising embers, frost crystals, mystic temple dust)
    /// - Zero-allocation EmitBurst() system for coins, hits, stomps, enemy deaths, landing puffs, and milestones.
    /// Uses Sprites/Default (transparent) and sortingOrder 26 so particles draw cleanly above world sprites and below UI.
    /// </summary>
    public class BiomeAtmosphereController : MonoBehaviour
    {
        public static BiomeAtmosphereController Instance { get; private set; }

        [SerializeField] private ParticleSystem ambientSystem;
        [SerializeField] private ParticleSystem burstSystem;

        private Transform _camTransform;
        private Material _particleMat;
        private BiomeType _currentBiome = BiomeType.ForgottenCaverns;

        public int AmbientParticleCount => ambientSystem != null ? ambientSystem.particleCount : 0;
        public int BurstParticleCount => burstSystem != null ? burstSystem.particleCount : 0;
        public BiomeType CurrentBiome => _currentBiome;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureSystems();
        }

        private void OnEnable()
        {
            GameEvents.OnBiomeChanged += HandleBiomeChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnBiomeChanged -= HandleBiomeChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_particleMat != null) Destroy(_particleMat);
        }

        private void Start()
        {
            if (Camera.main != null) _camTransform = Camera.main.transform;
            ApplyBiome(BiomeType.ForgottenCaverns);
        }

        private void LateUpdate()
        {
            if (_camTransform == null)
            {
                if (Camera.main != null) _camTransform = Camera.main.transform;
                else return;
            }
            if (ambientSystem != null)
            {
                var p = _camTransform.position;
                ambientSystem.transform.position = new Vector3(p.x, p.y, 0f);
            }
        }

        private void EnsureSystems()
        {
            if (_particleMat == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader != null) _particleMat = new Material(shader);
            }

            if (ambientSystem == null)
            {
                var go = new GameObject("AmbientParticles");
                go.transform.SetParent(transform, false);
                ambientSystem = go.AddComponent<ParticleSystem>();
                var rend = go.GetComponent<ParticleSystemRenderer>();
                rend.sortingOrder = 26;
                if (_particleMat != null) rend.material = _particleMat;

                var main = ambientSystem.main;
                main.loop = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 40;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 5.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.17f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);

                var emission = ambientSystem.emission;
                emission.rateOverTime = 7f;

                var shape = ambientSystem.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(11.0f, 20.0f, 0.2f);

                var sol = ambientSystem.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0f),
                    new Keyframe(0.18f, 1f),
                    new Keyframe(0.75f, 0.9f),
                    new Keyframe(1f, 0f)));

                ambientSystem.Play();
            }

            if (burstSystem == null)
            {
                var go = new GameObject("BurstParticles");
                go.transform.SetParent(transform, false);
                burstSystem = go.AddComponent<ParticleSystem>();
                var rend = go.GetComponent<ParticleSystemRenderer>();
                rend.sortingOrder = 28;
                if (_particleMat != null) rend.material = _particleMat;

                var main = burstSystem.main;
                main.loop = false;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 128;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.58f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.20f);
                main.gravityModifier = 0.65f;

                var emission = burstSystem.emission;
                emission.rateOverTime = 0f;

                var sol = burstSystem.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 1f),
                    new Keyframe(1f, 0f)));

                var col = burstSystem.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
                col.color = grad;
            }
        }

        private void HandleBiomeChanged(BiomeType biome, string _)
        {
            ApplyBiome(biome);
        }

        public void ApplyBiome(BiomeType biome)
        {
            _currentBiome = biome;
            EnsureSystems();
            if (ambientSystem == null) return;

            var main = ambientSystem.main;
            var vel = ambientSystem.velocityOverLifetime;
            vel.enabled = true;
            // Set all 3 axes to the same constant mode to avoid curve mode warnings
            vel.space = ParticleSystemSimulationSpace.World;

            var emission = ambientSystem.emission;

            switch (biome)
            {
                case BiomeType.MagmaDepths:
                    // Rising glowing volcanic embers & ash sparks
                    main.startColor = new ParticleSystem.MinMaxGradient(Hex(0xFFA229), Hex(0xFF465F));
                    vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
                    vel.y = new ParticleSystem.MinMaxCurve(0.95f, 2.25f);
                    vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                    emission.rateOverTime = 11f;
                    break;

                case BiomeType.FrozenAbyss:
                    // Crisp drifting frost crystals & diagonal snow
                    main.startColor = new ParticleSystem.MinMaxGradient(Hex(0x9BE4F5), Hex(0xF0E9FF));
                    vel.x = new ParticleSystem.MinMaxCurve(-0.85f, -0.25f);
                    vel.y = new ParticleSystem.MinMaxCurve(-1.4f, -0.55f);
                    vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                    emission.rateOverTime = 12f;
                    break;

                case BiomeType.AncientRuins:
                    // Mystic floating gold & muted-purple temple dust
                    main.startColor = new ParticleSystem.MinMaxGradient(Hex(0xCFB572), Hex(0x665078));
                    vel.x = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
                    vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
                    vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                    emission.rateOverTime = 8f;
                    break;

                default:
                    // Forgotten Caverns: bioluminescent cyan & moss spores
                    main.startColor = new ParticleSystem.MinMaxGradient(Hex(0x62D8E8), Hex(0x73965A));
                    vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
                    vel.y = new ParticleSystem.MinMaxCurve(-0.35f, 0.30f);
                    vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                    emission.rateOverTime = 8f;
                    break;
            }
        }

        public void EmitBurst(Vector3 worldPos, Color color, int count = 10, float speed = 3.2f, float sizeMin = 0.08f, float sizeMax = 0.18f)
        {
            EnsureSystems();
            if (burstSystem == null || count <= 0) return;

            // Clamp burst count so mid-range mobile GPUs never drop frames
            int safeCount = Mathf.Min(count, 24);
            var ep = new ParticleSystem.EmitParams
            {
                applyShapeToPosition = false,
                startColor = color
            };

            for (int i = 0; i < safeCount; i++)
            {
                float angle = (i / (float)safeCount) * Mathf.PI * 2f + Random.Range(-0.28f, 0.28f);
                float mag = Random.Range(speed * 0.45f, speed * 1.15f);
                ep.position = worldPos + new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.12f, 0.12f), 0f);
                ep.velocity = new Vector3(Mathf.Cos(angle) * mag, Mathf.Sin(angle) * mag, 0f);
                ep.startSize = Random.Range(sizeMin, sizeMax);
                ep.startLifetime = Random.Range(0.28f, 0.56f);
                burstSystem.Emit(ep, 1);
            }
        }

        public void EmitLandingPuff(Vector3 worldPos, Color color)
        {
            EnsureSystems();
            if (burstSystem == null) return;
            var ep = new ParticleSystem.EmitParams { startColor = color };
            for (int i = 0; i < 6; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                ep.position = worldPos + new Vector3(side * Random.Range(0.08f, 0.35f), 0f, 0f);
                ep.velocity = new Vector3(side * Random.Range(1.0f, 2.4f), Random.Range(0.35f, 1.1f), 0f);
                ep.startSize = Random.Range(0.09f, 0.15f);
                ep.startLifetime = Random.Range(0.22f, 0.36f);
                burstSystem.Emit(ep, 1);
            }
        }

        public void EmitCelebrationCone(Vector3 worldPos)
        {
            EmitBurst(worldPos, Hex(0xFFC857), 10, 4.4f, 0.12f, 0.22f);
            EmitBurst(worldPos, Hex(0x62D8E8), 8, 3.8f, 0.10f, 0.20f);
            EmitBurst(worldPos, Hex(0xEF5967), 6, 3.5f, 0.10f, 0.18f);
        }

        public static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }
    }
}
