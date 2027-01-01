using System;
using System.Collections.Generic;
using Covenant.Climate;
using Covenant.Performance;
using UnityEngine;
using UnityEngine.Rendering;

namespace Covenant.Weathering
{
    // Uses the existing world presentation lifecycle and shared particle budgets.
    public sealed partial class WorldLivedIn
    {
        sealed class FireSource
        {
            public Bounds LocalBounds;
            public Vector3 Origin;
            public float Width, Depth, Height, Phase;
            public Quaternion Rotation;
            public bool Sheltered;
            public float FlameDebt, SparkDebt, SmokeDebt;
        }

        sealed class FireSurface
        {
            public MeshRenderer Renderer;
            public int[] Slots;
            public Material[] SourceMaterials;
            public readonly List<FireSource> Sources = new List<FireSource>();
            public bool Active, Indoor, HasChimney;
            public float Distance;
        }

        readonly List<FireSurface> fireSurfaces = new List<FireSurface>();
        readonly List<FireSurface> nearbyFireSurfaces = new List<FireSurface>();
        readonly List<FireSource> litFires = new List<FireSource>();
        readonly Light[] fireLights = new Light[3];
        ParticleSystem fireFlames, fireTongues, fireSparks, fireSmoke;
        readonly MeshRenderer[] fireVolumes = new MeshRenderer[12];
        Material fireVolumeMaterial;
        MaterialPropertyBlock fireVolumeProperties;
        Material hiddenFire;
        float nextFireSelection;
        int activeFireLimit;

        void InitializeFire()
        {
            var shader = Resources.Load<Shader>("CovenantFire");
            if (shader == null || !shader.isSupported) return;

            // Read the existing authored fire submeshes, not guessed building positions.
            var boundsCache = new Dictionary<(Mesh, int), List<Bounds>>();
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!renderer.TryGetComponent<MeshFilter>(out var filter)) continue;
                var mesh = filter.sharedMesh;
                var materials = renderer.sharedMaterials;
                if (mesh == null || !mesh.isReadable || mesh.subMeshCount != materials.Length) continue;
                var slots = new List<int>();
                var surface = new FireSurface
                {
                    Renderer = renderer,
                    Indoor = renderer.name == "Generated furnishings",
                    HasChimney = renderer.name.StartsWith("ForgeStall", StringComparison.Ordinal)
                        || renderer.name == "Communal furnace" || renderer.name == "Great furnace"
                };
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    if (materials[slot] == null || materials[slot].name != "fire") continue;
                    if (mesh.GetTopology(slot) != MeshTopology.Triangles) continue;
                    if (!boundsCache.TryGetValue((mesh, slot), out var bounds))
                    {
                        bounds = FindFireBounds(mesh, slot);
                        boundsCache.Add((mesh, slot), bounds);
                    }
                    if (bounds.Count == 0) continue;
                    slots.Add(slot);
                    foreach (var box in bounds)
                        surface.Sources.Add(new FireSource { LocalBounds = box, Phase = AirRange(0, 100) });
                }
                if (slots.Count == 0) continue;
                surface.Slots = slots.ToArray();
                surface.SourceMaterials = new Material[slots.Count];
                for (int i = 0; i < slots.Count; i++) surface.SourceMaterials[i] = materials[slots[i]];
                fireSurfaces.Add(surface);
            }
            if (fireSurfaces.Count == 0) return;

            var noise = Own(MakeFireNoise());
            hiddenFire = FireMaterial(shader, noise, 3, "Hidden authored flame");
            var spriteShader = Resources.Load<Shader>("CovenantFlameSprite");
            if (spriteShader == null || !spriteShader.isSupported) return;
            fireFlames = CreateParticles("Fire: broad flame sheets", FlameSpriteMaterial(spriteShader, 17), null, 800, false);
            fireTongues = CreateParticles("Fire: rising flame tongues", FlameSpriteMaterial(spriteShader, 73), null, 600, false);
            fireSparks = CreateParticles("Fire: rising sparks", FireMaterial(shader, noise, 1, "Sparks"), null, 96, false);
            fireSmoke = CreateParticles("Fire: drifting smoke", FireMaterial(shader, noise, 2, "Smoke"), null, 48, false);
            ConfigureFireEmitter(fireFlames, false);
            ConfigureFireEmitter(fireTongues, false);
            ConfigureNoise(fireTongues, .12f, .7f);
            Grow(fireTongues, .85f, .55f);
            ConfigureFireEmitter(fireSparks, false);
            ConfigureFireEmitter(fireSmoke, false);
            ConfigureNoise(fireFlames, .08f, .9f);
            ConfigureNoise(fireSparks, .28f, .8f);
            ConfigureNoise(fireSmoke, .21f, .38f);
            Grow(fireFlames, .95f, .68f);
            Grow(fireSparks, 1f, .22f);
            Grow(fireSmoke, .6f, 1.8f);
            // Textured camera-facing sheets are the primary flame, not the volume proxy.
            for (int i = 0; i < fireLights.Length; i++)
            {
                var obj = new GameObject("Fire light " + (i + 1));
                obj.transform.SetParent(transform, false);
                var light = obj.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, .48f, .18f);
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.Auto;
                light.enabled = false;
                fireLights[i] = light;
            }
        }

        // WorldShape is flat shaded: triangle vertices can be duplicated between faces.
        // Join touching triangle bounds instead of assuming shared vertex indices.
        static List<Bounds> FindFireBounds(Mesh mesh, int slot)
        {
            var result = new List<Bounds>();
            var vertices = mesh.vertices;
            var indices = mesh.GetTriangles(slot);
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                var box = new Bounds(vertices[indices[i]], Vector3.zero);
                box.Encapsulate(vertices[indices[i + 1]]);
                box.Encapsulate(vertices[indices[i + 2]]);
                for (int j = 0; j < result.Count;)
                {
                    var padded = result[j];
                    padded.Expand(.04f);
                    if (!box.Intersects(padded)) { j++; continue; }
                    box.Encapsulate(result[j]);
                    result.RemoveAt(j);
                    j = 0; // Merging can bridge a previously separate face.
                }
                result.Add(box);
            }
            return result;
        }

        Material FlameSpriteMaterial(Shader shader, float seed)
        {
            const int size=256;
            var tex=Own(new Texture2D(size,size,TextureFormat.RGBA32,true,true));
            tex.name="Painted flame sheet "+seed;
            tex.wrapMode=TextureWrapMode.Clamp;
            tex.filterMode=FilterMode.Bilinear;
            var pixels=new Color[size*size];
            var heights=new float[5];var widths=new float[5];
            for(int k=0;k<5;k++){heights[k]=.58f+.40f*Mathf.PerlinNoise(seed+k*13,3);widths[k]=.24f+.09f*Mathf.PerlinNoise(seed,k);}
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float v=(y+.5f)/size, u=(x+.5f)/size*2-1;
                float heat=0, alpha=0;
                for(int k=0;k<5;k++)
                {
                    float h=heights[k];
                    float t=v/h;
                    if(t>=1)continue;
                    float center=(k-2)*.19f*(1-t)+.22f*Mathf.Sin(t*7+k*2+seed)*t;
                    float width=widths[k]*Mathf.Pow(1-t,.65f);
                    float n=Mathf.PerlinNoise(seed+k*7+u*5,v*9);
                    float edge=1-Mathf.Abs(u-center)/Mathf.Max(.01f,width)+(n-.5f)*.65f;
                    float a=Mathf.SmoothStep(0,1,Mathf.Clamp01(edge*2))*Mathf.SmoothStep(0,1,v*18);
                    alpha=Mathf.Max(alpha,a);
                    heat=Mathf.Max(heat,a*Mathf.Clamp01(edge*.75f+.4f*(1-t)));
                }
                Color col=Color.Lerp(new Color(1,.075f,.005f),new Color(1,.52f,.025f),Mathf.Clamp01(heat*1.7f));
                col=Color.Lerp(col,new Color(1,.94f,.55f),Mathf.SmoothStep(0,1,Mathf.Clamp01((heat-.45f)*2)));
                col.a=alpha*Mathf.SmoothStep(0,1,(1-v)*8);
                pixels[y*size+x]=col;
            }
            tex.SetPixels(pixels);tex.Apply(true,true);
            var mat=Own(new Material(shader));mat.SetTexture("_MainTex",tex);
            return mat;
        }

        static Texture2D MakeFireNoise()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Periodic combustion noise", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                byte broad = (byte)(255 * PeriodicFireNoise(u, v, 4, 19));
                byte fine = (byte)(255 * PeriodicFireNoise(u, v, 11, 37));
                pixels[y * size + x] = new Color32(broad, fine, 0, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        static float PeriodicFireNoise(float u, float v, float frequency, float seed)
        {
            float x = u * frequency, y = v * frequency;
            float a = Mathf.Lerp(Mathf.PerlinNoise(seed+x, seed+y), Mathf.PerlinNoise(seed+x-frequency, seed+y), u);
            float b = Mathf.Lerp(Mathf.PerlinNoise(seed+x, seed+y-frequency), Mathf.PerlinNoise(seed+x-frequency, seed+y-frequency), u);
            return Mathf.Clamp01(Mathf.Lerp(a, b, v));
        }

        Material FireMaterial(Shader shader, Texture2D noise, int mode, string label)
        {
            var material = Own(new Material(shader) { name = label });
            material.SetTexture("_Noise", noise);
            material.SetFloat("_Mode", mode);
            // Smoke composites after flames. Transparent proxy has no depth or shadow pass.
            material.renderQueue = mode == 2 ? 3010 : 3000;
            return material;
        }

        static void ConfigureFireEmitter(ParticleSystem system, bool upright)
        {
            var main = system.main;
            main.startRotation3D = false;
            main.startRotation = 0f;
            main.startSize3D = true;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = upright ? ParticleSystemRenderMode.VerticalBillboard : ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.minParticleSize = 0;
            renderer.maxParticleSize = .5f;
        }

        void ConfigureFireTier()
        {
            if (fireFlames == null) return;
            activeFireLimit = tier == PerformanceTier.High ? 8 : tier == PerformanceTier.Balanced ? 5 : 2;
            SetBudget(fireFlames, activeFireLimit * 65);
            SetBudget(fireTongues, activeFireLimit * 48);
            SetBudget(fireSparks, activeFireLimit * 16);
            SetBudget(fireSmoke, activeFireLimit * (tier == PerformanceTier.Low ? 8 : 20));
            if (fireVolumeMaterial != null)
                fireVolumeMaterial.SetFloat("_Steps", tier == PerformanceTier.High ? 28 : tier == PerformanceTier.Balanced ? 20 : 14);
            nextFireSelection = 0;
        }

        void SelectNearbyFires(Vector3 viewer)
        {
            nearbyFireSurfaces.Clear();
            litFires.Clear();
            float radius = tier == PerformanceTier.Low ? 24f : 45f;
            foreach (var surface in fireSurfaces)
            {
                var renderer = surface.Renderer;
                surface.Distance = float.PositiveInfinity;
                if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy)
                {
                    if(renderer.bounds.SqrDistance(viewer)>radius*radius)continue;
                    var t = renderer.transform;
                    var rotation=Quaternion.Euler(0,t.eulerAngles.y,0);
                    foreach (var source in surface.Sources)
                    {
                        var b = source.LocalBounds;
                        source.Origin = t.TransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
                        source.Width = Mathf.Max(.08f, t.TransformVector(Vector3.right * b.size.x).magnitude);
                        source.Depth = Mathf.Max(.08f, t.TransformVector(Vector3.forward * b.size.z).magnitude);
                        float authoredHeight = t.TransformVector(Vector3.up * b.size.y).magnitude;
                        source.Height = Mathf.Max(authoredHeight * .74f, Mathf.Max(Mathf.Max(source.Width, source.Depth) * .75f, .12f));
                        source.Rotation = rotation;
                        source.Sheltered = surface.Indoor || surface.HasChimney;
                        surface.Distance = Mathf.Min(surface.Distance, (source.Origin - viewer).sqrMagnitude);
                    }
                }
                if (surface.Distance <= radius * radius) nearbyFireSurfaces.Add(surface);
            }
            nearbyFireSurfaces.Sort((a,b) => a.Distance.CompareTo(b.Distance));
            int remaining = activeFireLimit;
            foreach (var surface in nearbyFireSurfaces)
            {
                // All visible fire slots of a renderer are replaced together or not at all.
                if (surface.Sources.Count > remaining) continue;
                remaining -= surface.Sources.Count;
                litFires.AddRange(surface.Sources);
            }
            foreach (var surface in fireSurfaces)
            {
                bool selected = surface.Sources.Count > 0 && litFires.Contains(surface.Sources[0]);
                if (selected != surface.Active) SetFireSurface(surface, selected);
            }
            litFires.Sort((a,b) => (a.Origin-viewer).sqrMagnitude.CompareTo((b.Origin-viewer).sqrMagnitude));
        }

        void SetFireSurface(FireSurface surface, bool active)
        {
            surface.Active = active;
            if (surface.Renderer == null) return;
            var materials = surface.Renderer.sharedMaterials;
            for (int i = 0; i < surface.Slots.Length; i++)
            {
                int slot = surface.Slots[i];
                if (slot >= materials.Length) continue;
                if (active && materials[slot] == surface.SourceMaterials[i]) materials[slot] = hiddenFire;
                else if (!active && materials[slot] == hiddenFire) materials[slot] = surface.SourceMaterials[i];
            }
            surface.Renderer.sharedMaterials = materials;
            foreach (var source in surface.Sources)
            {
                source.FlameDebt = active ? 3 : 0;
                source.SparkDebt = source.SmokeDebt = 0;
            }
        }

        void UpdateFire(Camera camera, WeatherState weather, float dt)
        {
            if (fireFlames == null) return;
            Vector3 viewer = camera.transform.position;
            if (Time.unscaledTime >= nextFireSelection)
            {
                nextFireSelection = Time.unscaledTime + .25f;
                SelectNearbyFires(viewer);
            }
            float angle = weather.WindDirection * Mathf.Deg2Rad;
            Vector3 wind = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * Mathf.Clamp(weather.WindSpeed, 0, 12);
            bool volume = false;
            if (volume) camera.depthTextureMode |= DepthTextureMode.Depth;
            UpdateFireVolumes(volume, wind);
            if (dt > 0)
            {
                foreach (var surface in nearbyFireSurfaces)
                {
                    if (!surface.Active || surface.Renderer == null || !surface.Renderer.gameObject.activeInHierarchy) continue;
                    foreach (var source in surface.Sources)
                        EmitFire(source, surface.Renderer.transform, surface.Indoor, surface.HasChimney, wind,
                            Mathf.Min(dt,.1f)*Mathf.Lerp(.18f,1,1-Mathf.SmoothStep(10,45,Vector3.Distance(source.Origin,viewer))), volume);
                }
            }
            int lightLimit = tier == PerformanceTier.Low ? 1 : tier == PerformanceTier.Balanced ? 2 : 3;
            for (int i = 0; i < fireLights.Length; i++)
            {
                var light = fireLights[i];
                bool enabled = i < lightLimit && i < litFires.Count;
                if(light.enabled!=enabled)light.enabled=enabled;
                if (!enabled) continue;
                var source = litFires[i];
                float time = Time.time;
                float flicker = .78f + .35f * Mathf.PerlinNoise(source.Phase, time * 6f)
                    + .12f * Mathf.PerlinNoise(source.Phase + 17, time * 15f);
                light.transform.position = source.Origin + Vector3.up * source.Height * .55f;
                light.range = Mathf.Clamp(2f + source.Height * 4f, 2.5f, 12f);
                light.color = Color.Lerp(new Color(1f,.32f,.08f),new Color(1f,.65f,.27f),Mathf.PerlinNoise(source.Phase+31,time*3f));
                light.intensity = Mathf.Clamp(.42f + source.Height * .44f, .42f, 2.2f) * flicker;
            }
        }

        void EmitFire(FireSource source, Transform anchor, bool indoor, bool chimney, Vector3 wind, float dt, bool volume)
        {
            if (indoor || chimney) wind *= .12f;
            float height = source.Height;
            source.FlameDebt += dt * 48;
            source.SparkDebt += dt * (chimney ? 1f : 7f);
            if (!indoor && !chimney) source.SmokeDebt += dt * (tier == PerformanceTier.Low ? 3f : 6f);
            int count = Mathf.Min(6, Mathf.FloorToInt(source.FlameDebt));
            source.FlameDebt -= count;
            for (int i = 0; i < count; i++)
            {
                float life = AirRange(.65f, 1.05f);
                float cardHeight = height * AirRange(.75f, 1.15f);
                float cardWidth = Mathf.Max(.07f, Mathf.Max(source.Width, source.Depth) * AirRange(.65f, 1.15f));
                fireFlames.Emit(new ParticleSystem.EmitParams
                {
                    position = source.Origin + Vector3.up * cardHeight * .40f,
                    velocity = Vector3.up * (height * AirRange(.16f,.36f)/life) + wind * .055f,
                    startSize3D = new Vector3(cardWidth, cardHeight, 1),
                    startLifetime = life,
                    startColor = new Color(1, 1, 1, AirRange(.55f, .85f)),
                    rotation = AirRange(-22f,22f)
                }, 1);
            }
            for (int i = 0; i < count; i++)
            {
                float life = AirRange(.45f,.8f);
                float h = height * AirRange(.65f,1.15f);
                fireTongues.Emit(new ParticleSystem.EmitParams {
                    position = source.Origin + Vector3.up * h * .5f,
                    velocity = Vector3.up * height * AirRange(.4f,.8f) + wind * .07f,
                    startSize3D = new Vector3(Mathf.Max(.05f,source.Width*AirRange(.28f,.55f)),h,1),
                    startLifetime = life, rotation = AirRange(-32f,32f),
                    startColor = new Color(1,1,1,AirRange(.4f,.75f))
                },1);
            }
            count = Mathf.Min(3, Mathf.FloorToInt(source.SparkDebt));
            source.SparkDebt -= count;
            for (int i = 0; i < count; i++)
            {
                float size = Mathf.Clamp(height * AirRange(.009f,.022f), .008f,.045f);
                fireSparks.Emit(new ParticleSystem.EmitParams
                {
                    position = FireOffset(source, anchor) + Vector3.up * height * .5f,
                    velocity = Vector3.up * AirRange(.5f,1.6f) * Mathf.Sqrt(height) + wind * .13f,
                    startSize3D = Vector3.one * size, startLifetime = AirRange(.45f,1.5f),
                    startColor = new Color(AirRandom(),1,1,1)
                }, 1);
            }
            count = Mathf.Min(2, Mathf.FloorToInt(source.SmokeDebt));
            source.SmokeDebt -= count;
            for (int i = 0; i < count; i++)
            {
                float size = Mathf.Max(.12f, height * AirRange(.45f,.85f));
                fireSmoke.Emit(new ParticleSystem.EmitParams
                {
                    position = source.Origin + Vector3.up * height * .85f,
                    velocity = Vector3.up * AirRange(.45f,.9f) + wind * .28f,
                    startSize3D = Vector3.one * size, startLifetime = AirRange(2.5f,4.5f),
                    startColor = new Color(AirRandom(),1,1,AirRange(.12f,.28f)), rotation = AirRange(-180f,180f)
                }, 1);
            }
        }

        Vector3 FireOffset(FireSource source, Transform anchor)
        {
            // Spread over the original local fuel bed, honoring rotated buildings.
            var b = source.LocalBounds;
            float angle = AirRange(0, Mathf.PI * 2);
            float radius = Mathf.Sqrt(AirRandom()) * .39f;
            var p = new Vector3(b.center.x + Mathf.Cos(angle)*radius*b.size.x,
                b.min.y, b.center.z + Mathf.Sin(angle)*radius*b.size.z);
            return anchor.TransformPoint(p);
        }

        void RestoreFireSurfaces()
        {
            foreach (var surface in fireSurfaces)
                if (surface.Active) SetFireSurface(surface, false);
            foreach (var light in fireLights)
                if (light != null) light.enabled = false;
            litFires.Clear();
            UpdateFireVolumes(false, Vector3.zero);
            nextFireSelection = 0;
        }
    }
}
