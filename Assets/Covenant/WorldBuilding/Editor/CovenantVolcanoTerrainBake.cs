using System;
using System.Collections.Generic;
using Covenant.Weathering;
using UnityEditor;
using UnityEngine;

/// <summary>Explicit editor-only operation. Never clones terrain or writes heightmaps in Play mode.</summary>
public static class CovenantVolcanoTerrainBake
{
    [MenuItem("Covenant/World/Sculpt Volcano (Existing Scene)")]
    public static void SculptFromMenu()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)
        {Debug.LogWarning("Exit Play mode before sculpting the volcano.");return;}
        if(!EditorUtility.DisplayDialog("Sculpt existing volcano",
            "Update only the generated terrain tiles around the existing volcano. Save these terrain assets; source R16 files stay unchanged. This may take a moment. Back up any local terrain edits first.",
            "Sculpt","Cancel"))return;
        SculptExistingScene();
    }

    // Also callable via Unity's -executeMethod CovenantVolcanoTerrainBake.SculptExistingScene.
    public static void SculptExistingScene()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Volcano terrain generation is editor-only.");
        var root=GameObject.Find("Trivium World");
        if(root==null)throw new InvalidOperationException("Open the assembled GameWorld scene first.");
        var terrains=root.GetComponentsInChildren<Terrain>(true);
        if(!VolcanoProfile.TryVent(terrains,out var floor))
            throw new InvalidOperationException("The volcano region is not loaded.");
        if(Mathf.Abs(floor.y-VolcanoProfile.CraterFloor)<.5f &&
            VolcanoProfile.TrySample(terrains,VolcanoProfile.Centre.x+27,VolcanoProfile.Centre.y,out var rim) &&
            rim>VolcanoProfile.CraterFloor+20)
        {Debug.Log("Volcano already sculpted; no terrain assets changed.");return;}
        var affected=new List<Terrain>();
        foreach(var t in terrains)
        {
            if(t==null||t.terrainData==null)continue;
            var p=t.transform.position;var s=t.terrainData.size;
            float nearX=Mathf.Clamp(VolcanoProfile.Centre.x,p.x,p.x+s.x);
            float nearZ=Mathf.Clamp(VolcanoProfile.Centre.y,p.z,p.z+s.z);
            if(VolcanoProfile.Distance(nearX,nearZ)>=VolcanoProfile.Radius)continue;
            string path=AssetDatabase.GetAssetPath(t.terrainData);
            if(!path.StartsWith("Assets/World/Generated/Terrain/",StringComparison.Ordinal))
                throw new InvalidOperationException("Refusing to modify a non-generated terrain asset: "+path);
            affected.Add(t);
        }
        if(affected.Count==0)throw new InvalidOperationException("No generated volcano tiles found.");
        try
        {
            for(int i=0;i<affected.Count;i++)
            {
                var t=affected[i];var data=t.terrainData;
                EditorUtility.DisplayProgressBar("Sculpt volcano",t.name,i/(float)affected.Count);
                SculptTile(t);
                PaintTile(t);
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssetIfDirty(data);
                t.Flush();
            }
        }
        finally{EditorUtility.ClearProgressBar();}
        Debug.Log("Volcano sculpted in "+affected.Count+" generated tiles. No runtime terrain cloning. Rebuild navigation and surface-bounce bake before production.");
    }
    static void Window(Vector3 p,Vector3 s,int w,int h,bool heights,out int x0,out int z0,out int x1,out int z1)
    {
        var c=VolcanoProfile.Centre;float r=VolcanoProfile.Radius;
        float sx=(heights?w-1:w)/s.x,sz=(heights?h-1:h)/s.z;
        x0=Mathf.Clamp(Mathf.FloorToInt((c.x-r-p.x)*sx),0,w-1);
        x1=Mathf.Clamp(Mathf.CeilToInt((c.x+r-p.x)*sx),0,w-1);
        z0=Mathf.Clamp(Mathf.FloorToInt((c.y-r-p.z)*sz),0,h-1);
        z1=Mathf.Clamp(Mathf.CeilToInt((c.y+r-p.z)*sz),0,h-1);
    }
    static void SculptTile(Terrain t)
    {
        var data=t.terrainData;var p=t.transform.position;var s=data.size;int n=data.heightmapResolution;
        Window(p,s,n,n,true,out int x0,out int z0,out int x1,out int z1);
        var heights=data.GetHeights(x0,z0,x1-x0+1,z1-z0+1);
        for(int z=0;z<heights.GetLength(0);z++)for(int x=0;x<heights.GetLength(1);x++)
        {
            float wx=p.x+(x0+x)*s.x/(n-1),wz=p.z+(z0+z)*s.z/(n-1);
            float h=p.y+heights[z,x]*s.y;
            heights[z,x]=Mathf.Clamp01((VolcanoProfile.Height(wx,wz,h)-p.y)/s.y);
        }
        data.SetHeights(x0,z0,heights);
    }
    static void PaintTile(Terrain t)
    {
        var data=t.terrainData;var p=t.transform.position;var s=data.size;
        int rock=-1,ash=-1;
        for(int i=0;i<data.terrainLayers.Length;i++)
        {
            var layer=data.terrainLayers[i];if(layer==null)continue;
            if(layer.name=="rock")rock=i;else if(layer.name=="ash")ash=i;
        }
        if(rock<0||ash<0)return;
        int w=data.alphamapWidth,h=data.alphamapHeight;
        Window(p,s,w,h,false,out int x0,out int z0,out int x1,out int z1);
        var weight=data.GetAlphamaps(x0,z0,x1-x0+1,z1-z0+1);
        for(int z=0;z<weight.GetLength(0);z++)for(int x=0;x<weight.GetLength(1);x++)
        {
            float wx=p.x+(x0+x+.5f)*s.x/w,wz=p.z+(z0+z+.5f)*s.z/h;
            float mask=VolcanoProfile.BareRockMask(wx,wz);if(mask<=0)continue;
            for(int k=0;k<weight.GetLength(2);k++)weight[z,x,k]*=1-mask;
            float a=VolcanoProfile.AshFraction(wx,wz);
            weight[z,x,ash]+=mask*a;weight[z,x,rock]+=mask*(1-a);
        }
        data.SetAlphamaps(x0,z0,weight);
    }
}
