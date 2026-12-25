using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Reads the authored doorstep quads instead of treating a prefab pivot as an entrance.</summary>
internal static class CovenantStructureGeometry
{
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
            if(filter.sharedMesh==null||!AssetDatabase.GetAssetPath(filter.sharedMesh).StartsWith("Assets/World/Generated/Buildings/",StringComparison.Ordinal))continue;
            foreach(var v in filter.sharedMesh.vertices)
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
            var mesh=filter.sharedMesh;var renderer=filter.GetComponent<MeshRenderer>();
            if(mesh==null||renderer==null||!AssetDatabase.GetAssetPath(mesh).StartsWith("Assets/World/Generated/Buildings/",StringComparison.Ordinal))continue;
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
}
