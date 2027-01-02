using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Covenant.WorldBuilding
{
    internal static class CovenantTerrainDepressions
    {
        const string Folder = "Assets/World/Generated/TerrainDepressions";
        internal static string MaskPath(TerrainData data)
        {
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(data));
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Terrain data must be saved as an asset.");
            return Folder + "/" + guid + ".asset";
        }

        [MenuItem("Covenant/World/Generate Terrain Depression Masks")]
        public static void Generate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            CovenantPrefabLibraryAudit.RequireIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/GameWorld.unity") throw new InvalidOperationException("Open GameWorld first.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/World/Generated", "TerrainDepressions");
            var tiles = new List<Terrain>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var terrain in root.GetComponentsInChildren<Terrain>(true))
                    if (terrain.terrainData) tiles.Add(terrain);
            if (tiles.Count == 0) throw new InvalidOperationException("No terrain tiles found.");
            GenerateForTiles(tiles);
            AssetDatabase.SaveAssets();
            Debug.Log("Generated terrain depression masks. Bind terrain weather materials next.");
        }

        internal static Dictionary<TerrainData, Texture2D> GenerateForTiles(List<Terrain> tiles)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/World/Generated", "TerrainDepressions");
            var masks = new Dictionary<TerrainData, Texture2D>();
            var done = new HashSet<TerrainData>();
            foreach (var terrain in tiles)
            {
                var data = terrain.terrainData;
                if (!done.Add(data)) continue;
                int size = data.heightmapResolution;
                var heights = data.GetHeights(0,0,size,size);
                var pixels = new Color32[size*size];
                float dx = data.size.x/(size-1), dz = data.size.z/(size-1);
                for (int z=0;z<size;z++)
                for (int x=0;x<size;x++)
                {
                    float h = heights[z,x]*data.size.y;
                    float left = Height(terrain,tiles,heights,x-1,z,dx,dz);
                    float right = Height(terrain,tiles,heights,x+1,z,dx,dz);
                    float down = Height(terrain,tiles,heights,x,z-1,dx,dz);
                    float up = Height(terrain,tiles,heights,x,z+1,dx,dz);
                    float depression = (left+right+down+up)*.25f-h;
                    float slopeX=(right-left)/(2*dx), slopeZ=(up-down)/(2*dz);
                    float normalY=1/Mathf.Sqrt(1+slopeX*slopeX+slopeZ*slopeZ);
                    float flat=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.975f,.999f,normalY));
                    byte basin=(byte)Mathf.RoundToInt(255*flat*Mathf.Clamp01(.38f+depression*5));
                    pixels[z*size+x]=new Color32(basin,0,0,255);
                }
                string path=MaskPath(data);
                var mask=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (!mask)
                {
                    mask=new Texture2D(size,size,TextureFormat.RGBA32,true,true);
                    mask.name=data.name+"_Depressions";
                    AssetDatabase.CreateAsset(mask,path);
                }
                else if(mask.width!=size || mask.height!=size) mask.Reinitialize(size,size,TextureFormat.RGBA32,true);
                mask.wrapMode=TextureWrapMode.Clamp;
                mask.filterMode=FilterMode.Bilinear;
                mask.SetPixels32(pixels);
                mask.Apply(true,false);
                EditorUtility.SetDirty(mask);
                masks.Add(data, mask);
            }
            return masks;
        }

        static float Height(Terrain terrain,List<Terrain> tiles,float[,] heights,int x,int z,float dx,float dz)
        {
            int last=heights.GetLength(0)-1;
            if(x>=0 && z>=0 && x<=last && z<=last) return heights[z,x]*terrain.terrainData.size.y;
            var origin=terrain.transform.position;
            var point=origin+new Vector3(x*dx,0,z*dz);
            foreach(var other in tiles)
            {
                if(other==terrain) continue;
                var p=other.transform.position;
                var size=other.terrainData.size;
                if(point.x<p.x || point.z<p.z || point.x>p.x+size.x || point.z>p.z+size.z) continue;
                return other.terrainData.GetInterpolatedHeight((point.x-p.x)/size.x,(point.z-p.z)/size.z)+p.y-origin.y;
            }
            return heights[Mathf.Clamp(z,0,last),Mathf.Clamp(x,0,last)]*terrain.terrainData.size.y;
        }
    }
}
