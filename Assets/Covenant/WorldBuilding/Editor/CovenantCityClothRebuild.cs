using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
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
    public static void Rebuild()
    {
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
                        for(int t=0;t<tris.Length;)
                        {
                            // WorldShape.Banner emits two four-vertex quads per flag.
                            if(t+12<=tris.Length&&Quad(tris,t)&&Quad(tris,t+6))
                            {
                                var a=positions[tris[t]];var b=positions[tris[t+1]];
                                var c=positions[tris[t+2]];var d=positions[tris[t+5]];
                                if(Mathf.Abs(a.y-d.y)<.02f&&Mathf.Abs(b.y-c.y)<.02f&&b.y>a.y+.2f)
                                {
                                    var patch=Banner(a,b,c,d,uvs[tris[t]],uvs[tris[t+1]],uvs[tris[t+2]],uvs[tris[t+5]]);
                                    patch.Material=FabricMaterial(materials[sub],shader);patches.Add(patch);t+=12;continue;
                                }
                            }
                            // Fail closed for unrecognised geometry: preserve it.
                            retained.Add(tris[t]);retained.Add(tris[t+1]);retained.Add(tris[t+2]);t+=3;
                        }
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
                    Mesh body=SaveMesh(rigid,Output+"/"+key+"_Rigid.asset");
                    prefab.GetComponent<MeshFilter>().sharedMesh=body;
                    var collider=prefab.GetComponent<MeshCollider>();
                    if(collider!=null){collider.sharedMesh=null;collider.sharedMesh=body;}
                    var group=new GameObject(Container);group.transform.SetParent(prefab.transform,false);
                    var renderers=new List<Renderer>{prefab.GetComponent<MeshRenderer>()};
                    for(int k=0;k<patches.Count;k++)
                    {
                        var patch=patches[k];
                        patch.Mesh.name=key+"_Fabric_"+k;
                        var mesh=SaveMesh(patch.Mesh,Output+"/"+key+"_Fabric_"+k+".asset");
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
            if(awnings==0||flags==0)throw new InvalidOperationException("Expected both awnings and banners; found "+awnings+" and "+flags);
            Debug.Log($"COVENANT_CITY_CLOTH_REBUILT prefabs={prefabs} awnings={awnings} banners={flags}. Original geometry and terrain unchanged.");
        }
        finally{EditorUtility.ClearProgressBar();}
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
        int nx=Mathf.Clamp(Mathf.CeilToInt((xmax-xmin)/.42f),8,18),ny=Mathf.Clamp(Mathf.CeilToInt((zmax-zmin)/.37f),6,16);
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
        patch=MakePatch(points,uv,pins,us.Count,vs.Count,true);
        return true;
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
        int nx=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(topA,topB)/.32f),4,12);
        int ny=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(topA,bottomA)/.32f),5,18);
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
    static Patch MakePatch(List<Vector3> points,List<Vector2> uv,List<bool> pins,int width,int height,bool awning)
    {
        var triangles=new List<int>();var colours=new Color[points.Count];var weights=new BoneWeight[points.Count];
        var coefficients=new ClothSkinningCoefficient[points.Count];
        for(int y=0;y<height-1;y++)for(int x=0;x<width-1;x++)
        {
            int a=y*width+x,b=a+1,c=a+width,d=c+1;
            if(awning){triangles.Add(a);triangles.Add(c);triangles.Add(b);triangles.Add(b);triangles.Add(c);triangles.Add(d);}
            else{triangles.Add(a);triangles.Add(b);triangles.Add(c);triangles.Add(b);triangles.Add(d);triangles.Add(c);}
        }
        float cap=awning ? .42f : .9f;
        for(int i=0;i<points.Count;i++)
        {
            float freedom=pins[i]?0:cap;
            coefficients[i]=new ClothSkinningCoefficient{maxDistance=freedom,collisionSphereDistance=0};
            colours[i]=new Color(pins[i]?0:1,0,0,1);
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
        cloth.coefficients=pins;cloth.useGravity=true;cloth.stretchingStiffness=.92f;
        cloth.bendingStiffness=awning ? .30f : .15f;cloth.damping=.42f;cloth.clothSolverFrequency=120;
        cloth.enableContinuousCollision=false;cloth.useVirtualParticles=false;
        cloth.worldVelocityScale=0;cloth.worldAccelerationScale=0;
        cloth.enabled=false; // Activated only by the distance budget in gameplay.
        panel.AddComponent<CityFabricWind>();
        GameObjectUtility.SetStaticEditorFlags(panel,0);
        return renderer;
    }
}
