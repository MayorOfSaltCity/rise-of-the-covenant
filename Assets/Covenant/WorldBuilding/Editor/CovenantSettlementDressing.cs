using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Covenant.Weathering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Random = System.Random;

/// <summary>Enhances the existing authored settlement layout; never assembles terrain, moves landmarks or changes population.</summary>
public static class CovenantSettlementDressing
{
    const string ScenePath = "Assets/Scenes/GameWorld.unity";
    const string RootName = "Settlement dressing (generated)";
    const string TemporaryName = "Settlement dressing (staging)";
    const string Props = "Assets/Medieval Props Pack 01/Universal Render Pipeline(URP)/Prefabs/";
    const string Trees = "Assets/Realistic Tree/Prefabs/Standard/";
    const string Materials = "Assets/World/DressingMaterials";
    static readonly string[] HomeProps = { "Barrel 01", "Wooden_Bucket_1", "Wooden Box 01", "Vase_2", "Crate_01", "Clay Pot" };
    static readonly string[] TradeProps = { "Barrel 01", "Crate_01", "Crate_02", "Crate_03", "Handcart", "Old_Table", "Wooden_Bucket_1" };
    static readonly string[] TreeSpecies = { "Ash", "Birch", "Chestnut", "Spruce", "Weeping Willow" };
    static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
    static readonly Dictionary<Material, Material> converted = new Dictionary<Material, Material>();
    static readonly List<Bounds> occupied = new List<Bounds>();
    static Terrain[] terrains;
    static Transform world;

    [MenuItem("Covenant/World/Upgrade Existing Settlements")]
    public static void Apply()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        ApplyToScene(scene);
        VerifyScene(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Unable to save the settlement upgrade.");
        AssetDatabase.SaveAssets();
        Debug.Log("COVENANT_SETTLEMENT_DRESSING_VERIFIED");
    }

    [MenuItem("Covenant/World/Verify Settlement Upgrade")]
    public static void Verify()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        VerifyScene(scene);
        Debug.Log("COVENANT_SETTLEMENT_DRESSING_VERIFIED");
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static GameObject Load(string path)
    {
        if (!prefabs.TryGetValue(path, out var prefab))
        {
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(prefab != null, "Missing local imported prefab: " + path);
            Require(prefab.GetComponentsInChildren<MeshRenderer>(true).Length > 0, "No mesh renderers: " + path);
            prefabs.Add(path, prefab);
        }
        return prefab;
    }

    static string TreePath(string type, int variant) =>
        Trees + type + "/" + (type == "Weeping Willow" ? "Weeping_Willow" : type) + " " + variant + ".prefab";

    static void ApplyToScene(Scene scene)
    {
        Require(GraphicsSettings.currentRenderPipeline == null,
            "Settlement dressing is configured for the project's Built-in Render Pipeline. Do not migrate the render pipeline.");
        world = scene.GetRootGameObjects().Single(g => g.name == "Trivium World").transform;
        terrains = world.GetComponentsInChildren<Terrain>(true);
        Require(terrains.Length == 24, "Expected the existing 24 terrain tiles.");
        // Preflight the actual templates before any scene changes.
        prefabs.Clear(); converted.Clear(); occupied.Clear();
        foreach (string name in HomeProps.Concat(TradeProps).Distinct()) Load(Props + name + ".prefab");
        foreach (string species in TreeSpecies)
            for (int variant = 1; variant <= 3; variant++) Load(TreePath(species, variant));
        Require(Shader.Find("Standard") != null, "Built-in Standard shader not available.");
        Directory.CreateDirectory(Materials);
        AssetDatabase.Refresh();

        Physics.SyncTransforms();
        foreach (var collider in world.GetComponentsInChildren<Collider>(true))
            if (collider != null && collider.enabled && !collider.isTrigger &&
                !(collider is TerrainCollider) && !Generated(collider.transform))
                occupied.Add(collider.bounds);

        var settlements = new List<Transform>();
        foreach (Transform civilisation in world)
            if (civilisation.name.StartsWith("C0", StringComparison.Ordinal))
                foreach (Transform settlement in civilisation) settlements.Add(settlement);
        Require(settlements.Count >= 20, "Authored settlement hierarchy missing.");
        var staged = new List<Transform>();
        int props = 0, trees = 0;
        try
        {
            foreach (var settlement in settlements)
            {
                Require(settlement.Find(TemporaryName) == null, "Unexpected staging root; remove only after inspecting: " + settlement.name);
                var detail = new GameObject(TemporaryName).transform;
                detail.SetParent(settlement, false);
                staged.Add(detail);
                Dress(settlement, detail, ref props, ref trees);
            }
            Require(props > 20 && trees > 10, $"Insufficient legal dressing placements: {props} props, {trees} trees.");
            // Only replace our own previously generated grouping after a successful staging pass.
            foreach (var detail in staged)
            {
                var old = detail.parent.Find(RootName);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                detail.name = RootName;
            }
        }
        catch
        {
            foreach (var detail in staged)
                if (detail != null && detail.name == TemporaryName) UnityEngine.Object.DestroyImmediate(detail.gameObject);
            throw;
        }
        Forests(settlements);
        Debug.Log($"Covenant dressing: {settlements.Count} existing sites, {props} functional props, {trees} trees. No landmarks moved.");
    }


    const string GroundedTrees = "Assets/World/GroundedTrees";
    static GameObject GroundedTree(GameObject source)
    {
        Directory.CreateDirectory(GroundedTrees);
        AssetDatabase.Refresh();
        string guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
        string path=GroundedTrees+"/"+guid+".prefab";
        if (UseSourceTreeMeshes(source)) return GroundedSourceTree(source,path);
        var root=new GameObject(source.name+" (terrain)");
        var temporary=new List<Mesh>();
        try
        {
            var model=(GameObject)PrefabUtility.InstantiatePrefab(source,root.transform);
            model.transform.localPosition=Vector3.zero;
            model.transform.localRotation=Quaternion.identity;
            var filters=model.GetComponentsInChildren<MeshFilter>(true).Where(f=>{
                var renderer=f.GetComponent<MeshRenderer>();
                if(f.sharedMesh==null||renderer==null||!renderer.enabled||!f.gameObject.activeInHierarchy)return false;
                var lod=f.GetComponentInParent<LODGroup>();
                return lod==null||lod.GetLODs().Length==0||lod.GetLODs()[0].renderers.Contains(renderer);
            }).ToArray();
            Require(filters.Length>0,"No usable LOD0 geometry: "+source.name);
            var groups=new Dictionary<Material,List<CombineInstance>>();
            foreach(var filter in filters)
            {
                var mesh=filter.sharedMesh;
                if(!mesh.isReadable)
                {
                    string assetPath=AssetDatabase.GetAssetPath(mesh);
                    var importer=AssetImporter.GetAtPath(assetPath) as ModelImporter;
                    Require(importer!=null,"Unreadable tree mesh: "+assetPath);
                    importer.isReadable=true;importer.SaveAndReimport();
                    mesh=filter.sharedMesh;
                }
                var mats=filter.GetComponent<MeshRenderer>().sharedMaterials;
                Require(mesh!=null&&mesh.isReadable&&mats.Length>=mesh.subMeshCount,"Invalid tree geometry/materials: "+source.name);
                for(int sub=0;sub<mesh.subMeshCount;sub++)
                {
                    var mat=mats[sub];Require(mat!=null,"Missing tree material: "+source.name);
                    if(!groups.TryGetValue(mat,out var list))groups.Add(mat,list=new List<CombineInstance>());
                    list.Add(new CombineInstance{mesh=mesh,subMeshIndex=sub,transform=root.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix});
                }
            }
            var parts=new List<CombineInstance>();
            foreach(var group in groups)
            {
                var part=new Mesh{indexFormat=IndexFormat.UInt32};
                temporary.Add(part);part.CombineMeshes(group.Value.ToArray(),true,true);
                parts.Add(new CombineInstance{mesh=part,transform=Matrix4x4.identity});
            }
            var combined=new Mesh{ name=source.name+" grounded LOD0",indexFormat=IndexFormat.UInt32 };
            temporary.Add(combined);combined.CombineMeshes(parts.ToArray(),false,false);
            combined.RecalculateBounds();
            float bottom=combined.bounds.min.y;
            var vertices=combined.vertices;
            for(int v=0;v<vertices.Length;v++)vertices[v].y-=bottom;
            combined.vertices=vertices;combined.RecalculateBounds();
            Require(combined.vertexCount>0&&combined.subMeshCount==groups.Count,"Empty or invalid combined tree: "+source.name);
            string meshPath=GroundedTrees+"/"+guid+".asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(saved==null){AssetDatabase.CreateAsset(combined,meshPath);saved=combined;temporary.Remove(combined);}
            else {EditorUtility.CopySerialized(combined,saved);EditorUtility.SetDirty(saved);}
            UnityEngine.Object.DestroyImmediate(model);
            root.AddComponent<MeshFilter>().sharedMesh=saved;
            root.AddComponent<MeshRenderer>().sharedMaterials=groups.Keys.ToArray();
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,path);
            Require(prefab!=null&&prefab.GetComponent<MeshRenderer>()!=null&&prefab.GetComponent<MeshFilter>().sharedMesh!=null,"Invalid terrain tree: "+source.name);
            Debug.Log($"Grounded terrain mesh {source.name}: {saved.vertexCount} vertices, {saved.subMeshCount} materials, offset {-bottom:F2}m");
            return prefab;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            foreach(var mesh in temporary)if(mesh!=null)UnityEngine.Object.DestroyImmediate(mesh);
        }
    }

    // These four species have vendor-authored multi-renderer LODs. Keep the original
    // mesh and material pairs rather than baking all foliage and bark into a single LOD0.
    static bool UseSourceTreeMeshes(GameObject source)
    {
        string path=AssetDatabase.GetAssetPath(source);
        return TreeSpecies.Skip(1).Any(species=>Enumerable.Range(1,3).Any(variant=>path==TreePath(species,variant)));
    }

    static GameObject GroundedSourceTree(GameObject source,string path)
    {
        bool exists=AssetDatabase.LoadAssetAtPath<GameObject>(path)!=null;
        var root=exists?PrefabUtility.LoadPrefabContents(path):new GameObject(Path.GetFileNameWithoutExtension(path));
        try
        {
            var model=(GameObject)PrefabUtility.InstantiatePrefab(source,root.transform);
            Require(model!=null,"Cannot instantiate tree model: "+source.name);
            PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            model.transform.localPosition=Vector3.zero;
            model.transform.localRotation=Quaternion.identity;
            // The vendor models can contain falling-leaf emitters. Terrain trees need meshes only.
            foreach(var particle in model.GetComponentsInChildren<ParticleSystem>(true))
            {
                particle.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=particle.main;main.playOnAwake=false;main.prewarm=false;
                var emission=particle.emission;emission.enabled=false;
                var renderer=particle.GetComponent<ParticleSystemRenderer>();
                if(renderer!=null)renderer.enabled=false;
            }
            foreach(var collider in model.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(collider);

            var validRenderers=model.GetComponentsInChildren<MeshRenderer>(true).Where(renderer=>{
                var filter=renderer.GetComponent<MeshFilter>();
                return renderer.enabled&&renderer.gameObject.activeInHierarchy&&filter!=null&&filter.sharedMesh!=null;
            }).ToArray();
            Require(validRenderers.Length>0,"No renderable source mesh: "+source.name);
            foreach(var renderer in validRenderers)
            {
                var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                var materials=renderer.sharedMaterials;
                Require(mesh.vertexCount>0&&materials.Length>=mesh.subMeshCount&&
                    materials.Take(mesh.subMeshCount).All(m=>m!=null&&m.shader!=null&&m.shader.isSupported),
                    "Missing source mesh/material: "+source.name+"/"+renderer.name);
            }

            var groups=model.GetComponentsInChildren<LODGroup>(true).Where(g=>g.GetLODs().Length>0).ToArray();
            LOD[] lods;
            if(groups.Length>0)
            {
                // Imported tree models normally contain one LODGroup. If geometry is split
                // into several groups, combine corresponding levels without losing a mesh.
                var groupLods=groups.Select(g=>g.GetLODs()).ToArray();
                var grouped=new HashSet<Renderer>(groupLods.SelectMany(g=>g).SelectMany(l=>l.renderers).Where(r=>r!=null));
                var permanent=validRenderers.Where(r=>!grouped.Contains(r)).Cast<Renderer>().ToArray();
                int count=groupLods.Max(g=>g.Length);
                var levels=new List<LOD>();
                for(int index=0;index<count;index++)
                {
                    var selected=groupLods.Select(g=>g[Mathf.Min(index,g.Length-1)]).ToArray();
                    var renderers=selected.SelectMany(l=>l.renderers).Where(r=>r is MeshRenderer mr&&validRenderers.Contains(mr))
                        .Concat(permanent).Distinct().ToArray();
                    if(renderers.Length==0)continue;
                    float transition=index==count-1?.001f:Mathf.Clamp(selected.Min(l=>l.screenRelativeTransitionHeight),.002f,.99f);
                    if(levels.Count>0)transition=Mathf.Min(transition,levels[levels.Count-1].screenRelativeTransitionHeight*.9f);
                    levels.Add(new LOD(transition,renderers));
                }
                Require(levels.Count>0,"No source LOD renderers: "+source.name);
                lods=levels.ToArray();
            }
            else
            {
                // Some imported variants expose just one mesh level.
                lods=new[]{new LOD(.001f,validRenderers.Cast<Renderer>().ToArray())};
            }
            // Ground the complete model by the lowest vertex bounds of its highest detail level.
            // A single offset applies to every LOD, so the tree never jumps between levels.
            float bottom=float.PositiveInfinity;
            foreach(var renderer in lods[0].renderers)
            {
                var filter=renderer.GetComponent<MeshFilter>();
                var b=filter.sharedMesh.bounds;
                for(int corner=0;corner<8;corner++)
                {
                    var p=b.center+Vector3.Scale(b.extents,new Vector3(
                        (corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                    bottom=Mathf.Min(bottom,root.transform.InverseTransformPoint(filter.transform.TransformPoint(p)).y);
                }
            }
            Require(!float.IsInfinity(bottom)&&!float.IsNaN(bottom),"Invalid tree bounds: "+source.name);
            model.transform.localPosition-=Vector3.up*bottom;
            // Retain the existing prefab root and asset GUID; replace only its old generated rendering.
            foreach(Transform child in root.transform.Cast<Transform>().ToArray())
                if(child!=model.transform)UnityEngine.Object.DestroyImmediate(child.gameObject);
            var oldRenderer=root.GetComponent<MeshRenderer>();if(oldRenderer!=null)UnityEngine.Object.DestroyImmediate(oldRenderer);
            var oldFilter=root.GetComponent<MeshFilter>();if(oldFilter!=null)UnityEngine.Object.DestroyImmediate(oldFilter);
            foreach(var group in groups)UnityEngine.Object.DestroyImmediate(group);
            // Unity's destroyed/missing component sentinel must be checked with Unity's null operator.
            // C# ?? can retain an editor fake-null object instead of adding the component.
            var lodGroup=root.GetComponent<LODGroup>();
            if(lodGroup==null)lodGroup=root.AddComponent<LODGroup>();
            Require(lodGroup!=null,"Unable to add terrain tree LODGroup: "+source.name);
            lodGroup.fadeMode=LODFadeMode.None;
            lodGroup.SetLODs(lods);
            lodGroup.RecalculateBounds();
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,path);
            Require(prefab!=null&&prefab.GetComponent<LODGroup>()!=null,"Unable to save source-mesh terrain tree: "+source.name);
            Debug.Log($"Terrain tree {source.name}: {lods.Length} original mesh LODs, grounded by {-bottom:F2}m");
            return prefab;
        }
        finally
        {
            if(exists)PrefabUtility.UnloadPrefabContents(root);
            else UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [MenuItem("Covenant/World/Repair Tree Meshes")]
    public static void RepairTreeMeshes()
    {
        Require(!EditorApplication.isPlayingOrWillChangePlaymode,"Stop Play mode before repairing tree meshes.");
        var scene=SceneManager.GetActiveScene();
        Require(scene.path==ScenePath,"Open the existing GameWorld scene first.");
        var worldRoot=scene.GetRootGameObjects().Single(g=>g.name=="Trivium World");
        var tiles=worldRoot.GetComponentsInChildren<Terrain>(true);
        Require(tiles.Length>0,"No existing terrain tiles.");
        prefabs.Clear();
        var replacements=new Dictionary<string,GameObject>();
        foreach(string species in TreeSpecies.Skip(1))
            for(int variant=1;variant<=3;variant++)
            {
                string sourcePath=TreePath(species,variant);
                var replacement=GroundedTree(Load(sourcePath));
                replacements[sourcePath]=replacement;
                replacements[AssetDatabase.GetAssetPath(replacement)]=replacement;
            }
        int updated=0;
        foreach(var tile in tiles)
        {
            var data=tile.terrainData;
            var prototypes=data.treePrototypes;
            var instances=data.treeInstances;
            bool changed=false;
            for(int i=0;i<prototypes.Length;i++)
            {
                if(prototypes[i].prefab==null)continue;
                string existing=AssetDatabase.GetAssetPath(prototypes[i].prefab);
                if(!replacements.TryGetValue(existing,out var replacement))continue;
                prototypes[i].prefab=replacement;
                changed=true;updated++;
            }
            if(!changed)continue;
            data.treePrototypes=prototypes;
            // Same indices, positions, rotations, sizes, colors and heights. No random replanting.
            data.SetTreeInstances(instances,false);
            data.RefreshPrototypes();
            tile.Flush();
            EditorUtility.SetDirty(data);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"COVENANT_TREE_MESHES_REPAIRED: {updated} existing prototype slots, tree placements retained.");
    }

    // Terrain instances, not thousands of individual scene objects.
    public static void GenerateForests(Scene scene)
    {
        world=scene.GetRootGameObjects().Single(g=>g.name=="Trivium World").transform;
        terrains=world.GetComponentsInChildren<Terrain>(true);
        var sites=new List<Transform>();
        foreach(Transform civ in world)if(civ.name.StartsWith("C0",StringComparison.Ordinal))foreach(Transform site in civ)sites.Add(site);
        prefabs.Clear();
        Forests(sites);
    }

    [MenuItem("Covenant/World/Regenerate Forests")]
    public static void RegenerateForests()
    {
        if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        GenerateForests(scene);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
    }

    static void Forests(List<Transform> settlements)
    {
        var sites = new List<Bounds>();
        foreach(var site in settlements)
        {
            bool found=false; Bounds bounds=default;
            foreach(Transform child in site)
                if(!Generated(child)&&RenderBounds(child,out var part))
                {if(!found){bounds=part;found=true;}else bounds.Encapsulate(part);}
            if(found)sites.Add(bounds);
        }
        var prototypes = TreeSpecies.SelectMany(species=>Enumerable.Range(1,3)
            .Select(variant=>new TreePrototype{prefab=GroundedTree(Load(TreePath(species,variant)))})).ToArray();
        // Explicit local prefab bindings; do not discover arbitrary vendor assets.
        int total=0;
        foreach(var terrain in terrains)
        {
            var data=terrain.terrainData;var origin=terrain.transform.position;var size=data.size;
            var rng=new Random(Seed(terrain.name+"/forest-v2"));
            var weights=data.GetAlphamaps(0,0,data.alphamapWidth,data.alphamapHeight);
            var localSites=sites.Where(q=>q.max.x>origin.x-350&&q.min.x<origin.x+size.x+350&&q.max.z>origin.z-350&&q.min.z<origin.z+size.z+350).ToArray();
            var instances=new List<TreeInstance>();
            terrain.drawTreesAndFoliage=true;
            // Jittered 4m lattice; continuous world-space noise creates stands and clearings.
            for(float z=2;z<size.z;z+=4)
            for(float x=2;x<size.x;x+=4)
            {
                float u=(x+Next(rng,-1.7f,1.7f))/size.x,v=(z+Next(rng,-1.7f,1.7f))/size.z;
                float wx=origin.x+u*size.x,wz=origin.z+v*size.z;
                float h=data.GetInterpolatedHeight(u,v)+origin.y;
                if(h<=20||data.GetSteepness(u,v)>36)continue;
                int ix=Mathf.Clamp((int)(u*data.alphamapWidth),0,data.alphamapWidth-1),iz=Mathf.Clamp((int)(v*data.alphamapHeight),0,data.alphamapHeight-1);
                float grass=0,blocked=0;
                for(int k=0;k<data.terrainLayers.Length;k++)
                {
                    var layer=data.terrainLayers[k];if(layer==null)continue;
                    string name=layer.name.ToLowerInvariant();
                    if(name.Contains("grass"))grass+=weights[iz,ix,k];
                    if(name.Contains("paving")||name.Contains("dirt")||name.Contains("soil")||name.Contains("sand")||name.Contains("ash"))blocked+=weights[iz,ix,k];
                }
                if(blocked>.15f||grass<.35f)continue;
                float distance=350;
                foreach(var q in localSites)
                {
                    float dx=Mathf.Max(0,Mathf.Max(q.min.x-wx,wx-q.max.x));
                    float dz=Mathf.Max(0,Mathf.Max(q.min.z-wz,wz-q.max.z));
                    distance=Mathf.Min(distance,Mathf.Sqrt(dx*dx+dz*dz));
                }
                if(distance<5)continue;
                float wilderness=Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,65,distance));
                float moisture=Mathf.Clamp01(WorldWearPolicy.Moisture(wx,wz));
                float stand=Mathf.PerlinNoise(wx*.006f+13,wz*.006f+27);
                float clearing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.47f,stand));
                float altitude=Mathf.InverseLerp(65,145,h);
                float density=Mathf.Lerp(.12f,1f,wilderness)*Mathf.Lerp(.35f,1f,clearing)*Mathf.Lerp(.72f,1f,moisture)*(1-.75f*Mathf.InverseLerp(135,175,h));
                if(rng.NextDouble()>density)continue;
                // Cooler uplands favour spruce/birch; moist lowlands favour willow/chestnut.
                int species;
                if(altitude>.55f)species=rng.NextDouble()<.8?3:1;
                else if(moisture>.72f&&h<55)species=rng.NextDouble()<.55?4:2;
                else if(moisture>.45f)species=rng.NextDouble()<.55?2:1;
                else species=0;
                float scale=Next(rng,.75f,1.25f);
                instances.Add(new TreeInstance{position=new Vector3(u,(h-origin.y)/size.y,v),prototypeIndex=species*3+rng.Next(3),heightScale=scale,widthScale=scale*Next(rng,.85f,1.15f),rotation=Next(rng,0,Mathf.PI*2),color=Color.white,lightmapColor=Color.white});
            }
            // Preserve unrelated terrain prototypes and instances; replace only our exact palette.
            var previous=data.treePrototypes;var old=data.treeInstances;
            var merged=previous.ToList();var indices=new int[prototypes.Length];
            for(int i=0;i<prototypes.Length;i++){int index=merged.FindIndex(q=>q.prefab==prototypes[i].prefab);if(index<0){index=merged.Count;merged.Add(prototypes[i]);}indices[i]=index;}
            var retained=old.Where(q=>q.prototypeIndex>=0&&q.prototypeIndex<previous.Length&&!prototypes.Any(p=>p.prefab==previous[q.prototypeIndex].prefab)&&!TreeSpecies.Any(species=>Enumerable.Range(1,3).Any(variant=>AssetDatabase.GetAssetPath(previous[q.prototypeIndex].prefab)==TreePath(species,variant)))).ToList();
            foreach(var tree in instances){var item=tree;item.prototypeIndex=indices[item.prototypeIndex];retained.Add(item);}
            data.treePrototypes=merged.ToArray();data.SetTreeInstances(retained.ToArray(),true);
            data.RefreshPrototypes();terrain.Flush();
            terrain.treeDistance=1100;terrain.treeBillboardDistance=180;terrain.treeMaximumFullLODCount=500;
            EditorUtility.SetDirty(data);EditorUtility.SetDirty(terrain);
            total+=instances.Count;
            Debug.Log($"Forest {terrain.name}: {instances.Count} ecological trees; layers: {string.Join(", ",data.terrainLayers.Select(l=>l==null?"null":l.name))}");
        }
        if(total==0)throw new InvalidOperationException("Forest generation produced zero trees. Inspect terrain layer names and tile diagnostics in Console.");
        Debug.Log($"COVENANT_FORESTS_GENERATED: {total} trees");
    }

    static bool Generated(Transform transform)
    {
        for (var node = transform; node != null; node = node.parent)
            if (node.name == RootName || node.name == TemporaryName) return true;
        return false;
    }

    static bool Home(string name) => new[] {"EmberHouse", "RiverHouse", "PortHouse", "Manor", "FreeHouse"}
        .Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));

    static bool Trade(string name)
    {
        name = name.ToLowerInvariant();
        return name.Contains("marketstall") || name.Contains("forgestall") || name.Contains("warehouse") ||
            name.Contains("barn") || name.Contains("furnace") || name.Contains("shipyard") || name.Contains("mine head");
    }

    static int Seed(string path)
    {
        unchecked { int seed = 19; foreach (char ch in path) seed = seed * 31 + ch; return seed; }
    }

    static float Next(Random rng, float min, float max) => Mathf.Lerp(min, max, (float)rng.NextDouble());

    static bool RenderBounds(Transform root, out Bounds bounds)
    {
        bounds = default; bool found = false;
        foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!renderer.enabled || renderer.bounds.size.sqrMagnitude < .001f) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return found;
    }

    static float Extent(Bounds b, Vector3 direction) =>
        Mathf.Abs(direction.x) * b.extents.x + Mathf.Abs(direction.z) * b.extents.z;

    static void Dress(Transform settlement, Transform detail, ref int props, ref int trees)
    {
        var rng = new Random(Seed(settlement.parent.name + "/" + settlement.name));
        var buildings = new List<Transform>();
        foreach (Transform child in settlement)
            if (!Generated(child) && RenderBounds(child, out _)) buildings.Add(child);
        if (buildings.Count == 0) return;
        bool ruins = settlement.parent.name.StartsWith("C06", StringComparison.Ordinal);
        string civ = settlement.parent.name.Substring(0, 3);
        var propsRoot = new GameObject("Props").transform; propsRoot.SetParent(detail, false);
        var treesRoot = new GameObject("Trees").transform; treesRoot.SetParent(detail, false);
        int targetProps = Mathf.Clamp(buildings.Count / 2, 4, 30), placedProps = 0;
        // Markets/industrial sites get functional crates and handcarts. Homes get ordinary domestic goods.
        if (!ruins)
        foreach (var anchor in buildings.Where(a => Trade(a.name)).Concat(buildings.Where(a => Home(a.name))))
        {
            if (placedProps >= targetProps || !RenderBounds(anchor, out Bounds bounds)) break;
            bool trade = Trade(anchor.name);
            string[] palette = trade ? TradeProps : HomeProps;
            // Place props against side/rear walls, not in the doorway or across the middle of a street.
            int count = trade ? 3 : 1;
            for (int i = 0; i < count && placedProps < targetProps; i++)
            {
                var prefab = Load(Props + palette[rng.Next(palette.Length)] + ".prefab");
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    Vector3 side = attempt % 3 == 0 ? anchor.right : attempt % 3 == 1 ? -anchor.right : -anchor.forward;
                    side.y = 0; side.Normalize();
                    Vector3 along = Vector3.Cross(Vector3.up, side);
                    Vector3 point = bounds.center + side * (Extent(bounds, side) + Next(rng,.8f,2.4f))
                        + along * Next(rng, -Extent(bounds, along)*.55f, Extent(bounds, along)*.55f);
                    if (!TryPlace(prefab, propsRoot, point, anchor.eulerAngles.y + Next(rng,-18f,18f), 1f, false)) continue;
                    placedProps++; props++; break;
                }
            }
        }

        Bounds site = new Bounds(buildings[0].position, Vector3.zero);
        foreach (var b in buildings) site.Encapsulate(b.position);
        int targetTrees = Mathf.Clamp(buildings.Count / 5 + 2, 2, 15);
        if (civ == "C01" || ruins) targetTrees = Mathf.Min(3, targetTrees);
        // Bias to the outskirts, keep existing roofs, walls, fields and authored tracks clear.
        int placedTrees = 0;
        for (int attempt = 0; attempt < targetTrees * 38 && placedTrees < targetTrees; attempt++)
        {
            float x = Next(rng, site.min.x - 14, site.max.x + 14);
            float z = Next(rng, site.min.z - 14, site.max.z + 14);
            var point = new Vector3(x,0,z);
            if (!Ground(point, true, out _, out _)) continue;
            float moisture = WorldWearPolicy.Moisture(x,z);
            string species = civ == "C04" ? (rng.Next(4) == 0 ? "Birch" : "Spruce")
                : civ == "C02" && moisture > .65f ? (rng.Next(3) == 0 ? "Weeping Willow" : "Birch")
                : civ == "C01" || ruins ? "Ash" : rng.Next(2) == 0 ? "Ash" : "Chestnut";
            var prefab = Load(TreePath(species, rng.Next(1,4)));
            if (TryPlace(prefab, treesRoot, point, Next(rng,0,360), Next(rng,.75f,1.10f), true))
            { placedTrees++; trees++; }
        }
    }

    static bool Ground(Vector3 point, bool tree, out float y, out Terrain chosen)
    {
        foreach (var terrain in terrains)
        {
            Vector3 origin = terrain.transform.position, size = terrain.terrainData.size;
            float u = (point.x - origin.x) / size.x, v = (point.z - origin.z) / size.z;
            if (u < 0 || v < 0 || u >= 1 || v >= 1) continue;
            var data = terrain.terrainData;
            y = terrain.SampleHeight(point) + origin.y; chosen = terrain;
            if (y <= 19.5f || data.GetSteepness(u,v) > (tree ? 21f : 12f)) return false;
            if (!tree) return true;
            int ix = Mathf.Clamp((int)(u * data.alphamapWidth),0,data.alphamapWidth-1);
            int iz = Mathf.Clamp((int)(v * data.alphamapHeight),0,data.alphamapHeight-1);
            var weights = data.GetAlphamaps(ix,iz,1,1);
            float blocked = 0, grass = 0;
            for (int i = 0; i < data.terrainLayers.Length; i++)
            {
                var layer = data.terrainLayers[i]; if (layer == null) continue;
                if (layer.name == "grass" || layer.name == "forest_grass") grass += weights[0,0,i];
                if (layer.name == "paving" || layer.name == "dirt" || layer.name == "sand" || layer.name == "ash")
                    blocked += weights[0,0,i];
            }
            return grass > .35f && blocked < .25f;
        }
        y = 0; chosen = null; return false;
    }

    static bool Overlaps(Bounds a, Bounds b, float gap)
    {
        // Buildings, props and trees cannot share their horizontal footprints.
        return Mathf.Abs(a.center.x - b.center.x) < a.extents.x+b.extents.x+gap &&
            Mathf.Abs(a.center.z - b.center.z) < a.extents.z+b.extents.z+gap;
    }

    static bool TryPlace(GameObject prefab, Transform parent, Vector3 point, float yaw, float scale, bool tree)
    {
        if (!Ground(point, tree, out float y, out _)) return false;
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        bool keep = false;
        try
        {
            instance.transform.SetPositionAndRotation(new Vector3(point.x,y,point.z), Quaternion.Euler(0,yaw,0));
            instance.transform.localScale *= scale;
            Physics.SyncTransforms();
            if (!RenderBounds(instance.transform, out Bounds bounds)) return false;
            if (tree ? bounds.size.y < 2f || bounds.size.y > 30f : bounds.size.y < .05f || bounds.size.y > 3f) return false;
            // Ground both props and trees against the actual rendered base.
            instance.transform.position += Vector3.up * (y - bounds.min.y);
            if (!RenderBounds(instance.transform,out bounds)) return false;
            if (occupied.Any(b => Overlaps(bounds,b,tree ? 1f : .55f))) return false;
            float radius = tree ? .9f : Mathf.Min(1.5f, Mathf.Max(bounds.extents.x,bounds.extents.z));
            foreach (var delta in new[] {Vector3.right,Vector3.left,Vector3.forward,Vector3.back})
            {
                if (!Ground(point + delta * radius, tree, out float edge, out _) || Mathf.Abs(edge-y) > (tree ? .7f : .25f))
                    return false;
            }
            if (tree)
            {
                // Vendor falling-leaf effects would bypass the existing mobile particle budgets.
                foreach (var ps in instance.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = ps.main; main.playOnAwake = false; main.prewarm = false;
                    var emission = ps.emission; emission.enabled = false;
                    ps.GetComponent<ParticleSystemRenderer>().enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(ps);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(ps.GetComponent<ParticleSystemRenderer>());
                }
                if (!instance.GetComponentsInChildren<Collider>(true).Any(c => c.enabled))
                {
                    var trunk = instance.AddComponent<CapsuleCollider>();
                    trunk.radius = .35f; trunk.height = 2.6f; trunk.center = Vector3.up * 1.3f;
                }
            }
            else
            {
                foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(ConvertMaterial).ToArray();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
            }
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    Require(material != null && material.shader != null && material.shader.isSupported &&
                        material.shader.name != "Hidden/InternalErrorShader", "Unsupported material on " + instance.name);
            occupied.Add(bounds);
            instance.name = (tree ? "Tree - " : "Prop - ") + prefab.name;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            keep = true;
            return true;
        }
        finally { if (!keep) UnityEngine.Object.DestroyImmediate(instance); }
    }

    // Read serialized URP material textures even where URP itself is not installed.
    static Texture TextureValue(Material material, params string[] keys)
    {
        var list = new SerializedObject(material).FindProperty("m_SavedProperties.m_TexEnvs");
        foreach (var key in keys)
        {
            if (material.HasProperty(key) && material.GetTexture(key) != null) return material.GetTexture(key);
            if (list == null) continue;
            for (int i = 0; i < list.arraySize; i++)
            {
                var entry = list.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("first").stringValue != key) continue;
                var tex = entry.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;
                if (tex != null) return tex;
            }
        }
        return null;
    }

    internal static Material ConvertMaterial(Material source)
    {
        Require(source != null, "Source prop material is missing.");
        if (converted.TryGetValue(source, out var existing)) return existing;
        string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
        Require(!string.IsNullOrEmpty(guid), "Source material is not a persistent asset: " + source.name);
        var albedo = TextureValue(source, "_BaseMap", "_MainTex");
        Require(albedo != null, "Missing imported prop albedo: " + source.name);
        string path = Materials + "/" + guid + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard")) { name = source.name + " (Built-in)" };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = Shader.Find("Standard");
        material.SetTexture("_MainTex", albedo);
        material.SetColor("_Color", source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white);
        var normal = TextureValue(source, "_BumpMap");
        material.SetTexture("_BumpMap", normal);
        if (normal != null) material.EnableKeyword("_NORMALMAP"); else material.DisableKeyword("_NORMALMAP");
        var metallic = TextureValue(source,"_MetallicGlossMap");
        material.SetTexture("_MetallicGlossMap",metallic);
        if (metallic != null) material.EnableKeyword("_METALLICGLOSSMAP"); else material.DisableKeyword("_METALLICGLOSSMAP");
        material.SetTexture("_OcclusionMap", TextureValue(source, "_OcclusionMap"));
        material.SetFloat("_Glossiness", .34f);
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        converted.Add(source, material);
        return material;
    }

    static void VerifyScene(Scene scene)
    {
        var root = scene.GetRootGameObjects().Single(g => g.name == "Trivium World").transform;
        Require(root.GetComponentsInChildren<Terrain>(true).Length == 24, "Terrain changed.");
        Require(scene.GetRootGameObjects().Any(g => g.name == "Trivium People"), "Population root missing.");
        Require(root.Find("C01 Ember hearth-clans/Hearthspire (Ember city)/Market arch") != null, "Market anchor missing.");
        Require(root.Find("C04 Highland dominion/Celestial capital/Celestial palace") != null, "Capital anchor missing.");
        int props = 0, trees = 0, sites = 0;
        foreach (Transform civ in root)
            if (civ.name.StartsWith("C0", StringComparison.Ordinal))
            foreach (Transform settlement in civ)
            {
                Require(settlement.Find(TemporaryName) == null, "Staging hierarchy remains.");
                var dressing = settlement.Find(RootName);
                Require(dressing != null, "Missing generated site: " + settlement.name);
                Require(dressing.Find("Props") != null && dressing.Find("Trees") != null, "Missing dressing groups.");
                props += dressing.Find("Props").childCount;
                trees += dressing.Find("Trees").childCount;
                sites++;
                foreach (var ps in dressing.GetComponentsInChildren<ParticleSystem>(true))
                    Require(!ps.main.playOnAwake && !ps.emission.enabled, "Unbudgeted vendor particle system.");
                foreach (var renderer in dressing.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var mat in renderer.sharedMaterials)
                        Require(mat != null && mat.shader != null && mat.shader.isSupported && mat.shader.name != "Hidden/InternalErrorShader", "Broken dressing material.");
            }
        Require(sites >= 20 && props > 20 && trees > 10, $"Dressing verification failed: {sites} sites, {props} props, {trees} trees.");
        Debug.Log($"Settlement verification: {sites} sites, {props} props and {trees} trees; terrain, people and landmarks retained.");
    }
}
