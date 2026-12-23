using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Covenant.Construction
{
    /// <summary>Original native-scale geometry, grouped into material meshes per module.
    /// The visible joints are geometry, not decals. Walkable openings use separate colliders.</summary>
    public static class ModularGeometry
    {
        public const int Stone=0, Timber=1, Infill=2, RoofCover=3, Metal=4;
        const float h=ConstructionPlan.WallHeight, b=ConstructionPlan.Bay;
        const float ridge=1.45f, run=2.68f;
        sealed class Surface
        {
            public readonly List<Vector3> V=new();
            public readonly List<Vector2> U=new();
            public readonly List<int> T=new();
            public void Quad(Vector3 c,Vector3 u,Vector3 v)
            {
                int i=V.Count;
                V.Add(c-u-v);V.Add(c+u-v);V.Add(c+u+v);V.Add(c-u+v);
                U.Add(new Vector2(0,0));U.Add(new Vector2(u.magnitude*2,0));
                U.Add(new Vector2(u.magnitude*2,v.magnitude*2));U.Add(new Vector2(0,v.magnitude*2));
                T.Add(i);T.Add(i+1);T.Add(i+2);T.Add(i);T.Add(i+2);T.Add(i+3);
            }
        }
        sealed class Builder
        {
            readonly Transform root;
            readonly Surface[] surfaces={new(),new(),new(),new(),new()};
            public Builder(Transform root){this.root=root;}
            public void Box(int mat,Vector3 centre,Vector3 size,Quaternion rotation)
            {
                var s=surfaces[mat];var x=rotation*Vector3.right*size.x*.5f;
                var y=rotation*Vector3.up*size.y*.5f;var z=rotation*Vector3.forward*size.z*.5f;
                s.Quad(centre+x,-z,y);s.Quad(centre-x,z,y);
                s.Quad(centre+y,x,-z);s.Quad(centre-y,x,z);
                s.Quad(centre+z,x,y);s.Quad(centre-z,-x,y);
            }
            public void Box(int material,float x,float y,float z,float w,float height,float d)
                =>Box(material,new Vector3(x,y,z),new Vector3(w,height,d),Quaternion.identity);
            public void Beam(int mat,Vector3 a,Vector3 end,float cross,float depth)
            {
                var delta=end-a;
                Box(mat,(a+end)*.5f,new Vector3(cross,delta.magnitude,depth),Quaternion.FromToRotation(Vector3.up,delta.normalized));
            }
            public void Collider(Vector3 centre,Vector3 size,Quaternion rotation)
            {
                var obstacle=new GameObject("Structural collision");
                obstacle.transform.SetParent(root,false);obstacle.transform.localPosition=centre;obstacle.transform.localRotation=rotation;
                obstacle.AddComponent<BoxCollider>().size=size;
            }
            public void Collider(float x,float y,float z,float w,float height,float d)
                =>Collider(new Vector3(x,y,z),new Vector3(w,height,d),Quaternion.identity);
            public void Finish(Material[] palette)
            {
                for(int i=0;i<surfaces.Length;i++)
                {
                    var s=surfaces[i];if(s.V.Count==0)continue;
                    var child=new GameObject("Surface "+i);child.transform.SetParent(root,false);
                    var mesh=new Mesh{name=root.name+" surface "+i,indexFormat=IndexFormat.UInt32};
                    mesh.SetVertices(s.V);mesh.SetUVs(0,s.U);mesh.SetTriangles(s.T,0);
                    mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
                    child.AddComponent<RuntimeConstructionMesh>().Owned=mesh;
                    child.AddComponent<MeshFilter>().sharedMesh=mesh;
                    child.AddComponent<MeshRenderer>().sharedMaterial=palette[i];
                }
            }
        }

        public static GameObject Place(Transform parent,Module module,BuildingStyle style,Material[] palette)
        {
            if(parent==null||module==null||palette==null||palette.Length!=5)throw new ArgumentException("Incomplete module");
            var go=new GameObject(module.Kind.ToString());
            go.transform.SetParent(parent,false);go.transform.localPosition=module.Position;
            go.transform.localRotation=Quaternion.Euler(0,module.Yaw,0);
            var g=new Builder(go.transform);
            switch(module.Kind)
            {
                case PartKind.Foundation: Foundation(g);break;
                case PartKind.Floor: Floor(g);break;
                case PartKind.Wall:case PartKind.DoorWall:case PartKind.WindowWall: Wall(g,module.Kind,style);break;
                case PartKind.Gable:Gable(g,style);break;
                case PartKind.Rafter:Rafters(g);break;
                case PartKind.Roof:Roof(g,style);break;
                case PartKind.Shutters:Shutters(g);break;
                default:throw new ArgumentException("Unknown module");
            }
            g.Finish(palette);
            return go;
        }

        public static GameObject MarkWorksite(Transform parent,Material[] palette,Supplies stock)
        {
            var site=new GameObject("Temporary construction stakes and supplies");
            site.transform.SetParent(parent,false);var g=new Builder(site.transform);
            // Survey stakes, stored timber and cut stone sit outside the structure, not in its doorway.
            foreach(float x in new[]{-2.8f,2.8f})foreach(float z in new[]{-2.8f,2.8f})
                g.Box(Timber,x,.32f,z,.09f,.64f,.09f);
            for(int i=0;i<Mathf.Min(5,(stock.Timber+7)/8);i++)
                g.Box(Timber,-1.15f,.09f+i*.13f,3.25f,1.75f,.11f,.27f);
            for(int i=0;i<Mathf.Min(6,(stock.Stone+7)/8);i++)
                g.Box(Stone,.7f+(i%3)*.34f,.13f+(i/3)*.27f,3.35f,.32f,.25f,.30f);
            for(int i=0;i<Mathf.Min(5,(stock.Cover+5)/6);i++)
                g.Box(RoofCover,1.9f,.04f+i*.08f,3.3f,.46f,.065f,.39f);
            g.Finish(palette);return site;
        }

        static void Foundation(Builder g)
        {
            // Running bond, recessed mortar seams, slightly overhanging coping and actual entry steps.
            for(int side=0;side<4;side++)
            for(int row=0;row<4;row++)
            {
                var q=Quaternion.Euler(0,side*90,0);
                for(int i=0;i<10;i++)
                {
                    float x=-2.4f+(i+.5f)*.48f;
                    float offset=(row%2==0?-.018f:.018f);
                    g.Box(Stone,q*new Vector3(x+offset,-.19f+(row+.5f)*.16f,-2.32f),
                        new Vector3(.445f,.145f,.24f+(i%3)*.02f),q);
                }
            }
            g.Box(Stone,0,-.06f,0,4.64f,.49f,4.64f);
            g.Collider(0,-.06f,0,4.7f,.52f,4.7f);
            for(int i=0;i<2;i++)
            {
                float z=-3.12f+i*.34f, height=.15f*(i+1);
                g.Box(Stone,-1.2f,height*.5f,z,1.46f,height,.38f);
                g.Collider(-1.2f,height*.5f,z,1.46f,height,.38f);
            }
        }
        static void Floor(Builder g)
        {
            for(int i=0;i<20;i++)
                g.Box(Timber,-2.28f+i*.24f,0,0,.232f,.10f,4.72f);
            g.Collider(0,0,0,4.8f,.10f,4.8f);
        }
        static void Wall(Builder g,PartKind kind,BuildingStyle style)
        {
            bool door=kind==PartKind.DoorWall,window=kind==PartKind.WindowWall;
            bool masonry=style==BuildingStyle.Ember||style==BuildingStyle.Highland;
            float opening=door?1.12f:window?.94f:0;
            float sill=door?0:window?.96f:h, lintel=door?2.17f:window?1.98f:h;
            if(opening==0) Panel(g,-b/2,b/2,0,h,masonry);
            else
            {
                Panel(g,-b/2,-opening/2,0,h,masonry);
                Panel(g,opening/2,b/2,0,h,masonry);
                if(sill>0)Panel(g,-opening/2,opening/2,0,sill,masonry);
                Panel(g,-opening/2,opening/2,lintel,h,masonry);
                g.Box(Timber,-opening/2-.045f,(lintel+sill)*.5f,-.02f,.13f,lintel-sill,.28f);
                g.Box(Timber,opening/2+.045f,(lintel+sill)*.5f,-.02f,.13f,lintel-sill,.28f);
                g.Box(Timber,0,lintel+.035f,-.025f,opening+.25f,.16f,.30f);
                if(window){g.Box(Timber,0,sill,-.12f,opening+.24f,.10f,.42f);g.Box(Timber,0,(sill+lintel)*.5f,0,.055f,lintel-sill,.07f);}
            }
            // Frame, sill rails, upper plates and braces make the structure read as built.
            for(int side=-1;side<=1;side+=2)
                g.Box(Timber,side*(b/2-.08f),h*.5f,0,.16f,h,.30f);
            g.Box(Timber,0,h-.09f,0,b,.18f,.30f);
            if(!door)g.Box(Timber,0,.12f,0,b,.18f,.28f);
            if(!masonry)
            {
                if(opening==0)
                {
                    g.Beam(Timber,new Vector3(-1.06f,.28f,-.16f),new Vector3(0,1.45f,-.16f),.14f,.09f);
                    g.Beam(Timber,new Vector3(1.06f,.28f,-.16f),new Vector3(0,1.45f,-.16f),.14f,.09f);
                }
                else for(int side=-1;side<=1;side+=2)
                    g.Beam(Timber,new Vector3(side*1.08f,.28f,-.16f),new Vector3(side*(opening/2+.10f),.92f,-.16f),.11f,.08f);
            }
        }
        static void Panel(Builder g,float left,float right,float bottom,float top,bool masonry)
        {
            float width=right-left,height=top-bottom;if(width<=.01f||height<=.01f)return;
            g.Box(masonry?Stone:Infill,(left+right)*.5f,(top+bottom)*.5f,0,width,height,.19f);
            g.Collider((left+right)*.5f,(top+bottom)*.5f,0,width,height,.23f);
            if(!masonry)return;
            int rows=Mathf.Max(1,Mathf.RoundToInt(height/.29f));
            for(int row=0;row<rows;row++)
            {
                int columns=Mathf.Max(1,Mathf.CeilToInt(width/.48f)+(row%2));
                float cw=width/columns,rh=height/rows;
                for(int i=0;i<columns;i++)
                    g.Box(Stone,left+(i+.5f)*cw,bottom+(row+.5f)*rh,-.107f,
                        Mathf.Max(.02f,cw-.023f),Mathf.Max(.02f,rh-.021f),.065f+(i%3)*.008f);
            }
        }
        static void Gable(Builder g,BuildingStyle style)
        {
            const int rows=12;float half=2.4f;
            for(int i=0;i<rows;i++)
            {
                float y=(i+.5f)*ridge/rows,w=2*half*(1-y/ridge);
                g.Box(Infill,0,y,0,w,ridge/rows-.008f,.16f);
            }
            g.Beam(Timber,new Vector3(-half,0,0),new Vector3(0,ridge,0),.18f,.27f);
            g.Beam(Timber,new Vector3(half,0,0),new Vector3(0,ridge,0),.18f,.27f);
            g.Box(Timber,0,ridge*.5f,0,.15f,ridge,.24f);
        }
        static void Rafters(Builder g)
        {
            for(int i=0;i<7;i++)
            {
                float z=-2.65f+i*(5.3f/6);
                g.Beam(Timber,new Vector3(-run,-.08f,z),new Vector3(0,ridge,z),.16f,.16f);
                g.Beam(Timber,new Vector3(run,-.08f,z),new Vector3(0,ridge,z),.16f,.16f);
                if(i%3==0)g.Box(Timber,0,.03f,z,4.8f,.16f,.19f);
            }
            g.Box(Timber,0,ridge,0,.20f,.18f,5.45f);
        }
        static void Roof(Builder g,BuildingStyle style)
        {
            float angle=-Mathf.Atan2(ridge,run)*Mathf.Rad2Deg, length=Mathf.Sqrt(run*run+ridge*ridge);
            var q=Quaternion.Euler(0,0,angle);
            Vector3 top=new Vector3(0,ridge+.10f,0);
            // This half slopes down towards +X. The second module rotates by 180 degrees.
            g.Box(Timber,top+q*new Vector3(length*.5f,-.035f,0),new Vector3(length,.08f,5.48f),q);
            g.Collider(top+q*new Vector3(length*.5f,0,0),new Vector3(length,.10f,5.48f),q);
            int courses=style==BuildingStyle.Free?9:12, columns=style==BuildingStyle.Ember?16:19;
            float pitch=length/courses,span=5.48f/columns;
            for(int row=0;row<courses;row++)
            for(int i=0;i<columns;i++)
            {
                float z=-2.74f+(i+.5f)*span;
                // Overlapping courses, slightly irregular ends and ridged tile profile.
                var p=top+q*new Vector3((row+.5f)*pitch,.055f,z);
                g.Box(RoofCover,p,new Vector3(pitch+.045f,.055f+(i%3)*.008f,span-.012f),q);
            }
            g.Box(Timber,top+q*new Vector3(length,-.08f,0),new Vector3(.13f,.19f,5.56f),q);
        }
        static void Shutters(Builder g)
        {
            // Open shutters on every window bay; they do not obstruct the opening.
            for(int face=0;face<4;face++)
            for(int bay=0;bay<2;bay++)
            {
                if(face!=2&&bay!=1)continue;
                var q=Quaternion.Euler(0,face*90,0);
                for(int side=-1;side<=1;side+=2)
                {
                    float centre=(bay-.5f)*b+side*.71f;
                    for(int plank=0;plank<3;plank++)
                        g.Box(Timber,q*new Vector3(centre+(plank-1)*.135f,1.47f,-2.59f),new Vector3(.128f,.99f,.065f),q);
                    foreach(float y in new[]{1.09f,1.84f})
                        g.Box(Metal,q*new Vector3(centre,y,-2.64f),new Vector3(.45f,.055f,.03f),q);
                }
            }
        }
    }
}
