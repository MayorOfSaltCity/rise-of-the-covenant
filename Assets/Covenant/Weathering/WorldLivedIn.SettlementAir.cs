using System;
using System.Collections.Generic;
using Covenant.Climate;
using Covenant.Performance;
using UnityEngine;

namespace Covenant.Weathering
{
    // Shared, camera-local systems, never one ParticleSystem per building or tree.
    public sealed partial class WorldLivedIn
    {
        struct ForgeSource
        {
            public Transform Anchor;
            public Vector3 Smoke, Embers;
            public float Strength;
        }

        readonly System.Random airRandom = new System.Random(19017);
        readonly List<ForgeSource> forges = new List<ForgeSource>();
        ParticleSystem forgeSmoke, forgeEmbers;
        float smokeDebt, emberDebt;

        float AirRandom() => (float)airRandom.NextDouble();
        float AirRange(float min, float max) => Mathf.Lerp(min, max, AirRandom());

        static void ConfigureMovingParticles(ParticleSystem leaf, ParticleSystem grains, ParticleSystem haze)
        {
            // Small gusts perturb each particle instead of rotating every particle as one sheet.
            ConfigureNoise(leaf, .65f, .42f);
            ConfigureNoise(grains, .18f, .65f);
            ConfigureNoise(haze, .38f, .28f);
            Grow(haze, .6f, 1.5f);
        }

        static void ConfigureNoise(ParticleSystem ps, float strength, float frequency)
        {
            if (ps == null) return;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = strength;
            noise.frequency = frequency;
            noise.scrollSpeed = .28f;
            noise.damping = true;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Low;
        }

        static void Grow(ParticleSystem ps, float start, float end)
        {
            if (ps == null) return;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, start, 1, end));
        }

        void InitializeSettlementAir(Shader shader)
        {
            forgeSmoke = CreateParticles("Forge smoke", ParticleMaterial(shader, "Smoke"), null, 72, false);
            forgeEmbers = CreateParticles("Forge embers", ParticleMaterial(shader, "Ember"), null, 48, false);
            ConfigureNoise(forgeSmoke, .32f, .35f);
            ConfigureNoise(forgeEmbers, .45f, .8f);
            Grow(forgeSmoke, .45f, 1.7f);
            Grow(forgeEmbers, 1f, .25f);
            // Only existing, canon fire sources are used. These offsets match WorldArchitecture.
            forges.Clear();
            foreach (Transform candidate in GetComponentsInChildren<Transform>(true))
            {
                if (candidate.name == "Communal furnace" || candidate.name == "Great furnace")
                    forges.Add(new ForgeSource { Anchor = candidate, Smoke = new Vector3(0,17.5f,0),
                        Embers = new Vector3(0,16.4f,0), Strength = 1f });
                else if (candidate.name.StartsWith("ForgeStall", StringComparison.Ordinal))
                    forges.Add(new ForgeSource { Anchor = candidate, Smoke = new Vector3(-1.6f,5.7f,-2f),
                        Embers = new Vector3(-1.6f,1.45f,-1.7f), Strength = .55f });
            }
        }

        void ConfigureSettlementAirTier()
        {
            SetBudget(forgeSmoke, WorldWearPolicy.ForgeSmokeBudget(tier));
            SetBudget(forgeEmbers, WorldWearPolicy.ForgeEmberBudget(tier));
            smokeDebt = emberDebt = 0;
        }

        void EmitSettlementAir(Vector3 viewer, WeatherState weather, float dt)
        {
            if (forgeSmoke == null || forgeEmbers == null) return;
            int smokeBudget = WorldWearPolicy.ForgeSmokeBudget(tier);
            int emberBudget = WorldWearPolicy.ForgeEmberBudget(tier);
            if (smokeBudget == 0 && emberBudget == 0) return;
            // Limit emission to the nearest two actual structures, regardless of settlement size.
            int first = -1, second = -1;
            float near = 60f * 60f, nextNear = near;
            for (int i = 0; i < forges.Count; i++)
            {
                if (forges[i].Anchor == null || !forges[i].Anchor.gameObject.activeInHierarchy) continue;
                float distance = (forges[i].Anchor.position - viewer).sqrMagnitude;
                if (distance < near) { second = first; nextNear = near; first = i; near = distance; }
                else if (distance < nextNear) { second = i; nextNear = distance; }
            }
            if (first < 0) { smokeDebt = emberDebt = 0; return; }
            float angle = weather.WindDirection * Mathf.Deg2Rad;
            Vector3 wind = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * Mathf.Clamp(weather.WindSpeed, 0, 12);
            smokeDebt += dt * smokeBudget * .15f;
            emberDebt += dt * emberBudget * .4f;
            EmitForge(forgeSmoke, ref smokeDebt, true, first, second, wind);
            EmitForge(forgeEmbers, ref emberDebt, false, first, second, wind);
        }

        void EmitForge(ParticleSystem system, ref float debt, bool smoke, int first, int second, Vector3 wind)
        {
            int attempts = Mathf.Min(8, Mathf.FloorToInt(debt));
            debt -= attempts;
            for (int i = 0; i < attempts; i++)
            {
                var source = forges[second >= 0 && AirRandom() < .38f ? second : first];
                if (AirRandom() > source.Strength) continue;
                Vector3 origin = source.Anchor.TransformPoint(smoke ? source.Smoke : source.Embers);
                origin += new Vector3(AirRange(-.22f,.22f), AirRange(0,.15f), AirRange(-.22f,.22f));
                Color color = smoke ? new Color(.33f,.31f,.29f,.28f) :
                    Color.Lerp(new Color(1f,.22f,.03f,.9f), new Color(1f,.8f,.23f,1f), AirRandom());
                Vector3 speed = wind * (smoke ? .22f : .12f) + Vector3.up * AirRange(.45f, smoke ? 1.5f : 2.4f);
                system.Emit(new ParticleSystem.EmitParams { position = origin, velocity = speed,
                    startColor = color, startSize = smoke ? AirRange(.65f,1.3f) : AirRange(.045f,.10f),
                    startLifetime = smoke ? AirRange(3.5f,6f) : AirRange(.6f,1.9f) }, 1);
            }
        }
    }
}
