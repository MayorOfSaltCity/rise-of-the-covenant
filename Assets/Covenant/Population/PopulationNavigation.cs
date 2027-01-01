using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>One asynchronous, camera-local navigation mesh. Only authored world colliders
/// contribute; UMA bodies, weather debris and the player never become static obstacles.</summary>
public sealed class PopulationNavigation : MonoBehaviour
{
    const float BuildRadius = 120f, MoveThreshold = 42f;
    readonly List<NavMeshBuildSource> sources = new();
    readonly List<NavMeshBuildMarkup> markups = new();
    Transform world;
    NavMeshData active, pending;
    NavMeshDataInstance instance;
    AsyncOperation operation;
    Vector3 target, builtAt;
    bool hasCentre, disposed, geometryDirty;
    public void RequestGeometryRebuild(){geometryDirty=true;}
    public bool Ready => instance.valid;
    public Transform World => world;
    public int Revision { get; private set; }

    public void Track(Vector3 position)
    {
        if (disposed || operation != null || (hasCentre && !geometryDirty && HorizontalDistance(position,builtAt) < MoveThreshold)) return;
        if (world == null)
        {
            var root = GameObject.Find("Trivium World");
            if (root == null) return;
            world = root.transform;
        }
        if (NavMesh.GetSettingsCount() == 0) return;
        target = new Vector3(position.x, 90, position.z);
        var bounds = new Bounds(target, new Vector3(BuildRadius*2, 240, BuildRadius*2));
        sources.Clear();
        NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
        sources.RemoveAll(s => s.component == null || !s.component.transform.IsChildOf(world));
        if (sources.Count == 0) return;
        var settings = NavMesh.GetSettingsByIndex(0);
        settings.overrideTileSize = true;
        settings.tileSize = 128;
        pending = new NavMeshData(settings.agentTypeID);
        geometryDirty=false;
        operation = NavMeshBuilder.UpdateNavMeshDataAsync(pending, settings, sources, bounds);
        operation.completed += Finished;
    }

    void Finished(AsyncOperation _)
    {
        operation = null;
        if (disposed) { if (pending != null) Destroy(pending); return; }
        if (instance.valid) instance.Remove();
        if (active != null) Destroy(active);
        active = pending; pending = null;
        instance = NavMesh.AddNavMeshData(active);
        builtAt = target; hasCentre = true; Revision++;
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    { a.y = b.y = 0; return Vector3.Distance(a,b); }

    public Vector3 PresentationPosition(Vector3 logical,bool preserveInteriorFloor=false)
    {
        if(preserveInteriorFloor)
        {
            if(Ready&&NavMesh.SamplePosition(logical,out var indoor,.55f,NavMesh.AllAreas)&&
                Mathf.Abs(indoor.position.y-logical.y)<.4f)return indoor.position;
            return logical; // saved/abstract indoor floor, never snap a raised home under the floor
        }
        if(TryMaterialize(logical,out var point))return point;
        // A visual body can exist before a navigation tile has baked. Place it on the
        // existing terrain height rather than withholding every resident.
        foreach(var terrain in Terrain.activeTerrains)
        {
            Vector3 origin=terrain.transform.position,size=terrain.terrainData.size;
            if(logical.x>=origin.x&&logical.x<=origin.x+size.x&&logical.z>=origin.z&&logical.z<=origin.z+size.z)
            {
                float ground=terrain.SampleHeight(logical)+origin.y;
                if(Mathf.Abs(logical.y-ground)>1.2f)logical.y=ground+.05f;
                return logical;
            }
        }
        return logical;
    }
    public bool TryMaterialize(Vector3 logical,out Vector3 point)
    {
        point=default;if(!Ready)return false;
        if(NavMesh.SamplePosition(logical,out var exact,.65f,NavMesh.AllAreas)&&Mathf.Abs(exact.position.y-logical.y)<.45f)
        {point=exact.position;return true;}
        float y=logical.y;
        foreach(var terrain in Terrain.activeTerrains)
        {
            Vector3 o=terrain.transform.position,s=terrain.terrainData.size;
            if(logical.x>=o.x&&logical.x<=o.x+s.x&&logical.z>=o.z&&logical.z<=o.z+s.z)
            {y=terrain.SampleHeight(logical)+o.y;break;}
        }
        var ground=new Vector3(logical.x,y,logical.z);
        if(!NavMesh.SamplePosition(ground,out var hit,4f,NavMesh.AllAreas)||Mathf.Abs(hit.position.y-y)>1.7f)return false;
        point=hit.position;return true;
    }
    // Authored indoor interaction points are already on the intended floor. The
    // exterior downward ray would hit the roof, so use a tight same-floor NavMesh sample.
    public bool TryReachableInterior(Vector3 from,Vector3 desired,out Vector3 destination)
    {
        destination=default;
        if(!Ready||!NavMesh.SamplePosition(from,out var start,1.25f,NavMesh.AllAreas)||
            !NavMesh.SamplePosition(desired,out var end,.65f,NavMesh.AllAreas)||
            Mathf.Abs(desired.y-end.position.y)>.45f)return false;
        var path=new NavMeshPath();
        if(!NavMesh.CalculatePath(start.position,end.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)return false;
        destination=end.position;return true;
    }

    public bool TryReachable(Vector3 from, Vector3 desired, out Vector3 destination)
    {
        destination = default;
        if (!Ready || !NavMesh.SamplePosition(from,out var start,1.8f,NavMesh.AllAreas)) return false;
        if (!Physics.Raycast(desired + Vector3.up*8, Vector3.down,out var floor, 35,~0,QueryTriggerInteraction.Ignore)
            || !floor.collider.transform.IsChildOf(world) || floor.point.y < 18.4f || floor.normal.y < .75f) return false;
        if (!NavMesh.SamplePosition(floor.point, out var end, 1.5f, NavMesh.AllAreas) || Mathf.Abs(end.position.y-floor.point.y) > .7f) return false;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(start.position,end.position,NavMesh.AllAreas,path) || path.status != NavMeshPathStatus.PathComplete) return false;
        destination = end.position; return true;
    }

    void OnDestroy()
    {
        disposed = true;
        if (instance.valid) instance.Remove();
        if (active != null) Destroy(active);
        if (operation == null && pending != null) Destroy(pending);
        // A running build owns its data until Finished; the completion handler disposes it.
    }
}
