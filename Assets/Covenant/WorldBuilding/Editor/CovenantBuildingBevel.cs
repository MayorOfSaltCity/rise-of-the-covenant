using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Covenant.WorldBuilding
{
    /// <summary>Editor-only bevel of the generated rigid render meshes; source meshes, colliders
    /// and cloth objects are never modified. Existing material slots and world coordinates survive.</summary>
    public static class CovenantBuildingBevel
    {
        const string Root="Assets/World/Generated";
        const string Buildings=Root+"/Buildings";
        const string Cloth=Root+"/CityCloth";
        const string Output=Root+"/ArchitectureBevel";
        const float Epsilon=.0001f;
        sealed class Face
        {
            public int[] corners=new int[4];
            public Vector3[] inset=new Vector3[4];
            public Vector3 normal,tangent,bitangent;
            public bool wrap;
            public float offset,origin,scale=1;
            public Vector2 UV(Vector3 p) => wrap
                ? new Vector2(offset+(Vector3.Dot(p,tangent)-origin)*scale,p.y)
                : new Vector2(Vector3.Dot(p,tangent),Vector3.Dot(p,bitangent));
            public Vector3 At(int corner)=>inset[Array.IndexOf(corners,corner)];
        }
        readonly struct Edge
        {
            public readonly int a,b;
            public Edge(int a,int b){this.a=Math.Min(a,b);this.b=Math.Max(a,b);}
        }
        sealed class Buffer
        {
            public readonly List<Vector3> positions,normals;
            public readonly List<Vector2> uv;
            public Buffer(Mesh source)
            {positions=source.vertices.ToList();normals=source.normals.ToList();uv=source.uv.ToList();}
            public void Polygon(List<int> tris,Vector3[] p,Vector3[] n,Vector2[] tex,Vector3 outward)
            {
                if(Vector3.Dot(Vector3.Cross(p[1]-p[0],p[2]-p[0]),outward)<0)
                {Array.Reverse(p);Array.Reverse(n);Array.Reverse(tex);}
                int start=positions.Count;
                positions.AddRange(p);normals.AddRange(n);uv.AddRange(tex);
                for(int k=1;k+1<p.Length;k++){tris.Add(start);tris.Add(start+k);tris.Add(start+k+1);}
            }
        }

        static float Width(string name)
        {
            switch(name)
            {
                case "ashlar":case "basalt":case "sandstone":case "ruinstone":return .065f;
                case "brick":case "cobble":return .045f;
                case "marble":return .035f;
                case "plaster":case "whitewash":case "ochre":return .040f;
                case "timber":case "darktimber":case "charred":return .018f;
                case "slate":case "blueslate":case "terracotta":case "greentile":case "thatch":return .022f;
                case "iron":case "bronze":case "gilt":return .009f;
                default:return 0; // cloth, flags, flames, glass, crops and all imported materials excluded
            }
        }
        static bool Wall(string name)=>new[]{"ashlar","basalt","sandstone","ruinstone","brick","cobble","marble","plaster","whitewash","ochre"}.Contains(name);

        // Recover a face from its two triangles, regardless of which diagonal the quad uses.
        static bool Quad(int[] indices,int start,out int[] loop)
        {
            loop=null;
            if(start+6>indices.Length)return false;
            var a=indices.Skip(start).Take(6).ToArray();
            if(a.Distinct().Count()!=4)return false;
            var directed=new List<(int a,int b)>();
            for(int i=0;i<6;i+=3)for(int j=0;j<3;j++)directed.Add((a[i+j],a[i+(j+1)%3]));
            var boundary=directed.Where(e=>!directed.Contains((e.b,e.a))).ToArray();
            if(boundary.Length!=4)return false;
            var p=new List<int>{boundary[0].a};
            for(int j=0;j<3;j++)
            {
                var next=boundary.Where(e=>e.a==p[p.Count-1]).ToArray();
                if(next.Length!=1||p.Contains(next[0].b))return false;
                p.Add(next[0].b);
            }
            if(!boundary.Contains((p[3],p[0])))return false;
            loop=p.ToArray();return true;
        }

        static bool Recover(Vector3[] vertices,int[] indices,int start,float width,out List<Vector3> points,
            out Face[] faces,out Dictionary<Edge,List<int>> edges)
        {
            points=new List<Vector3>();faces=new Face[6];edges=new Dictionary<Edge,List<int>>();
            var pts=points;var recoveredFaces=faces;
            if(start+36>indices.Length)return false;
            var original=new HashSet<int>();
            for(int f=0;f<6;f++)
            {
                if(!Quad(indices,start+f*6,out var loop))return false;
                var face=new Face();faces[f]=face;
                for(int j=0;j<4;j++)
                {
                    if(!original.Add(loop[j]))return false;
                    Vector3 p=vertices[loop[j]];
                    int id=pts.FindIndex(q=>(q-p).sqrMagnitude<Epsilon*Epsilon);
                    if(id<0){id=points.Count;points.Add(p);}
                    face.corners[j]=id;
                }
                if(face.corners.Distinct().Count()!=4)return false;
            }
            if(points.Count!=8 || original.Count!=24 || original.Max()-original.Min()!=23)return false;
            Vector3 centre=Vector3.zero;foreach(var point in points)centre+=point;centre/=8;
            float shortest=float.MaxValue;
            for(int f=0;f<6;f++)
            {
                var face=faces[f];var p=face.corners.Select(i=>pts[i]).ToArray();
                Vector3 n=Vector3.Cross(p[1]-p[0],p[2]-p[0]).normalized;
                if(n.sqrMagnitude<.9f||Mathf.Abs(Vector3.Dot(n,p[3]-p[0]))>.001f)return false;
                if(Vector3.Dot(n,centre-p[0])>0)return false;
                foreach(var point in points)if(Vector3.Dot(n,point-p[0])>.001f)return false;
                face.normal=n;face.tangent=Vector3.Cross(n,Vector3.up);
                face.tangent=face.tangent.sqrMagnitude<.01f?Vector3.right:face.tangent.normalized;
                face.bitangent=Vector3.Cross(face.tangent,n);
                for(int j=0;j<4;j++)
                {
                    var a=p[(j+3)%4]-p[j];var b=p[(j+1)%4]-p[j];
                    if(Vector3.Dot(Vector3.Cross(b,a),n)<=Epsilon*Epsilon)return false;
                    shortest=Mathf.Min(shortest,b.magnitude);
                    var edge=new Edge(face.corners[j],face.corners[(j+1)%4]);
                    if(!edges.TryGetValue(edge,out var list)){list=new List<int>();edges.Add(edge,list);}
                    list.Add(f);
                }
            }
            if(edges.Count!=12||edges.Values.Any(x=>x.Count!=2))return false;
            for(int i=0;i<8;i++)if(recoveredFaces.Count(f=>f.corners.Contains(i))!=3)return false;
            // Cap the cut using the smallest incident edge/angle, preventing collapse in tiny trim.
            float cut=Mathf.Min(width,shortest*.12f);
            if(cut<.0005f)return false;
            foreach(var face in faces)for(int j=0;j<4;j++)
            {
                Vector3 p=points[face.corners[j]];
                Vector3 a=(points[face.corners[(j+3)%4]]-p).normalized;
                Vector3 b=(points[face.corners[(j+1)%4]]-p).normalized;
                float sine=Vector3.Cross(a,b).magnitude;
                if(sine<.12f)return false;
                face.inset[j]=p+(a+b)*Mathf.Min(cut/sine,shortest*.15f);
            }
            return true;
        }

        // Continuous masonry courses around upright rectangular solids. Keep texture scale in metres;
        // adjust horizontal repeat slightly so the closing corner has no grout phase discontinuity.
        static float WrapWallUV(List<Vector3> points,Face[] faces,Material mat)
        {
            var sides=faces.Where(f=>Mathf.Abs(f.normal.y)<.005f).ToArray();
            if(sides.Length!=4)return 0;
            var ordered=new List<Face>{sides[0]};
            var starts=new Dictionary<Face,int>();var ends=new Dictionary<Face,int>();
            var lengths=new Dictionary<Face,float>();
            foreach(var f in sides)
            {
                var bottom=f.corners.OrderBy(i=>points[i].y).Take(2).OrderBy(i=>Vector3.Dot(points[i],f.tangent)).ToArray();
                starts[f]=bottom[0];ends[f]=bottom[1];
                lengths[f]=Vector3.Dot(points[bottom[1]]-points[bottom[0]],f.tangent);
                if(lengths[f]<.8f)return 0;
            }
            while(ordered.Count<4)
            {
                var next=sides.FirstOrDefault(f=>!ordered.Contains(f)&&starts[f]==ends[ordered[ordered.Count-1]]);
                if(next==null)return 0;
                ordered.Add(next);
            }
            if(ends[ordered[3]]!=starts[ordered[0]])return 0;
            float perimeter=lengths.Values.Sum(),period=1f/Mathf.Max(.001f,Mathf.Abs(mat.mainTextureScale.x));
            float target=Mathf.Max(1,Mathf.Round(perimeter/period))*period;
            float scale=target/perimeter,offset=0;
            if(scale<.75f||scale>1.25f)return 0;
            foreach(var f in ordered)
            {f.wrap=true;f.offset=offset;f.origin=Vector3.Dot(points[starts[f]],f.tangent);f.scale=scale;offset+=lengths[f]*scale;}
            return target;
        }
        static void Emit(Buffer buf,List<int> tris,List<Vector3> points,Face[] faces,Dictionary<Edge,List<int>> edges,float wrap)
        {
            foreach(var f in faces)
                buf.Polygon(tris,(Vector3[])f.inset.Clone(),Enumerable.Repeat(f.normal,4).ToArray(),f.inset.Select(f.UV).ToArray(),f.normal);
            foreach(var pair in edges)
            {
                var edge=pair.Key;var a=faces[pair.Value[0]];var b=faces[pair.Value[1]];
                Vector3 a0=a.At(edge.a),a1=a.At(edge.b),b0=b.At(edge.a),b1=b.At(edge.b);
                Vector3 n=(a.normal+b.normal).normalized;
                Vector2 au0=a.UV(a0),au1=a.UV(a1),bu0=a.UV(b0),bu1=a.UV(b1);
                if(wrap>0&&a.wrap&&b.wrap)
                {
                    // At the perimeter seam, shift a whole repeat. Both side faces retain their phase.
                    float shift=Mathf.Round((au0.x-b.UV(b0).x)/wrap)*wrap;
                    bu0=b.UV(b0)+new Vector2(shift,0);bu1=b.UV(b1)+new Vector2(shift,0);
                }
                // One rounded-normal strip per edge. Its boundary exactly meets the corner triangles.
                buf.Polygon(tris,new[]{a0,a1,b1,b0},new[]{a.normal,a.normal,b.normal,b.normal},
                    new[]{au0,au1,bu1,bu0},n);
            }
            for(int i=0;i<8;i++)
            {
                int corner=i;var incident=faces.Where(f=>f.corners.Contains(corner)).ToArray();
                var p=incident.Select(f=>f.At(corner)).ToArray();
                var outward=incident.Aggregate(Vector3.zero,(a,f)=>a+f.normal).normalized;
                buf.Polygon(tris,p,incident.Select(f=>f.normal).ToArray(),p.Select(incident[0].UV).ToArray(),outward);
            }
        }

        static Mesh Build(Mesh source,Material[] materials,out int solids)
        {
            solids=0;
            if(source==null||!source.isReadable||source.subMeshCount!=materials.Length||
                source.normals.Length!=source.vertexCount||source.uv.Length!=source.vertexCount)return null;
            var vertices=source.vertices;var buf=new Buffer(source);
            var output=new List<int>[source.subMeshCount];
            for(int sub=0;sub<source.subMeshCount;sub++)
            {
                var material=materials[sub];string name=material!=null?material.name:"";
                float width=Width(name);
                var indices=source.GetTriangles(sub);
                var list=output[sub]=new List<int>();
                for(int k=0;k<indices.Length;)
                {
                    if(width>0&&Recover(vertices,indices,k,width,out var p,out var f,out var e))
                    {
                        float wrap=Wall(name)?WrapWallUV(p,f,material):0;
                        Emit(buf,list,p,f,e,wrap);solids++;k+=36;
                    }
                    else{list.Add(indices[k]);list.Add(indices[k+1]);list.Add(indices[k+2]);k+=3;}
                }
            }
            if(solids==0)return null;
            var mesh=new Mesh{name=source.name+" bevel render"};
            if(buf.positions.Count>65000)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(buf.positions);mesh.SetUVs(0,buf.uv);mesh.SetNormals(buf.normals);
            mesh.subMeshCount=output.Length;
            for(int i=0;i<output.Length;i++)mesh.SetTriangles(output[i],i,false);
            mesh.RecalculateTangents();mesh.RecalculateBounds();
            return mesh;
        }
        static Mesh Save(Mesh mesh,string path)
        {
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(saved==null){AssetDatabase.CreateAsset(mesh,path);return mesh;}
            EditorUtility.CopySerialized(mesh,saved);EditorUtility.SetDirty(saved);
            UnityEngine.Object.DestroyImmediate(mesh);return saved;
        }

        [MenuItem("Covenant/World/Rebuild Building Bevels")]
        public static void Rebuild()=>RebuildSelected(null);

        internal static void RebuildSelected(ISet<string> keys)
        {
            if(keys!=null&&keys.Count==0)return;
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before rebuilding building bevels.");
            CovenantPrefabLibraryAudit.RequireIdle();
            if(!AssetDatabase.IsValidFolder(Buildings))throw new InvalidOperationException("Assemble the world first.");
            if(!AssetDatabase.IsValidFolder(Output))AssetDatabase.CreateFolder(Root,"ArchitectureBevel");
            var paths=AssetDatabase.FindAssets("t:Prefab",new[]{Buildings}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(x=>x).ToArray();
            int changed=0,solidCount=0,oldTriangles=0,newTriangles=0,finalised=0;
            try
            {
                for(int i=0;i<paths.Length;i++)
                {
                    string path=paths[i],key=Path.GetFileNameWithoutExtension(path);
                    if(keys!=null&&!keys.Contains(key))continue;
                    EditorUtility.DisplayProgressBar("Building bevels",key,(float)i/Mathf.Max(1,paths.Length));
                    var prefab=PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        var filter=prefab.GetComponent<MeshFilter>();var renderer=prefab.GetComponent<MeshRenderer>();
                        var collider=prefab.GetComponent<MeshCollider>();
                        if(filter==null||renderer==null||filter.sharedMesh==null)continue;
                        // The old six-quad bevel algorithm assumes independent cuboids.
                        // It cannot bevel a sliced and welded boundary without reopening joints.
                        if(collider!=null&&collider.sharedMesh!=null&&collider.sharedMesh.name.EndsWith(" finalised",StringComparison.Ordinal))
                        {finalised++;continue;}
                        var source=filter.sharedMesh;
                        string sourcePath=AssetDatabase.GetAssetPath(source);
                        if(sourcePath.StartsWith(Output+"/",StringComparison.Ordinal))
                            {
                            // Cloth-bearing prefabs must never fall back to the authored
                            // full mesh: it contains the roof and flag already rendered by cloth.
                            var rigid=AssetDatabase.LoadAssetAtPath<Mesh>(Cloth+"/"+key+"_RigidV2.asset");
                            bool hasCloth=prefab.GetComponentsInChildren<UnityEngine.Cloth>(true).Length>0;
                            source=hasCloth?rigid:(collider!=null?collider.sharedMesh:null);
                        }
                        if(source==null)continue;
                        sourcePath=AssetDatabase.GetAssetPath(source);
                        if(!sourcePath.StartsWith(Buildings+"/",StringComparison.Ordinal)&&!sourcePath.StartsWith(Cloth+"/",StringComparison.Ordinal))continue;
                        var mesh=Build(source,renderer.sharedMaterials,out int solids);
                        if(mesh==null)continue;
                        oldTriangles+=source.triangles.Length/3;newTriangles+=mesh.triangles.Length/3;
                        var saved=Save(mesh,Output+"/"+key+"_Bevel.asset");
                        filter.sharedMesh=saved;
                        // MeshCollider stays on its existing collision hull; all fabric children retain their own meshes.
                        var lod=prefab.GetComponent<LODGroup>();if(lod!=null)lod.RecalculateBounds();
                        if(PrefabUtility.SaveAsPrefabAsset(prefab,path)==null)throw new InvalidOperationException("Failed to save "+key);
                        changed++;solidCount+=solids;
                    }
                    finally{PrefabUtility.UnloadPrefabContents(prefab);}
                }
                AssetDatabase.SaveAssets();
                // Repair only stale generated mesh overrides, not custom renderer geometry.
                int repaired=0;
                foreach(var filter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                {
                    if(!filter.gameObject.scene.IsValid()||filter.sharedMesh==null)continue;
                    var original=PrefabUtility.GetCorrespondingObjectFromSource(filter);
                    if(original==null||original.sharedMesh==null||filter.sharedMesh==original.sharedMesh)continue;
                    string next=AssetDatabase.GetAssetPath(original.sharedMesh),old=AssetDatabase.GetAssetPath(filter.sharedMesh);
                    if(!next.StartsWith(Output+"/",StringComparison.Ordinal))continue;
                    string key=Path.GetFileNameWithoutExtension(next).Replace("_Bevel","");
                    if(keys!=null&&!keys.Contains(key))continue;
                    string oldName=Path.GetFileNameWithoutExtension(old);
                    if(oldName!=key&&oldName!=key+"_Rigid"&&oldName!=key+"_RigidV2"&&oldName!=key+"_Bevel")continue;
                    if(!old.StartsWith(Buildings+"/",StringComparison.Ordinal)&&!old.StartsWith(Cloth+"/",StringComparison.Ordinal)&&!old.StartsWith(Output+"/",StringComparison.Ordinal))continue;
                    Undo.RecordObject(filter,"Apply generated building bevel");
                    filter.sharedMesh=original.sharedMesh;PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                    EditorSceneManager.MarkSceneDirty(filter.gameObject.scene);repaired++;
                }
                if(changed==0&&finalised==0)throw new InvalidOperationException("No generated solid buildings were eligible for beveling.");
                if(finalised>0)Debug.Log("Preserved "+finalised+" finalised building meshes; legacy cuboid bevels do not apply to welded shells.");
                Debug.Log($"COVENANT_BUILDING_BEVELS prefabs={changed} solids={solidCount} renderTriangles={oldTriangles}->{newTriangles} repairedInstances={repaired}. Save scene if instances were repaired.");
            }
            finally{EditorUtility.ClearProgressBar();}
        }
    }
}
