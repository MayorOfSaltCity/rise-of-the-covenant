using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Architectural studies made from measured, native-scale kit modules, not a settlement generator.
/// The vendor scene supplies source identities; Unity's installed geometry supplies dimensions.
/// Never writes GameWorld, modifies vendor assets or moves canon landmarks.
/// </summary>
public static class CovenantModularArchitect
{
    const string Manifest = "Design/architecture/medieval-kit-index.json";
    const string VendorPackName = "Medieval Environment Pack";
    const string StudioFolder = "Assets/World/ArchitecturalStudies";
    const string ReportFolder = "Logs/Architecture";
    const float Tolerance = .08f;

    [Serializable] sealed class Index
    {
        public string sourceScene;
        public string sourceCommit;
        public KitItem[] items;
    }

    [Serializable] sealed class KitItem
    {
        public string label, guid, family;
        public float[] demoPosition, demoRotation;
    }

    [Serializable] sealed class Socket
    {
        public string name;
        public Vector3 position, rotation;
    }

    [Serializable] sealed class MeasuredPart
    {
        public string label, guid, family, path, status, guidPath, resolution;
        public string[] candidatePaths;
        public Vector3 centre, size, nativeScale;
        public int meshes, vertices, colliders;
        public string[] materials;
        public Socket[] sockets;
        [NonSerialized] public GameObject prefab;
        public Bounds Bounds => new Bounds(centre,size);
        public bool Ready => prefab != null && status == "Ready";
    }

    [Serializable] sealed class SurveyReport
    {
        public string sourceScene;
        public string[] packFolders, sourceScenePaths;
        public int referenced, resolved, ready, missing, ambiguous, meshless, incompatible, nameResolved;
        public int candidateAssets, indexedNameMatches;
        public MeasuredPart[] parts;
    }

    [Serializable] sealed class StudyReceipt
    {
        public string study, result, wall, arch, roof, floor;
        public int xBays, zBays;
        public float width, depth, wallHeight;
    }

    [Serializable] sealed class StudioReport { public string scene; public StudyReceipt[] studies; }

    sealed class Fit
    {
        public MeasuredPart wall, arch, roof, floor;
        public float wallYaw, archYaw, roofYaw, floorYaw;
        public int x, z, floorX, floorZ;
        public float bay, height, thickness, score;
        public float Width => x*bay;
        public float Depth => z*bay;
    }

    sealed class DesignBrief
    {
        public string name;
        public int preferredX, preferredZ, minX, minZ, maxX, maxZ, frontage;
        public bool floor;
    }

    // No arbitrary palette substitutions: these are studies for canon functions, not code-authored geography.
    static readonly DesignBrief[] Briefs =
    {
        new DesignBrief { name="C01 Hearthspire - open forge workshop", preferredX=2,preferredZ=2,
            minX=1,minZ=1,maxX=3,maxZ=3,frontage=1,floor=false },
        new DesignBrief { name="C02 Confluence - covered market arcade", preferredX=3,preferredZ=2,
            minX=2,minZ=1,maxX=4,maxZ=3,frontage=2,floor=false },
        new DesignBrief { name="C05 Free Hearth - communal assembly hall", preferredX=3,preferredZ=3,
            minX=2,minZ=2,maxX=4,maxZ=4,frontage=1,floor=true }
    };

    [MenuItem("Covenant/Architecture/Survey Medieval Kit")]
    public static void Survey()
    {
        var report = MeasureKit();
        Debug.Log($"COVENANT_KIT_SURVEY: {report.ready}/{report.referenced} ready; {report.nameResolved} resolved by name; {report.missing} missing; {report.ambiguous} ambiguous; {report.meshless} without meshes; {report.incompatible} material/pipeline incompatible. {ReportFolder}/kit-measurements.json");
    }

    [MenuItem("Covenant/Architecture/Build Measured Architectural Studies")]
    public static void BuildStudio()
    {
        var measured = MeasureKit();
        if (measured.ready == 0)
            throw new InvalidOperationException(NoReadyMessage(measured));

        var fits = Briefs.Select(b => FindFit(b,measured.parts)).ToArray();
        var results = Briefs.Select((b,i) => Receipt(b,fits[i])).ToArray();
        Directory.CreateDirectory(ReportFolder);
        var report = new StudioReport { studies=results };
        if (fits.All(f => f == null))
        {
            File.WriteAllText(Path.Combine(ReportFolder,"architecture-studies.json"),JsonUtility.ToJson(report,true));
            throw new InvalidOperationException("No native-scale wall/arch/roof combinations passed footprint checks. Inspect the measurement report; do not distort modules or substitute guesses.");
        }

        // A separate editor-only review scene. No GameWorld or build settings edits.
        EnsureStudioFolder();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        string savePath = AssetDatabase.GenerateUniqueAssetPath(StudioFolder+"/Measured Architecture Studio.unity");
        try
        {
            var root = NewRoot("Architectural studies - unapproved",scene);
            float cursor = 0, largestDepth=0;
            for (int i=0;i<Briefs.Length;i++)
            {
                var fit = fits[i]; if (fit==null) continue;
                var study = new GameObject(Briefs[i].name).transform;
                study.SetParent(root,false);
                cursor += fit.Width*.5f+3;
                study.localPosition = new Vector3(cursor,0,0);
                BuildStudy(study,fit,Briefs[i]);
                cursor += fit.Width*.5f+3;
                largestDepth=Mathf.Max(largestDepth,fit.Depth);
            }
            // Only a neutral review ground and camera, not part of any building.
            var platform=GameObject.CreatePrimitive(PrimitiveType.Plane);
            SceneManager.MoveGameObjectToScene(platform,scene);
            platform.name="Review ground";
            platform.transform.position=new Vector3(cursor/2,-.035f,0);
            platform.transform.localScale=new Vector3(Mathf.Max(2,cursor/10f+1),1,Mathf.Max(2,largestDepth/10f+1));
            var sun=NewRoot("Study sun",scene).gameObject.AddComponent<Light>();
            sun.type=LightType.Directional; sun.intensity=1.15f;
            sun.transform.rotation=Quaternion.Euler(48,-35,0);
            var camera=NewRoot("Study camera",scene).gameObject.AddComponent<Camera>();
            camera.orthographic=true;
            camera.orthographicSize=Mathf.Max(6,cursor*.4f,largestDepth*.85f);
            var focus=new Vector3(cursor/2,2f,0);
            camera.transform.position=focus+new Vector3(0,Mathf.Max(10,cursor*.65f),-Mathf.Max(18,cursor));
            camera.transform.LookAt(focus);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene,savePath)) throw new InvalidOperationException("Studio save failed.");
            report.scene=savePath;
            File.WriteAllText(Path.Combine(ReportFolder,"architecture-studies.json"),JsonUtility.ToJson(report,true));
            Debug.Log($"COVENANT_ARCHITECTURE_STUDIO_CREATED: {fits.Count(f=>f!=null)}/{Briefs.Length} geometrically fitting studies; review {savePath} before approving any replacement.");
        }
        catch
        {
            EditorSceneManager.CloseScene(scene,true);
            throw;
        }
    }

    [MenuItem("Covenant/Architecture/Build Native-Scale Kit Atlas")]
    public static void BuildAtlas()
    {
        var measured=MeasureKit();
        var families=measured.parts.Where(p=>p.Ready).GroupBy(p=>p.family).ToArray();
        if(families.Length==0)throw new InvalidOperationException(NoReadyMessage(measured));
        EnsureStudioFolder();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        string path=AssetDatabase.GenerateUniqueAssetPath(StudioFolder+"/Native Scale Kit Atlas.unity");
        try
        {
            var root=NewRoot("Measured kit modules (native scale)",scene);
            float z=0;
            foreach(var family in families)
            {
                var group=new GameObject(family.Key).transform;group.SetParent(root,false);
                group.localPosition=new Vector3(0,0,z);
                float x=0,rowDepth=0,localZ=0;int columns=0;
                foreach(var module in family.OrderBy(p=>p.label))
                {
                    if(columns==5){localZ+=rowDepth+3;x=0;rowDepth=0;columns=0;}
                    x+=module.size.x/2;
                    Place(group,module,0,new Vector3(x,0,localZ+module.size.z/2));
                    rowDepth=Mathf.Max(rowDepth,module.size.z);
                    x+=module.size.x/2+3;columns++;
                }
                z+=localZ+rowDepth+7;
            }
            var light=NewRoot("Atlas lighting",scene).gameObject.AddComponent<Light>();
            light.type=LightType.Directional;light.intensity=1.15f;light.transform.rotation=Quaternion.Euler(50,-40,0);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene,path))throw new InvalidOperationException("Could not save native-scale atlas.");
            Debug.Log("COVENANT_ARCHITECTURE_ATLAS_CREATED: "+path);
        }
        catch {EditorSceneManager.CloseScene(scene,true);throw;}
    }

    static void EnsureStudioFolder()
    {
        CovenantPrefabLibraryAudit.RequireIdle();
        if (!AssetDatabase.IsValidFolder("Assets/World"))
            throw new InvalidOperationException("The authored world folder is missing.");
        if (!AssetDatabase.IsValidFolder(StudioFolder))
            AssetDatabase.CreateFolder("Assets/World","ArchitecturalStudies");
    }

    static Transform NewRoot(string name, Scene scene)
    {
        var go=new GameObject(name); SceneManager.MoveGameObjectToScene(go,scene); return go.transform;
    }

    static SurveyReport MeasureKit()
    {
        CovenantPrefabLibraryAudit.RequireIdle();
        if (!File.Exists(Manifest)) throw new FileNotFoundException("Kit manifest missing",Manifest);
        var index=JsonUtility.FromJson<Index>(File.ReadAllText(Manifest));
        if (index==null || index.items==null || index.items.Length==0)
            throw new InvalidDataException("Invalid kit index.");
        // Survey only assets already imported by Unity. No forced nested refresh or vendor writes.
        var allPaths=AssetDatabase.GetAllAssetPaths();
        var sourceScenes=allPaths.Where(p=>p.EndsWith("/"+Path.GetFileName(index.sourceScene),
            StringComparison.OrdinalIgnoreCase)).ToArray();
        var folders=allPaths.Select(PackFolder).Where(p=>p!=null)
            .Concat(sourceScenes.Select(ScenePackFolder).Where(p=>p!=null))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p=>p,StringComparer.Ordinal).ToArray();
        var packPaths=allPaths.Where(p=>folders.Any(root=>p.StartsWith(root+"/",StringComparison.OrdinalIgnoreCase)))
            .OrderBy(p=>p,StringComparer.Ordinal).ToArray();
        var candidateAssets=packPaths.Where(p=>p.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrEmpty(Path.GetExtension(p)) && AssetImporter.GetAtPath(p) is ModelImporter)).ToArray();
        var byName=candidateAssets.GroupBy(p=>NameKey(Path.GetFileNameWithoutExtension(p)))
            .ToDictionary(g=>g.Key,g=>g.ToArray());
        // Some distinct demo GUIDs share a name. Never silently map them to one physical asset.
        var ambiguousNames=new HashSet<string>(index.items.GroupBy(i=>NameKey(i.label))
            .Where(g=>g.Select(i=>i.guid).Distinct().Count()>1).Select(g=>g.Key));
        var report=new SurveyReport { sourceScene=index.sourceScene,referenced=index.items.Length,
            packFolders=folders,sourceScenePaths=sourceScenes,candidateAssets=candidateAssets.Length,
            indexedNameMatches=index.items.Count(i=>byName.ContainsKey(NameKey(i.label))),
            parts=index.items.Select(i=>Measure(i,byName,ambiguousNames)).ToArray() };
        report.resolved=report.parts.Count(p=>p.prefab!=null);
        report.ready=report.parts.Count(p=>p.Ready);
        report.missing=report.parts.Count(p=>p.status=="Missing source");
        report.ambiguous=report.parts.Count(p=>p.status=="Ambiguous source");
        report.meshless=report.parts.Count(p=>p.status=="Missing mesh");
        report.incompatible=report.parts.Count(p=>p.status=="Material or render pipeline incompatible");
        report.nameResolved=report.parts.Count(p=>p.resolution=="Pack name match");
        Directory.CreateDirectory(ReportFolder);
        File.WriteAllText(Path.Combine(ReportFolder,"kit-measurements.json"),JsonUtility.ToJson(report,true));
        return report;
    }

    static string PackFolder(string assetPath)
    {
        var segments=assetPath.Split('/');
        for(int i=1;i<segments.Length;i++)
            if(string.Equals(segments[i],VendorPackName,StringComparison.OrdinalIgnoreCase))
                return string.Join("/",segments.Take(i+1));
        return null;
    }

    static string ScenePackFolder(string scenePath)
    {
        // Also handle a renamed kit root if the original creation scene has moved with it.
        int demo=scenePath.LastIndexOf("/_Demo Scenes/",StringComparison.OrdinalIgnoreCase);
        if(demo<=0) return null;
        string root=scenePath.Substring(0,demo);
        return root.IndexOf('/')>=0 ? root : null;
    }

    static string NameKey(string name) =>
        Regex.Replace(name??string.Empty,@"[^a-zA-Z0-9]","").ToLowerInvariant();

    static string NoReadyMessage(SurveyReport report) =>
        $"No usable source meshes. Found {report.packFolders.Length} pack folder(s), " +
        $"{report.candidateAssets} prefab/model assets ({report.indexedNameMatches} indexed name matches), " +
        $"{report.resolved}/{report.referenced} resolved, " +
        $"{report.missing} missing, {report.ambiguous} ambiguous, {report.meshless} without meshes, " +
        $"{report.incompatible} material/pipeline incompatible. See {ReportFolder}/kit-measurements.json " +
        "for searched folders, source paths and per-module status.";

    static MeasuredPart Measure(KitItem item,Dictionary<string,string[]> byName,HashSet<string> ambiguousNames)
    {
        var part=new MeasuredPart { label=item.label, guid=item.guid, family=item.family,
            guidPath=AssetDatabase.GUIDToAssetPath(item.guid),status="Missing source" };
        part.path=part.guidPath;
        if (!string.IsNullOrEmpty(part.path))
            part.prefab=AssetDatabase.LoadAssetAtPath<GameObject>(part.path);
        if (part.prefab!=null)
            part.resolution="GUID";
        else
        {
            // GUIDs survive a folder move, but not a reimport with regenerated metadata.
            // Only consider exact module-name matches within the named vendor pack.
            var key=NameKey(item.label);
            if (!byName.TryGetValue(key,out var paths)) paths=Array.Empty<string>();
            part.candidatePaths=paths;
            if (paths.Length==0)
            {
                if (!string.IsNullOrEmpty(part.guidPath)) part.status="Source is not an imported GameObject";
                return part;
            }
            if (ambiguousNames.Contains(key))
            {
                part.status="Ambiguous source";
                return part;
            }
            // Prefer the vendor prefab over its raw model; prefab carries material/pivot setup.
            var prefabs=paths.Where(p=>p.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)).ToArray();
            if (prefabs.Length>0) paths=prefabs;
            var familyKey=NameKey(item.family);
            var familyMatches=paths.Where(p=>p.Split('/').Take(p.Split('/').Length-1)
                .Any(segment=>NameKey(segment)==familyKey)).ToArray();
            if (familyMatches.Length==1) paths=familyMatches;
            if (paths.Length!=1)
            {
                part.status="Ambiguous source";
                return part;
            }
            part.path=paths[0];
            part.prefab=AssetDatabase.LoadAssetAtPath<GameObject>(part.path);
            if (part.prefab==null) { part.status="Source is not an imported GameObject"; return part; }
            part.resolution="Pack name match";
        }

        Transform origin=part.prefab.transform;
        part.nativeScale=origin.localScale;
        // Express the actual vertex bounds in native, unrotated prefab-root metres.
        var rootMatrix=Matrix4x4.Scale(origin.localScale)*origin.worldToLocalMatrix;
        var bounds=new Bounds();
        bool present=false;
        foreach (var filter in part.prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh==null) continue;
            Bounds local=filter.sharedMesh.bounds;
            bounds=Union(bounds,TransformBounds(local,rootMatrix*filter.transform.localToWorldMatrix),ref present);
            part.meshes++; part.vertices+=filter.sharedMesh.vertexCount;
        }
        foreach (var skinned in part.prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skinned.sharedMesh==null) continue;
            bounds=Union(bounds,TransformBounds(skinned.localBounds,rootMatrix*skinned.transform.localToWorldMatrix),ref present);
            part.meshes++; part.vertices+=skinned.sharedMesh.vertexCount;
        }
        part.colliders=part.prefab.GetComponentsInChildren<Collider>(true).Count(c=>c.enabled&&!c.isTrigger);
        var materials=part.prefab.GetComponentsInChildren<Renderer>(true)
            .Where(r=>!(r is ParticleSystemRenderer)).SelectMany(r=>r.sharedMaterials).Distinct().ToArray();
        part.materials=materials.Select(m=>m==null?"Missing material":m.name+" | "+(m.shader==null?"Missing shader":m.shader.name)).ToArray();
        part.sockets=part.prefab.GetComponentsInChildren<Transform>(true)
            .Where(t=>Regex.IsMatch(t.name,"socket|snap|hinge|anchor",RegexOptions.IgnoreCase))
            .Select(t=>new Socket {name=t.name,position=rootMatrix.MultiplyPoint3x4(t.position),
                rotation=(Quaternion.Inverse(origin.rotation)*t.rotation).eulerAngles}).ToArray();
        part.centre=bounds.center; part.size=bounds.size;
        if (!present || bounds.size.sqrMagnitude<.001f) part.status="Missing mesh";
        else if (materials.Length==0 || materials.Any(m=>m==null || m.shader==null || !m.shader.isSupported ||
                    m.shader.name=="Hidden/InternalErrorShader"))
            part.status="Material or render pipeline incompatible";
        else part.status="Ready";
        return part;
    }

    static Bounds Union(Bounds a,Bounds b,ref bool present)
    {
        if (!present) { present=true; return b; }
        a.Encapsulate(b); return a;
    }

    static Bounds TransformBounds(Bounds source,Matrix4x4 matrix)
    {
        var result=new Bounds(matrix.MultiplyPoint3x4(source.center),Vector3.zero);
        for(int x=-1;x<=1;x+=2) for(int y=-1;y<=1;y+=2) for(int z=-1;z<=1;z+=2)
            result.Encapsulate(matrix.MultiplyPoint3x4(source.center+Vector3.Scale(source.extents,new Vector3(x,y,z))));
        return result;
    }

    static Bounds Rotated(MeasuredPart part,float yaw) =>
        TransformBounds(part.Bounds,Matrix4x4.Rotate(Quaternion.Euler(0,yaw,0)));

    static float WallYaw(MeasuredPart part) => part.size.x>=part.size.z ? 0 : 90;

    static bool Panel(MeasuredPart p)
    {
        // An envelope panel should be tall, reasonably thin and human-scale.
        float length=Mathf.Max(p.size.x,p.size.z), thickness=Mathf.Min(p.size.x,p.size.z);
        return p.Ready && length>=1.2f && length<=12f && p.size.y>=1.8f && p.size.y<=6f &&
            thickness>0 && thickness<=Mathf.Min(1.2f,length*.4f);
    }

    static Fit FindFit(DesignBrief brief,MeasuredPart[] kit)
    {
        var walls=kit.Where(p=>p.family=="Building Parts"&&Regex.IsMatch(p.label,@"^Wall[1-4][a-d]$")&&Panel(p)).ToArray();
        var arches=kit.Where(p=>p.family=="Building Parts"&&p.label.StartsWith("WallArch",StringComparison.Ordinal)&&Panel(p)).ToArray();
        var roofs=kit.Where(p=>p.Ready&&p.family=="Building Parts"&&p.label.StartsWith("Roof",StringComparison.Ordinal)).ToArray();
        var floors=kit.Where(p=>p.Ready&&p.family=="Building Parts"&&p.label.StartsWith("Floor",StringComparison.Ordinal)&&p.size.y<.8f).ToArray();
        Fit best=null;
        foreach(var wall in walls)
        foreach(var arch in arches)
        {
            float wy=WallYaw(wall),ay=WallYaw(arch);
            var wb=Rotated(wall,wy);var ab=Rotated(arch,ay);
            float bay=wb.size.x,height=wb.size.y,thickness=Mathf.Max(wb.size.z,ab.size.z);
            if (Mathf.Abs(wb.size.x-ab.size.x)>Tolerance || Mathf.Abs(wb.size.y-ab.size.y)>Tolerance) continue;
            for(int x=brief.minX;x<=brief.maxX;x++)
            for(int z=brief.minZ;z<=brief.maxZ;z++)
            {
                if(x<brief.frontage) continue;
                float w=x*bay,d=z*bay;
                foreach(var roof in roofs)
                foreach(float ry in new[]{0f,90f})
                {
                    var rb=Rotated(roof,ry);
                    if(rb.size.y<.3f || rb.size.y>height*2) continue;
                    // Let roof geometry dictate the plan. Native-scale roof must cover total wall thickness
                    // with a modest, nonnegative eave allowance; reject stretched or floating roofs.
                    float ex=rb.size.x-(w+thickness),ez=rb.size.z-(d+thickness);
                    if(ex < -Tolerance || ez < -Tolerance || ex > 2f || ez > 2f) continue;
                    var fit=new Fit {wall=wall,arch=arch,roof=roof,wallYaw=wy,archYaw=ay,roofYaw=ry,
                        x=x,z=z,bay=bay,height=height,thickness=thickness};
                    if (brief.floor && !FindFloor(fit,floors)) continue;
                    fit.score=Mathf.Abs(x-brief.preferredX)*2+Mathf.Abs(z-brief.preferredZ)*2+
                        Mathf.Abs(ex-.55f)+Mathf.Abs(ez-.55f)+Mathf.Abs(wb.size.y-ab.size.y)*10;
                    if(best==null||fit.score<best.score) best=fit;
                }
            }
        }
        return best;
    }

    static bool FindFloor(Fit fit,MeasuredPart[] floors)
    {
        foreach (var floor in floors)
        foreach (float yaw in new[]{0f,90f})
        {
            var b=Rotated(floor,yaw);
            if(b.size.x<.5f||b.size.z<.5f)continue;
            int x=Mathf.RoundToInt(fit.Width/b.size.x),z=Mathf.RoundToInt(fit.Depth/b.size.z);
            if(x<1||z<1||x>8||z>8)continue;
            if(Mathf.Abs(x*b.size.x-fit.Width)>Tolerance||Mathf.Abs(z*b.size.z-fit.Depth)>Tolerance)continue;
            fit.floor=floor;fit.floorYaw=yaw;fit.floorX=x;fit.floorZ=z;return true;
        }
        return false;
    }

    static StudyReceipt Receipt(DesignBrief brief,Fit f) => f==null ?
        new StudyReceipt {study=brief.name,result="No matching native-scale combination; not built"} :
        new StudyReceipt {study=brief.name,result="Geometry fit only; architectural review required",
            wall=f.wall.label,arch=f.arch.label,roof=f.roof.label,floor=f.floor?.label,
            xBays=f.x,zBays=f.z,width=f.Width,depth=f.Depth,wallHeight=f.height};

    // Each placement is a separate imported module, with its source pivot corrected via its measured bounds.
    // No arbitrary nonuniform scaling, no replicated vendor building prefab.
    static void Place(Transform parent,MeasuredPart part,float yaw,Vector3 target)
    {
        var obj=(GameObject)PrefabUtility.InstantiatePrefab(part.prefab,parent);
        obj.transform.localRotation=Quaternion.Euler(0,yaw,0);
        obj.transform.localScale=part.nativeScale;
        var b=Rotated(part,yaw);
        obj.transform.localPosition=target-new Vector3(b.center.x,b.min.y,b.center.z);
        obj.name=part.label;
        ValidatePlacement(obj.transform,parent,target,b.size);
        // Keep studio purely visual; don't run imported animated effects or scene behaviours accidentally.
        foreach(var ps in obj.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main=ps.main;main.playOnAwake=false;main.prewarm=false;
            var emission=ps.emission;emission.enabled=false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(ps);
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
    }

    static void ValidatePlacement(Transform instance,Transform parent,Vector3 target,Vector3 expectedSize)
    {
        var matrix=parent.worldToLocalMatrix;
        var envelope=new Bounds();bool found=false;
        foreach(var filter in instance.GetComponentsInChildren<MeshFilter>(true))
            if(filter.sharedMesh!=null)envelope=Union(envelope,TransformBounds(filter.sharedMesh.bounds,matrix*filter.transform.localToWorldMatrix),ref found);
        foreach(var skinned in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if(skinned.sharedMesh!=null)envelope=Union(envelope,TransformBounds(skinned.localBounds,matrix*skinned.transform.localToWorldMatrix),ref found);
        if(!found || (envelope.size-expectedSize).sqrMagnitude>.0025f ||
            Mathf.Abs(envelope.center.x-target.x)>.035f || Mathf.Abs(envelope.min.y-target.y)>.035f ||
            Mathf.Abs(envelope.center.z-target.z)>.035f)
            throw new InvalidOperationException("Module native-scale placement disagrees with measured geometry: "+instance.name);
    }

    static void BuildStudy(Transform parent,Fit f,DesignBrief brief)
    {
        float floorY=f.floor==null?0:Rotated(f.floor,f.floorYaw).size.y;
        // Front faces the study camera (-Z). Arcades occupy the central/front bays; rear and sides are solid panels.
        int firstArch=Mathf.Max(0,(f.x-brief.frontage)/2);
        for(int x=0;x<f.x;x++)
        {
            float u=-f.Width/2+(x+.5f)*f.bay;
            bool arch=x>=firstArch&&x<firstArch+brief.frontage;
            Place(parent,arch?f.arch:f.wall,arch?f.archYaw:f.wallYaw,new Vector3(u,floorY,-f.Depth/2));
            Place(parent,f.wall, f.wallYaw+180,new Vector3(u,floorY,f.Depth/2));
        }
        for(int z=0;z<f.z;z++)
        {
            float v=-f.Depth/2+(z+.5f)*f.bay;
            Place(parent,f.wall,f.wallYaw+90,new Vector3(-f.Width/2,floorY,v));
            Place(parent,f.wall,f.wallYaw-90,new Vector3(f.Width/2,floorY,v));
        }
        if(f.floor!=null)
        {
            var b=Rotated(f.floor,f.floorYaw);
            for(int x=0;x<f.floorX;x++)for(int z=0;z<f.floorZ;z++)
                Place(parent,f.floor,f.floorYaw,new Vector3(-f.Width/2+(x+.5f)*b.size.x,0,-f.Depth/2+(z+.5f)*b.size.z));
        }
        Place(parent,f.roof,f.roofYaw,new Vector3(0,floorY+f.height,0));
    }
}
