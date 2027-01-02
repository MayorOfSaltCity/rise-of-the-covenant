using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Covenant.Weathering;

/// <summary>Post-processes authored generated city prefabs only. Never imports, assembles terrain,
/// changes building design source, moves settlements or overwrites their original mesh assets.</summary>
public static class CovenantCityClothRebuild
{
    const string Buildings="Assets/World/Generated/Buildings";
    const string Output="Assets/World/Generated/CityCloth";
    const string Container="City fabric (generated)";
    sealed class Patch
    {
        public Mesh Mesh;public Material Material;
        public ClothSkinningCoefficient[] Pins;
        public bool Awning;
    }

    [MenuItem("Covenant/World/Rebuild City Cloth")]
    public static void Rebuild()=>RebuildSelected(null);

    [MenuItem("Covenant/World/Apply City Fabric Maps")]
    public static void ApplyFabricMaps()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play mode first.");
        CovenantPrefabLibraryAudit.RequireIdle();
        var shader=Shader.Find("Covenant/City Fabric");
        const string prefix="Assets/World/Textures/HD/hessian_230/hessian_230";
        var albedo=AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+"_diff_4k.jpg");
        var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+"_nor_gl_4k.exr");
        var roughness=AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+"_rough_4k.exr");
        if(!shader||!shader.isSupported||ShaderUtil.ShaderHasError(shader)||!albedo||!normal||!roughness)
            throw new InvalidOperationException("City fabric shader and indexed hessian maps are required.");
        if(!AssetDatabase.IsValidFolder(Output))throw new InvalidOperationException("No generated city fabric materials found.");
        int count=0;
        foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{Output}))
        {
            var material=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if(!material||!material.name.StartsWith("cloth_",StringComparison.Ordinal))continue;
            Undo.RecordObject(material,"Apply city fabric maps");
            material.shader=shader;BindFabricMaps(material,albedo,normal,roughness);
            EditorUtility.SetDirty(material);count++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Updated "+count+" city awning materials. Heraldry, meshes and cloth constraints preserved.");
    }

    static void BindFabricMaps(Material material,Texture2D albedo,Texture2D normal,Texture2D roughness)
    {
        material.SetTexture("_MainTex",albedo);material.SetFloat("_Metallic",0);material.SetFloat("_Glossiness",.12f);
        if(normal)
        {
            material.SetTexture("_BumpMap",normal);material.SetFloat("_BumpScale",1);
            material.SetTextureScale("_BumpMap",material.GetTextureScale("_MainTex"));
            material.SetTextureOffset("_BumpMap",material.GetTextureOffset("_MainTex"));
            material.EnableKeyword("_NORMALMAP");
        }
        if(roughness)
        {
            material.SetTexture("_RoughnessMap",roughness);material.SetFloat("_UseRoughnessMap",1);
            material.SetTextureScale("_RoughnessMap",material.GetTextureScale("_MainTex"));
            material.SetTextureOffset("_RoughnessMap",material.GetTextureOffset("_MainTex"));
        }
    }

    internal static void RebuildSelected(ISet<string> keys)
    {
        if(keys!=null&&keys.Count==0)return;
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play mode before rebuilding city cloth.");
        CovenantPrefabLibraryAudit.RequireIdle();
        if(!AssetDatabase.IsValidFolder(Buildings))throw new InvalidOperationException("Assemble the cities first.");
        var shader=Shader.Find("Covenant/City Fabric");
        if(shader==null||!shader.isSupported||ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("City fabric shader must compile before modifying generated prefabs.");
        var probe=new Material(shader);
        try
        {
            if(probe.passCount<1)throw new InvalidOperationException("Fabric shader has no rendering passes.");
            ShaderUtil.CompilePass(probe,0,true);
            if(ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Fabric shader failed to compile; no prefab changes made.");
        }
        finally{UnityEngine.Object.DestroyImmediate(probe);}
        if(!AssetDatabase.IsValidFolder(Output))AssetDatabase.CreateFolder("Assets/World/Generated","CityCloth");
        int prefabs=0,awnings=0,flags=0;
        string[] paths=AssetDatabase.FindAssets("t:Prefab",new[]{Buildings}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(s=>s).ToArray();
        try
        {
            for(int p=0;p<paths.Length;p++)
            {
                string path=paths[p],key=System.IO.Path.GetFileNameWithoutExtension(path);
                if(keys!=null&&!keys.Contains(key))continue;
                if(key=="Ship"||key=="ShipFrame"||key=="Lighthouse")continue; // not city awnings/flags
                var source=AssetDatabase.LoadAssetAtPath<Mesh>(Buildings+"/"+key+".asset");
                if(source==null||!source.isReadable)continue;
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var sourceRenderer=asset!=null?asset.GetComponent<MeshRenderer>():null;
                if(sourceRenderer==null||sourceRenderer.sharedMaterials.Length!=source.subMeshCount)continue;
                var materials=sourceRenderer.sharedMaterials;
                bool hasCandidate=materials.Any(m=>m!=null&&m.name.StartsWith("banner_",StringComparison.Ordinal))||
                    (IsAwningBuilding(key)&&materials.Any(m=>m!=null&&m.name.StartsWith("cloth_",StringComparison.Ordinal)));
                if(!hasCandidate)continue;
                EditorUtility.DisplayProgressBar("Rebuild City Cloth",key,p/(float)Mathf.Max(1,paths.Length));
                var patches=new List<Patch>();
                var kept=new int[source.subMeshCount][];
                var positions=source.vertices;var uvs=source.uv;
                for(int sub=0;sub<source.subMeshCount;sub++)
                {
                    int[] tris=source.GetTriangles(sub);
                    string mat=materials[sub]!=null?materials[sub].name:"";
                    var retained=new List<int>();
                    if(mat.StartsWith("banner_",StringComparison.Ordinal))
                    {
                        // Recover each double-sided flag as two connected quad faces.
                        // This does not depend on triangle order in the serialized mesh.
                        var banners=ExtractBanners(key,positions,uvs,tris);
                        foreach(var patch in banners){patch.Material=FabricMaterial(materials[sub],shader);patches.Add(patch);}
                        Debug.Log($"CITY_BANNER_CONVERTED {key}/{mat}: {banners.Count}");
                    }
                    else if(IsAwningBuilding(key)&&mat.StartsWith("cloth_",StringComparison.Ordinal)&&TryAwning(key,positions,tris,out var awning))
                    {
                        // The known awning is the first six quads (36 indices); keep the market goods.
                        awning.Material=FabricMaterial(materials[sub],shader);patches.Add(awning);
                        retained.AddRange(tris.Skip(36));
                    }
                    else retained.AddRange(tris);
                    kept[sub]=retained.ToArray();
                }
                if(patches.Count==0)continue;
                var prefab=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var old=prefab.transform.Find(Container);if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
                    var rigid=UnityEngine.Object.Instantiate(source);rigid.name=key+" rigid without fabric";
                    for(int sub=0;sub<kept.Length;sub++)rigid.SetTriangles(kept[sub],sub,false);
                    rigid.RecalculateBounds();
                    Mesh body=SaveMesh(rigid,Output+"/"+key+"_RigidV2.asset");
                    prefab.GetComponent<MeshFilter>().sharedMesh=body;
                    var collider=prefab.GetComponent<MeshCollider>();
                    if(collider!=null){collider.sharedMesh=null;collider.sharedMesh=body;}
                    var group=new GameObject(Container);group.transform.SetParent(prefab.transform,false);
                    var renderers=new List<Renderer>{prefab.GetComponent<MeshRenderer>()};
                    var furniture=prefab.transform.Find("Generated furnishings");
                    if(furniture!=null)renderers.AddRange(furniture.GetComponentsInChildren<Renderer>(true));
                    for(int k=0;k<patches.Count;k++)
                    {
                        var patch=patches[k];
                        patch.Mesh.name=key+"_Fabric_"+k;
                        var mesh=SaveMesh(patch.Mesh,Output+"/"+key+"_FabricV2_"+k+".asset");
                        renderers.Add(AttachCloth(group.transform,mesh,patch.Material,patch.Pins,patch.Awning,k));
                        if(patch.Awning)awnings++;else flags++;
                    }
                    var lod=prefab.GetComponent<LODGroup>();
                    if(lod!=null)
                    {
                        var levels=lod.GetLODs();
                        if(levels.Length>0){levels[0].renderers=renderers.ToArray();lod.SetLODs(levels);lod.RecalculateBounds();}
                    }
                    if(PrefabUtility.SaveAsPrefabAsset(prefab,path)==null)throw new InvalidOperationException("Failed to save "+path);
                    prefabs++;
                }
                finally{PrefabUtility.UnloadPrefabContents(prefab);}
            }
            AssetDatabase.SaveAssets();
            RetrofitLoadedCityInstances(keys);
            if(keys==null&&(awnings==0||flags==0))throw new InvalidOperationException("Expected both awnings and banners; found "+awnings+" and "+flags);
            Debug.Log($"COVENANT_CITY_CLOTH_REBUILT prefabs={prefabs} awnings={awnings} banners={flags}. Original geometry and terrain unchanged.");
        }
        finally{EditorUtility.ClearProgressBar();}
    }
    sealed class BannerFace
    {
        public int[] Indices;
        public Vector3 Centre;
    }
    static List<Patch> ExtractBanners(string key,Vector3[] vertices,Vector2[] uv,int[] tris)
    {
        var result=new List<Patch>();if(tris.Length==0)return result;
        var faces=new List<BannerFace>();
        var byVertex=new Dictionary<int,List<int>>();
        int total=tris.Length/3;
        for(int t=0;t<total;t++)for(int k=0;k<3;k++)
        {
            int v=tris[t*3+k];if(!byVertex.TryGetValue(v,out var list))byVertex[v]=list=new List<int>();
            list.Add(t);
        }
        var visited=new bool[total];
        for(int first=0;first<total;first++)
        {
            if(visited[first])continue;
            var pending=new Queue<int>();var indices=new HashSet<int>();int triangleCount=0;
            pending.Enqueue(first);visited[first]=true;
            while(pending.Count>0)
            {
                int t=pending.Dequeue();triangleCount++;
                for(int k=0;k<3;k++)
                {
                    int id=tris[t*3+k];indices.Add(id);
                    foreach(int adjacent in byVertex[id])if(!visited[adjacent])
                    {visited[adjacent]=true;pending.Enqueue(adjacent);}
                }
            }
            if(indices.Count!=4||triangleCount!=2)
                throw new InvalidOperationException(key+": banner material contained a non-quad surface; not silently removing it.");
            int[] ids=indices.OrderBy(x=>x).ToArray();
            var centre=ids.Aggregate(Vector3.zero,(sum,id)=>sum+vertices[id])/4;
            faces.Add(new BannerFace{Indices=ids,Centre=centre});
        }
        int FindUv(BannerFace face,Vector2 target)
        {
            int id=face.Indices.OrderBy(x=>(uv[x]-target).sqrMagnitude).First();
            if((uv[id]-target).sqrMagnitude>.01f)throw new InvalidOperationException(key+": banner UV corner missing.");
            return id;
        }
        var used=new bool[faces.Count];
        for(int i=0;i<faces.Count;i++)
        {
            if(used[i])continue;
            int partner=-1;float distance=.13f;
            for(int j=i+1;j<faces.Count;j++)
            {
                if(used[j])continue;
                float d=Vector3.Distance(faces[i].Centre,faces[j].Centre);
                if(d<distance){distance=d;partner=j;}
            }
            if(partner<0)throw new InvalidOperationException(key+": banner front face has no matching back face.");
            var front=faces[i];used[i]=used[partner]=true;
            int a=FindUv(front,new Vector2(0,0)),b=FindUv(front,new Vector2(0,1));
            int cc=FindUv(front,new Vector2(1,1)),d0=FindUv(front,new Vector2(1,0));
            result.Add(Banner(vertices[a],vertices[b],vertices[cc],vertices[d0],uv[a],uv[b],uv[cc],uv[d0]));
        }
        if(result.Count*12!=tris.Length)throw new InvalidOperationException(key+": incomplete flag extraction.");
        return result;
    }

    // Generated prefab propagation usually handles this. Also fix any loaded city instance
    // whose old rigid mesh override or missing generated child would otherwise hide a flag.
    static void RetrofitLoadedCityInstances(ISet<string> keys)
    {
        var world=GameObject.Find("Trivium World");
        if(world==null){Debug.Log("Open GameWorld to inspect updated city prefab instances.");return;}
        int changed=Covenant.WorldBuilding.CovenantBuildingSurfaceRepair.RepairLoadedMeshes(keys);
        foreach(var filter in world.GetComponentsInChildren<MeshFilter>(true))
        {
            if(filter==null||filter.sharedMesh==null)continue;
            string path=AssetDatabase.GetAssetPath(filter.sharedMesh),key;
            if(path.StartsWith(Buildings+"/",StringComparison.Ordinal))key=System.IO.Path.GetFileNameWithoutExtension(path);
            else if(path.StartsWith(Output+"/",StringComparison.Ordinal)&&(path.EndsWith("_Rigid.asset",StringComparison.Ordinal)||path.EndsWith("_RigidV2.asset",StringComparison.Ordinal)))
                key=System.IO.Path.GetFileNameWithoutExtension(path).Replace("_RigidV2","").Replace("_Rigid","");
            else continue;
            if(keys!=null&&!keys.Contains(key))continue;
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Buildings+"/"+key+".prefab");
            var body=prefab!=null?prefab.GetComponent<MeshFilter>()?.sharedMesh:null;
            var originalContainer=prefab!=null?prefab.transform.Find(Container):null;
            if(body==null||originalContainer==null)continue;
            bool altered=false;
            if(filter.sharedMesh!=body)
            {
                // Prefab instances were already repaired above; don't overwrite remaining custom overrides.
                if(PrefabUtility.IsPartOfPrefabInstance(filter))continue;
                var renderer=filter.GetComponent<MeshRenderer>();
                var sourceRenderer=prefab.GetComponent<MeshRenderer>();
                if(renderer==null||sourceRenderer==null||sourceRenderer.sharedMaterials.Length!=body.subMeshCount)continue;
                renderer.sharedMaterials=sourceRenderer.sharedMaterials;
                filter.sharedMesh=body;if(PrefabUtility.IsPartOfPrefabInstance(filter))PrefabUtility.RecordPrefabInstancePropertyModifications(filter);altered=true;
                var collider=filter.GetComponent<MeshCollider>();
                var sourceCollider=prefab.GetComponent<MeshCollider>();
                if(collider!=null&&sourceCollider!=null&&sourceCollider.sharedMesh!=null){collider.sharedMesh=null;collider.sharedMesh=sourceCollider.sharedMesh;if(PrefabUtility.IsPartOfPrefabInstance(collider))PrefabUtility.RecordPrefabInstancePropertyModifications(collider);}
            }
            var generated=filter.transform.Find(Container);
            if(generated==null)
            {
                var copy=UnityEngine.Object.Instantiate(originalContainer.gameObject,filter.transform,false);
                copy.name=Container;generated=copy.transform;altered=true;
            }
            var skins=generated.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var lod=filter.GetComponent<LODGroup>();
            if(lod!=null)
            {
                var levels=lod.GetLODs();var rigid=filter.GetComponent<MeshRenderer>();
                if(levels.Length>0&&rigid!=null&&skins.Any(s=>!levels[0].renderers.Contains(s)))
                {
                    levels[0].renderers=levels[0].renderers.Where(r=>r!=null).Concat(new Renderer[]{rigid}).Concat(skins.Cast<Renderer>()).Distinct().ToArray();
                    lod.SetLODs(levels);lod.RecalculateBounds();if(PrefabUtility.IsPartOfPrefabInstance(lod))PrefabUtility.RecordPrefabInstancePropertyModifications(lod);altered=true;
                }
            }
            if(altered)changed++;
        }
        int flags=world.GetComponentsInChildren<Cloth>(true).Count(cloth=>cloth.name.StartsWith("Hanging banner ",StringComparison.Ordinal));
        int awnings=world.GetComponentsInChildren<Cloth>(true).Count(cloth=>cloth.name.StartsWith("Tattered awning ",StringComparison.Ordinal));
        if(changed>0)EditorSceneManager.MarkSceneDirty(world.scene);
        Debug.Log($"CITY_CLOTH_IN_SCENE flags={flags} awnings={awnings} instanceRepairs={changed}. Save scene if repairs changed local overrides.");
    }
    static bool IsAwningBuilding(string key)=>key.StartsWith("MarketStall",StringComparison.Ordinal)||
        key.StartsWith("ForgeStall",StringComparison.Ordinal)||key.StartsWith("PortHouse",StringComparison.Ordinal);
    static bool Quad(int[] t,int i)=>t[i]==t[i+3]&&t[i+2]==t[i+4]&&
        t[i]!=t[i+1]&&t[i]!=t[i+2]&&t[i]!=t[i+5];

    static bool TryAwning(string key,Vector3[] verts,int[] triangles,out Patch patch)
    {
        patch=null;if(triangles.Length<36)return false;
        for(int i=0;i<36;i+=6)if(!Quad(triangles,i))return false;
        var corners=triangles.Take(36).Select(i=>verts[i]).Distinct().ToArray();
        if(corners.Length!=8)return false;
        float xmin=corners.Min(v=>v.x),xmax=corners.Max(v=>v.x),zmin=corners.Min(v=>v.z),zmax=corners.Max(v=>v.z);
        if(xmax-xmin<2||zmax-zmin<1)return false;
        Vector3 Corner(float x,float z)
        {
            var near=corners.Where(v=>Mathf.Abs(v.x-x)<.01f&&Mathf.Abs(v.z-z)<.01f).ToArray();
            if(near.Length!=2||Mathf.Abs(near[0].y-near[1].y)>.18f)throw new InvalidOperationException("Expected a thin generated awning at "+key);
            return (near[0]+near[1])*.5f;
        }
        Vector3 bl=Corner(xmin,zmin),br=Corner(xmax,zmin),fl=Corner(xmin,zmax),fr=Corner(xmax,zmax);
        int nx=Mathf.Clamp(Mathf.CeilToInt((xmax-xmin)/.15f),16,40),ny=Mathf.Clamp(Mathf.CeilToInt((zmax-zmin)/.15f),12,36);
        // Exact support coordinates taken from the matching existing MarketStall/ForgeStall design.
        float postX=key.StartsWith("ForgeStall")?3:1.8f;
        float backZ=key.StartsWith("ForgeStall")?-2.5f:-1.2f;
        float frontZ=key.StartsWith("ForgeStall")?2.5f:1.2f;
        bool wallAwning=key.StartsWith("PortHouse");
        var us=Steps(nx,wallAwning?new[]{0f,1f}:new[]{Mathf.InverseLerp(xmin,xmax,-postX),Mathf.InverseLerp(xmin,xmax,postX)});
        var vs=Steps(ny,wallAwning?new[]{0f,.88f}:new[]{Mathf.InverseLerp(zmin,zmax,backZ),Mathf.InverseLerp(zmin,zmax,frontZ)});
        var points=new List<Vector3>();var uv=new List<Vector2>();var pins=new List<bool>();
        uint seed=StableHash(key);
        for(int y=0;y<vs.Count;y++)for(int x=0;x<us.Count;x++)
        {
            float u=us[x],v=vs[y];
            Vector3 p=Vector3.Lerp(Vector3.Lerp(bl,br,u),Vector3.Lerp(fl,fr,u),v);
            bool pinned=wallAwning?(v<.001f||Mathf.Abs(v-.88f)<.001f&&(u<.001f||u>.999f)):
                (Mathf.Abs(p.x-postX)<.013f||Mathf.Abs(p.x+postX)<.013f)&&
                (Mathf.Abs(p.z-backZ)<.013f||Mathf.Abs(p.z-frontZ)<.013f);
            if(!pinned)
            {
                // Fabric droop, modest folds and a torn uneven leading hem. The supports stay exact.
                float hem=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,1,v));
                float ragged=Mathf.PerlinNoise(u*16+(seed%101)*.2f,5.7f);
                p.y-=.20f*Mathf.Sin(Mathf.PI*u)*Mathf.Sin(Mathf.PI*v)+hem*(.07f+.24f*ragged);
                p.y+=.035f*Mathf.Sin(u*19+v*5)*Mathf.Sin(Mathf.PI*v);
                p.z+=hem*(ragged-.5f)*.19f;
            }
            points.Add(p);uv.Add(new Vector2(u*(xmax-xmin),v*(zmax-zmin)));pins.Add(pinned);
        }
        // Relax the sheet under gravity in the editor, retaining its authored anchors.
        RelaxDrape(points,pins,us.Count,vs.Count);
        patch=MakePatch(points,uv,pins,us.Count,vs.Count,true,seed);
        return true;
    }
    static void RelaxDrape(List<Vector3> points,List<bool> pins,int width,int height)
    {
        var rest=points.ToArray();
        var previous=points.ToArray();
        const float dt=1f/60f;
        for(int frame=0;frame<120;frame++)
        {
            for(int i=0;i<points.Count;i++)
            {
                if(pins[i])continue;
                Vector3 p=points[i];
                points[i]=p+(p-previous[i])*.88f+Vector3.down*(9.81f*dt*dt);
                previous[i]=p;
            }
            for(int iteration=0;iteration<10;iteration++)
            {
                for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                {
                    int i=y*width+x;
                    if(x+1<width)Constrain(i,i+1,1);
                    if(y+1<height)Constrain(i,i+width,1);
                    if(x+1<width&&y+1<height){Constrain(i,i+width+1,.7f);Constrain(i+1,i+width,.7f);}
                    if(x+2<width)Constrain(i,i+2,.12f);
                    if(y+2<height)Constrain(i,i+2*width,.12f);
                }
                // Bound sag relative to the authored roof to avoid dropping into goods or people.
                for(int i=0;i<points.Count;i++)
                {
                    if(pins[i]){points[i]=rest[i];continue;}
                    Vector3 p=points[i];
                    p.y=Mathf.Max(p.y,rest[i].y-.32f);
                    points[i]=p;
                }
            }
        }
        void Constrain(int a,int b,float stiffness)
        {
            float wa=pins[a]?0:1,wb=pins[b]?0:1;
            if(wa+wb==0)return;
            Vector3 d=points[b]-points[a];float length=d.magnitude;
            if(length<.00001f)return;
            Vector3 correction=d*((length-Vector3.Distance(rest[a],rest[b]))/length*stiffness/(wa+wb));
            points[a]+=correction*wa;points[b]-=correction*wb;
        }
    }

    static List<float> Steps(int segments,float[] extra)
    {
        var steps=Enumerable.Range(0,segments+1).Select(i=>i/(float)segments).ToList();
        foreach(float e in extra){steps.RemoveAll(v=>Mathf.Abs(v-e)<.008f);steps.Add(e);}
        steps.Sort();return steps;
    }
    static uint StableHash(string key){unchecked{uint h=2166136261;foreach(char c in key){h^=c;h*=16777619;}return h;}}
    static Patch Banner(Vector3 bottomA,Vector3 topA,Vector3 topB,Vector3 bottomB,Vector2 uvBottomA,Vector2 uvTopA,Vector2 uvTopB,Vector2 uvBottomB)
    {
        int nx=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(topA,topB)/.14f),10,30);
        int ny=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(topA,bottomA)/.14f),16,44);
        var points=new List<Vector3>();var uv=new List<Vector2>();var pins=new List<bool>();
        for(int y=0;y<=ny;y++)for(int x=0;x<=nx;x++)
        {
            float u=x/(float)nx,v=y/(float)ny;
            points.Add(Vector3.Lerp(Vector3.Lerp(topA,topB,u),Vector3.Lerp(bottomA,bottomB,u),v));
            uv.Add(Vector2.Lerp(Vector2.Lerp(uvTopA,uvTopB,u),Vector2.Lerp(uvBottomA,uvBottomB,u),v));
            pins.Add(y==0);
        }
        return MakePatch(points,uv,pins,nx+1,ny+1,false);
    }
    static Patch MakePatch(List<Vector3> points,List<Vector2> uv,List<bool> pins,int width,int height,bool awning,uint seed=0)
    {
        var triangles=new List<int>();var colours=new Color[points.Count];var weights=new BoneWeight[points.Count];
        var coefficients=new ClothSkinningCoefficient[points.Count];
        for(int y=0;y<height-1;y++)for(int x=0;x<width-1;x++)
        {
            int a=y*width+x,b=a+1,c=a+width,d=c+1;
            if(awning)
            {
                // Deterministic irregular holes and edge tears, never cut an anchor cell.
                bool anchored=pins[a]||pins[b]||pins[c]||pins[d];
                float u=(x+.5f)/(width-1),v=(y+.5f)/(height-1);
                float phase=(seed%997)*.013f;
                float noise=Mathf.PerlinNoise(u*21+phase,v*19+phase);
                bool torn=false;
                for(int h=0;h<2+(int)(seed%3);h++)
                {
                    float hu=.18f+.64f*Mathf.PerlinNoise(phase+h*3.7f,2.1f);
                    float hv=.18f+.64f*Mathf.PerlinNoise(phase+h*5.3f,8.2f);
                    float du=(u-hu)/.045f,dv=(v-hv)/.065f;
                    torn|=du*du+dv*dv<.65f+noise*.65f;
                }
                torn|=v>.91f&&noise>.62f;
                if(!anchored&&torn)continue;
                triangles.Add(a);triangles.Add(c);triangles.Add(b);triangles.Add(b);triangles.Add(c);triangles.Add(d);
            }
            else{triangles.Add(a);triangles.Add(b);triangles.Add(c);triangles.Add(b);triangles.Add(d);triangles.Add(c);}
        }
        float cap=awning ? .75f : 1.25f;
        var pinnedPoints=points.Where((point,index)=>pins[index]).ToArray();
        for(int i=0;i<points.Count;i++)
        {
            float nearest=float.MaxValue;
            foreach(var pinned in pinnedPoints)nearest=Mathf.Min(nearest,Vector3.Distance(points[i],pinned));
            float weight=pins[i]?0:Mathf.SmoothStep(0,1,Mathf.Clamp01(nearest/(awning ? .9f : .55f)));
            float freedom=cap*weight;
            coefficients[i]=new ClothSkinningCoefficient{maxDistance=freedom,collisionSphereDistance=0};
            colours[i]=new Color(weight,0,0,1);
            weights[i]=new BoneWeight{boneIndex0=0,weight0=1};
        }
        if(!pins.Any(x=>x)||pins.All(x=>x))throw new InvalidOperationException("Fabric must have pinned and free vertices.");
        var mesh=new Mesh();
        mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
        mesh.colors=colours;mesh.boneWeights=weights;mesh.bindposes=new[]{Matrix4x4.identity};
        mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
        var bounds=mesh.bounds;bounds.Expand(2*cap);mesh.bounds=bounds;
        return new Patch{Mesh=mesh,Pins=coefficients,Awning=awning};
    }
    static Material FabricMaterial(Material source,Shader shader)
    {
        string path=Output+"/"+source.name+"_Fabric.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        var fresh=new Material(source){shader=shader,name=source.name+"_Fabric"};
        // Keep banner heraldry intact; only replace plain awning cloth with woven hessian.
        if(source.name.StartsWith("cloth_",StringComparison.Ordinal))
        {
            const string prefix="Assets/World/Textures/HD/hessian_230/hessian_230";
            var albedo=AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+"_diff_4k.jpg");
            var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+"_nor_gl_4k.exr");
            var roughness=AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+"_rough_4k.exr");
            if(albedo!=null)
            {
                BindFabricMaps(fresh,albedo,normal,roughness);
            }
            else Debug.LogWarning("HD hessian missing; preserving authored cloth texture.");
        }
        if(material==null){AssetDatabase.CreateAsset(fresh,path);material=fresh;}
        else{EditorUtility.CopySerialized(fresh,material);UnityEngine.Object.DestroyImmediate(fresh);EditorUtility.SetDirty(material);}
        return material;
    }
    static Mesh SaveMesh(Mesh mesh,string path)
    {
        var previous=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(previous==null){AssetDatabase.CreateAsset(mesh,path);return mesh;}
        EditorUtility.CopySerialized(mesh,previous);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(previous);return previous;
    }
    static Renderer AttachCloth(Transform parent,Mesh mesh,Material material,ClothSkinningCoefficient[] pins,bool awning,int i)
    {
        var panel=new GameObject((awning?"Tattered awning ":"Hanging banner ")+i);
        panel.transform.SetParent(parent,false);
        var anchor=new GameObject("Cloth support anchor").transform;anchor.SetParent(panel.transform,false);
        var renderer=panel.AddComponent<SkinnedMeshRenderer>();renderer.sharedMesh=mesh;
        renderer.bones=new[]{anchor};renderer.rootBone=anchor;renderer.sharedMaterial=material;
        renderer.localBounds=mesh.bounds;renderer.updateWhenOffscreen=false;
        var cloth=panel.AddComponent<Cloth>();
        if(cloth.coefficients.Length!=pins.Length)throw new InvalidOperationException("Cloth vertex mapping mismatch: "+mesh.name);
        cloth.coefficients=pins;cloth.useGravity=true;cloth.stretchingStiffness=.85f;
        cloth.bendingStiffness=awning ? .13f : .07f;cloth.damping=.17f;cloth.clothSolverFrequency=120;
        cloth.enableContinuousCollision=false;cloth.useVirtualParticles=0f;
        cloth.worldVelocityScale=0;cloth.worldAccelerationScale=0;
        cloth.enabled=false; // Activated only by the distance budget in gameplay.
        panel.AddComponent<CityFabricWind>();
        GameObjectUtility.SetStaticEditorFlags(panel,0);
        return renderer;
    }
}
