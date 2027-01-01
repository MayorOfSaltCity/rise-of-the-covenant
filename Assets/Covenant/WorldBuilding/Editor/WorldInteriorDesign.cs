using System.Collections.Generic;
using UnityEngine;

namespace Covenant.WorldBuilding
{
    /// <summary>Common furniture and unobstructed standing points. Shell and furnishing meshes
    /// remain separate so structural grading never interprets furniture as a foundation.</summary>
    internal sealed class WorldInteriorDesign
    {
        internal readonly WorldShape Furniture=new WorldShape();
        internal readonly List<Vector3> Beds=new List<Vector3>(), Tables=new List<Vector3>(), Work=new List<Vector3>();
        internal BuildingInterior.Use Kind;
        internal Vector3 Door;
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);

        internal static WorldInteriorDesign Residence(float w,float d,float floor,float door)
        {
            var plan=new WorldInteriorDesign{Kind=BuildingInterior.Use.Residence,Door=P(door,floor,d/2+.5f)};
            foreach(int sign in new[]{-1,1})
                plan.Bed(sign*(w/2-.85f),floor,-d/2+1.45f,sign);
            plan.Table(w/2-1.25f,floor,.45f,-1);
            plan.Furniture.Box("ashlar",-w/2+.55f,floor,-.25f,.65f,.55f,1f);
            plan.Furniture.Box("fire",-w/2+.55f,floor+.55f,-.25f,.35f,.22f,.55f);
            plan.Furniture.Box("timber",w/2-.65f,floor,-.95f,.75f,.65f,.75f);
            return plan;
        }

        internal static WorldInteriorDesign Inn(float w,float d,float floor)
        {
            var p=new WorldInteriorDesign{Kind=BuildingInterior.Use.Inn,Door=P(0,floor,d/2+.5f)};
            foreach(float x in new[]{-w/2+.85f,-w/2+2.65f,w/2-2.65f,w/2-.85f})
                p.Bed(x,floor,-d/2+1.4f,x<0?-1:1);
            p.Table(w/2-1.65f,floor,1.9f,-1);
            p.Table(w/2-1.65f,floor,-.7f,-1);
            p.Furniture.Box("timber",-w/2+1.5f,floor,1.4f,.65f,1.05f,3.2f);
            p.Work.Add(P(-w/2+1.5f,floor,3.8f));
            p.Tables.Add(P(-w/2+2.35f,floor,1.4f));
            foreach(float z in new[]{.1f,1.2f,2.3f})
                p.Barrel(-w/2+.55f,floor,z);
            p.Furniture.Box("ashlar",0,floor,-d/2+.55f,1.3f,.55f,.7f);
            p.Furniture.Box("fire",0,floor+.55f,-d/2+.55f,.8f,.25f,.4f);
            p.Work.Add(P(0,floor,-d/2+1.6f)); // kitchen/hearth station distinct from brewing counter
            return p;
        }

        internal static WorldInteriorDesign Warehouse(float w,float d,float floor)
        {
            var p=new WorldInteriorDesign{Kind=BuildingInterior.Use.Warehouse,Door=P(0,floor,d/2+.5f)};
            for(float z=-d/2+1.4f;z<d/2-1.8f;z+=2.1f)
            foreach(int sign in new[]{-1,1})
            {
                p.Furniture.Box("timber",sign*(w/2-1.05f),floor,z,1.35f,1.05f,1.35f);
                p.Work.Add(P(sign*(w/2-2.6f),floor,z));
            }
            p.Tables.Add(P(0,floor,d/2-1.6f));
            return p;
        }

        internal static WorldInteriorDesign Stall(bool forge)
        {
            var p=new WorldInteriorDesign{Kind=forge?BuildingInterior.Use.Workshop:BuildingInterior.Use.Shop,
                Door=P(0,0,forge?3.2f:1.8f)};
            if(forge){p.Work.Add(P(1.1f,0,.6f));p.Work.Add(P(-1.6f,0,-.5f));p.Tables.Add(P(0,0,3.4f));}
            else{p.Work.Add(P(-.85f,0,-.15f));p.Work.Add(P(.85f,0,-.15f));p.Tables.Add(P(0,0,1.9f));}
            return p;
        }

        void Bed(float x,float y,float z,int wall)
        {
            Furniture.Box("darktimber",x,y,z,1.05f,.38f,2f);
            Furniture.Box("cloth_blue",x,y+.38f,z,1f,.18f,1.85f);
            Furniture.Box("cloth_ochre",x,y+.56f,z-.65f,.8f,.10f,.38f);
            Beds.Add(P(x-wall*1.05f,y,z+.35f));
        }
        void Table(float x,float y,float z,int approach)
        {
            Furniture.Box("timber",x,y+.75f,z,1.2f,.14f,1.2f);
            foreach(float dx in new[]{-.45f,.45f})foreach(float dz in new[]{-.45f,.45f})
                Furniture.Box("darktimber",x+dx,y,z+dz,.13f,.75f,.13f);
            Furniture.Box("timber",x,y,z-1.02f,.58f,.42f,.45f);
            Tables.Add(P(x+approach*1.05f,y,z));
        }
        void Barrel(float x,float y,float z)
        {
            Furniture.Prism("timber",x,y,z,.36f,.36f,.85f,10);
            Furniture.Prism("iron",x,y+.15f,z,.38f,.38f,.07f,10);
            Furniture.Prism("iron",x,y+.63f,z,.38f,.38f,.07f,10);
        }
        internal void Bind(BuildingInterior component)=>component.Configure(Kind,Door,Beds.ToArray(),Tables.ToArray(),Work.ToArray());
    }
}
