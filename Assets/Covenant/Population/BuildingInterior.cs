using System;
using UnityEngine;

/// <summary>Reusable local-space interaction points for an enterable building.
/// Physical furniture and walkable floors are authored by the procedural building generator.
/// No animation or extra inventory is implied by an interaction point.</summary>
public sealed class BuildingInterior : MonoBehaviour
{
    public enum Use { Residence, Inn, Shop, Warehouse, Workshop }
    public enum Activity { Sleep, Eat, Work, Customer, Shelter }
    [SerializeField] Use use;
    [SerializeField] Vector3[] beds=Array.Empty<Vector3>();
    [SerializeField] Vector3[] tables=Array.Empty<Vector3>();
    [SerializeField] Vector3[] stations=Array.Empty<Vector3>();
    [SerializeField] Vector3 entrance;
    public Use Kind=>use;
    public int BedCount=>beds.Length;
    public Vector3 Entrance=>transform.TransformPoint(entrance);

    public void Configure(Use kind,Vector3 door,Vector3[] rest,Vector3[] dining,Vector3[] work)
    {use=kind;entrance=door;beds=rest??Array.Empty<Vector3>();tables=dining??Array.Empty<Vector3>();stations=work??Array.Empty<Vector3>();}

    public bool TryPoint(Activity activity,string resident,out Vector3 point,int slot=-1)
    {
        var candidates=activity==Activity.Sleep?beds:
            activity==Activity.Work?stations:
            activity==Activity.Eat||activity==Activity.Customer?tables:
            tables.Length>0?tables:beds.Length>0?beds:stations;
        point=default;
        if(candidates.Length==0)return false;
        uint hash=2166136261;unchecked{foreach(char c in resident??"")hash=(hash^c)*16777619;}
        int index=slot>=0?slot%candidates.Length:(int)(hash%(uint)candidates.Length);
        point=transform.TransformPoint(candidates[index]);
        // Open stalls and forge shelters use the existing terrain rather than a raised floor.
        if(use==Use.Shop||use==Use.Workshop)
            foreach(var terrain in Terrain.activeTerrains)
            {
                var o=terrain.transform.position;var size=terrain.terrainData.size;
                if(point.x>=o.x&&point.x<=o.x+size.x&&point.z>=o.z&&point.z<=o.z+size.z)
                {point.y=terrain.SampleHeight(point)+o.y;break;}
            }
        return true;
    }

    public static BuildingInterior On(Transform building)=>building==null?null:building.GetComponent<BuildingInterior>();
}
