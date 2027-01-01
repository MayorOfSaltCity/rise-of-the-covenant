using System;
using System.Collections.Generic;
using System.Linq;
using Covenant.Characters.Actions;
using Covenant.Combat;
using Covenant.Inventory;
using UnityEngine;

/// <summary>Persistent farm animals and local predators. Visual blocks are projections of the ledger.</summary>
public sealed class WildlifeSimulation : IDisposable
{
    public enum Species { Cow, Sheep, Chicken, Wolf }

    [Serializable] public sealed class Animal
    {
        public string Id, Town;
        public Species Kind;
        public Vector3 Position;
        public float Health;
        public int Meat;
        public long NextHunt;
    }

    [Serializable] public sealed class FarmState
    {
        public string Town;
        public long LastHarvestDay = -1;
        public long LastBirthDay = -1;
    }

    [Serializable] public sealed class Snapshot
    {
        public Animal[] Animals;
        public FarmState[] Farms;
        public long NextId, Step = -1;
    }

    sealed class View
    {
        public GameObject Root;
        public Combatant Combat;
        public Transform Geometry;
        public BoxCollider Collider;
    }

    const int StepSeconds = 300;
    const float ViewRadius = 100;
    readonly Transform parent;
    readonly Transform world;
    readonly Dictionary<string, Transform> farms;
    readonly Dictionary<string, Animal> animals = new(StringComparer.Ordinal);
    readonly Dictionary<string, FarmState> farmStates = new(StringComparer.Ordinal);
    readonly Dictionary<string, View> views = new(StringComparer.Ordinal);
    long nextId, step = -1;

    public WildlifeSimulation(Transform parent, Transform world, IDictionary<string, Transform> farms)
    {
        this.parent = parent;
        this.world = world;
        this.farms = new Dictionary<string, Transform>(farms, StringComparer.Ordinal);
    }

    static float MaxHealth(Species kind) => kind switch
    {
        Species.Cow => 100, Species.Sheep => 45, Species.Chicken => 15, _ => 65
    };
    static int MeatYield(Species kind) => kind switch
    {
        Species.Cow => 16, Species.Sheep => 6, Species.Chicken => 2, _ => 0
    };
    static int Capacity(Species kind) => kind switch
    {
        Species.Cow => 4, Species.Sheep => 6, Species.Chicken => 8, _ => 1
    };

    static float Distance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0;
        return Vector3.Distance(a, b);
    }

    // A stable hash keeps the initial herd and wandering reproducible without changing Unity's random state.
    static uint Hash(string id, long salt)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (char c in id) hash = (hash ^ c) * 16777619;
            return (hash ^ (uint)salt) * 16777619;
        }
    }

    bool TryGround(Vector3 candidate, out Vector3 point)
    {
        point = default;
        foreach (var terrain in Terrain.activeTerrains)
        {
            var o = terrain.transform.position;
            var size = terrain.terrainData.size;
            if (candidate.x < o.x || candidate.x > o.x + size.x ||
                candidate.z < o.z || candidate.z > o.z + size.z) continue;
            float h = terrain.SampleHeight(candidate) + o.y;
            if (h < 18.4f) return false;
            var normal = terrain.terrainData.GetInterpolatedNormal((candidate.x-o.x)/size.x, (candidate.z-o.z)/size.z);
            if (normal.y < .8f) return false;
            point = new Vector3(candidate.x, h + .04f, candidate.z);
            // Avoid authored obstacles and buildings; animal views are not world geometry.
            foreach (var hit in Physics.OverlapSphere(point + Vector3.up*.6f, .65f, ~0, QueryTriggerInteraction.Ignore))
                if (world != null && hit.transform.IsChildOf(world) && !(hit is TerrainCollider)) return false;
            return true;
        }
        return false;
    }

    bool Spawn(string town, Species kind)
    {
        string id = "animal:" + (nextId + 1);
        var centre = farms[town].position;
        for (int i = 0; i < 32; i++)
        {
            float angle = (Hash(id, i) % 360) * Mathf.Deg2Rad;
            float radius = kind == Species.Wolf ? 45 + i%22 : 9 + i%22;
            var candidate = centre + new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius;
            if (!TryGround(candidate, out var point) || animals.Values.Any(a => a.Health > 0 && Distance(a.Position,point)<1.5f)) continue;
            nextId++;
            animals.Add(id,new Animal { Id=id, Town=town, Kind=kind, Position=point, Health=MaxHealth(kind),
                NextHunt=step<0?0:step+576 });
            return true;
        }
        return false;
    }

    public void Reset()
    {
        Dispose();
        animals.Clear();
        farmStates.Clear();
        nextId=0;
        step=-1;
        foreach (string town in farms.Keys.OrderBy(x=>x,StringComparer.Ordinal))
        {
            farmStates.Add(town,new FarmState { Town=town });
            foreach (Species kind in Enum.GetValues(typeof(Species)))
                for (int n=0;n<Capacity(kind);n++) Spawn(town,kind);
        }
    }

    IEnumerable<Animal> Living(string town,Species kind) =>
        animals.Values.Where(a=>a.Town==town&&a.Kind==kind&&a.Health>0);

    void Kill(Animal animal, bool eaten)
    {
        animal.Health=0;
        animal.Meat=eaten?0:MeatYield(animal.Kind);
    }

    void Move(Animal animal, Vector3 target, float range, float speed)
    {
        if (Distance(animal.Position,target)<.2f) return;
        var direction=target-animal.Position;direction.y=0;
        var candidate=animal.Position+direction.normalized*Mathf.Min(speed,direction.magnitude);
        if (Distance(candidate,farms[animal.Town].position)>range || !TryGround(candidate,out var point)) return;
        // Check several points along a logical movement segment, not only its endpoint.
        for(int i=1;i<4;i++) if(!TryGround(Vector3.Lerp(animal.Position,point,i*.25f),out _))return;
        animal.Position=point;
    }

    void SimulateStep(long now)
    {
        foreach (var animal in animals.Values.Where(a=>a.Health>0).OrderBy(a=>a.Id,StringComparer.Ordinal).ToArray())
        {
            if(animal.Health<=0)continue;
            var centre=farms[animal.Town].position;
            if(animal.Kind==Species.Wolf && now>=animal.NextHunt)
            {
                var prey=animals.Values.Where(a=>a.Town==animal.Town&&a.Kind!=Species.Wolf&&a.Health>0)
                    .OrderBy(a=>Distance(a.Position,animal.Position)).ThenBy(a=>a.Id,StringComparer.Ordinal).FirstOrDefault();
                if(prey!=null)
                {
                    Move(animal,prey.Position,85,8);
                    if(Distance(animal.Position,prey.Position)<=2.2f)
                    {
                        prey.Health=Mathf.Max(0,prey.Health-20);
                        if(prey.Health<=0){Kill(prey,true);animal.NextHunt=now+576;} // two simulated days
                    }
                    continue;
                }
            }
            if(animal.Kind!=Species.Wolf)
            {
                var threat=Living(animal.Town,Species.Wolf).FirstOrDefault(w=>now>=w.NextHunt&&Distance(w.Position,animal.Position)<9);
                if(threat!=null)
                {
                    var away=animal.Position-threat.Position;away.y=0;
                    if(away.sqrMagnitude>.01f)Move(animal,animal.Position+away.normalized*8,35,5);
                    continue;
                }
            }
            float angle=(Hash(animal.Id,now)%360)*Mathf.Deg2Rad;
            float radius=animal.Kind==Species.Wolf?55:22;
            var goal=centre+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius;
            Move(animal,goal,animal.Kind==Species.Wolf?85:35,animal.Kind==Species.Wolf?3:1.5f);
        }

        long day=now/288;
        foreach(var farm in farmStates.Values)
        {
            if(farm.LastBirthDay<0){farm.LastBirthDay=day;continue;}
            if(day-farm.LastBirthDay<3)continue;
            farm.LastBirthDay=day;
            // A genuine new animal requires two survivors. No replacement of a dead individual.
            foreach(var kind in new[]{Species.Cow,Species.Sheep,Species.Chicken})
            {
                int count=Living(farm.Town,kind).Count();
                if(count>=2&&count<Capacity(kind))Spawn(farm.Town,kind);
            }
        }
    }

    public void Advance(double worldSeconds)
    {
        if(worldSeconds<0||double.IsNaN(worldSeconds)||double.IsInfinity(worldSeconds))return;
        long target=(long)(worldSeconds/StepSeconds);
        if(step<0)
        {
            step=target;
            foreach(var animal in animals.Values.Where(a=>a.Kind==Species.Wolf))animal.NextHunt=step+576;
            return;
        }
        // Never simulate offline time or repeat an already completed step.
        // A large clock jump is not permission to simulate hours of unattended catch-up.
        if(target-step>288){step=target;return;}
        while(step<target)SimulateStep(++step);
    }

    public bool CanHarvest(string town,long day) =>
        farmStates.TryGetValue(town,out var farm)&&farm.LastHarvestDay<day&&
        animals.Values.Any(a=>a.Town==town&&a.Health>0&&a.Kind!=Species.Wolf);

    public int Harvest(string town,long day,int shortage,Func<int,bool> storeFood)
    {
        if(!CanHarvest(town,day))return 0;
        var farm=farmStates[town];
        int food=Living(town,Species.Cow).Count()*2+Living(town,Species.Chicken).Count(); // milk and eggs
        if(food>0&&!storeFood(food))return 0;
        farm.LastHarvestDay=day;
        // A food shortage may justify selling a sheep, but retain at least two breeding adults.
        var sheep=Living(town,Species.Sheep).OrderBy(a=>a.Id,StringComparer.Ordinal).ToArray();
        if(shortage>food&&sheep.Length>2&&storeFood(MeatYield(Species.Sheep)))
        {
            Kill(sheep[0],true);food+=MeatYield(Species.Sheep);
        }
        return food;
    }

    static void Block(Transform root,string name,Vector3 position,Vector3 size)
    {
        var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name=name;part.transform.SetParent(root,false);
        part.transform.localPosition=position;part.transform.localScale=size;
        part.GetComponent<Collider>().enabled=false;
        var properties=new MaterialPropertyBlock();
        var grey=new Color(.48f,.48f,.48f,1);
        properties.SetColor("_BaseColor",grey);properties.SetColor("_Color",grey);
        part.GetComponent<Renderer>().SetPropertyBlock(properties);
        // No animation, mesh or external material asset lookup.
    }

    View BuildView(Animal animal)
    {
        var root=new GameObject(animal.Kind+" "+animal.Id);
        // Keep runtime animal colliders out of the authored world/NavMesh source hierarchy.
        if(parent!=null&&(world==null||!parent.IsChildOf(world)))root.transform.SetParent(parent,false);
        root.transform.position=animal.Position;
        var geometry=new GameObject("Grey block geometry").transform;
        geometry.SetParent(root.transform,false);
        bool chicken=animal.Kind==Species.Chicken;
        float s=animal.Kind==Species.Cow ? 1.35f : animal.Kind==Species.Sheep ? .85f : animal.Kind==Species.Wolf ? .75f : .42f;
        float bodyY=chicken ? .65f : .83f;
        Block(geometry,"Body",new Vector3(0,bodyY,0)*s,new Vector3(animal.Kind==Species.Wolf ? .44f : .66f,.65f,chicken ? .75f : 1.25f)*s);
        Block(geometry,"Head",new Vector3(0,bodyY+.18f,.67f)*s,new Vector3(.42f,.48f,.43f)*s);
        Block(geometry,chicken?"Beak":"Muzzle",new Vector3(0,bodyY+.1f,.95f)*s,new Vector3(.23f,.22f,animal.Kind==Species.Wolf ? .52f : .24f)*s);
        foreach(float x in new[]{-.25f,.25f})
        {
            Block(geometry,"Front leg",new Vector3(x,.25f,.42f)*s,new Vector3(.16f,.5f,.16f)*s);
            if(!chicken)Block(geometry,"Rear leg",new Vector3(x,.25f,-.42f)*s,new Vector3(.16f,.5f,.16f)*s);
            if(!chicken)Block(geometry,"Ear",new Vector3(x,bodyY+.48f,.67f)*s,new Vector3(.13f,.25f,.17f)*s);
        }
        Block(geometry,"Tail",new Vector3(0,bodyY+.17f,-.77f)*s,new Vector3(.16f,.18f,.55f)*s);
        if(animal.Kind==Species.Cow)foreach(float x in new[]{-.28f,.28f})
            Block(geometry,"Horn",new Vector3(x,bodyY+.55f,.68f)*s,new Vector3(.12f,.27f,.12f)*s);
        if(animal.Kind==Species.Sheep)Block(geometry,"Wool",new Vector3(0,bodyY+.12f,0)*s,new Vector3(.9f,.75f,1.35f)*s);
        if(chicken)Block(geometry,"Comb",new Vector3(0,bodyY+.5f,.67f)*s,new Vector3(.13f,.23f,.25f)*s);
        var collider=root.AddComponent<BoxCollider>();
        collider.center=new Vector3(0,Mathf.Max(.42f,.75f*s),0);
        collider.size=new Vector3(Mathf.Max(.35f,.8f*s),Mathf.Max(.85f,1.5f*s),1.8f*s);
        var actions=root.AddComponent<CharacterActions>();
        var combat=root.AddComponent<Combatant>();combat.ConfigurePopulation(actions,CombatRank.Creep,"Wildlife");
        combat.DamageReceived+=(attacker,victim,damage,defeated)=>
        {
            animal.Health=victim.Health;
            if(defeated)Kill(animal,false);
        };
        var view=new View{Root=root,Combat=combat,Geometry=geometry,Collider=collider};
        ApplyState(animal,view);
        return view;
    }

    static void ApplyState(Animal animal,View view)
    {
        if(!Mathf.Approximately(view.Combat.Health,animal.Health))
            view.Combat.Actions.Condition.Restore(animal.Health,100,0,0,0);
        view.Combat.Actions.enabled=animal.Health>0;
        if(animal.Health<=0&&view.Combat.Outcome==CombatOutcome.Active)view.Combat.RestoreOutcome(CombatOutcome.Defeated,0);
        view.Geometry.localRotation=animal.Health>0?Quaternion.identity:Quaternion.Euler(0,0,90);
        view.Collider.enabled=animal.Health>0;
    }

    public void Present(Vector3 observer)
    {
        foreach(var animal in animals.Values)
        {
            bool visible=(animal.Health>0||animal.Meat>0)&&Distance(observer,animal.Position)<=ViewRadius;
            if(!visible)
            {
                if(views.Remove(animal.Id,out var old)){old.Root.SetActive(false);UnityEngine.Object.Destroy(old.Root);}
                continue;
            }
            if(!views.TryGetValue(animal.Id,out var view))views.Add(animal.Id,view=BuildView(animal));
            var direction=animal.Position-view.Root.transform.position;
            var flat=direction;flat.y=0;
            if(flat.sqrMagnitude>.01f&&animal.Health>0)view.Root.transform.rotation=Quaternion.LookRotation(flat);
            // Presentation may glide between logical positions, but combat uses the visible body.
            view.Root.transform.position=Vector3.MoveTowards(view.Root.transform.position,animal.Position,3f);
            ApplyState(animal,view);
        }
    }

    bool WithinReach(Transform player,View view,float range)
    {
        if(Vector3.Distance(player.position,view.Root.transform.position)>range)return false;
        var from=player.position+Vector3.up;
        var to=view.Root.transform.position+Vector3.up*.5f;
        foreach(var hit in Physics.RaycastAll(from,(to-from).normalized,Vector3.Distance(from,to),~0,QueryTriggerInteraction.Ignore))
            if(!hit.transform.IsChildOf(player)&&!hit.transform.IsChildOf(view.Root.transform))return false;
        return true;
    }

    public Combatant NearbyTarget(Transform player,float range) => views.Values
        .Where(v=>v.Combat.Active&&WithinReach(player,v,range))
        .OrderBy(v=>Vector3.Distance(player.position,v.Root.transform.position)).Select(v=>v.Combat).FirstOrDefault();

    public bool HasCarcass(Transform player) => animals.Values.Any(a=>a.Health<=0&&a.Meat>0&&
        views.TryGetValue(a.Id,out var view)&&WithinReach(player,view,2.5f));

    public int CollectMeat(Transform player,InventoryModel inventory)
    {
        if(inventory==null)return 0;
        var carcass=animals.Values.Where(a=>a.Health<=0&&a.Meat>0&&views.TryGetValue(a.Id,out var v)&&WithinReach(player,v,2.5f))
            .OrderBy(a=>Vector3.Distance(player.position,views[a.Id].Root.transform.position)).FirstOrDefault();
        if(carcass==null)return 0;
        int collected=0;
        while(carcass.Meat>0&&inventory.Add("industry.Food",1)){carcass.Meat--;collected++;}
        return collected;
    }

    public string Report(string town) => string.Join(", ",Enum.GetValues(typeof(Species)).Cast<Species>().Select(k=>k+"="+Living(town,k).Count()));

    public Snapshot Capture()=>new Snapshot { NextId=nextId,Step=step,Animals=animals.Values.ToArray(),Farms=farmStates.Values.ToArray() };
    public void Validate(Snapshot saved)
    {
        if(saved==null)return;
        if(saved.Animals==null||saved.Farms==null||saved.NextId<0||saved.Step< -1||saved.Farms.Length!=farms.Count)
            throw new ArgumentException("Invalid wildlife state");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var a in saved.Animals)
            if(a==null||string.IsNullOrEmpty(a.Id)||!a.Id.StartsWith("animal:",StringComparison.Ordinal)||!long.TryParse(a.Id.Substring(7),out var id)||id<=0||id>saved.NextId||!ids.Add(a.Id)||a.Town==null||!farms.ContainsKey(a.Town)||
                !Enum.IsDefined(typeof(Species),a.Kind)||float.IsNaN(a.Health)||a.Health<0||a.Health>MaxHealth(a.Kind)||a.Meat<0||a.Meat>MeatYield(a.Kind)||(a.Health>0&&a.Meat!=0)||a.NextHunt<0||
                float.IsNaN(a.Position.x)||float.IsNaN(a.Position.y)||float.IsNaN(a.Position.z)||float.IsInfinity(a.Position.x)||float.IsInfinity(a.Position.y)||float.IsInfinity(a.Position.z)||
                Distance(a.Position,farms[a.Town].position)>90)throw new ArgumentException("Invalid animal");
        ids.Clear();
        foreach(var f in saved.Farms)
            if(f==null||f.Town==null||!farms.ContainsKey(f.Town)||!ids.Add(f.Town)||f.LastHarvestDay< -1||f.LastBirthDay< -1)
                throw new ArgumentException("Invalid farm state");
    }

    public void Restore(Snapshot saved)
    {
        Validate(saved);
        if(saved==null){Reset();return;} // one-time legacy world initialization
        Dispose();animals.Clear();farmStates.Clear();
        nextId=saved.NextId;step=saved.Step;
        foreach(var animal in saved.Animals)animals.Add(animal.Id,animal);
        foreach(var farm in saved.Farms)farmStates.Add(farm.Town,farm);
    }

    public void Dispose()
    {
        foreach(var view in views.Values){view.Root.SetActive(false);UnityEngine.Object.Destroy(view.Root);}
        views.Clear();
    }
}
