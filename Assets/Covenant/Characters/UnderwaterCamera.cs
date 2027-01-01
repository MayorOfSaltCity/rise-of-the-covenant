using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Covenant.Characters
{
    /// <summary>Camera-only immersion in the generated sea and river meshes.</summary>
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class UnderwaterCamera : MonoBehaviour
    {
        sealed class Surface
        {
            public MeshFilter Filter;
            public Bounds Bounds;
            public Vector3[] Vertices;
            public int[] Indices;
            public bool River;
        }
        readonly List<Surface> surfaces = new List<Surface>();
        Camera view;
        Material effect;
        float nextScan;
        int sceneHandle = -1;

        void OnEnable()
        {
            view = GetComponent<Camera>();
            var shader = Resources.Load<Shader>("CovenantUnderwater");
            if(shader != null && shader.isSupported)
                effect = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            view.depthTextureMode |= DepthTextureMode.Depth;
            nextScan = 0;
        }

        void RefreshSurfaces()
        {
            int handle = SceneManager.GetActiveScene().handle;
            if(handle == sceneHandle && Time.unscaledTime < nextScan) return;
            sceneHandle = handle;
            nextScan = Time.unscaledTime + 5f;
            surfaces.Clear();
            foreach(var filter in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                var mesh = filter.sharedMesh;
                if(mesh == null || !mesh.isReadable) continue;
                bool river = filter.name == "River" && mesh.name == "River";
                if(!river && !(filter.name == "Sea" && mesh.name == "Sea")) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if(renderer == null || !renderer.enabled) continue;
                var vertices = mesh.vertices;
                for(int i=0;i<vertices.Length;i++) vertices[i]=filter.transform.TransformPoint(vertices[i]);
                surfaces.Add(new Surface { Filter=filter, Vertices=vertices,
                    Indices=mesh.triangles, Bounds=renderer.bounds, River=river });
            }
        }

        static bool HeightAt(Surface surface, Vector3 point, out float height)
        {
            height = float.NegativeInfinity;
            var bounds=surface.Bounds;
            if(point.x<bounds.min.x || point.x>bounds.max.x || point.z<bounds.min.z || point.z>bounds.max.z)
                return false;
            var vertices=surface.Vertices;
            var indices=surface.Indices;
            bool found=false;
            for(int i=0;i+2<indices.Length;i+=3)
            {
                Vector3 a=vertices[indices[i]], b=vertices[indices[i+1]], c=vertices[indices[i+2]];
                float dx=b.x-a.x, dz=b.z-a.z, ex=c.x-a.x, ez=c.z-a.z;
                float det=dx*ez-dz*ex;
                if(Mathf.Abs(det)<.00001f) continue;
                float px=point.x-a.x, pz=point.z-a.z;
                float u=(px*ez-pz*ex)/det, v=(dx*pz-dz*px)/det;
                if(u<-.00001f || v<-.00001f || u+v>1.00001f) continue;
                height=Mathf.Max(height,a.y+u*(b.y-a.y)+v*(c.y-a.y));
                found=true;
            }
            return found;
        }

        bool Submerged(Vector3 point,out float depth,out bool river)
        {
            depth=0;river=false;
            foreach(var surface in surfaces)
            {
                if(surface.Filter==null || !surface.Filter.gameObject.activeInHierarchy) continue;
                if(!HeightAt(surface,point,out var level) || level-point.y<=depth) continue;
                depth=level-point.y;river=surface.River;
            }
            if(depth<=0) return false;
            // The sea mesh extends under land; never trigger inside terrain or on dry ground.
            foreach(var terrain in Terrain.activeTerrains)
            {
                Vector3 p=terrain.transform.position, size=terrain.terrainData.size;
                if(point.x<p.x||point.x>p.x+size.x||point.z<p.z||point.z>p.z+size.z) continue;
                if(terrain.SampleHeight(point)+p.y>point.y+.05f) return false;
            }
            return true;
        }

        Vector3 Ray(float x,float y)
        {
            Vector3 ray=view.ViewportPointToRay(new Vector3(x,y,0)).direction;
            return ray/Mathf.Max(.001f,Vector3.Dot(view.transform.forward,ray));
        }

        void OnRenderImage(RenderTexture source,RenderTexture destination)
        {
            if(effect==null) { Graphics.Blit(source,destination); return; }
            RefreshSurfaces();
            if(!Submerged(view.transform.position,out float depth,out bool river))
            { Graphics.Blit(source,destination); return; }

            effect.SetFloat("_Submersion",Mathf.SmoothStep(0,1,depth/.35f));
            effect.SetFloat("_WaterDepth",depth);
            effect.SetFloat("_Density",river?.20f:.115f);
            effect.SetColor("_WaterColor",river?new Color(.12f,.27f,.24f):new Color(.045f,.21f,.27f));
            effect.SetVector("_Ray00",Ray(0,0));effect.SetVector("_Ray10",Ray(1,0));
            effect.SetVector("_Ray01",Ray(0,1));effect.SetVector("_Ray11",Ray(1,1));
            Graphics.Blit(source,destination,effect);
        }

        void OnDisable()
        {
            surfaces.Clear();
            if(effect!=null) Destroy(effect);
            effect=null;
        }
    }
}
