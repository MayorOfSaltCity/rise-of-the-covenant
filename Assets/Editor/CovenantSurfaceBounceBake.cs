using System;
using System.Collections.Generic;
using Covenant.Weathering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CovenantSurfaceBounceBake
{
    const string AssetPath="Assets/Resources/Covenant/SurfaceBounceAtlas.asset";
    // Suitable for Unity batch mode: opens the current authored scene but never saves it.
    public static void BakeGameWorld()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/GameWorld.unity");
        Bake();
    }
    [MenuItem("Covenant/World/Bake Surface Bounce")]
    public static void Bake()
    {
        GameObject root=GameObject.Find("Trivium World");
        if(root==null)throw new InvalidOperationException("Open GameWorld before baking surface transport.");
        var terrains=root.GetComponentsInChildren<Terrain>(true);
        if(terrains.Length==0)throw new InvalidOperationException("No world terrain.");
        Physics.SyncTransforms();
        float minX=float.PositiveInfinity,minZ=float.PositiveInfinity,maxX=float.NegativeInfinity,maxZ=float.NegativeInfinity;
        foreach(var t in terrains)
        {
            Vector3 p=t.transform.position,s=t.terrainData.size;
            minX=Mathf.Min(minX,p.x);minZ=Mathf.Min(minZ,p.z);maxX=Mathf.Max(maxX,p.x+s.x);maxZ=Mathf.Max(maxZ,p.z+s.z);
        }
        float cell=SurfaceBounceTransport.CellSize;
        int width=Mathf.CeilToInt((maxX-minX)/cell),height=Mathf.CeilToInt((maxZ-minZ)/cell);
        if(width>2048||height>2048)throw new InvalidOperationException("Unexpected terrain bounds for bounce atlas.");
        // Only bake populated geometry and its radial neighbourhood; untouched wilderness uses the sky/reflection layer.
        var active=new HashSet<int>();
        foreach(Transform civilisation in root.transform)
        {
            if(!civilisation.name.StartsWith("C0",StringComparison.Ordinal))continue;
            foreach(Transform settlement in civilisation)
            {
                var renderers=settlement.GetComponentsInChildren<MeshRenderer>(true);
                if(renderers.Length==0)continue;
                Bounds b=renderers[0].bounds;
                foreach(var r in renderers)b.Encapsulate(r.bounds);
                b.Expand(SurfaceBounceTransport.Radius*2);
                int x0=Mathf.Clamp(Mathf.FloorToInt((b.min.x-minX)/cell),0,width-1);
                int x1=Mathf.Clamp(Mathf.CeilToInt((b.max.x-minX)/cell),0,width-1);
                int z0=Mathf.Clamp(Mathf.FloorToInt((b.min.z-minZ)/cell),0,height-1);
                int z1=Mathf.Clamp(Mathf.CeilToInt((b.max.z-minZ)/cell),0,height-1);
                for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)active.Add(z*width+x);
            }
        }
        if(active.Count==0)throw new InvalidOperationException("No authored settlements discovered; existing bake left intact.");
        var pixels=new Color[width*height];
        int done=0;
        try
        {
            foreach(int index in active)
            {
                if((done++&127)==0&&!Application.isBatchMode&&EditorUtility.DisplayCancelableProgressBar("Bake diffuse surface transport",done+" / "+active.Count,done/(float)active.Count))return;
                int x=index%width,z=index/width;
                pixels[index]=SurfaceBounceTransport.Sample(root.transform,terrains,minX+(x+.5f)*cell,minZ+(z+.5f)*cell);
            }
            // Save only after every ray completes; cancellation preserves the previous asset.
            var tex=new Texture2D(width,height,TextureFormat.RGBA32,false,true){name="Four directional surface transfer channels",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            tex.SetPixels(pixels);tex.Apply(false,false);
            var asset=AssetDatabase.LoadAssetAtPath<SurfaceBounceAtlas>(AssetPath);
            if(asset==null){asset=ScriptableObject.CreateInstance<SurfaceBounceAtlas>();AssetDatabase.CreateAsset(asset,AssetPath);}
            var prior=asset.Transfer;
            AssetDatabase.AddObjectToAsset(tex,asset);
            asset.Transfer=tex;asset.Origin=new Vector2(minX,minZ);asset.CellSize=cell;asset.Width=width;asset.Height=height;
            if(prior!=null&&AssetDatabase.IsSubAsset(prior))UnityEngine.Object.DestroyImmediate(prior,true);
            EditorUtility.SetDirty(asset);AssetDatabase.SaveAssets();AssetDatabase.ImportAsset(AssetPath);
            Debug.Log("Covenant surface bounce baked: "+active.Count+" cells. The four channels store geometry transport, not daylight.");
        }
        finally{EditorUtility.ClearProgressBar();}
    }
}
