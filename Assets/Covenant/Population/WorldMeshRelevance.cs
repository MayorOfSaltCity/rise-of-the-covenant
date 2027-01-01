using UnityEngine;
using Covenant.Performance;

/// <summary>One visual relevance policy; no logical resident state depends on camera visibility.</summary>
public static class WorldMeshRelevance
{
    public readonly struct Demand
    {
        public readonly bool Visible, Prepare;
        public readonly int Lod;
        public readonly float Priority;
        public Demand(bool visible,bool prepare,int lod,float priority)
        {Visible=visible;Prepare=prepare;Lod=lod;Priority=priority;}
    }
    public static Demand Evaluate(Camera view,Vector3 location,Vector3 player,Vector3 predictedEye,float radius)
    {
        Vector3 point=location+Vector3.up;
        float d=Vector3.Distance(view.transform.position,point);
        float nearby=Vector3.Distance(player,location);
        if(nearby>=radius*.67f&&nearby>=23&&d>radius&&(predictedEye-point).sqrMagnitude>(radius+34)*(radius+34))
            return new Demand(false,false,1,200+Mathf.Min(d,nearby));
        var vp=view.WorldToViewportPoint(point);
        float pixels=view.orthographic?view.pixelHeight*1.8f/Mathf.Max(.1f,view.orthographicSize*2):
            view.pixelHeight*1.8f/(2*Mathf.Max(1,d)*Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f));
        bool inView=vp.z>0&&vp.x>=-.12f&&vp.x<=1.12f&&vp.y>=-.15f&&vp.y<=1.15f;
        bool expanded=vp.z>0&&vp.x>=-.65f&&vp.x<=1.65f&&vp.y>=-.60f&&vp.y<=1.60f;
        // A near reserve handles quick camera turns. Outer band opens only where a future view is plausible.
        bool visible=nearby<23||(inView&&d<=radius&&pixels>=12);
        bool prepare=visible||nearby<radius*.67f||
            (expanded&&(predictedEye-point).sqrMagnitude<=(radius+34)*(radius+34));
        int lod=pixels>=65||nearby<20?0:1;
        float priority=(visible?0:200)+Mathf.Min(d,nearby)-(inView?12:0);
        return new Demand(visible,prepare,lod,priority);
    }
    public static PerformanceTier Tier(MobilePerformance performance)
    {
        string name=QualitySettings.names[QualitySettings.GetQualityLevel()];
        var cap=PerformancePolicy.QualityTier(name);
        return performance==null?cap:(PerformanceTier)Mathf.Min((int)cap,(int)performance.Tier);
    }
    public static int VisibleBudget(PerformanceTier t)=>t==PerformanceTier.Low?18:t==PerformanceTier.High?40:30;
    public static int PreparedBudget(PerformanceTier t)=>t==PerformanceTier.Low?6:t==PerformanceTier.High?16:10;
    // These are Terrain renderer settings only. Do not clone TerrainData, repaint, or change tree positions.
    public static void ApplyTreeBudget(Terrain terrain,PerformanceTier tier)
    {
        if(terrain==null)return;
        terrain.treeDistance=tier==PerformanceTier.Low?200:tier==PerformanceTier.High?470:320;
        terrain.treeBillboardDistance=tier==PerformanceTier.Low?35:tier==PerformanceTier.High?85:55;
        terrain.treeMaximumFullLODCount=tier==PerformanceTier.Low?28:tier==PerformanceTier.High?100:54;
        terrain.treeCrossFadeLength=8;
        // Terrain detail rendering has its own distance culling; trees retain the existing budget.
        terrain.detailObjectDistance=tier==PerformanceTier.Low?35:tier==PerformanceTier.High?90:60;
        terrain.heightmapPixelError=tier==PerformanceTier.Low?18:tier==PerformanceTier.High?7:12;
        terrain.basemapDistance=tier==PerformanceTier.Low?90:tier==PerformanceTier.High?220:140;
        terrain.drawInstanced=SystemInfo.supportsInstancing;
    }
}
