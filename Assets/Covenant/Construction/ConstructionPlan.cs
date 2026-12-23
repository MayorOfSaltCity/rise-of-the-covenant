using System;
using System.Collections.Generic;
using UnityEngine;

namespace Covenant.Construction
{
    public enum PartKind { Foundation, Floor, Wall, DoorWall, WindowWall, Gable, Rafter, Roof, Shutters }
    public enum BuildingStyle { Ember, River, Strait, Highland, Free }
    [Serializable] public struct Supplies
    {
        public int Stone, Timber, Cover;
        public Supplies(int stone,int timber,int cover){Stone=stone;Timber=timber;Cover=cover;}
        public bool Valid=>Stone>=0&&Timber>=0&&Cover>=0;
        public bool Covers(Supplies cost)=>Valid&&cost.Valid&&Stone>=cost.Stone&&Timber>=cost.Timber&&Cover>=cost.Cover;
        public Supplies Spend(Supplies cost)
        {
            if(!Covers(cost))throw new InvalidOperationException("Insufficient construction supplies");
            return new Supplies(Stone-cost.Stone,Timber-cost.Timber,Cover-cost.Cover);
        }
    }
    public sealed class Module
    {
        public readonly PartKind Kind;
        public readonly Vector3 Position;
        public readonly float Yaw;
        public readonly Supplies Cost;
        public readonly int Hours;
        public Module(PartKind kind,Vector3 position,float yaw,Supplies cost,int hours)
        {Kind=kind;Position=position;Yaw=yaw;Cost=cost;Hours=hours;}
    }

    /// <summary>Native 2.4 metre bays, with an open entrance and structural build ordering.
    /// Geometry is original. Plans are data; modules can be reused in other assemblies.</summary>
    public static class ConstructionPlan
    {
        public const string Workshop="workshop-v1";
        public const int WorkshopModuleCount=16;
        public const float Bay=2.4f, WallHeight=2.7f, FloorY=.45f;
        public const float HalfFootprint=2.4f, PlotHalfExtent=4.65f;
        public static Module[] Modules(string id)
        {
            if(id!=Workshop)throw new ArgumentException("Unknown construction plan");
            var m=new List<Module>();
            void Add(PartKind k,float x,float y,float z,float yaw,Supplies cost,int hours)
                =>m.Add(new Module(k,new Vector3(x,y,z),yaw,cost,hours));
            Add(PartKind.Foundation,0,0,0,0,new Supplies(20,0,0),6);
            Add(PartKind.Floor,0,FloorY,0,0,new Supplies(0,8,0),4);
            // Wall panels face the outside along their local -Z. Door is an opening, not a painted rectangle.
            for(int face=0;face<4;face++)
            for(int bay=0;bay<2;bay++)
            {
                float yaw=face*90f;
                var p=Quaternion.Euler(0,yaw,0)*new Vector3((bay-.5f)*Bay,FloorY,-HalfFootprint);
                var kind=face==0&&bay==0?PartKind.DoorWall:face==2||bay==1?PartKind.WindowWall:PartKind.Wall;
                Add(kind,p.x,p.y,p.z,yaw,new Supplies(3,3,0),3);
            }
            Add(PartKind.Gable,0,FloorY+WallHeight,-HalfFootprint,0,new Supplies(1,3,0),3);
            Add(PartKind.Gable,0,FloorY+WallHeight,HalfFootprint,180,new Supplies(1,3,0),3);
            Add(PartKind.Rafter,0,FloorY+WallHeight,0,0,new Supplies(0,6,0),4);
            Add(PartKind.Roof,0,FloorY+WallHeight,0,0,new Supplies(0,2,12),5);
            Add(PartKind.Roof,0,FloorY+WallHeight,0,180,new Supplies(0,2,12),5);
            Add(PartKind.Shutters,0,FloorY,0,0,new Supplies(0,4,0),3);
            return m.ToArray();
        }
        public static Supplies Total(string id)
        {
            var total=new Supplies();
            foreach(var m in Modules(id)){total.Stone+=m.Cost.Stone;total.Timber+=m.Cost.Timber;total.Cover+=m.Cost.Cover;}
            return total;
        }
    }

    [Serializable] public sealed class ConstructionProgress
    {
        public int Completed, Labor;
        // Materials are consumed once, when a module starts, never once per worker or reload.
        public int Contribute(Module[] modules,ref Supplies stock,int hours)
        {
            if(hours<0)throw new ArgumentOutOfRangeException(nameof(hours));
            Validate(modules,stock);
            int built=0;
            while(hours>0&&Completed<modules.Length)
            {
                var part=modules[Completed];
                if(Labor==0){if(!stock.Covers(part.Cost))break;stock=stock.Spend(part.Cost);}
                int used=Math.Min(hours,part.Hours-Labor);
                Labor+=used;hours-=used;
                if(Labor==part.Hours){Completed++;Labor=0;built++;}
            }
            return built;
        }
        public void Validate(Module[] modules,Supplies stock)
        {
            if(!stock.Valid||Completed<0||Completed>modules.Length||Labor<0||
                (Completed==modules.Length?Labor!=0:Labor>=modules[Completed].Hours))
                throw new ArgumentException("Invalid construction progress");
        }
    }
}
