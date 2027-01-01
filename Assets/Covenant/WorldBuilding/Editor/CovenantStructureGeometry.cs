using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Reads the authored doorstep quads instead of treating a prefab pivot as an entrance.</summary>
internal static class CovenantStructureGeometry
{
    const string Generated="Assets/World/Generated/";
    const string Buildings=Generated+"Buildings/";

    static bool TryMeshKey(Mesh mesh,out string key)
    {
        key=null;if(mesh==null)return false;
        string path=AssetDatabase.GetAssetPath(mesh);
        string name=System.IO.Path.GetFileNameWithoutExtension(path);
        if(path.StartsWith(Buildings,StringComparison.Ordinal))
        {key=name;return !string.IsNullOrEmpty(key);}
        // Cloth and bevel are derived presentation meshes. Their topology is not
        // the authored box/quad topology used by doorway and foundation extraction.
        if(path.StartsWith(Generated+"CityCloth/",StringComparison.Ordinal))
        {
            foreach(string suffix in new[]{"_RigidV2","_Rigid"})
                if(name.EndsWith(suffix,StringComparison.Ordinal))
                {key=name.Substring(0,name.Length-suffix.Length);return true;}
        }
        if(path.StartsWith(Generated+"ArchitectureBevel/",StringComparison.Ordinal)&&name.EndsWith("_Bevel",StringComparison.Ordinal))
        {key=name.Substring(0,name.Length-"_Bevel".Length);return true;}
        return false;
    }

    static bool TryPrefabKey(GameObject instance,out string key)
    {
        key=null;
        if(!PrefabUtility.IsAnyPrefabInstanceRoot(instance))return false;
        string path=PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instance);
        if(string.IsNullOrEmpty(path)||!path.StartsWith(Buildings,StringComparison.Ordinal))return false;
        key=System.IO.Path.GetFileNameWithoutExtension(path);return !string.IsNullOrEmpty(key);
    }

    internal static bool TryGetBuildingKey(Transform root,out string key)
    {
        if(TryPrefabKey(root.gameObject,out key))return true;
        var filter=root.GetComponent<MeshFilter>();
        if(filter==null){key=null;return false;}
        if(TryMeshKey(filter.sharedMesh,out key))return true;
        var source=PrefabUtility.GetCorrespondingObjectFromSource(filter);
        return source!=null&&TryMeshKey(source.sharedMesh,out key);
    }

    // Resolve the original structural asset without changing the scene instance's
    // mesh, collider, cloth or bevel. Furniture and decorative children are excluded.
    internal static bool TryGetAuthoredMesh(MeshFilter filter,out Mesh mesh)
    {
        mesh=null;if(filter==null)return false;
        string key;
        if(!TryPrefabKey(filter.gameObject,out key)&&!TryMeshKey(filter.sharedMesh,out key))
        {
            var source=PrefabUtility.GetCorrespondingObjectFromSource(filter);
            if(source==null||!TryMeshKey(source.sharedMesh,out key))return false;
        }
        mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Buildings+key+".asset");
        if(mesh==null||mesh.vertexCount==0||!mesh.isReadable)
            throw new InvalidOperationException("Missing or unreadable authored structural mesh "+Buildings+key+".asset for "+filter.name);
        return true;
    }

    internal struct Entrance
    {
        internal Vector3 threshold, forward;
        internal float width;
    }
    internal static Bounds BoundsInRoot(Transform root)
    {
        bool found=false; Bounds bounds=default;
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if(!TryGetAuthoredMesh(filter,out var authored))continue;
            foreach(var v in authored.vertices)
            {
                var p=root.InverseTransformPoint(filter.transform.TransformPoint(v));
                p=Vector3.Scale(p,root.lossyScale);
                if(!found){bounds=new Bounds(p,Vector3.zero);found=true;}else bounds.Encapsulate(p);
            }
        }
        if(!found)throw new InvalidOperationException("No authored structural vertices: "+root.name);
        return bounds;
    }
    internal static List<Entrance> Entrances(Transform root)
    {
        var result=new List<Entrance>();
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if(!TryGetAuthoredMesh(filter,out var mesh))continue;
            var key=System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(mesh));
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Buildings+key+".prefab");
            var renderer=prefab!=null?prefab.GetComponent<MeshRenderer>():filter.GetComponent<MeshRenderer>();
            if(renderer==null)continue;
            var vertices=mesh.vertices;var materials=renderer.sharedMaterials;
            for(int sub=0;sub<mesh.subMeshCount&&sub<materials.Length;sub++)
            {
                // WorldArchitecture.Door builds a 1 m deep ashlar threshold. Its real x,
                // y and z include the authored door offset, raised floor and porch offset.
                if(materials[sub]==null||!materials[sub].name.StartsWith("ashlar",StringComparison.OrdinalIgnoreCase))continue;
                var indices=mesh.GetTriangles(sub);
                for(int i=0;i+5<indices.Length;i+=6)
                {
                    var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];
                    if(Vector3.Cross(b-a,c-a).normalized.y<.99f)continue;
                    Bounds quad=new Bounds(a,Vector3.zero);
                    for(int j=0;j<6;j++)quad.Encapsulate(vertices[indices[i+j]]);
                    if(quad.size.y>.005f||Mathf.Abs(quad.size.z-1)>.025f||quad.size.x<1.8f||quad.size.x>5.5f)continue;
                    var point=filter.transform.TransformPoint(new Vector3(quad.center.x,quad.max.y,quad.max.z));
                    var forward=filter.transform.TransformDirection(Vector3.forward);forward.y=0;forward.Normalize();
                    if(result.Any(e=>Vector3.Distance(e.threshold,point)<.05f))continue;
                    result.Add(new Entrance{threshold=point,forward=forward,width=quad.size.x*filter.transform.lossyScale.x});
                }
            }
        }
        return result;
    }

    internal static void Support(Transform root,Func<Vector2,float> ground,CovenantContourLayout.Geometry geometry,
        Func<Vector2,bool> allowed=null,float maxExtension=float.PositiveInfinity)
    {
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if(!TryGetAuthoredMesh(filter,out var mesh))continue;
            var vertices=mesh.vertices;
            for(int sub=0;sub<mesh.subMeshCount;sub++)
            {
                var triangles=mesh.GetTriangles(sub);
                for(int i=0;i+5<triangles.Length;i+=6)
                {
                    var a=filter.transform.TransformPoint(vertices[triangles[i]]);
                    var b=filter.transform.TransformPoint(vertices[triangles[i+1]]);
                    var c=filter.transform.TransformPoint(vertices[triangles[i+2]]);
                    if(Vector3.Cross(b-a,c-a).normalized.y>-.99f||Mathf.Max(a.y,Mathf.Max(b.y,c.y))>root.position.y+.5f)continue;
                    var d=filter.transform.TransformPoint(vertices[triangles[i+5]]);
                    // WorldShape quads use (0,1,2,0,2,3). Only actual lower solid
                    // faces receive supports, so a gate opening remains an opening.
                    var points=new[]{a,b,c,d};bool gap=false;
                    foreach(var point in points)
                    {
                        var p=new Vector2(point.x,point.z);
                        if((allowed==null||allowed(p))&&point.y-ground(p)>.05f)gap=true;
                    }
                    if(!gap)continue;
                    for(int j=0;j<4;j++)
                    {
                        var first=points[j];var last=points[(j+1)%4];
                        int count=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(first,last)/.5f));
                        for(int k=0;k<count;k++)
                        {
                            var u=Vector3.Lerp(first,last,k/(float)count);var v=Vector3.Lerp(first,last,(k+1)/(float)count);
                            var pu=new Vector2(u.x,u.z);var pv=new Vector2(v.x,v.z);
                            // Retained coastal plots must not grow new walls into water or off-map.
                            if(allowed!=null&&(!allowed(pu)||!allowed(pv)))continue;
                            float yu=ground(pu),yv=ground(pv);
                            if(u.y-yu>maxExtension||v.y-yv>maxExtension)continue;
                            var gu=new Vector3(u.x,Mathf.Min(u.y,yu-.1f),u.z);
                            var gv=new Vector3(v.x,Mathf.Min(v.y,yv-.1f),v.z);
                            if((gu-u).sqrMagnitude<.0001f&&(gv-v).sqrMagnitude<.0001f)continue;
                            geometry.Quad(gu,u,v,gv);
                        }
                    }
                }
            }
        }
    }
}
