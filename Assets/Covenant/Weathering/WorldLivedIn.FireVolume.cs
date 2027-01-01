using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;

namespace Covenant.Weathering
{
    public sealed partial class WorldLivedIn
    {
        void InitializeFireVolumes()
        {
            var shader = Resources.Load<Shader>("CovenantFireVolume");
            if (shader == null || !shader.isSupported || !SystemInfo.supports3DTextures || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.Depth)) return;
            fireVolumeMaterial = Own(new Material(shader) { name = "Turbulent combustion volume" });
            fireVolumeMaterial.SetTexture("_VolumeNoise", Own(MakeFireVolumeNoise()));
            fireVolumeProperties = new MaterialPropertyBlock();
            var box = Own(MakeFireVolumeBox());
            for (int i = 0; i < fireVolumes.Length; i++)
            {
                var obj = new GameObject("Fire volume " + (i + 1));
                obj.transform.SetParent(transform, false);
                obj.AddComponent<MeshFilter>().sharedMesh = box;
                var renderer = obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = fireVolumeMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.enabled = false;
                fireVolumes[i] = renderer;
            }
        }

        static Mesh MakeFireVolumeBox()
        {
            var mesh = new Mesh { name = "Fire volume bounds" };
            mesh.vertices = new[]
            {
                new Vector3(-.5f,-.5f,-.5f), new Vector3(.5f,-.5f,-.5f),
                new Vector3(.5f,.5f,-.5f), new Vector3(-.5f,.5f,-.5f),
                new Vector3(-.5f,-.5f,.5f), new Vector3(.5f,-.5f,.5f),
                new Vector3(.5f,.5f,.5f), new Vector3(-.5f,.5f,.5f)
            };
            mesh.triangles = new[]
            {
                0,2,1,0,3,2, 4,5,6,4,6,7, 0,4,7,0,7,3,
                1,2,6,1,6,5, 0,1,5,0,5,4, 3,7,6,3,6,2
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        static Texture3D MakeFireVolumeNoise()
        {
            const int size = 40;
            var texture = new Texture3D(size,size,size,GraphicsFormat.R8G8B8A8_UNorm,TextureCreationFlags.None)
            {
                name = "Periodic three-dimensional combustion noise",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size*size*size];
            for (int z = 0; z < size; z++)
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x+.5f)/size, v = (y+.5f)/size, w = (z+.5f)/size;
                pixels[x + size*(y + size*z)] = new Color(
                    FireValueNoise(u,v,w,4,17), FireValueNoise(u,v,w,9,31),
                    FireValueNoise(u,v,w,16,59), 1);
            }
            texture.SetPixels(pixels);
            texture.Apply(false,true);
            return texture;
        }

        static float FireValueNoise(float x, float y, float z, int frequency, int seed)
        {
            x *= frequency; y *= frequency; z *= frequency;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
            float u = x-ix, v = y-iy, w = z-iz;
            u = u*u*(3-2*u); v = v*v*(3-2*v); w = w*w*(3-2*w);
            float a = Mathf.Lerp(FireNoiseCell(ix,iy,iz,frequency,seed),FireNoiseCell(ix+1,iy,iz,frequency,seed),u);
            float b = Mathf.Lerp(FireNoiseCell(ix,iy+1,iz,frequency,seed),FireNoiseCell(ix+1,iy+1,iz,frequency,seed),u);
            float c = Mathf.Lerp(FireNoiseCell(ix,iy,iz+1,frequency,seed),FireNoiseCell(ix+1,iy,iz+1,frequency,seed),u);
            float d = Mathf.Lerp(FireNoiseCell(ix,iy+1,iz+1,frequency,seed),FireNoiseCell(ix+1,iy+1,iz+1,frequency,seed),u);
            return Mathf.Lerp(Mathf.Lerp(a,b,v),Mathf.Lerp(c,d,v),w);
        }

        static float FireNoiseCell(int x,int y,int z,int frequency,int seed)
        {
            unchecked
            {
                uint h = (uint)(x%frequency)*73856093u ^ (uint)(y%frequency)*19349663u
                    ^ (uint)(z%frequency)*83492791u ^ (uint)seed*2654435761u;
                h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
                return (h & 0xffffu)/65535f;
            }
        }

        void UpdateFireVolumes(bool supported, Vector3 wind)
        {
            for (int i = 0; i < fireVolumes.Length; i++)
            {
                var renderer = fireVolumes[i];
                if (renderer == null) continue;
                renderer.enabled = supported && i < litFires.Count;
                if (!renderer.enabled) continue;
                var source = litFires[i];
                float height = source.Height*1.55f;
                float width = source.Width*1.32f;
                float depth = source.Depth*1.32f;
                renderer.transform.SetPositionAndRotation(source.Origin + Vector3.up*(height*.5f),source.Rotation);
                renderer.transform.localScale = new Vector3(width,height,depth);
                var localWind = Quaternion.Inverse(source.Rotation)*wind*(source.Sheltered ? .018f : .045f);
                fireVolumeProperties.SetFloat("_Phase",source.Phase);
                fireVolumeProperties.SetVector("_Bend",new Vector4(localWind.x,localWind.z,0,0));
                renderer.SetPropertyBlock(fireVolumeProperties);
            }
        }
    }
}
