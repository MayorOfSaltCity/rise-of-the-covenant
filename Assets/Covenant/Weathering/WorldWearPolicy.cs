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

        public static bool IsMasonry(string name) => name is "ashlar" or "basalt" or "sandstone" or "marble" or "brick" or "ruinstone";
        public static bool IsPlaster(string name) => name is "plaster" or "whitewash" or "ochre";
        public static bool IsTimber(string name) => name is "timber" or "darktimber" or "charred";

        public static float MasonryRelief(string name) => name switch
        {
            "ashlar" => .01025f, "basalt" => .011f, "sandstone" => .010f,
            "marble" => .0058f, "brick" => .0136f, "ruinstone" => .015f, _ => 0
        };

        public static void ConfigureWindowGlass(Material material)
        {
            if (material == null) return;
            material.color = new Color(.82f,.92f,.96f,.16f);
            material.mainTexture = null;
            material.SetFloat("_BumpScale",.12f);
            material.SetFloat("_Glossiness",.86f);
            material.SetFloat("_Metallic",0);
            material.SetFloat("_Mode",3);
            material.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.One);
            material.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite",0);
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHABLEND_ON");
            material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_EMISSION");
            material.SetColor("_EmissionColor",Color.black);
            material.globalIlluminationFlags=MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            material.SetOverrideTag("RenderType","Transparent");
            material.renderQueue=3000;
        }

        public static bool Configure(Material material, Shader shader)
        {
            if (material == null || shader == null || !shader.isSupported || !EligibleMaterial(material.name)) return false;
            Vector3 wear = MaterialWear(material.name);
            // Keep authored textures and their metre scale through a shader change.
            var albedo = material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
            var normal = material.HasProperty("_BumpMap") ? material.GetTexture("_BumpMap") : null;
            var mask = material.HasProperty("_SurfaceMask") ? material.GetTexture("_SurfaceMask") : null;
            Vector2 scale = material.HasProperty("_MainTex") ? material.GetTextureScale("_MainTex") : Vector2.one;
            Vector2 offset = material.HasProperty("_MainTex") ? material.GetTextureOffset("_MainTex") : Vector2.zero;
            if (material.shader != shader) material.shader = shader;
            if (albedo != null)
            {
                material.SetTexture("_MainTex", albedo);
                material.SetTextureScale("_MainTex", scale);
                material.SetTextureOffset("_MainTex", offset);
            }
            if (normal != null) material.SetTexture("_BumpMap", normal);
            if (mask != null) material.SetTexture("_SurfaceMask", mask);
            material.SetFloat("_RoofSnow", material.name is "slate" or "blueslate" or "terracotta" or "greentile" or "thatch" ? 1 : 0);
            material.SetFloat("_WallMasonry", IsMasonry(material.name) ? 1 : 0);
            material.SetFloat("_WallPlaster", IsPlaster(material.name) ? 1 : 0);
            material.SetFloat("_WallTimber", IsTimber(material.name) ? 1 : 0);
            material.SetFloat("_ReliefDepth", IsPlaster(material.name) ? .0065f : MasonryRelief(material.name));
            if (IsMasonry(material.name) || IsPlaster(material.name) || IsTimber(material.name))
                material.SetFloat("_Metallic", 0);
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
            material.SetFloat("_MicroStrength", IsPlaster(material.name) ? .28f : material.name is "marble" or "greentile" ? .22f : IsTimber(material.name) ? .65f : .55f);
            material.SetFloat("_UseSurfaceMask", material.GetTexture("_SurfaceMask") != null
                && material.GetTexture("_SurfaceMask").name == material.name + "_pbr" ? 1 : 0);
            material.enableInstancing = true;
            return true;
        }
    }
}
