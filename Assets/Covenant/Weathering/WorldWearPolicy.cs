using UnityEngine;
using Covenant.Climate;
using Covenant.Performance;

namespace Covenant.Weathering
{
    public static class WorldWearPolicy
    {
        // Dirt and plants are not part of the particle budget.
        public static int LitterPerCell(PerformanceTier tier) => tier == PerformanceTier.Low ? 1 : tier == PerformanceTier.Balanced ? 2 : 4;
        public static int LeafBudget(PerformanceTier tier) => tier == PerformanceTier.Low ? 0 : tier == PerformanceTier.Balanced ? 24 : 64;
        public static int SandBudget(PerformanceTier tier) => tier == PerformanceTier.High ? 96 : 0;
        public static int DustBudget(PerformanceTier tier) => tier == PerformanceTier.High ? 64 : 0;
        public static int ForgeSmokeBudget(PerformanceTier tier) => tier == PerformanceTier.High ? 72 : tier == PerformanceTier.Balanced ? 24 : 0;
        public static int ForgeEmberBudget(PerformanceTier tier) => tier == PerformanceTier.High ? 48 : tier == PerformanceTier.Balanced ? 12 : 0;

        public static float AirborneAmount(WeatherState weather, float wetness)
        {
            if (weather.Precipitation != Precipitation.None) return 0;
            return Mathf.Clamp01((weather.WindSpeed - 1f) / 7f) * (1 - Mathf.Clamp01(wetness));
        }

        public static PerformanceTier EffectiveTier(PerformanceTier cap, PerformanceTier adaptive)
            => (PerformanceTier)Mathf.Min((int)cap, (int)adaptive);

        // Stable across sessions and independent of UnityEngine.Random.
        public static uint CellSeed(int x, int z, int salt)
        {
            unchecked
            {
                uint v = (uint)x * 374761393u + (uint)z * 668265263u + (uint)salt * 2246822519u;
                v = (v ^ (v >> 13)) * 1274126177u;
                return v ^ (v >> 16);
            }
        }

        // Ashlands are drier, river country greener, coast salt-stained.
        public static float Moisture(float x, float z)
        {
            float river = Mathf.Exp(-Mathf.Abs(x - 1000f) / 240f);
            float ash = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1180, 1420, z))
                        * (1 - Mathf.InverseLerp(1650, 1850, x));
            return Mathf.Clamp01(.36f + .48f * river - .25f * ash);
        }

        public static bool EligibleMaterial(string name)
        {
            switch (name)
            {
                case "ashlar": case "basalt": case "sandstone": case "marble":
                case "brick": case "ruinstone": case "cobble": case "plaster":
                case "whitewash": case "ochre": case "timber": case "darktimber":
                case "charred": case "slate": case "blueslate":
                case "terracotta": case "greentile": case "thatch": return true;
                default: return false;
            }
        }

        // Grime, moss, climbing plants: roof tiles and timber aren't treated like stone walls.
        public static Vector3 MaterialWear(string name)
        {
            switch (name)
            {
                case "ruinstone": return new Vector3(.85f, .95f, .75f);
                case "basalt": return new Vector3(.80f, .58f, .52f);
                case "marble": return new Vector3(.48f, .38f, .30f);
                case "whitewash": case "plaster": case "ochre": return new Vector3(.68f, .54f, .38f);
                case "timber": case "darktimber": return new Vector3(.60f, .27f, .12f);
                case "charred": return new Vector3(.90f, .08f, 0);
                case "thatch": return new Vector3(.52f, .22f, 0);
                case "slate": case "blueslate": case "terracotta": case "greentile":
                    return new Vector3(.56f, .65f, 0);
                case "cobble": return new Vector3(.80f, .48f, 0);
                default: return new Vector3(.72f, .70f, .58f);
            }
        }

        public static bool Configure(Material material, Shader shader)
        {
            if (material == null || shader == null || !shader.isSupported || !EligibleMaterial(material.name)) return false;
            Vector3 wear = MaterialWear(material.name);
            material.shader = shader;
            material.SetFloat("_Grime", wear.x);
            material.SetFloat("_Moss", wear.y);
            material.SetFloat("_Vines", wear.z);
            float roughness = material.name switch
            {
                "marble" => .56f, "slate" or "blueslate" or "greentile" => .68f,
                "timber" or "darktimber" => .81f, "thatch" or "charred" => .96f,
                "terracotta" => .8f, "plaster" or "whitewash" or "ochre" => .91f, _ => .86f
            };
            material.SetFloat("_Roughness", roughness);
            material.SetFloat("_MicroStrength", material.name is "marble" or "greentile" ? .22f : .55f);
            material.SetFloat("_UseSurfaceMask", material.GetTexture("_SurfaceMask") != null
                && material.GetTexture("_SurfaceMask").name == material.name + "_pbr" ? 1 : 0);
            material.enableInstancing = true;
            return true;
        }
    }
}
