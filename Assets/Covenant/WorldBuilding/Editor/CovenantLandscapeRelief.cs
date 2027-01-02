using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Covenant.WorldBuilding
{
    /// <summary>Visual terrain relief only. Uses the authored paint, roads and actual trees;
    /// never edits elevations, colliders, tree positions or the settlement layout.</summary>
    internal static class CovenantLandscapeRelief
    {
        const string Root="Assets/World/Generated";
        internal const string ForestLayer="forest_grass";
        internal static readonly string[] BaseLayers={"grass","sand","rock","ash","soil","dirt","paving"};

        readonly struct RootPatch
        {
            public readonly Vector2 Position;
            public readonly float Radius;
            public RootPatch(Vector2 position,float radius){Position=position;Radius=radius;}
        }

        internal static bool ValidLayers(TerrainLayer[] layers)
        {
            if(layers==null||(layers.Length!=BaseLayers.Length&&layers.Length!=BaseLayers.Length+1))return false;
            for(int i=0;i<BaseLayers.Length;i++)
                if(layers[i]==null||layers[i].name!=BaseLayers[i])return false;
            return layers.Length==BaseLayers.Length||
                layers[BaseLayers.Length]!=null&&layers[BaseLayers.Length].name==ForestLayer;
        }

        [MenuItem("Covenant/World/Bake Landscape Relief")]
        public static void Bake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before baking landscape relief.");
            CovenantPrefabLibraryAudit.RequireIdle();
            var world=GameObject.Find("Trivium World");
            var terrainRoot=world!=null?world.transform.Find("Terrain"):null;
            if(terrainRoot==null)throw new InvalidOperationException("Open the existing GameWorld scene first.");
            var terrains=terrainRoot.GetComponentsInChildren<Terrain>(true);
            ValidateTerrains(terrains);
            if(!CovenantSettlementTerrain.TryReadPaintNetwork(out var roads))
                throw new InvalidOperationException("The saved street network is missing. Keep the existing terrain unchanged and restore its road plan first.");
            AssetDatabase.SaveAssets();
            string backup=Path.Combine("Logs","LandscapeRelief",DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff"));
            Directory.CreateDirectory(backup);
            foreach(var terrain in terrains)
            {
                string path=AssetDatabase.GetAssetPath(terrain.terrainData);
                if(string.IsNullOrEmpty(path))throw new InvalidOperationException("TerrainData must be saved before the bake: "+terrain.name);
                File.Copy(path,Path.Combine(backup,Path.GetFileName(path)),true);
            }
            WorldTextures.BakeLandscapeLayers(Root);
            Apply(terrains,roads);
            AssetDatabase.SaveAssets();
            Debug.Log("COVENANT_LANDSCAPE_RELIEF_BAKED: "+terrains.Length+" terrain tiles; original heightmaps unchanged. Terrain backup: "+backup);
        }

        static void ValidateTerrains(Terrain[] terrains)
        {
            if(terrains==null||terrains.Length==0)throw new InvalidOperationException("No existing terrain tiles.");
            if(terrains.Any(t=>t==null||t.terrainData==null||!ValidLayers(t.terrainData.terrainLayers)))
                throw new InvalidOperationException("Unexpected terrain layer configuration; no terrain paint was changed.");
            if(terrains.Select(t=>t.terrainData).Distinct().Count()!=terrains.Length)
                throw new InvalidOperationException("Terrain tiles must use independent TerrainData assets.");
        }

        internal static void Apply(Terrain[] terrains,IEnumerable<CovenantSettlementTerrain.Street> roads)
        {
            ValidateTerrains(terrains);
            var forest=AssetDatabase.LoadAssetAtPath<TerrainLayer>(Root+"/Layers/"+ForestLayer+".terrainlayer");
            if(forest==null)throw new InvalidOperationException("The forest relief layer has not been baked.");
            var dirt=(roads??Array.Empty<CovenantSettlementTerrain.Street>()).Where(r=>r.paint=="dirt"&&r.half>0).ToArray();
            var roots=new List<RootPatch>();
            foreach(var terrain in terrains)
            {
                var data=terrain.terrainData;
                var origin=terrain.transform.position;
                var size=data.size;
                foreach(var tree in data.treeInstances)
                    roots.Add(new RootPatch(new Vector2(origin.x+tree.position.x*size.x,origin.z+tree.position.z*size.z),
                        Mathf.Clamp(tree.widthScale*4.1f,2.5f,5.5f)));
            }
            try
            {
                for(int index=0;index<terrains.Length;index++)
                {
                    var terrain=terrains[index];
                    EditorUtility.DisplayProgressBar("Landscape relief",terrain.name,index/(float)terrains.Length);
                    Paint(terrain,forest,dirt,roots);
                }
            }
            finally{EditorUtility.ClearProgressBar();}
        }

        static void Paint(Terrain terrain,TerrainLayer forest,CovenantSettlementTerrain.Street[] roads,List<RootPatch> roots)
        {
            var data=terrain.terrainData;
            int oldW=data.alphamapWidth,oldH=data.alphamapHeight;
            var old=data.GetAlphamaps(0,0,oldW,oldH);
            var layers=data.terrainLayers;
            int forestIndex=BaseLayers.Length,oldLayerCount=layers.Length;
            // Older 512m tiles used a 256 control map (two metres per texel).
            // Resample existing paint before altering terrain layers or resolution, retaining all weights.
            int resolution=Mathf.Max(1024,data.alphamapResolution);
            if(data.alphamapResolution!=resolution)data.alphamapResolution=resolution;
            int w=data.alphamapWidth,h=data.alphamapHeight;
            if(oldLayerCount==BaseLayers.Length)
                data.terrainLayers=layers.Concat(new[]{forest}).ToArray();
            else if(layers[forestIndex]!=forest)
            {
                layers[forestIndex]=forest;
                data.terrainLayers=layers;
            }
            float[,,] map=old;
            if(w!=oldW||h!=oldH||oldLayerCount!=BaseLayers.Length+1)
            {
                map=new float[h,w,BaseLayers.Length+1];
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                {
                    float sx=Mathf.Clamp((x+.5f)*oldW/w-.5f,0,oldW-1);
                    float sy=Mathf.Clamp((y+.5f)*oldH/h-.5f,0,oldH-1);
                    int x0=Mathf.FloorToInt(sx),y0=Mathf.FloorToInt(sy);
                    int x1=Mathf.Min(x0+1,oldW-1),y1=Mathf.Min(y0+1,oldH-1);
                    for(int i=0;i<oldLayerCount;i++)
                        map[y,x,i]=Mathf.Lerp(Mathf.Lerp(old[y0,x0,i],old[y0,x1,i],sx-x0),
                            Mathf.Lerp(old[y1,x0,i],old[y1,x1,i],sx-x0),sy-y0);
                }
            }
            var origin=terrain.transform.position;
            var size=data.size;
            float dx=size.x/w,dz=size.z/h;
            float[,] canopy=new float[h,w],roadCentre=new float[h,w],roadCoverage=new float[h,w];

            // Rasterize real tree positions, including trees just beyond a tile seam.
            foreach(var root in roots)
            {
                float r=root.Radius;
                float localX=root.Position.x-origin.x,localZ=root.Position.y-origin.z;
                if(localX+r<0||localX-r>size.x||localZ+r<0||localZ-r>size.z)continue;
                int x0=Mathf.Clamp(Mathf.FloorToInt((localX-r)/dx),0,w-1),x1=Mathf.Clamp(Mathf.CeilToInt((localX+r)/dx),0,w-1);
                int z0=Mathf.Clamp(Mathf.FloorToInt((localZ-r)/dz),0,h-1),z1=Mathf.Clamp(Mathf.CeilToInt((localZ+r)/dz),0,h-1);
                for(int y=z0;y<=z1;y++)for(int x=x0;x<=x1;x++)
                {
                    float ox=(x+.5f)*dx-localX,oz=(y+.5f)*dz-localZ;
                    float distance=Mathf.Sqrt(ox*ox+oz*oz);
                    float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(r*.28f,r,distance));
                    canopy[y,x]=Mathf.Max(canopy[y,x],weight);
                }
            }

            // The saved dirt-road centreline is the source of truth. A value of zero
            // means untouched, one means shoulder, two means the fully compacted centre.
            foreach(var road in roads)
            {
                float ax=road.a.x-origin.x,az=road.a.y-origin.z,bx=road.b.x-origin.x,bz=road.b.y-origin.z;
                float minX=Mathf.Min(ax,bx)-road.half,maxX=Mathf.Max(ax,bx)+road.half;
                float minZ=Mathf.Min(az,bz)-road.half,maxZ=Mathf.Max(az,bz)+road.half;
                if(maxX<0||minX>size.x||maxZ<0||minZ>size.z)continue;
                int x0=Mathf.Clamp(Mathf.FloorToInt(minX/dx),0,w-1),x1=Mathf.Clamp(Mathf.CeilToInt(maxX/dx),0,w-1);
                int z0=Mathf.Clamp(Mathf.FloorToInt(minZ/dz),0,h-1),z1=Mathf.Clamp(Mathf.CeilToInt(maxZ/dz),0,h-1);
                var a=new Vector2(ax,az);var ab=new Vector2(bx-ax,bz-az);
                float length=Mathf.Max(.0001f,ab.sqrMagnitude);
                for(int y=z0;y<=z1;y++)for(int x=x0;x<=x1;x++)
                {
                    var p=new Vector2((x+.5f)*dx,(y+.5f)*dz);
                    float t=Mathf.Clamp01(Vector2.Dot(p-a,ab)/length);
                    float distance=Vector2.Distance(p,a+t*ab)/road.half;
                    if(distance>1)continue;
                    float centre=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,.80f,distance));
                    roadCentre[y,x]=Mathf.Max(roadCentre[y,x],1+centre);
                    roadCoverage[y,x]=Mathf.Max(roadCoverage[y,x],1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,1f,distance)));
                }
            }

            const int Grass=0,Sand=1,Dirt=5,Paving=6;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                // Redistribute only the combined original grass/forest weight. Repeated bakes
                // are idempotent and removing a tree restores the visible grassy surface.
                float natural=map[y,x,Grass]+map[y,x,forestIndex];
                float cover=canopy[y,x]*.92f*(1-roadCoverage[y,x])*
                    (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.22f,map[y,x,Paving])));
                map[y,x,forestIndex]=natural*cover;
                map[y,x,Grass]=natural-map[y,x,forestIndex];

                // Use existing sand for the smooth centre and existing dirt for rough shoulders.
                // Repartition only the sand+dirt contribution inside the saved dirt road.
                // Paved roads, crop plots and all other layer weights remain intact.
                if(roadCentre[y,x]>0&&map[y,x,Paving]<.15f)
                {
                    float total=map[y,x,Sand]+map[y,x,Dirt];
                    if(total>.0001f)
                    {
                        float central=Mathf.Clamp01(roadCentre[y,x]-1);
                        map[y,x,Sand]=Mathf.Lerp(map[y,x,Sand],total*central,roadCoverage[y,x]);
                        map[y,x,Dirt]=total-map[y,x,Sand];
                    }
                }
            }
            data.SetAlphamaps(0,0,map);
            if(!terrain.drawInstanced)
            {
                Undo.RecordObject(terrain,"Enable terrain surface normal maps");
                terrain.drawInstanced=true;
                PrefabUtility.RecordPrefabInstancePropertyModifications(terrain);
                if(terrain.gameObject.scene.IsValid())EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            }
            terrain.Flush();
            EditorUtility.SetDirty(data);
            EditorUtility.SetDirty(terrain);
        }
    }
}
