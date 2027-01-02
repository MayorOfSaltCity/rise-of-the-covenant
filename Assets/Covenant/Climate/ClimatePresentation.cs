using UnityEngine;
using UnityEngine.Rendering;
using Covenant.Performance;

namespace Covenant.Climate
{
    public sealed class ClimatePresentation : MonoBehaviour
    {
        [SerializeField] ClimateDirector climate;
        [SerializeField] Light sun;
        [SerializeField] ParticleSystem rain, snow;
        [SerializeField] WindZone wind;
        [SerializeField] Gradient sunlight;
        [SerializeField] AnimationCurve daylight = AnimationCurve.Linear(0, 0, 1, 1);
        [SerializeField, Min(0)] float maxParticles = 300;

        ParticleSystem runtimeRain, runtimeFineRain, runtimeSnow;
        Material precipitationMaterial;
        Material rainMaterial;
        Texture2D precipitationTexture, rainTexture;
        float nextBudget;
        PerformanceTier renderTier;
        Material budgetMaterial;
        PerformanceTier budgetShaderTier;

        // Older assembled worlds have a climate director but no authored precipitation emitters.
        // Retain authored references and only create the missing presentation.
        public void EnsureRuntimeBinding(ClimateDirector director)
        {
            if (climate != null) climate.Updated -= Apply;
            climate = director;
            if (rain == null) rain = runtimeRain = CreateEmitter(false);
            if (runtimeRain != null && rain == runtimeRain && runtimeFineRain == null)
                runtimeFineRain = CreateEmitter(false, true);
            if (snow == null) snow = runtimeSnow = CreateEmitter(true);
            if (isActiveAndEnabled && climate != null)
            {
                climate.Updated += Apply;
                Apply(climate.Current);
            }
        }

        void OnEnable()
        {
            if (climate == null) return;
            climate.Updated += Apply;
            Apply(climate.Current);
        }

        void OnDisable()
        {
            if (climate != null) climate.Updated -= Apply;
            Set(rain, 0, runtimeRain != null && rain == runtimeRain, false);
            Set(runtimeFineRain, 0, true, false);
            Set(snow, 0, runtimeSnow != null && snow == runtimeSnow, true);
        }

        void OnDestroy()
        {
            if (runtimeRain != null) Destroy(runtimeRain.gameObject);
            if (runtimeFineRain != null) Destroy(runtimeFineRain.gameObject);
            if (runtimeSnow != null) Destroy(runtimeSnow.gameObject);
            if (precipitationMaterial != null) Destroy(precipitationMaterial);
            if (rainMaterial != null) Destroy(rainMaterial);
            if (rainTexture != null) Destroy(rainTexture);
            if (precipitationTexture != null) Destroy(precipitationTexture);
        }

        void Apply(WeatherState w)
        {
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(w.Hour * 15 - 90, 170, 0);
                float t = Mathf.Clamp01(Mathf.Sin((w.Hour - 6) * Mathf.PI / 12));
                sun.intensity = Mathf.Max(0, daylight.Evaluate(t)) * (1 - w.CloudCover * .65f);
                if (sunlight != null) sun.color = sunlight.Evaluate(w.Hour / 24);
            }

            var camera = Camera.main;
            UpdateRuntimeEmitter(runtimeRain, camera, w, false);
            UpdateRuntimeEmitter(runtimeFineRain, camera, w, false);
            UpdateRuntimeEmitter(runtimeSnow, camera, w, true);
            bool generatedRain = runtimeRain != null && rain == runtimeRain;
            bool generatedSnow = runtimeSnow != null && snow == runtimeSnow;
            float rainIntensity = w.Precipitation == Precipitation.Rain && (!generatedRain || camera != null) ? w.Intensity : 0;
            Set(rain, rainIntensity, generatedRain, false, runtimeFineRain != null ? 540f : 1500f);
            Set(runtimeFineRain, generatedRain ? rainIntensity : 0, true, false, 960f);
            Set(snow, w.Precipitation == Precipitation.Snow && (!generatedSnow || camera != null) ? w.Intensity : 0, generatedSnow, true);

            if (wind != null)
            {
                wind.windMain = w.WindSpeed;
                wind.transform.rotation = Quaternion.Euler(0, w.WindDirection, 0);
            }
        }

        void LateUpdate()
        {
            if(Time.unscaledTime>=nextBudget)
            {
                nextBudget=Time.unscaledTime+.5f;renderTier=MobilePerformance.RenderTier;
                if(rainMaterial!=null&&(budgetMaterial!=rainMaterial||budgetShaderTier!=renderTier))
                {
                    budgetMaterial=rainMaterial;budgetShaderTier=renderTier;
                    var shader=Resources.Load<Shader>(renderTier==PerformanceTier.High?"CovenantRainDroplet":"CovenantDebris");
                    if(shader!=null&&shader.isSupported&&rainMaterial.shader!=shader)rainMaterial.shader=shader;
                }
                if(climate!=null)Apply(climate.Current);
            }
            if((runtimeRain==null||!runtimeRain.isPlaying)&&(runtimeFineRain==null||!runtimeFineRain.isPlaying)&&(runtimeSnow==null||!runtimeSnow.isPlaying))return;
            // Position only the emitters, never the particles already falling in world space.
            var camera = Camera.main;
            if (camera == null) return;
            if (runtimeRain != null && runtimeRain.isPlaying) runtimeRain.transform.position = camera.transform.position + Vector3.up * 8f;
            if (runtimeFineRain != null && runtimeFineRain.isPlaying) runtimeFineRain.transform.position = camera.transform.position + Vector3.up * 8f;
            if (runtimeSnow != null && runtimeSnow.isPlaying) runtimeSnow.transform.position = camera.transform.position + Vector3.up * 5f;
        }

        static void UpdateRuntimeEmitter(ParticleSystem system, Camera camera, WeatherState w, bool isSnow)
        {
            if (system == null || camera == null) return;
            system.transform.position = camera.transform.position + Vector3.up * (isSnow ? 5f : 8f);
            float angle = w.WindDirection * Mathf.Deg2Rad;
            float drift = Mathf.Clamp(w.WindSpeed, 0, 20) * (isSnow ? .45f : .25f);
            float x = Mathf.Sin(angle) * drift, z = Mathf.Cos(angle) * drift;
            var velocity = system.velocityOverLifetime;
            velocity.x = new ParticleSystem.MinMaxCurve(x - .25f, x + .25f);
            velocity.z = new ParticleSystem.MinMaxCurve(z - .25f, z + .25f);
        }

        ParticleSystem CreateEmitter(bool isSnow, bool fineRain = false)
        {
            if (isSnow ? !EnsureParticleMaterial() : !EnsureRainMaterial()) return null;

            var obj = new GameObject(isSnow ? "Climate snow (runtime)" : fineRain ? "Climate fine rain (runtime)" : "Climate rain (runtime)");
            obj.transform.SetParent(transform, false);
            obj.transform.rotation = Quaternion.identity;
            var system = obj.AddComponent<ParticleSystem>();
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0;
            main.startLifetime = isSnow ? new ParticleSystem.MinMaxCurve(4f, 6f) : fineRain ? new ParticleSystem.MinMaxCurve(1.8f, 2.2f) : new ParticleSystem.MinMaxCurve(1.1f, 1.5f);
            if (isSnow)
            {
                main.startSize = new ParticleSystem.MinMaxCurve(.035f, .095f);
                main.startColor = new Color(.94f, .97f, 1f, .92f);
            }
            else
            {
                // Two mass bands of flat sprites: fine droplets are smaller and fall more slowly.
                // No stretched billboards or rain meshes.
                main.startSize = fineRain ? new ParticleSystem.MinMaxCurve(.045f, .07f) : new ParticleSystem.MinMaxCurve(.075f, .115f);
                main.startColor = new Color(.94f, .98f, 1f, fineRain ? .60f : .70f);
            }
            main.gravityModifier = 0;
            main.maxParticles = isSnow ? 2200 : fineRain ? 2200 : 1000;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24f, .3f, 24f);
            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0;

            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = isSnow ? new ParticleSystem.MinMaxCurve(-2.4f, -1.4f) : fineRain ? new ParticleSystem.MinMaxCurve(-9f, -6f) : new ParticleSystem.MinMaxCurve(-15f, -11f);

            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .08f), new GradientAlphaKey(1, .85f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;

            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = isSnow ? precipitationMaterial : rainMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return system;
        }

        bool EnsureRainMaterial()
        {
            if (rainMaterial != null) return true;
            var shader = Resources.Load<Shader>(MobilePerformance.RenderTier==PerformanceTier.High?"CovenantRainDroplet":"CovenantDebris");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("Covenant rain refraction shader is unavailable; using visible droplet sprite.", this);
                shader = Resources.Load<Shader>("CovenantDebris");
                if (shader == null || !shader.isSupported) return false;
            }

            // A real alpha sprite keeps droplets recognisable even if the screen grab has no contrast.
            const int size = 64;
            rainTexture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
                { name = "Climate water droplet", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size - .5f, v = (y + .5f) / size;
                    float t = Mathf.Clamp01((v - .05f) / .90f);
                    float width = .42f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * t)), .65f) * (1 - .60f * t);
                    float edge = Mathf.Abs(u) / Mathf.Max(.001f, width);
                    float coverage = Mathf.Clamp01((width - Mathf.Abs(u)) * size);
                    if (v <= .05f || v >= .95f) coverage = 0;
                    float rim = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.58f, .94f, edge));
                    float highlight = rim * Mathf.Clamp01(.55f - u * 2);
                    float shade = Mathf.Lerp(.43f, 1f, highlight);
                    pixels[y * size + x] = new Color(shade, shade, shade, coverage * Mathf.Lerp(.43f, .95f, rim));
                }
            rainTexture.SetPixels(pixels);
            rainTexture.Apply(false, true);
            rainMaterial = new Material(shader) { name = "Climate rain (runtime)", mainTexture = rainTexture };
            return true;
        }

        bool EnsureParticleMaterial()
        {
            if (precipitationMaterial != null) return true;
            var shader = Resources.Load<Shader>("CovenantDebris");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("Covenant precipitation particle shader is unavailable.", this);
                return false;
            }
            const int size = 32;
            precipitationTexture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
                { name = "Climate precipitation sprite", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size * 2f - 1f, v = (y + .5f) / size * 2f - 1f;
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - u * u - v * v), 1.25f);
                    pixels[y * size + x] = new Color(1, 1, 1, alpha);
                }
            precipitationTexture.SetPixels(pixels);
            precipitationTexture.Apply(false, true);
            precipitationMaterial = new Material(shader) { name = "Climate precipitation (runtime)", mainTexture = precipitationTexture };
            return true;
        }

        void Set(ParticleSystem system, float intensity, bool generated, bool isSnow, float generatedRainRate = 1500f)
        {
            if (system == null) return;
            float density=renderTier==PerformanceTier.Low?.30f:renderTier==PerformanceTier.Balanced?.55f:.80f;
            if(generated)
            {
                var main=system.main;
                int cap=isSnow?1800:system==runtimeFineRain?1100:500;
                main.maxParticles=Mathf.Max(1,Mathf.RoundToInt(cap*density));
            }
            var emission = system.emission;
            // Preserve authored emission budgets; the camera-local fallback has its own bounded density.
            emission.rateOverTime = (generated ? (isSnow ? 325f : generatedRainRate)*density : maxParticles) * Mathf.Clamp01(intensity);
            if (intensity > 0 && !system.isPlaying) system.Play(!generated);
            else if (intensity <= 0 && system.isPlaying) system.Stop(!generated, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
