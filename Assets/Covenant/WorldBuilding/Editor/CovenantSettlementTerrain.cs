using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Rebuildable settlement elevation on the existing 24 Terrain objects, with no overlay collider.</summary>
public static class CovenantSettlementTerrain
{
    const string Folder = "Assets/World/SettlementContours";
    const string ScenePath = "Assets/Scenes/GameWorld.unity";
    const float Margin = 24;
    [Serializable]
    internal struct Street
    {
        public Vector2 a, b;
        public float half;
        public string paint;
        internal Street(Vector2 a, Vector2 b, float half,string paint="dirt") { this.a=a; this.b=b; this.half=half;this.paint=paint; }
    }

    [Serializable] sealed class StreetData { public Street[] streets; public Street[] pedestrian; }

    // Keep the regional road plan independent of the derived entrance links. A refit
    // may regenerate local approaches but must not reroute an already saved trade network.
    internal static bool TryReadRegionalNetwork(out Street[] streets,out Street[] pedestrian)
    {
        streets=Array.Empty<Street>(); pedestrian=Array.Empty<Street>();
        string path=Folder+"/regional-streets.json";
        if(!File.Exists(path))return false;
        var data=JsonUtility.FromJson<StreetData>(File.ReadAllText(path));
        if(data==null||data.streets==null||data.streets.Length==0||data.pedestrian==null||
            data.streets.Any(s=>s.half<=0||string.IsNullOrEmpty(s.paint)))
            throw new InvalidOperationException("Saved regional street network is invalid: "+path);
        streets=data.streets; pedestrian=data.pedestrian; return true;
    }

    // The grading network includes the derived entrance links, unlike the regional plan.
    internal static bool TryReadPaintNetwork(out Street[] streets)
    {
        string path=Folder+"/streets.json";
        if(!File.Exists(path))return TryReadRegionalNetwork(out streets,out _);
        var data=JsonUtility.FromJson<StreetData>(File.ReadAllText(path));
        if(data==null||data.streets==null||data.streets.Length==0||
            data.streets.Any(s=>s.half<=0||string.IsNullOrEmpty(s.paint)))
            throw new InvalidOperationException("Saved street network is invalid: "+path);
        streets=data.streets;return true;
    }

    internal static void SaveRegionalNetwork(IEnumerable<Street> streets,IEnumerable<Street> pedestrian)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Folder+"/regional-streets.json",JsonUtility.ToJson(
            new StreetData{streets=streets.ToArray(),pedestrian=pedestrian.ToArray()},true));
        AssetDatabase.Refresh();
    }

    [MenuItem("Covenant/World/Generate Settlement Terrain (0.5 m)")]
    public static void Generate() => GenerateScene(.5f);
    [MenuItem("Covenant/World/Generate Settlement Terrain (0.25 m)")]
    public static void GenerateFine() => GenerateScene(.25f);

    static void GenerateScene(float spacing)
    {
        // Elevation changes invalidate foundations and entrance stairs: use the full dependency pass.
        float previous=RequestedSpacing;RequestedSpacing=spacing;
        try{CovenantWorldAssembly.RefitSettlements();}
        finally{RequestedSpacing=previous;}
    }
    internal static float RequestedSpacing=.5f;

    static string Key(Terrain terrain) => Mathf.RoundToInt(terrain.transform.position.x/512)+"_"+Mathf.RoundToInt(terrain.transform.position.z/512);
    static float Sample(float[,] h,float x,float z)
    {
        int w=h.GetLength(1), d=h.GetLength(0);
        float gx=Mathf.Clamp01(x)*(w-1),gz=Mathf.Clamp01(z)*(d-1);
        int ix=Mathf.Min((int)gx,w-2),iz=Mathf.Min((int)gz,d-2);
        return Mathf.Lerp(Mathf.Lerp(h[iz,ix],h[iz,ix+1],gx-ix),
            Mathf.Lerp(h[iz+1,ix],h[iz+1,ix+1],gx-ix),gz-iz);
    }

    internal static void DisconnectNeighbors(Terrain[] terrains)
    {
        Covenant.Streaming.TerrainSeams.Disconnect(terrains);
        foreach(var terrain in terrains)
            if(terrain!=null)
            {
                EditorUtility.SetDirty(terrain);
                if(PrefabUtility.IsPartOfPrefabInstance(terrain))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(terrain);
            }
    }

    [MenuItem("Covenant/World/Disable Terrain Neighbors")]
    public static void DisableTerrainNeighbors()
    {
        var terrains=LoadedTerrains();
        if(terrains.Length==0){Debug.LogWarning("No terrain tiles in loaded scenes.");return;}
        Undo.RecordObjects(terrains,"Disable Terrain Neighbors");
        DisconnectNeighbors(terrains);
        foreach(var scene in terrains.Select(t=>t.gameObject.scene).Distinct())
            EditorSceneManager.MarkSceneDirty(scene);
        Selection.objects=Array.Empty<UnityEngine.Object>();
        Debug.Log("Isolated "+terrains.Length+" terrain tiles across loaded scenes. Auto Connect disabled; unique grouping IDs assigned. Save the modified scenes.");
        ReportTerrainNeighbors();
    }

    static Terrain[] LoadedTerrains()
    {
        var all=new List<Terrain>();
        for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
            if(!scene.isLoaded)continue;
            foreach(var root in scene.GetRootGameObjects())all.AddRange(root.GetComponentsInChildren<Terrain>(true));
        }
        return all.Distinct().ToArray();
    }

    [MenuItem("Covenant/World/Report Terrain Neighbors")]
    public static void ReportTerrainNeighbors()
    {
        var terrains=LoadedTerrains();
        var lines=new List<string>();
        foreach(var t in terrains)
        {
            var p=t.transform.position;
            var d=t.terrainData;
            string Name(Terrain n)=>n==null?"none":n.name;
            lines.Add($"{t.gameObject.scene.name}/{t.name} at {p}: active={t.isActiveAndEnabled}, resolution={d?.heightmapResolution}, group={t.groupingID}, auto={t.allowAutoConnect}, left={Name(t.leftNeighbor)}, top={Name(t.topNeighbor)}, right={Name(t.rightNeighbor)}, bottom={Name(t.bottomNeighbor)}");
        }
        // Overlapping active terrains can cause ambiguous tile discovery in Unity's tools.
        for(int i=0;i<terrains.Length;i++)for(int j=i+1;j<terrains.Length;j++)
        {
            var a=terrains[i];var b=terrains[j];
            if(!a.isActiveAndEnabled||!b.isActiveAndEnabled||a.terrainData==null||b.terrainData==null)continue;
            var p=a.transform.position;var q=b.transform.position;
            var s=a.terrainData.size;var z=b.terrainData.size;
            float overlapX=Mathf.Min(p.x+s.x,q.x+z.x)-Mathf.Max(p.x,q.x);
            float overlapZ=Mathf.Min(p.z+s.z,q.z+z.z)-Mathf.Max(p.z,q.z);
            if(overlapX>.01f&&overlapZ>.01f)
                lines.Add($"OVERLAP: {a.gameObject.scene.name}/{a.name} and {b.gameObject.scene.name}/{b.name} ({overlapX:F2} x {overlapZ:F2} m)");
        }
        Debug.Log("Terrain neighbor report: "+terrains.Length+" tiles\n"+string.Join("\n",lines));
    }

    // Called after regional heights and street routing are established. Baselines are refreshed
    // only by the assembly/refit, never from a previously refined surface during a standalone rebuild.
    internal static void Apply(Transform root,float spacing,IEnumerable<Street> streets,bool refreshBaseline)
    {
        if(spacing!=.5f && spacing!=.25f) throw new ArgumentOutOfRangeException(nameof(spacing));
        Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
        var terrains=root.Find("Terrain").GetComponentsInChildren<Terrain>(true).OrderBy(Key).ToArray();
        if(terrains.Length!=24) throw new InvalidOperationException("Expected the authored 6 x 4 regional terrain grid (24 tiles), found "+terrains.Length);
        if(terrains.Select(Key).Distinct().Count()!=terrains.Length||
            terrains.Select(t=>t.terrainData).Distinct().Count()!=terrains.Length)
            throw new InvalidOperationException("Regional terrain tiles have duplicate positions or shared TerrainData.");
        var plots=new List<Bounds>();
        foreach(Transform civ in root)
        {
            if(!civ.name.StartsWith("C0",StringComparison.Ordinal)) continue;
            foreach(Transform town in civ)
            foreach(Transform child in town)
            {
                var filters=child.GetComponentsInChildren<MeshFilter>(true);
                bool found=false; Bounds bounds=default;
                foreach(var filter in filters)
                {
                    if(!CovenantStructureGeometry.TryGetAuthoredMesh(filter,out var authored))continue;
                    var local=authored.bounds;
                    for(int c=0;c<8;c++)
                    {
                        var p=filter.transform.TransformPoint(local.center+Vector3.Scale(local.extents,
                            new Vector3((c&1)==0?-1:1,(c&2)==0?-1:1,(c&4)==0?-1:1)));
                        if(!found){bounds=new Bounds(p,Vector3.zero);found=true;}else bounds.Encapsulate(p);
                    }
                }
                if(found) plots.Add(bounds);
            }
        }
        if(plots.Count<100) throw new InvalidOperationException("Settlement building inventory is incomplete");
        string routePath=Folder+"/streets.json";
        if(streets==null&&!File.Exists(routePath)) throw new InvalidOperationException("Run Refit Settlements to Landscape first to persist the existing street network.");
        var routes=streets!=null?streets.ToArray():
            (File.Exists(routePath)?JsonUtility.FromJson<StreetData>(File.ReadAllText(routePath)).streets:Array.Empty<Street>());
        // Preflight all terrain/collider and baseline identities before any elevation write.
        foreach(var terrain in terrains)
        {
            var data=terrain.terrainData; var collider=terrain.GetComponent<TerrainCollider>();
            if(data==null || collider==null || collider.terrainData!=data ||
                (data.size-new Vector3(512,180,512)).sqrMagnitude>.01f ||
                string.IsNullOrEmpty(AssetDatabase.GetAssetPath(data)))
                throw new InvalidOperationException("Unexpected terrain or collider: "+terrain.name);
        }
        string backup="Logs/SettlementContours/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff");
        Directory.CreateDirectory(backup);
        File.Copy(ScenePath,backup+"/GameWorld.unity",true);
        foreach(var terrain in terrains)
            File.Copy(AssetDatabase.GetAssetPath(terrain.terrainData),backup+"/"+Key(terrain)+".asset",true);
        // Mixed-resolution terrain must never be linked, even temporarily during resizing.
        DisconnectNeighbors(terrains);
        if(streets!=null) File.WriteAllText(routePath,JsonUtility.ToJson(new StreetData{streets=routes},true));
        foreach(var terrain in terrains)
        {
            var data=terrain.terrainData; var origin=terrain.transform.position;
            string baselinePath=Folder+"/regional_"+Key(terrain)+".asset";
            var baseline=AssetDatabase.LoadAssetAtPath<TerrainData>(baselinePath);
            if(baseline==null)
            {
                baseline=UnityEngine.Object.Instantiate(data);
                AssetDatabase.CreateAsset(baseline,baselinePath);
            }
            else if(refreshBaseline) EditorUtility.CopySerialized(data,baseline);
            EditorUtility.SetDirty(baseline);
            var tile=new Rect(origin.x,origin.z,512,512);
            var localPlots=plots.Where(b=>tile.Overlaps(new Rect(b.min.x-Margin,b.min.z-Margin,b.size.x+2*Margin,b.size.z+2*Margin))).ToArray();
            if(localPlots.Length==0) continue;
            int resolution=Mathf.RoundToInt(512/spacing)+1;
            var source=baseline.GetHeights(0,0,baseline.heightmapResolution,baseline.heightmapResolution);
            var values=new float[resolution,resolution];
            // Bin street segments to avoid scanning the complete world road network per sample.
            var bins=new Dictionary<Vector2Int,List<Street>>();
            foreach(var road in routes)
            {
                float reach=road.half+1;
                int x0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(road.a.x,road.b.x)-reach-origin.x)/16));
                int x1=Mathf.Min(31,Mathf.FloorToInt((Mathf.Max(road.a.x,road.b.x)+reach-origin.x)/16));
                int z0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(road.a.y,road.b.y)-reach-origin.z)/16));
                int z1=Mathf.Min(31,Mathf.FloorToInt((Mathf.Max(road.a.y,road.b.y)+reach-origin.z)/16));
                for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                {
                    var key=new Vector2Int(x,z);
                    if(!bins.TryGetValue(key,out var list))bins[key]=list=new List<Street>();
                    list.Add(road);
                }
            }
            for(int z=0;z<resolution;z++)for(int x=0;x<resolution;x++)
            {
                float u=x/(float)(resolution-1),v=z/(float)(resolution-1);
                float y=Sample(source,u,v);
                var p=new Vector2(origin.x+x*spacing,origin.z+z*spacing);
                // Exact original border elevations keep mixed-resolution tile boundaries continuous.
                float border=Mathf.Min(Mathf.Min(x*spacing,z*spacing),Mathf.Min((resolution-1-x)*spacing,(resolution-1-z)*spacing));
                if(border>0 && bins.TryGetValue(new Vector2Int(Mathf.Min(31,(int)(x*spacing/16)),Mathf.Min(31,(int)(z*spacing/16))),out var near))
                {
                    float crown=0;
                    foreach(var road in near)
                    {
                        var ab=road.b-road.a;
                        float t=Mathf.Clamp01(Vector2.Dot(p-road.a,ab)/Mathf.Max(.001f,ab.sqrMagnitude));
                        float d=Vector2.Distance(p,road.a+t*ab);
                        float width=Mathf.Max(.5f,road.half);
                        // Bounded camber, wheelway grading and downhill side drains are elevation,
                        // not a texture overlay. Blend each segment's profile at its junctions.
                        float profile=.12f*Mathf.Pow(Mathf.Clamp01(1-d/width),2);
                        float gutter=-.16f*Mathf.Clamp01(1-Mathf.Abs(d-width-.3f)/.35f);
                        float sideLevel=Sample(source,(road.a.x+t*ab.x-origin.x)/512,(road.a.y+t*ab.y-origin.z)/512);
                        float grade=Mathf.Clamp((sideLevel-y)*data.size.y,-.18f,.18f)*Mathf.Clamp01(1-d/width);
                        float delta=profile+gutter+grade;
                        if(Mathf.Abs(delta)>Mathf.Abs(crown))crown=delta;
                    }
                    // Keep every existing building contact surface and entrance apron unchanged.
                    if(Mathf.Abs(crown)>.00001f)
                    {
                        float settlement=0,contact=1;
                        foreach(var b in localPlots)
                        {
                            float dx=Mathf.Max(Mathf.Max(b.min.x-p.x,0),p.x-b.max.x),dz=Mathf.Max(Mathf.Max(b.min.z-p.y,0),p.y-b.max.z);
                            float distance=Mathf.Sqrt(dx*dx+dz*dz);
                            contact=Mathf.Min(contact,Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,4,distance)));
                            settlement=Mathf.Max(settlement,1-Mathf.SmoothStep(0,1,distance/Margin));
                        }
                        y+=crown*settlement*contact*Mathf.SmoothStep(0,1,border/4)/data.size.y;
                    }
                }
                values[z,x]=y;
            }
            var size=data.size;
            data.heightmapResolution=resolution; data.size=size; data.SetHeights(0,0,values);
            terrain.GetComponent<TerrainCollider>().terrainData=data;
            terrain.heightmapPixelError=1;
            terrain.basemapDistance=1500;terrain.drawInstanced=true; terrain.Flush(); EditorUtility.SetDirty(data);
        }
        Physics.SyncTransforms();
        AssetDatabase.SaveAssets();
        Debug.Log("Settlement TerrainData rebuilt at "+spacing+" m; regional baselines: "+Folder+"; backup: "+backup);
    }
}
