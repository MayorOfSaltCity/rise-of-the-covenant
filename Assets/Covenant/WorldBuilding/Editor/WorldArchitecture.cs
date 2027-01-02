using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Covenant.WorldBuilding
{
    /// <summary>Building designs for each civilisation. Origin is at ground centre; the front faces +Z.</summary>
    public static class WorldArchitecture
    {
        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        public static GameObject Prefab(string key)
        {
            if(prefabs.TryGetValue(key,out var prefab)&&prefab!=null)return prefab;
            prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/World/Generated/Buildings/"+key+".prefab");
            if(prefab!=null)prefabs[key]=prefab;
            return prefab;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // ---- Shared details ----

        static void Plinth(WorldShape s, string material, float w, float d)
        {
            s.Box(material, 0, -4, 0, w + .4f, 4.35f, d + .4f);
            s.FloorSurface(WorldFloorMaterials.Ground,0,.35f,0,w+.4f,d+.4f);
        }

        static void Window(WorldShape s, float x, float y, float z, float yaw, float w = .9f, float h = 1.2f) =>
            s.At(V(x, y, z), yaw, () =>
            {
                s.WindowPortal(w,h);
                s.Box("glass", 0, 0, -.025f, w, h, .04f);
                s.Box("darktimber", 0, -.12f, .1f, w + .3f, .12f, .24f);
                s.Box("darktimber", 0, h, .08f, w + .3f, .14f, .18f);
                foreach (var side in new[] { -w / 2, 0, w / 2 }) s.Box("darktimber", side, 0, .08f, .09f, h, .08f);
                s.Box("darktimber", 0, h * .55f, .08f, w, .08f, .08f);
            });

        static void Door(WorldShape s, float x, float y, float z, float yaw, float w = 1.3f, float h = 2.3f, bool open = false) =>
            s.At(V(x, y, z), yaw, () =>
            {
                if(!open)s.Box("timber", 0, 0, .05f, w, h, .1f);
                s.Box("darktimber", 0, h, .1f, w + .5f, .25f, .3f);
                foreach (var side in new[] { -w / 2 - .1f, w / 2 + .1f }) s.Box("darktimber", side, 0, .1f, .2f, h, .25f);
                if(!open)s.Box("iron", w * .3f, h * .45f, .14f, .12f, .12f, .06f);
                s.Box("ashlar", 0, -.25f, .5f, w + .6f, .25f, 1f);
            });

        // Hollow wall shell with a continuous opening through every material band.
        // The plinth/floor already supplies the walkable surface.
        static void RoomWalls(WorldShape s,string material,float w,float d,float y,float h,float doorX,float doorY,float doorW,float doorH)
        {
            const float t=.25f;
            s.Box(material,0,y,-d/2+t/2,w,h,t);
            foreach(int sign in new[]{-1,1})s.Box(material,sign*(w/2-t/2),y,0,t,h,d-2*t);
            float left=doorX-doorW/2,right=doorX+doorW/2;
            void Front(float a,float b,float bottom,float height)
            {
                if(b-a>.001f&&height>.001f)s.Box(material,(a+b)/2,bottom,d/2-t/2,b-a,height,t);
            }
            Front(-w/2,left,y,h);Front(right,w/2,y,h);
            Front(left,right,y,Mathf.Clamp(doorY-y,0,h));
            float top=Mathf.Max(y,doorY+doorH);
            Front(left,right,top,y+h-top);
        }

        static void Windows(WorldShape s, float w, float d, float y, bool front = true)
        {
            for (float x = -w / 2 + 1.5f; x <= w / 2 - 1.4f; x += 2.6f)
            {
                if (front) Window(s, x, y, d / 2, 0);
                Window(s, x, y, -d / 2, 180);
            }
            for (float z = -d / 2 + 1.8f; z <= d / 2 - 1.7f; z += 2.8f)
            {
                Window(s, w / 2, y, z, 90);
                Window(s, -w / 2, y, z, -90);
            }
        }

        // A facade opening uses coordinates local to its outward-facing wall.
        readonly struct FacadeOpening
        {
            public readonly int Face;
            public readonly float X,Y,W,H;
            public readonly bool IsDoor;
            public FacadeOpening(int face,float x,float y,float w,float h,bool door=false)
            {Face=face;X=x;Y=y;W=w;H=h;IsDoor=door;}
        }

        static List<FacadeOpening> WindowOpenings(float w,float d,float y,bool front=true)
        {
            var result=new List<FacadeOpening>();
            for(float x=-w/2+1.5f;x<=w/2-1.4f;x+=2.6f)
            {
                if(front)result.Add(new FacadeOpening(0,x,y,.9f,1.2f));
                result.Add(new FacadeOpening(1,-x,y,.9f,1.2f));
            }
            for(float z=-d/2+1.8f;z<=d/2-1.7f;z+=2.8f)
            {
                result.Add(new FacadeOpening(2,-z,y,.9f,1.2f));
                result.Add(new FacadeOpening(3,z,y,.9f,1.2f));
            }
            return result;
        }

        static void WindowedShell(WorldShape s,string material,float w,float d,float y,float h,List<FacadeOpening> openings)
        {
            const float thickness=.25f;
            for(int face=0;face<4;face++)
            {
                int f=face;
                float span=f<2?w:d-2*thickness;
                Vector3 at=f==0?V(0,0,d/2):f==1?V(0,0,-d/2):f==2?V(w/2,0,0):V(-w/2,0,0);
                float yaw=f==0?0:f==1?180:f==2?90:-90;
                s.At(at,yaw,()=>
                {
                    float left=-span/2,right=span/2;
                    var cuts=new List<float>{left,right};
                    var holes=new List<FacadeOpening>();
                    foreach(var o in openings)
                    {
                        if(o.Face!=f||o.Y>=y+h||o.Y+o.H<=y)continue;
                        float a=Mathf.Clamp(o.X-o.W/2,left,right),b=Mathf.Clamp(o.X+o.W/2,left,right);
                        if(b-a<=.001f)continue;
                        cuts.Add(a);cuts.Add(b);holes.Add(o);
                    }
                    cuts.Sort();
                    for(int i=0;i+1<cuts.Count;i++)
                    {
                        float a=cuts[i],b=cuts[i+1],mid=(a+b)/2;
                        if(b-a<=.001f)continue;
                        var vertical=new List<Vector2>();
                        foreach(var o in holes)
                            if(mid>o.X-o.W/2&&mid<o.X+o.W/2)
                                vertical.Add(new Vector2(Mathf.Max(y,o.Y),Mathf.Min(y+h,o.Y+o.H)));
                        vertical.Sort((p,q)=>p.x.CompareTo(q.x));
                        float bottom=y;
                        void Fill(float top)
                        {
                            if(top-bottom>.001f)s.Box(material,mid,bottom,-thickness/2,b-a,top-bottom,thickness);
                        }
                        foreach(var hole in vertical)
                        {
                            Fill(hole.x);
                            bottom=Mathf.Max(bottom,hole.y);
                        }
                        Fill(y+h);
                    }
                    foreach(var o in openings)
                        if(o.Face==f&&!o.IsDoor&&o.Y>=y-.001f&&o.Y+o.H<=y+h+.001f)
                            Window(s,o.X,o.Y,0,0,o.W,o.H);
                });
            }
        }

        // Flat structural boards deliberately bypass the rough-timber profile used by beams.
        static void Board(WorldShape s,string material,float x,float y,float z,float w,float h,float d)
        {
            if(w>.001f&&h>.001f&&d>.001f)s.Taper(material,x,y,z,w,d,w,d,h);
        }

        static void PerimeterBand(WorldShape s,string material,float w,float d,float y,float h,float depth=.30f)
        {
            Board(s,material,0,y,-d/2+depth/2,w,h,depth);
            Board(s,material,0,y,d/2-depth/2,w,h,depth);
            Board(s,material,-w/2+depth/2,y,0,depth,h,d-2*depth);
            Board(s,material,w/2-depth/2,y,0,depth,h,d-2*depth);
        }

        // Straight walkable flights: continuous treads, timber stringers, a full-height
        // stairwell, and a protected landing. Both floor and steps are in the shell collider.
        static void UpperFloor(WorldShape s,float lowerW,float lowerD,float upperW,float upperD,
            float from,float to,float thickness=.22f,bool anotherFlight=false)
        {
            const float stairWidth=1.28f, landing=.85f;
            if(to<=from||lowerW<3||lowerD<5)throw new InvalidOperationException("Insufficient room for an upper storey stair.");
            int count=Mathf.CeilToInt((to-from)/.18f);
            float rise=(to-from)/count;
            float run=Mathf.Min(.27f,(lowerD-.50f-2*landing)/count);
            if(run<.22f)throw new InvalidOperationException("Insufficient stair tread depth for the authored floor height.");
            float start=-lowerD/2+.25f+landing, end=start+run*count;
            float x=0, left=x-stairWidth/2-.10f,right=x+stairWidth/2+.10f;
            float rear=start-.08f,front=end;
            s.HasUpperStorey=true;

            void Floor(float a,float b,float z0,float z1)
            {
                // No gaps between planks, and no board bridges the stairwell.
                for(float px=a;px<b-.001f;)
                {
                    float next=Mathf.Min(px+.34f,b);
                    Board(s,"timber",(px+next)/2,to-thickness,(z0+z1)/2,next-px,thickness,z1-z0);
                    px=next;
                }
                s.FloorSurface(WorldFloorMaterials.Boards,(a+b)/2,to,(z0+z1)/2,b-a,z1-z0);
            }
            Floor(-upperW/2,left,-upperD/2,upperD/2);
            Floor(right,upperW/2,-upperD/2,upperD/2);
            Floor(left,right,-upperD/2,rear);
            Floor(left,right,front,upperD/2);

            for(int i=0;i<count;i++)
            {
                float z=start+(i+.5f)*run;
                // Each riser exactly meets the next; the final tread is flush with the landing.
                Board(s,"timber",x,from+i*rise,z,stairWidth,rise,run);
                s.FloorSurface(WorldFloorMaterials.Boards,x,from+(i+1)*rise,z,stairWidth,run);
            }
            foreach(int sign in new[]{-1,1})
            {
                float sx=x+sign*(stairWidth/2+.04f);
                s.Beam("darktimber",V(sx,from-.07f,start),V(sx,to-.07f,end),.17f);
                int posts=Mathf.CeilToInt((end-start)/1.1f);
                for(int i=0;i<=posts;i++)
                {
                    float t=i/(float)posts;
                    Board(s,"darktimber",sx,Mathf.Lerp(from+rise,to,t),Mathf.Lerp(start+run*.5f,end,t),.10f,1,.10f);
                }
                s.Beam("darktimber",V(sx,from+rise+.95f,start+run*.5f),V(sx,to+.95f,end),.10f);
                float railX=sign<0?left-.05f:right+.05f;
                int guards=Mathf.CeilToInt((front-rear)/1.2f);
                for(int i=0;i<=guards;i++)
                    Board(s,"darktimber",railX,to,Mathf.Lerp(rear,front,i/(float)guards),.10f,1,.10f);
                Board(s,"darktimber",railX,to+.91f,(rear+front)/2,.12f,.10f,front-rear);
            }
            // On intermediate floors the next flight occupies the rear entrance.
            if(!anotherFlight)
                Board(s,"darktimber",x,to+.91f,rear,right-left+.12f,.10f,.12f);
        }

        static void Column(WorldShape s, string material, float x, float y, float z, float height, float radius = .45f)
        {
            s.Box(material, x, y, z, radius * 2.8f, .35f, radius * 2.8f);
            s.Prism(material, x, y + .35f, z, radius, radius * .82f, height - .75f, 10);
            s.Box(material, x, y + height - .4f, z, radius * 2.7f, .4f, radius * 2.7f);
        }

        static void Steps(WorldShape s, string material, float w, float frontZ, float height, int count)
        {
            for (int i = 0; i < count; i++)
                s.Box(material, 0, -.5f, frontZ + (count - i - .5f) * .55f, w, .5f + height * (i + 1) / count, .55f);
        }

        static void Brazier(WorldShape s, float x, float y, float z, float scale = 1)
        {
            s.Prism("iron", x, y, z, .18f * scale, .12f * scale, 1.1f * scale, 6);
            s.Prism("bronze", x, y + 1.1f * scale, z, .3f * scale, .65f * scale, .45f * scale, 8);
            s.Prism("fire", x, y + 1.45f * scale, z, .42f * scale, 0, 1.1f * scale, 5);
            s.Prism("fire", x + .2f * scale, y + 1.45f * scale, z - .1f, .22f * scale, 0, .7f * scale, 4);
        }

        static void Post(WorldShape s, float x, float z, float h, float t = .22f, string material = "darktimber") =>
            s.Box(material, x, 0, z, t, h, t);

        static void Lantern(WorldShape s, float x, float y, float z)
        {
            s.Box("lamp", x, y, z, .28f, .4f, .28f);
            s.Prism("iron", x, y + .4f, z, .3f, 0, .25f, 4);
        }

        // ---- C01 Ember hearth-clans: basalt, dark timber, slate, forge fire ----

        static void EmberHouse(WorldShape s, Random r)
        {
            float w = 7 + r.Next(3), d = 8 + r.Next(2), ground = 3.2f, upper = r.Next(3) == 0 ? 0 : 2.9f;
            Plinth(s, "basalt", w, d);
            float doorX=r.Next(2)==0?-1.6f:1.6f;
            if(upper>0)
            {
                var groundOpenings=WindowOpenings(w,d,1.3f,false);
                groundOpenings.Add(new FacadeOpening(0,0,1.3f,1.2f,1.1f));
                groundOpenings.Add(new FacadeOpening(0,doorX,.3f,1.8f,2.3f,true));
                WindowedShell(s,"ashlar",w,d,.3f,ground,groundOpenings);
            }
            else
            {
                RoomWalls(s,"ashlar",w,d,.3f,ground,doorX,.3f,1.8f,2.3f);
                Window(s,0,1.3f,d/2,0,1.2f,1.1f);
                Windows(s,w,d,1.3f,false);
            }
            Door(s,doorX,.3f,d/2,0,1.8f,2.3f,true);
            s.Interior=WorldInteriorDesign.Residence(w,d,.35f,doorX);
            float top = .3f + ground;
            if (upper > 0)
            {
                float uw = w + .7f, ud = d + .7f;
                UpperFloor(s,w,d,uw,ud,.35f,top+.28f,.28f);
                PerimeterBand(s,"darktimber",uw+.15f,ud+.15f,top,.28f);
                var upperOpenings=WindowOpenings(uw,ud,top+1.1f,false);
                upperOpenings.Add(new FacadeOpening(0,0,top+1.1f,1.3f,1.2f));
                WindowedShell(s,"plaster",uw,ud,top+.28f,upper,upperOpenings);
                foreach (var x in new[] { -uw / 2, -uw / 6, uw / 6, uw / 2 })
                    foreach (var z in new[] { -ud / 2, ud / 2 }) s.Box("darktimber", x, top, z, .2f, upper + .28f, .2f);
                foreach (var z in new[] { -ud / 6, ud / 6 })
                    foreach (var x in new[] { -uw / 2, uw / 2 }) s.Box("darktimber", x, top, z, .2f, upper + .28f, .2f);
                foreach (var z in new[] { ud / 2 + .03f, -ud / 2 - .03f })
                {
                    s.Beam("darktimber", V(-uw / 2, top + .3f, z), V(-uw / 6, top + upper, z), .16f);
                    s.Beam("darktimber", V(uw / 2, top + .3f, z), V(uw / 6, top + upper, z), .16f);
                }
                w = uw; d = ud; top += upper + .28f;
            }
            s.Box("darktimber", 0, top, 0, w + .2f, .22f, d + .2f);
            float rise = w * .45f;
            s.Gable("slate", upper > 0 ? "plaster" : "ashlar", 0, top + .22f, 0, w, d, rise);
            float cx = w * .26f * (r.Next(2) == 0 ? -1 : 1);
            s.Box("basalt", cx, top, -d * .22f, .9f, rise + 1.2f, .9f);
            s.Box("ashlar", cx, top + rise + 1.2f, -d * .22f, 1.15f, .25f, 1.15f);
            if (r.Next(2) == 0) s.Banner("banner_ember", w / 2 - .9f, top - .2f, d / 2 + .25f, .9f, 2.1f);
            Lantern(s, -.2f, 2.4f, d / 2 + .3f);
        }

        static void ForgeStall(WorldShape s, Random r)
        {
            s.Interior=WorldInteriorDesign.Stall(true);
            foreach (var x in new[] { -3f, 3f }) { Post(s, x, -2.5f, 3.6f); Post(s, x, 2.5f, 3f); }
            s.Hexa("cloth_red", V(-3.4f, 2.95f, 3f), V(3.4f, 2.95f, 3f), V(3.4f, 3.6f, -2.9f), V(-3.4f, 3.6f, -2.9f),
                V(-3.4f, 3.05f, 3f), V(3.4f, 3.05f, 3f), V(3.4f, 3.7f, -2.9f), V(-3.4f, 3.7f, -2.9f));
            s.Box("basalt", -1.6f, 0, -1.8f, 2.2f, 1.2f, 1.4f);
            s.Box("fire", -1.6f, 1.2f, -1.7f, 1.2f, .25f, .8f);
            s.Taper("basalt", -1.6f, 2.3f, -2f, 2.2f, 1.2f, .8f, .8f, 3.4f);
            s.Box("timber", 1.1f, 0, -.4f, .7f, .7f, .7f);
            s.Taper("iron", 1.1f, .7f, -.4f, .35f, .3f, 1.1f, .4f, .4f);
            s.Box("timber", 0, .8f, 2.2f, 5.6f, .15f, 1f);
            foreach (var x in new[] { -2.6f, 2.6f }) s.Box("darktimber", x, 0, 2.2f, .2f, .8f, .8f);
            for (float x = -2.2f; x <= 2.2f; x += .9f) s.Dome("iron", x, .95f, 2.2f, .28f, .28f, 8, 3);
            s.Banner("banner_ember", 2.4f, 2.8f, 2.75f, .9f, 1.7f);
        }

        static void CommunalFurnace(WorldShape s, Random r)
        {
            Plinth(s, "basalt", 12, 12);
            s.Prism("basalt", 0, .3f, 0, 5.2f, 3.6f, 6, 12);
            s.Prism("brick", 0, 6.3f, 0, 3.4f, 2f, 9, 12);
            foreach (var y in new[] { 6.2f, 10.5f, 15f }) s.Prism("iron", 0, y, 0, y < 7 ? 3.75f : y < 12 ? 2.9f : 2.25f, y < 7 ? 3.75f : y < 12 ? 2.9f : 2.25f, .35f, 12);
            s.Prism("fire", 0, 15.3f, 0, 1.4f, 0, 2.4f, 7);
            s.Arch("ashlar", 0, .3f, 5.2f, 2.2f, 1.2f, .8f, 1.4f, .5f);
            s.Box("fire", 0, .3f, 4.75f, 2.2f, 2.1f, .2f);
            Brazier(s, -4, .3f, 5.5f);
            Brazier(s, 4, .3f, 5.5f);
        }

        static void EmberTemple(WorldShape s, Random r)
        {
            s.Box("basalt", 0, -5, 0, 32, 8, 28);
            Steps(s, "ashlar", 12, 14, 3, 10);
            s.At(V(0,0,-2),0,()=>RoomWalls(s,"ashlar",24,16,3,9,0,3,3.4f,5));
            for (float x = -10.5f; x <= 10.5f; x += 3f) Column(s, "marble", x, 3, 9.5f, 8, .6f);
            s.Box("ashlar", 0, 11, 6.5f, 24, 1.4f, 8);
            s.At(V(0, 0, 8.5f), 0, () => s.Gable("bronze", "ashlar", 0, 12.4f, 0, 23, 4, 3.4f, .3f));
            Door(s, 0, 3, 6, 0, 3.4f, 5);
            foreach (var x in new[] { -8f, -4.5f, 4.5f, 8f }) Window(s, x, 5.5f, 6, 0, 1.3f, 3.2f);
            foreach (var z in new[] { -7f, -3f, 1f })
            {
                Window(s, 12, 5.5f, z, 90, 1.3f, 3.2f);
                Window(s, -12, 5.5f, z, -90, 1.3f, 3.2f);
            }
            s.Box("ashlar", 0, 12, -2, 25, .8f, 17);
            s.Prism("ashlar", 0, 12.8f, -3, 7.2f, 7.2f, 5, 16);
            for (int i = 0; i < 16; i++)
                s.At(V(0, 0, -3), i * 22.5f, () => Column(s, "marble", 0, 12.8f, 7.4f, 5, .35f));
            s.Prism("marble", 0, 17.8f, -3, 7.9f, 7.9f, .7f, 16);
            s.Dome("bronze", 0, 18.5f, -3, 7.3f, 7f);
            s.Prism("gilt", 0, 25.3f, -3, 1f, .7f, 1.4f, 8);
            s.Prism("fire", 0, 26.7f, -3, .8f, 0, 2.2f, 6);
            foreach (var x in new[] { -14f, 14f })
            {
                s.Prism("ashlar", x, 3, -10, 2.2f, 1.9f, 14, 8);
                s.Prism("slate", x, 17, -10, 2.6f, 0, 5, 8);
                Brazier(s, x * .6f, 3, 12.5f, 1.7f);
                s.Banner("banner_ember", x * .72f, 11, 10.4f, 2f, 5.5f);
            }
        }

        static void GateArch(WorldShape s, Random r)
        {
            s.Arch("ashlar", 0, 0, 0, 9, 3.6f, 3.5f, 4, 1.8f);
            foreach (var x in new[] { -8f, 8f })
            {
                s.Box("basalt", x, -4, 0, 4.6f, 5.4f, 5.4f);
                s.Box("ashlar", x, 1.4f, 0, 4, 11.6f, 4.8f);
                s.Hip("slate", x, 13, 0, 4.2f, 5, 4.5f);
                s.Banner("banner_ember", x, 9.5f, 2.65f, 1.7f, 4.6f);
                s.Banner("banner_ember", x, 9.5f, -2.65f, 1.7f, 4.6f);
                Brazier(s, x * .72f, 0, 3.4f);
            }
            for (float x = -5.5f; x <= 5.5f; x += 1.55f)
                foreach (var z in new[] { -1.7f, 1.7f }) s.Box("ashlar", x, 9.9f, z, .85f, .9f, .6f);
        }

        static void CityWall(WorldShape s, Random r)
        {
            s.Box("basalt", 0, -5, 0, 10.6f, 7, 3);
            s.Box("ashlar", 0, 2, 0, 10.6f, 4.5f, 2.4f);
            for (float x = -4.4f; x <= 4.5f; x += 2.2f) s.Box("ashlar", x, 6.5f, .85f, 1.2f, 1f, .7f);
            s.Box("ashlar", 0, 6.5f, -1f, 10.6f, .5f, .4f);
        }

        static void WatchTower(WorldShape s, Random r)
        {
            s.Box("basalt", 0, -5, 0, 7.4f, 7, 7.4f);
            s.HollowTaper("ashlar",0,2,0,6.6f,6.6f,5.4f,5.4f,13,.35f);
            Door(s, 0, .2f, 3.25f, 0);
            foreach (var y in new[] { 6f, 10f }) for (int i = 0; i < 4; i++)
                s.At(Vector3.zero, i * 90, () => Window(s, 0, y, y < 8 ? 3.05f : 2.85f, 0, .5f, 1.3f));
            s.Box("darktimber", 0, 15, 0, 7.2f, .4f, 7.2f);
            foreach (var x in new[] { -3.2f, 3.2f }) foreach (var z in new[] { -3.2f, 3.2f }) s.Box("darktimber", x, 15.4f, z, .3f, 3, .3f);
            foreach (var z in new[] { -3.3f, 3.3f }) { s.Box("timber", 0, 15.4f, z, 6.6f, 1.1f, .15f); s.Box("timber", z, 15.4f, 0, .15f, 1.1f, 6.6f); }
            s.Hip("slate", 0, 18.4f, 0, 7, 7, 4);
            Brazier(s, 0, 15.4f, 0);
            s.Banner("banner_ember", 0, 14, 3.4f, 1.5f, 4);
        }

        static void Hall(WorldShape s, float w, float d, string wall, string roof, string banner, int storeys, bool portico)
        {
            float h = storeys * 3.6f;
            Plinth(s, "ashlar", w, d);
            if(storeys>1)
            {
                for(int i=0;i<storeys;i++)
                {
                    float y=.3f+i*3.6f;
                    var openings=WindowOpenings(w,d,y+1.2f,i>0);
                    if(i==0)
                    {
                        for(float x=-w/2+1.5f;x<=w/2-1.4f;x+=2.6f)
                            if(Mathf.Abs(x)>2.4f)openings.Add(new FacadeOpening(0,x,1.5f,.9f,1.2f));
                        openings.Add(new FacadeOpening(0,0,.3f,2.6f,3,true));
                    }
                    WindowedShell(s,wall,w,d,y,3.6f,openings);
                    float next=y+3.6f;
                    if(i+1<storeys)
                    {
                        UpperFloor(s,w,d,w,d,i==0?.35f:y,next,.30f,i+2<storeys);
                        PerimeterBand(s,"ashlar",w+.3f,d+.3f,next-.2f,.3f);
                    }
                    else s.Box("ashlar",0,next-.2f,0,w+.3f,.3f,d+.3f);
                }
            }
            else
            {
                RoomWalls(s,wall,w,d,.3f,h,0,.3f,2.6f,3);
                Windows(s,w,d,1.5f,false);
                s.Box("ashlar",0,.3f+h-.2f,0,w+.3f,.3f,d+.3f);
                for(float x=-w/2+1.5f;x<=w/2-1.4f;x+=2.6f)
                    if(Mathf.Abs(x)>2.4f)Window(s,x,1.5f,d/2,0);
            }
            Door(s,0,.3f,d/2,0,2.6f,3,storeys>1);
            if (portico)
            {
                Steps(s, "ashlar", 9, d / 2 + 2.6f, .3f, 3);
                s.Box("ashlar", 0, -1, d / 2 + 1.4f, 8.8f, 1.3f, 2.8f);
                foreach (var x in new[] { -3.8f, -1.8f, 1.8f, 3.8f }) Column(s, "marble", x, .3f, d / 2 + 2.2f, 4.4f, .35f);
                s.Box("marble", 0, 4.7f, d / 2 + 1.4f, 9, .6f, 2.8f);
                s.At(V(0, 0, d / 2 + 1.4f), 0, () => s.Gable(roof, wall, 0, 5.3f, 0, 8.6f, 2.6f, 1.8f, .2f));
            }
            foreach (var x in new[] { -w / 2 + .3f, w / 2 - .3f }) s.Banner(banner, x, h - .4f, d / 2 + .3f, 1.2f, 3.2f);
            s.Hip(roof, 0, h + .3f, 0, w, d, Mathf.Min(w, d) * .35f);
        }

        static void MineHead(WorldShape s, Random r)
        {
            s.Box("basalt", 0, -3, -4, 8, 8, 3);
            s.Arch("darktimber", 0, 0, -2.3f, 2.6f, 1.4f, .5f, .6f, .4f);
            s.Box("charred", 0, 0, -2.45f, 2.6f, 2.6f, .1f);
            foreach (var x in new[] { -2.2f, 2.2f }) { s.Beam("timber", V(x, -1, 1), V(x * .35f, 8, 2.5f), .35f); s.Beam("timber", V(x, -1, 4.5f), V(x * .35f, 8, 2.5f), .35f); }
            s.Beam("darktimber", V(-1.4f, 8, 2.5f), V(1.4f, 8, 2.5f), .4f);
            s.At(V(0, 7.6f, 2.5f), 90, () => s.Prism("iron", 0, 0, 0, .8f, .8f, .2f, 12));
            foreach (var x in new[] { -.6f, .6f }) s.Box("iron", x, 0, 2, .12f, .12f, 8);
            s.Taper("timber", 0, .45f, 4.4f, 1.1f, 1.5f, 1.6f, 2f, .9f);
            s.Dome("basalt", 0, 1.3f, 4.4f, .75f, .5f, 8, 3);
            s.Dome("basalt", 4.5f, -.2f, 3, 2.6f, 1.6f, 9, 3);
        }

        static void BurnedHouse(WorldShape s, Random r)
        {
            Plinth(s, "basalt", 8, 9);
            foreach (var side in new[] { -1, 1 })
                for (float z = -4f; z <= 4f; z += 1.6f)
                    s.Box("basalt", side * 3.8f, .3f, z, .5f, .6f + (float)r.NextDouble() * 3, 1.6f);
            for (float x = -3f; x <= 3f; x += 1.5f) s.Box("ashlar", x, .3f, -4.25f, 1.5f, .5f + (float)r.NextDouble() * 3.4f, .5f);
            for (int i = 0; i < 7; i++)
                s.Beam("charred", V(-4 + (float)r.NextDouble() * 3, .4f, -4 + (float)r.NextDouble() * 8), V((float)r.NextDouble() * 4, 1 + (float)r.NextDouble() * 4, -4 + (float)r.NextDouble() * 8), .28f);
            s.Box("charred", 0, .3f, 0, 6.8f, .15f, 7.8f);
            s.FloorSurface(WorldFloorMaterials.Charred,0,.45f,0,6.8f,7.8f);
        }

        static void DetentionYard(WorldShape s, Random r)
        {
            for (float t = -8; t <= 8; t += .8f)
            {
                foreach (var p in new[] { V(t, 0, -8), V(-8, 0, t), V(8, 0, t) }) s.Prism("darktimber", p.x, -1, p.z, .3f, .08f, 4.8f, 5);
                if (Mathf.Abs(t) > 2) s.Prism("darktimber", t, -1, 8, .3f, .08f, 4.8f, 5);
            }
            foreach (var x in new[] { -4f, 4f })
            {
                s.Box("timber", x, 0, -4, 3.2f, .2f, 3.2f);
                for (float t = -1.5f; t <= 1.5f; t += .5f) { s.Box("iron", x + t, .2f, -2.45f, .08f, 2.4f, .08f); s.Box("iron", x + t, .2f, -5.55f, .08f, 2.4f, .08f); }
                s.Box("iron", x, 2.6f, -4, 3.2f, .15f, 3.2f);
            }
        }

        static void MarketStall(WorldShape s, Random r)
        {
            s.Interior=WorldInteriorDesign.Stall(false);
            string cloth = new[] { "cloth_red", "cloth_blue", "cloth_ochre" }[r.Next(3)];
            foreach (var x in new[] { -1.8f, 1.8f }) { Post(s, x, -1.2f, 3f, .15f, "timber"); Post(s, x, 1.2f, 2.5f, .15f, "timber"); }
            s.Hexa(cloth, V(-2.1f, 2.4f, 1.7f), V(2.1f, 2.4f, 1.7f), V(2.1f, 3f, -1.4f), V(-2.1f, 3f, -1.4f),
                V(-2.1f, 2.48f, 1.7f), V(2.1f, 2.48f, 1.7f), V(2.1f, 3.08f, -1.4f), V(-2.1f, 3.08f, -1.4f));
            s.Box("timber", 0, 0, .9f, 3.6f, .95f, .8f);
            for (float x = -1.4f; x <= 1.4f; x += .7f) s.Dome(r.Next(2) == 0 ? "cloth_red" : "crops", x, .95f, .9f, .3f, .25f, 7, 3);
            s.Prism("timber", 2.3f, 0, .5f, .4f, .4f, .9f, 9);
            s.Box("timber", -2.3f, 0, -.3f, .8f, .8f, .8f);
        }

        static void Shrine(WorldShape s, Random r)
        {
            s.Prism("basalt", 0, -3, 0, 4.2f, 4.2f, 3.4f, 8);
            for (int i = 0; i < 6; i++) s.At(Vector3.zero, i * 60, () => Column(s, "ashlar", 0, .4f, 3.2f, 3.6f, .28f));
            s.Prism("ashlar", 0, 4f, 0, 3.9f, 3.9f, .5f, 8);
            s.Dome("bronze", 0, 4.5f, 0, 3.6f, 2.2f, 12, 4);
            Brazier(s, 0, .4f, 0);
        }

        static void Graves(WorldShape s, Random r)
        {
            for (float x = -8; x <= 8; x += 2.3f)
                for (float z = -6; z <= 6; z += 3f)
                {
                    if (r.Next(6) == 0) continue;
                    float h = .7f + (float)r.NextDouble() * .7f;
                    s.Box("ruinstone", x, -.4f, z, .7f, h + .4f, .22f);
                    s.Prism("ruinstone", x, h, z, .38f, 0, .25f, 4);
                    s.Box("cobble", x, -.1f, z + 1, .8f, .25f, 1.6f);
                }
        }

        // ---- C02 River covenant: stilted halls, whitewash, thatch, green tile ----

        static void RiverHouse(WorldShape s, Random r)
        {
            float w = 6.5f + r.Next(3), d = 8, floor = 1.4f;
            foreach (var x in new[] { -w / 2 + .3f, 0, w / 2 - .3f })
                foreach (var z in new[] { -d / 2 + .3f, 0, d / 2 - .3f }) s.Box("darktimber", x, -3, z, .35f, floor + 3, .35f);
            s.Box("timber", 0, floor, .8f, w + 1, .3f, d + 2.4f);
            s.FloorSurface(WorldFloorMaterials.Ground,0,floor+.3f,.8f,w+1,d+2.4f);
            RoomWalls(s,"whitewash",w,d,floor+.3f,3,0,floor+.3f,1.8f,2.3f);
            s.Interior=WorldInteriorDesign.Residence(w,d,floor+.3f,0);
            foreach (var x in new[] { -w / 2, w / 2 }) foreach (var z in new[] { -d / 2, d / 2 }) s.Box("timber", x, floor + .3f, z, .25f, 3, .25f);
            Door(s,0,floor+.3f,d/2,0,1.8f,2.3f,true);
            Windows(s, w, d, floor + 1.4f, false);
            foreach (var x in new[] { -w / 2 + 1.1f, w / 2 - 1.1f }) Window(s, x, floor + 1.4f, d / 2, 0);
            s.Gable(r.Next(3) == 0 ? "greentile" : "thatch", "whitewash", 0, floor + 3.3f, 0, w, d, w * .5f, 1.1f);
            for (int i = 0; i < 6; i++) s.Box("timber", 0, -.3f, d / 2 + 4.2f - i * .4f, 1.6f, .3f + (i + 1) * .24f, .4f);
            foreach (var x in new[] { -w / 2 - .4f, -1.4f, 1.4f, w / 2 + .4f }) s.Box("timber", x, floor + .3f, d / 2 + 1.9f, .12f, 1, .12f);
            foreach (var x in new[] { -(w / 2 + 1.8f) / 2, (w / 2 + 1.8f) / 2 }) s.Box("timber", x, floor + 1.2f, d / 2 + 1.9f, w / 2 - 1f, .1f, .1f);
        }

        static void Inn(WorldShape s, Random r)
        {
            const float w=12,d=11,h=3.6f;
            Plinth(s,"ashlar",w,d);
            RoomWalls(s,"plaster",w,d,.3f,h,0,.3f,2.4f,2.6f);
            Door(s,0,.3f,d/2,0,2.4f,2.6f,true);
            Windows(s,w,d,1.3f,false);
            Window(s,-3.4f,1.3f,d/2,0);
            Window(s,3.4f,1.3f,d/2,0);
            s.Gable("thatch","plaster",0,.3f+h,0,w,d,3.1f);
            s.Banner("banner_free",-2.5f,3.6f,d/2+.25f,1.1f,1.5f);
            s.Interior=WorldInteriorDesign.Inn(w,d,.35f);
        }

        static void Barn(WorldShape s, Random r)
        {
            Plinth(s, "ashlar", 9, 14);
            s.Box("timber", 0, .3f, 0, 9, 3.8f, 14);
            s.Box("darktimber", 0, .3f, 7.05f, 3.4f, 3.2f, .1f);
            s.Gable("thatch", "timber", 0, 4.1f, 0, 9, 14, 4.6f, .9f);
            for (int i = 0; i < 4; i++) s.Dome("thatch", 6.2f, 0, -5 + i * 2.2f, 1f, 1.4f, 9, 3);
        }

        static void WaterMill(WorldShape s, Random r)
        {
            RiverHouse(s, r);
            const int spokes = 12;
            var hub = V(5.6f, 2.2f, 0);
            for (int i = 0; i < spokes; i++)
            {
                float a = i * Mathf.PI * 2 / spokes, b = (i + 1) * Mathf.PI * 2 / spokes;
                Vector3 p = hub + V(0, Mathf.Sin(a) * 3.2f, Mathf.Cos(a) * 3.2f), q = hub + V(0, Mathf.Sin(b) * 3.2f, Mathf.Cos(b) * 3.2f);
                s.Beam("darktimber", hub, p, .18f);
                s.Beam("timber", p, q, .25f);
                s.Beam("timber", p + V(-.6f, 0, 0), p + V(.6f, 0, 0), .35f);
            }
            s.Beam("iron", V(3, 2.2f, 0), V(6.4f, 2.2f, 0), .3f);
        }

        static void Monastery(WorldShape s, Random r)
        {
            s.Box("ashlar", 0, -6, 0, 34, 7, 30);
            Steps(s, "ashlar", 7, 15, 1, 4);
            float y = 1;
            float[] widths = { 14, 10.5f, 7 };
            for (int i = 0; i < 3; i++)
            {
                float w = widths[i];
                s.At(V(0,0,-5),0,()=>RoomWalls(s,"whitewash",w,w*.75f,y,4,0,y,0,0));
                s.At(V(0, 0, -5), 0, () => Windows(s, w, w * .75f, y + 1.3f));
                s.Hip("greentile", 0, y + 4, -5, w + 1.4f, w * .75f + 1.4f, 2.2f, 1.1f);
                y += 5.2f;
            }
            s.Prism("gilt", 0, y - .4f, -5, .5f, 0, 3.5f, 8);
            Door(s, 0, 1, .25f, 0, 2.2f, 3);
            foreach (var side in new[] { -1, 1 })
            {
                for (float z = -11; z <= 11; z += 2.75f) s.Box("timber", side * 11.5f, 1, z, .3f, 3, .3f);
                s.Box("whitewash", side * 15.5f, 1, 0, 1, 3.6f, 27);
                s.Hip("greentile", side * 13.5f, 4, 0, 4.4f, 24, 1.6f);
                s.Banner("banner_river", side * 3.6f, 4.8f, .7f, 1.3f, 3.2f);
                Lantern(s, side * 4, 1, 13.5f);
            }
            s.Box("ashlar", 0, 1, 7, 8, .5f, 6);
            s.Box("river", 0, 1.35f, 7, 7, .2f, 5);
        }

        static void CouncilHall(WorldShape s, Random r)
        {
            Plinth(s, "ashlar", 20, 14);
            s.At(V(0,0,-1),0,()=>
            {
                RoomWalls(s,"whitewash",18,10,.3f,5,0,.3f,3,3.6f);
                Windows(s,18,10,1.8f,false);
            });
            for (float x = -9.5f; x <= 9.5f; x += 2.7f) { Column(s, "timber", x, .3f, 6, 5, .28f); Column(s, "timber", x, .3f, -7, 5, .28f); }
            s.Box("darktimber", 0, 5.3f, -.5f, 20.4f, .5f, 14.4f);
            s.Gable("greentile", "whitewash", 0, 5.8f, -.5f, 20, 14, 5.5f, 1.2f);
            Door(s, 0, .3f, 4, 0, 3, 3.6f);
            foreach (var x in new[] { -5.5f, 5.5f }) { Window(s, x, 1.8f, 4, 0, 1.6f, 2); s.Banner("banner_river", x * 1.5f, 5.1f, 6.5f, 1.4f, 3.4f); }
            Steps(s, "ashlar", 8, 6.4f, .3f, 3);
        }

        static void Bridge(WorldShape s, Random r)
        {
            s.Box("timber", 0, 0, 0, 6, .45f, 34);
            foreach (var x in new[] { -2.8f, 2.8f })
            {
                s.Box("darktimber", x, 1.4f, 0, .18f, .18f, 34);
                for (float z = -16.5f; z <= 16.5f; z += 3.3f) s.Box("darktimber", x, .45f, z, .2f, 1.1f, .2f);
                for (float z = -14f; z <= 14f; z += 7) s.Box("darktimber", x * .85f, -7, z, .5f, 7, .5f);
            }
            foreach (var z in new[] { -18.5f, 18.5f })
                s.Hexa("timber", V(-3, -.9f, z), V(3, -.9f, z), V(3, 0, z - Mathf.Sign(z) * 1.5f), V(-3, 0, z - Mathf.Sign(z) * 1.5f),
                    V(-3, -.6f, z), V(3, -.6f, z), V(3, .45f, z - Mathf.Sign(z) * 1.5f), V(-3, .45f, z - Mathf.Sign(z) * 1.5f));
        }

        static void Field(WorldShape s, Random r)
        {
            s.Box("crops", 0, -1.5f, 0, 18, 1.65f, 14);
            for (float x = -9; x <= 9; x += 3) foreach (var z in new[] { -7.3f, 7.3f }) s.Box("timber", x, -.5f, z, .16f, 1.4f, .16f);
            foreach (var z in new[] { -7.3f, 7.3f }) s.Box("timber", 0, .65f, z, 18, .08f, .08f);
        }

        // ---- C03 Strait confederacy: sandstone, whitewash, terracotta, harbours ----

        static void PortHouse(WorldShape s, Random r)
        {
            float w = 7 + r.Next(2), d = 7, h = r.Next(2) == 0 ? 3.4f : 6.4f;
            string wall = r.Next(2) == 0 ? "whitewash" : "sandstone";
            Plinth(s, "sandstone", w, d);
            if(h>4)
            {
                var groundOpenings=WindowOpenings(w,d,1.3f,false);
                groundOpenings.Add(new FacadeOpening(0,1.6f,1.3f,.9f,1.2f));
                groundOpenings.Add(new FacadeOpening(0,-1.5f,.3f,1.8f,2.3f,true));
                WindowedShell(s,wall,w,d,.3f,3.4f,groundOpenings);
                UpperFloor(s,w,d,w,d,.35f,3.7f,.20f);
                PerimeterBand(s,"sandstone",w+.2f,d+.2f,3.5f,.2f);
                WindowedShell(s,wall,w,d,3.7f,h+.3f-3.7f,WindowOpenings(w,d,4.4f));
            }
            else
            {
                RoomWalls(s,wall,w,d,.3f,h,-1.5f,.3f,1.8f,2.3f);
                Window(s,1.6f,1.3f,d/2,0);
                Windows(s,w,d,1.3f,false);
            }
            Door(s,-1.5f,.3f,d/2,0,1.8f,2.3f,true);
            s.Interior=WorldInteriorDesign.Residence(w,d,.35f,-1.5f);
            if (r.Next(2) == 0)
            {
                float t = h + .3f;
                foreach (var z in new[] { -d / 2, d / 2 }) s.Box(wall, 0, t, z, w + .2f, .8f, .3f);
                foreach (var x in new[] { -w / 2, w / 2 }) s.Box(wall, x, t, 0, .3f, .8f, d);
                s.Box("timber", 0, t, 0, w, .1f, d);
                s.Dome("terracotta", w * .2f, t, -1, 1.6f, 1.4f, 10, 4);
            }
            else s.Hip("terracotta", 0, h + .3f, 0, w, d, 2.4f, .5f);
            s.Hexa(r.Next(2) == 0 ? "cloth_blue" : "cloth_ochre", V(-3.1f, 2.5f, d / 2 + 1.5f), V(.1f, 2.5f, d / 2 + 1.5f), V(.1f, 3f, d / 2), V(-3.1f, 3f, d / 2),
                V(-3.1f, 2.58f, d / 2 + 1.5f), V(.1f, 2.58f, d / 2 + 1.5f), V(.1f, 3.08f, d / 2), V(-3.1f, 3.08f, d / 2));
        }

        static void Lighthouse(WorldShape s, Random r)
        {
            s.Prism("sandstone", 0, -6, 0, 6, 5.4f, 8, 12);
            s.Prism("whitewash", 0, 2, 0, 4, 2.6f, 20, 14);
            foreach (var y in new[] { 7f, 14f }) s.Prism("cloth_blue", 0, y, 0, 4.05f - (y - 2) * .07f, 3.9f - (y - 2) * .07f, 2, 14);
            Door(s, 0, 2, 3.85f, 0);
            s.Prism("sandstone", 0, 22, 0, 3.6f, 3.6f, .6f, 14);
            for (int i = 0; i < 8; i++) s.At(Vector3.zero, i * 45, () => s.Box("iron", 0, 22.6f, 2.2f, .18f, 3, .18f));
            s.Prism("fire", 0, 23, 0, 1.3f, 0, 2.6f, 8);
            s.Dome("terracotta", 0, 25.6f, 0, 2.9f, 2.6f, 12, 5);
        }

        static void TwinShrine(WorldShape s, Random r)
        {
            s.Box("sandstone", 0, -4, 0, 18, 4.6f, 10);
            foreach (var x in new[] { -5f, 5f })
            {
                foreach (var dx in new[] { -2.4f, 2.4f }) foreach (var dz in new[] { -2.4f, 2.4f }) Column(s, "marble", x + dx, .6f, dz, 5, .35f);
                s.Box("sandstone", x, 5.6f, 0, 6, .7f, 6);
                s.Dome("greentile", x, 6.3f, 0, 3f, x < 0 ? 3.8f : 2.4f, 14, 5);
                Brazier(s, x, .6f, 0);
                s.Banner("banner_strait", x, 5.4f, 3.1f, 1.4f, 2.6f);
            }
            s.Beam("bronze", V(-5, 6, 0), V(5, 6, 0), .35f);
        }

        static void Warehouse(WorldShape s, Random r)
        {
            Plinth(s, "sandstone", 10, 16);
            RoomWalls(s,"sandstone",10,16,.3f,5,0,.3f,3,3.6f);
            s.Arch("brick", 0, .3f, 8.1f, 3, 2.2f, .5f, .3f, .4f);
            s.Box("ashlar",0,.05f,8.5f,3.6f,.25f,1f);
            s.Interior=WorldInteriorDesign.Warehouse(10,16,.35f);
            Windows(s, 10, 16, 3.2f, false);
            s.Gable("terracotta", "sandstone", 0, 5.3f, 0, 10, 16, 3.4f, .4f);
            for (int i = 0; i < 4; i++) s.Box("timber", 5.9f, 0, -5 + i * 1.5f, 1.2f, 1.1f, 1.2f);
        }

        static void Pier(WorldShape s, Random r)
        {
            s.Box("timber", 0, 0, 20, 5, .4f, 44);
            s.Box("timber", 0, 0, 40, 16, .4f, 5);
            for (float z = 0; z <= 42; z += 6) foreach (var x in new[] { -2.3f, 2.3f }) s.Box("darktimber", x, -10, z, .45f, 11, .45f);
            foreach (var x in new[] { -7.6f, 7.6f }) s.Box("darktimber", x, -10, 40, .45f, 11, .45f);
            foreach (var x in new[] { -6f, 6f }) { s.Prism("timber", x, .4f, 39, .5f, .5f, 1, 9); Lantern(s, x, 1.5f, 39); }
        }

        static void Ship(WorldShape s, Random r)
        {
            float[] z = { -9, -6, 0, 6, 10 }, half = { 1.4f, 2.6f, 3f, 2.2f, .15f };
            for (int i = 0; i < 4; i++)
                s.Hexa("darktimber", V(-half[i] * .4f, -1, z[i]), V(half[i] * .4f, -1, z[i]), V(half[i + 1] * .4f, -1, z[i + 1]), V(-half[i + 1] * .4f, -1, z[i + 1]),
                    V(-half[i], 1.6f, z[i]), V(half[i], 1.6f, z[i]), V(half[i + 1], 1.6f, z[i + 1]), V(-half[i + 1], 1.6f, z[i + 1]));
            s.Box("timber", 0, 1.6f, -7, 3.6f, 1.6f, 3.4f);
            s.Beam("timber", V(0, 1, 0), V(0, 14, 0), .35f);
            s.Beam("timber", V(-4.5f, 11.5f, 0), V(4.5f, 11.5f, 0), .2f);
            s.Banner("banner_strait", 0, 11.3f, .3f, 7.5f, 7);
            s.Beam("timber", V(0, 1.6f, 9), V(0, 3.4f, 13), .22f);
        }

        static void ShipFrame(WorldShape s, Random r)
        {
            s.Beam("darktimber", V(0, .8f, -9), V(0, .8f, 9), .5f);
            for (float z = -7.5f; z <= 7.5f; z += 1.5f)
                foreach (var side in new[] { -1, 1 })
                {
                    float w = 3f * (1 - z * z / 90);
                    s.Beam("timber", V(0, .9f, z), V(side * w, 1.5f, z), .25f);
                    s.Beam("timber", V(side * w, 1.5f, z), V(side * w * 1.15f, 4, z), .25f);
                }
            foreach (var z in new[] { -6f, 0, 6f }) s.Box("darktimber", 0, -2, z, 2, 2.6f, .6f);
        }

        static void Fort(WorldShape s, Random r)
        {
            foreach (var p in new[] { V(-13, 0, -13), V(13, 0, -13), V(-13, 0, 13), V(13, 0, 13) })
            {
                s.Prism("ashlar", p.x, -6, p.z, 4.6f, 4, 18, 10);
                s.Prism("blueslate", p.x, 12, p.z, 4.8f, 0, 6, 10);
            }
            foreach (var side in new[] { -13f, 13f })
            {
                s.Box("ashlar", side, -5, 0, 2.4f, 13, 23);
                for (float t = -9; t <= 9; t += 2.5f) s.Box("ashlar", side, 8, t, 2.4f, 1, 1.2f);
            }
            s.Box("ashlar", 0, -5, -13, 23, 13, 2.4f);
            s.Arch("ashlar", 0, 0, 13, 4, 3, 7.5f, 2.6f, 3);
            s.Box("basalt", 0, -5, 13, 19, 5, 2.6f);
            s.Box("ashlar",0,-4,-3,10,4.35f,10);
            s.At(V(0,0,-3),0,()=>RoomWalls(s,"ashlar",10,10,.35f,11.65f,0,.35f,0,0));
            s.At(V(0, 0, -3), 0, () => Windows(s, 10, 10, 8));
            s.Hip("blueslate", 0, 12, -3, 10, 10, 5);
            foreach (var x in new[] { -5f, 5f }) s.Banner("banner_highland", x, 7, 14.45f, 1.7f, 4);
        }

        // ---- C04 Highland dominion: marble, red brick, blue slate, gilt ----

        static void Manor(WorldShape s, Random r)
        {
            float w = 10 + r.Next(3), d = 8;
            Plinth(s, "marble", w, d);
            var groundOpenings=WindowOpenings(w,d,1.3f,false);
            foreach(var x in new[]{-w/2+1.8f,w/2-1.8f})
                groundOpenings.Add(new FacadeOpening(0,x,1.3f,1.1f,1.5f));
            groundOpenings.Add(new FacadeOpening(0,0,.3f,1.8f,2.7f,true));
            WindowedShell(s,"marble",w,d,.3f,3.4f,groundOpenings);
            s.Interior=WorldInteriorDesign.Residence(w,d,.35f,0);
            UpperFloor(s,w,d,w,d,.35f,3.9f,.30f);
            PerimeterBand(s,"marble",w+.3f,d+.3f,3.6f,.3f);
            WindowedShell(s,"brick",w,d,3.9f,3f,WindowOpenings(w,d,4.6f));
            s.Box("marble",0,6.9f,0,w+.4f,.35f,d+.4f);
            Door(s,0,.3f,d/2,0,1.8f,2.7f,true);
            foreach (var x in new[] { -1.4f, 1.4f }) Column(s, "marble", x, .3f, d / 2 + .8f, 3.3f, .22f);
            s.Box("marble", 0, 3.6f, d / 2 + .7f, 3.6f, .3f, 1.5f);
            s.Hip("blueslate", 0, 7.25f, 0, w, d, 3.2f);
            foreach (var x in new[] { -w * .3f, w * .3f }) s.Box("brick", x, 7.2f, -1, .8f, 3.6f, .8f);
        }

        static void Barracks(WorldShape s, Random r)
        {
            Plinth(s, "ashlar", 22, 9);
            RoomWalls(s,"brick",22,9,.3f,4.2f,0,.3f,0,0);
            Windows(s, 22, 9, 1.6f, false);
            foreach (var x in new[] { -6f, 0, 6f }) Door(s, x, .3f, 4.5f, 0, 1.6f, 2.6f);
            foreach (var x in new[] { -9f, -3f, 3f, 9f }) s.Banner("banner_highland", x, 3.9f, 4.7f, 1, 2.2f);
            s.Gable("blueslate", "brick", 0, 4.5f, 0, 9, 22, 3, .5f);
        }

        static void Palace(WorldShape s, Random r)
        {
            s.Box("ashlar", 0, -8, 0, 64, 11, 42);
            Steps(s, "marble", 20, 21, 3, 10);
            s.At(V(0,0,-6),0,()=>
            {
                var lower=new List<FacadeOpening>{new FacadeOpening(0,0,3,4,6,true)};
                var upper=new List<FacadeOpening>();
                for(float x=-15;x<=15;x+=3.75f)
                {
                    if(Mathf.Abs(x)>2.8f)lower.Add(new FacadeOpening(0,x,5,1.5f,3));
                    upper.Add(new FacadeOpening(0,x,10.5f,1.5f,3));
                }
                WindowedShell(s,"marble",36,20,3,6.4f,lower);
                UpperFloor(s,36,20,36,20,3,9.4f,.30f);
                WindowedShell(s,"marble",36,20,9.4f,6.6f,upper);
            });
            for (float x = -16; x <= 16; x += 4) Column(s, "marble", x, 3, 8, 10, .7f);
            s.Box("marble", 0, 13, 6, 35, 1.6f, 6);
            s.At(V(0, 0, 6), 0, () => s.Gable("blueslate", "marble", 0, 14.6f, 0, 20, 6, 4.6f, .4f));
            Door(s,0,3,4,0,4,6,true);
            s.Hip("blueslate", 0, 16, -6, 36, 20, 5, 1.2f);
            s.At(V(0,0,-8),0,()=>RoomWalls(s,"marble",14,12,16,9,0,16,0,0));
            s.At(V(0, 0, -8), 0, () => Windows(s, 14, 12, 21));
            s.Box("gilt", 0, 24.6f, -8, 14.6f, .6f, 12.6f);
            s.Dome("gilt", 0, 25.2f, -8, 6.5f, 8);
            s.Prism("gilt", 0, 33, -8, .6f, 0, 5, 8);
            foreach (var x in new[] { -24f, 24f })
            {
                s.At(V(x,0,-4),0,()=>
                {
                    var lower=WindowOpenings(12,26,4.5f,false);
                    for(float pane=-12f/2+1.5f;pane<=12f/2-1.4f;pane+=2.6f)
                        if(Mathf.Abs(pane)>1.6f)lower.Add(new FacadeOpening(0,pane,4.5f,.9f,1.2f));
                    lower.Add(new FacadeOpening(0,0,3,2.1f,3,true));
                    WindowedShell(s,"marble",12,26,3,4.3f,lower);
                    Door(s,0,3,13,0,2.1f,3,true);
                    UpperFloor(s,12,26,12,26,3,7.3f,.30f);
                    WindowedShell(s,"marble",12,26,7.3f,4.7f,WindowOpenings(12,26,8));
                });
                s.Hip("blueslate", x, 12, -4, 12, 26, 5);
                foreach (var z in new[] { -18f, 11f })
                {
                    s.Prism("marble", x * 1.2f, 3, z, 3.2f, 3, 17, 10);
                    s.Prism("gilt", x * 1.2f, 20, z, 3.6f, 3.6f, .5f, 10);
                    s.Prism("blueslate", x * 1.2f, 20.5f, z, 3.6f, 0, 8, 10);
                }
                s.Banner("banner_highland", x * .75f, 11.5f, 9.3f, 2.6f, 7);
                Brazier(s, x * .5f, 3, 18, 1.8f);
            }
        }

        static void Observatory(WorldShape s, Random r)
        {
            s.Prism("ashlar", 0, -10, 0, 13, 11, 11, 16);
            s.HollowPrism("marble",0,1,0,8,8,16,.35f);
            for (int i = 1; i < 16; i += 2) s.At(Vector3.zero, i * 22.5f, () => Window(s, 0, 3, 7.95f, 0, 1, 3));
            Door(s, 0, 1, 7.86f, 0, 1.8f, 3);
            s.Prism("gilt", 0, 9, 0, 8.5f, 8.5f, .7f, 16);
            s.Dome("bronze", 0, 9.7f, 0, 8.1f, 8, 24, 8);
            s.Beam("charred", V(0, 16, 3), V(0, 18.1f, .2f), 1.6f);
            s.Beam("gilt", V(0, 14, 2.5f), V(0, 20, 9), .7f);
            for (int i = 0; i < 4; i++) s.At(Vector3.zero, 45 + i * 90, () => Column(s, "marble", 0, 1, 11, 6, .5f));
        }

        static void CoronationGround(WorldShape s, Random r)
        {
            for (int i = 0; i < 4; i++) s.Prism("marble", 0, i == 0 ? -4 : i * .7f, 0, 16 - i * 2.4f, 16 - i * 2.4f, i == 0 ? 4.7f : .7f, 24);
            for (int i = 0; i < 8; i++)
                s.At(Vector3.zero, i * 45 + 22.5f, () =>
                {
                    s.Taper("ashlar", 0, .7f, 14.4f, 1.4f, 1.4f, .8f, .8f, 9);
                    s.Prism("gilt", 0, 9.7f, 14.4f, .57f, 0, 1.4f, 4);
                });
            s.Box("marble", 0, 2.8f, -1, 3, .5f, 3);
            s.Box("gilt", 0, 3.3f, -1.4f, 1.6f, .7f, 1.4f);
            s.Box("gilt", 0, 4f, -2f, 1.6f, 2.4f, .3f);
        }

        static void WarEngine(WorldShape s, Random r)
        {
            foreach (var x in new[] { -2.2f, 2.2f })
            {
                s.Box("darktimber", x, .8f, 0, .5f, .5f, 8);
                s.Beam("timber", V(x, 1, -2), V(x * .4f, 6, 0), .4f);
                s.Beam("timber", V(x, 1, 2), V(x * .4f, 6, 0), .4f);
                foreach (var z in new[] { -3f, 3f }) for (int i = 0; i < 6; i++)
                    s.Beam("darktimber", V(x * 1.2f, 1, z), V(x * 1.2f, 1 + Mathf.Sin(i * Mathf.PI / 3), z + Mathf.Cos(i * Mathf.PI / 3)), .25f);
            }
            s.Beam("iron", V(-1.5f, 6, 0), V(1.5f, 6, 0), .4f);
            s.Beam("timber", V(0, 3.5f, -3), V(0, 10, 4.5f), .45f);
            s.Box("iron", 0, 2.2f, -3.2f, 1.8f, 1.6f, 1.8f);
        }

        // ---- C05 Free hearth communities: reused imperial stone, ochre, thatch ----

        static void FreeHouse(WorldShape s, Random r)
        {
            float w = 6.5f + r.Next(3), d = 7;
            Plinth(s, "ruinstone", w, d);
            RoomWalls(s,"ruinstone",w,d,.3f,1.6f,-1.2f,.3f,1.8f,2.3f);
            RoomWalls(s,"ochre",w-.15f,d-.15f,1.9f,2,-1.2f,.3f,1.8f,2.3f);
            s.Interior=WorldInteriorDesign.Residence(w,d,.35f,-1.2f);
            foreach (var x in new[] { -w / 2, w / 2 }) foreach (var z in new[] { -d / 2, d / 2 }) s.Box("timber", x, 1.9f, z, .25f, 2, .25f);
            Door(s,-1.2f,.3f,d/2,0,1.8f,2.3f,true);
            Window(s, 1.6f, 1.9f, (d-.15f)/2, 0, .9f, 1);
            Windows(s, w-.15f, d-.15f, 1.9f, false);
            s.Gable(r.Next(2) == 0 ? "thatch" : "terracotta", "ochre", 0, 3.9f, 0, w, d, w * .4f, .7f);
            s.Box("ruinstone", w * .28f, 3.6f, -1.5f, .8f, w * .4f + .8f, .8f);
            if (r.Next(2) == 0) Column(s, "marble", w / 2 + .9f, 0, 2, 1.8f, .4f);
        }

        static void AssemblyHall(WorldShape s, Random r)
        {
            s.Prism("ruinstone", 0, -4, 0, 12, 12, 4.4f, 12);
            s.HollowPrism("ochre",0,.4f,0,9,4.6f,12,.35f);
            for (int i = 0; i < 12; i++) s.At(Vector3.zero, i * 30, () => Column(s, "marble", 0, .4f, 10.8f, 4.8f, .35f));
            for (int i = 1; i < 12; i++) s.At(Vector3.zero, i * 30, () => Window(s, 0, 2, 8.75f, 0, 1.4f, 1.8f));
            Door(s, 0, .4f, 8.72f, 0, 2.8f, 3.4f);
            s.Prism("timber", 0, 5, 0, 12.2f, 12.2f, .5f, 12);
            s.Prism("thatch", 0, 5.5f, 0, 12.6f, 2.4f, 5.5f, 12);
            s.Prism("timber", 0, 11, 0, 1.8f, 1.8f, 1.4f, 8);
            s.Prism("thatch", 0, 12.4f, 0, 2.6f, 0, 2, 8);
            foreach (var x in new[] { -3.6f, 3.6f }) { s.Banner("banner_free", x, 4.8f, 11.4f, 1.6f, 3.4f); Brazier(s, x * 1.5f, .4f, 10); }
        }

        static void Palisade(WorldShape s, Random r)
        {
            for (float x = -5; x <= 5; x += .72f) s.Prism("timber", x, -2, 0, .38f, .1f, 5.4f + (float)r.NextDouble() * .5f, 5);
            s.Box("darktimber", 0, 2, -.4f, 10.4f, .25f, .2f);
        }

        static void Well(WorldShape s, Random r)
        {
            s.Prism("ashlar", 0, -1, 0, 1.8f, 1.8f, 1.9f, 10);
            s.Prism("river", 0, .8f, 0, 1.4f, 1.4f, .15f, 10);
            foreach (var x in new[] { -1.5f, 1.5f }) Post(s, x, 0, 3.2f);
            s.Gable("terracotta", "timber", 0, 3.2f, 0, 4, 2.6f, 1.1f, .3f);
        }

        // ---- C06 First empire: broken marble and serpent iconography ----

        static void RuinColumns(WorldShape s, Random r)
        {
            s.Box("ruinstone", 0, -3, 0, 22, 3.4f, 10);
            for (float x = -9; x <= 9; x += 3.6f)
                foreach (var z in new[] { -3.5f, 3.5f })
                {
                    float h = r.Next(3) == 0 ? 9 : 1.5f + (float)r.NextDouble() * 5;
                    s.Prism("ruinstone", x, .4f, z, .8f, .7f, h, 10);
                    if (h >= 9) s.Box("ruinstone", x, 9.4f, z, 2, .6f, 2);
                }
            for (int i = 0; i < 5; i++)
                s.At(V((float)r.NextDouble() * 16 - 8, .5f, (float)r.NextDouble() * 4 - 2), r.Next(360), () => s.Beam("ruinstone", V(-1.6f, .4f, 0), V(1.6f, .5f, 0), 1.2f));
        }

        static void RuinWall(WorldShape s, Random r)
        {
            for (float x = -7; x <= 7; x += 2)
            {
                float h = 1 + (float)r.NextDouble() * 6;
                s.Box("ruinstone", x, -3, 0, 2, h + 3, 1.6f);
                if (r.Next(3) == 0) s.Box("charred", x, h, 0, 1.4f, .3f, 1.2f);
            }
            for (int i = 0; i < 9; i++) s.Box("ruinstone", (float)r.NextDouble() * 14 - 7, -.4f, 1.5f + (float)r.NextDouble() * 3, 1.1f, .6f + (float)r.NextDouble(), .9f);
        }

        static void RuinArch(WorldShape s, Random r)
        {
            s.Arch("ruinstone", 0, 0, 0, 8, 5, 2.8f, 3, 2);
            s.Box("ruinstone", -5.4f, 11, 0, 2.8f, 2.4f, 3);
            s.Box("ruinstone", -3.6f, 11, 0, 1, 1.2f, 3);
            foreach (var x in new[] { -5.4f, 5.4f }) s.Box("ruinstone", x, -4, 0, 3.6f, 4.3f, 4);
        }

        static void SerpentStatue(WorldShape s, Random r)
        {
            s.Box("basalt", 0, -3, 0, 9, 4.5f, 9);
            var previous = V(3, 2, 0);
            for (int i = 1; i <= 48; i++)
            {
                float a = i * .42f, radius = 3 - i * .045f;
                var next = V(Mathf.Cos(a) * radius, 2 + i * .17f, Mathf.Sin(a) * radius);
                s.Beam("ruinstone", previous, next + (next - previous) * .25f, 1.5f - i * .012f);
                previous = next;
            }
            var head = previous + V(0, 1.2f, 0);
            s.Beam("ruinstone", previous, head, .95f);
            s.Beam("ruinstone", head, head + V(0, -.3f, 2.4f), 1.2f);
            s.Beam("gilt", head + V(-.63f, .15f, .9f), head + V(.63f, .15f, .9f), .2f);
        }

        static void VaultEntrance(WorldShape s, Random r)
        {
            s.Dome("ruinstone", 0, -.5f, -5, 11, 7, 14, 4);
            s.Box("ruinstone", 0, -3, 4.6f, 8, 3.4f, 5);
            s.Arch("marble", 0, .4f, 5.6f, 3.2f, 2.2f, 1.6f, 2.4f, 1);
            s.Box("bronze", 0, .4f, 5, 3.2f, 3.8f, .3f);
            s.Prism("gilt", 0, 5.3f, 6.85f, .5f, .5f, .15f, 8);
            foreach (var x in new[] { -4.6f, 4.6f }) s.Taper("ruinstone", x, 0, 8, 1.3f, 1.3f, .7f, .7f, 7);
        }

        public static void Build(string root)
        {
            CovenantPrefabLibraryAudit.RequireIdle();
            var folder = root + "/Buildings";
            if (!AssetDatabase.IsValidFolder(root)) throw new InvalidOperationException("Missing generated-world root: " + root);
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(root, "Buildings");
            prefabs.Clear();

            VisitDesigns((key,design,seed)=>Save(folder,key,design,seed));
            AssetDatabase.SaveAssets();
        }

        // The same seeded design registry is used for full generation and in-place finalisation.
        static void VisitDesigns(Action<string,Action<WorldShape,Random>,int> visit)
        {
            void One(string key, Action<WorldShape, Random> design) => visit(key,design,1);
            void Many(string key, Action<WorldShape, Random> design, int count = 4)
            {
                for (int i = 0; i < count; i++) visit(key+i,design,17+i*31);
            }

            Many("EmberHouse", EmberHouse, 6);
            One("Inn", Inn);
            Many("ForgeStall", ForgeStall, 2);
            One("CommunalFurnace", CommunalFurnace);
            One("EmberTemple", EmberTemple);
            One("GateArch", GateArch);
            One("CityWall", CityWall);
            One("WatchTower", WatchTower);
            One("RecordsOffice", (s, r) => Hall(s, 14, 10, "ashlar", "slate", "banner_ember", 2, true));
            One("Archive", (s, r) => Hall(s, 20, 12, "basalt", "slate", "banner_ember", 3, true));
            One("Refuge", (s, r) => Hall(s, 16, 9, "plaster", "slate", "banner_free", 1, false));
            One("MineHead", MineHead);
            Many("BurnedHouse", BurnedHouse, 3);
            One("DetentionYard", DetentionYard);
            Many("MarketStall", MarketStall, 4);
            One("Shrine", Shrine);
            One("Graves", Graves);
            Many("RiverHouse", RiverHouse);
            One("Barn", Barn);
            One("WaterMill", WaterMill);
            One("Monastery", Monastery);
            One("CouncilHall", CouncilHall);
            One("HealingHouse", (s, r) => Hall(s, 14, 9, "whitewash", "greentile", "banner_river", 1, true));
            One("Bridge", Bridge);
            One("Field", Field);
            Many("PortHouse", PortHouse, 6);
            One("Lighthouse", Lighthouse);
            One("TwinShrine", TwinShrine);
            One("Warehouse", Warehouse);
            One("CustomsPost", (s, r) => Hall(s, 12, 9, "sandstone", "terracotta", "banner_strait", 2, false));
            One("Pier", Pier);
            One("Ship", Ship);
            One("ShipFrame", ShipFrame);
            One("Fort", Fort);
            Many("Manor", Manor);
            One("Barracks", Barracks);
            One("Palace", Palace);
            One("Court", (s, r) => Hall(s, 22, 14, "marble", "blueslate", "banner_highland", 2, true));
            One("Academy", (s, r) => Hall(s, 30, 12, "brick", "blueslate", "banner_highland", 2, true));
            One("Observatory", Observatory);
            One("CoronationGround", CoronationGround);
            One("WarEngine", WarEngine);
            Many("FreeHouse", FreeHouse);
            One("AssemblyHall", AssemblyHall);
            One("Library", (s, r) => Hall(s, 18, 11, "ruinstone", "terracotta", "banner_free", 2, true));
            One("Palisade", Palisade);
            One("Well", Well);
            One("RuinColumns", RuinColumns);
            One("RuinWall", RuinWall);
            One("RuinArch", RuinArch);
            One("SerpentStatue", SerpentStatue);
            One("VaultEntrance", VaultEntrance);
        }

        internal static void VisitFloorSurfaces(Action<string,List<WorldFloorMaterials.Surface>> visit)
        {
            VisitDesigns((key,design,seed) =>
            {
                if (!IsBuilding(key)) return;
                var shape = new WorldShape(seed); design(shape,new Random(seed));
                var floors = shape.FloorSurfaces(); if (floors.Count > 0) visit(key,floors);
            });
        }

        // Existing worlds can upgrade generated prefabs in place without reassembling the map.
        [MenuItem("Covenant/World/Upgrade Building Interiors")]
        public static void UpgradeInteriors()=>UpgradeBuildings(false);

        [MenuItem("Covenant/World/Upgrade Upper Storeys")]
        public static void UpgradeUpperStoreys()=>UpgradeBuildings(true);

        static bool IsBuilding(string key)
        {
            switch(key)
            {
                case "Graves":case "Bridge":case "Field":case "Pier":case "Ship":case "ShipFrame":
                case "WarEngine":case "Well":case "RuinColumns":case "RuinWall":case "RuinArch":
                case "SerpentStatue":case "CoronationGround":case "Palisade":case "CityWall":return false;
                default:return true;
            }
        }

        [MenuItem("Covenant/World/Finalise Building Meshes")]
        public static void FinaliseBuildingMeshes()=>UpgradeBuildings(false,true);

        static void UpgradeBuildings(bool upperOnly,bool finaliseAll=false)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before upgrading building interiors.");
            CovenantPrefabLibraryAudit.RequireIdle();
            const string folder="Assets/World/Generated/Buildings";
            if(!AssetDatabase.IsValidFolder(folder))throw new InvalidOperationException("Existing generated buildings are missing.");
            string backup=Path.Combine("Logs",finaliseAll?"BuildingMeshFinalisation":"BuildingInteriorUpgrade",DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff"));
            Directory.CreateDirectory(backup);
            var upgraded=new HashSet<string>(StringComparer.Ordinal);
            var cloth=new HashSet<string>(StringComparer.Ordinal);
            var beveled=new HashSet<string>(StringComparer.Ordinal);
            void Upgrade(string key,Action<WorldShape,Random> design,int seed)
            {
                if(finaliseAll&&!IsBuilding(key))return;
                var shape=new WorldShape(seed);design(shape,new Random(seed));
                if(upperOnly&&!shape.HasUpperStorey)return;
                string prefabPath=folder+"/"+key+".prefab", meshPath=folder+"/"+key+".asset";
                var existing=AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if(existing==null)
                {
                    if(!finaliseAll&&key=="Inn")Save(folder,key,design,seed);
                    return;
                }
                if(AssetDatabase.LoadAssetAtPath<Mesh>(meshPath)==null)throw new InvalidOperationException("Missing generated mesh: "+meshPath);
                File.Copy(prefabPath,Path.Combine(backup,key+".prefab"),true);
                File.Copy(meshPath,Path.Combine(backup,key+".asset"),true);
                string interiorPath=Path.GetDirectoryName(folder)+"/Interiors/"+key+".asset";
                if(File.Exists(interiorPath))File.Copy(interiorPath,Path.Combine(backup,key+".interior.asset"),true);
                var instance=PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    var existingBody=instance.GetComponent<MeshFilter>()?.sharedMesh;
                    string existingPath=existingBody!=null?AssetDatabase.GetAssetPath(existingBody):"";
                    if(!IsBuilding(key)&&existingPath.StartsWith("Assets/World/Generated/ArchitectureBevel/",StringComparison.Ordinal))beveled.Add(key);
                    var oldFabric=instance.transform.Find("City fabric (generated)");
                    if(oldFabric!=null)
                    {
                        cloth.Add(key);
                        // The regenerated authored mesh contains the fabric again. Remove the
                        // old generated copy before restoring cloth from the new mesh.
                        UnityEngine.Object.DestroyImmediate(oldFabric.gameObject);
                    }
                    ApplyShape(folder,key,shape,instance);
                    if(PrefabUtility.SaveAsPrefabAsset(instance,prefabPath)==null)
                        throw new InvalidOperationException("Could not update prefab "+key);
                    upgraded.Add(key);
                }
                finally{PrefabUtility.UnloadPrefabContents(instance);}
            }
            void Many(string key,Action<WorldShape,Random> design,int count=4)
            {for(int i=0;i<count;i++)Upgrade(key+i,design,17+i*31);}
            if(finaliseAll)VisitDesigns(Upgrade);
            else
            {
            Many("EmberHouse",EmberHouse,6);Many("PortHouse",PortHouse,6);Many("Manor",Manor);
            if(upperOnly)
            {
                Upgrade("RecordsOffice",(s,r)=>Hall(s,14,10,"ashlar","slate","banner_ember",2,true),1);
                Upgrade("Archive",(s,r)=>Hall(s,20,12,"basalt","slate","banner_ember",3,true),1);
                Upgrade("CustomsPost",(s,r)=>Hall(s,12,9,"sandstone","terracotta","banner_strait",2,false),1);
                Upgrade("Court",(s,r)=>Hall(s,22,14,"marble","blueslate","banner_highland",2,true),1);
                Upgrade("Academy",(s,r)=>Hall(s,30,12,"brick","blueslate","banner_highland",2,true),1);
                Upgrade("Library",(s,r)=>Hall(s,18,11,"ruinstone","terracotta","banner_free",2,true),1);
                Upgrade("Palace",Palace,1);
            }
            else
            {
                Many("RiverHouse",RiverHouse);Many("FreeHouse",FreeHouse);
                Many("MarketStall",MarketStall);Many("ForgeStall",ForgeStall,2);
                Upgrade("Warehouse",Warehouse,1);Upgrade("Inn",Inn,1);
            }
            }
            AssetDatabase.SaveAssets();
            if(cloth.Count>0)CovenantCityClothRebuild.RebuildSelected(cloth);
            if(beveled.Count>0)CovenantBuildingBevel.RebuildSelected(beveled);
            int repaired=CovenantBuildingSurfaceRepair.RepairLoadedMeshes(upgraded);
            Debug.Log((finaliseAll?"Building meshes finalised":upperOnly?"Upper storeys":"Building interiors")+" updated in place; buildings: "+upgraded.Count+
                "; repaired mesh overrides: "+repaired+"; backup: "+backup);
        }

        static Mesh PersistMesh(Mesh mesh,string path)
        {
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing==null){AssetDatabase.CreateAsset(mesh,path);return mesh;}
            EditorUtility.CopySerialized(mesh,existing);
            EditorUtility.SetDirty(existing);UnityEngine.Object.DestroyImmediate(mesh);return existing;
        }

        static Material[] Materials(string root,string[] names)
        {
            var result=new Material[names.Length];
            for(int i=0;i<names.Length;i++)
            {
                result[i]=AssetDatabase.LoadAssetAtPath<Material>(root+"/Materials/"+names[i]+".mat");
                if(result[i]==null)throw new InvalidOperationException("Missing generated material "+names[i]);
            }
            return result;
        }

        static void ApplyShape(string folder,string key,WorldShape shape,GameObject instance)
        {
            string root=Path.GetDirectoryName(folder).Replace('\\','/');
            WorldFloorMaterials.Ensure(root);
            var shell=shape.ToMesh(IsBuilding(key)?key+" finalised":key,out var names,IsBuilding(key));
            var shellMaterials=Materials(root,names);
            var mesh=PersistMesh(shell,folder+"/"+key+".asset");
            if(!instance.TryGetComponent<MeshFilter>(out var filter))filter=instance.AddComponent<MeshFilter>();
            if(!instance.TryGetComponent<MeshRenderer>(out var renderer))renderer=instance.AddComponent<MeshRenderer>();
            if(!instance.TryGetComponent<MeshCollider>(out var collider))collider=instance.AddComponent<MeshCollider>();
            filter.sharedMesh=mesh;renderer.sharedMaterials=shellMaterials;
            collider.sharedMesh=null;collider.sharedMesh=mesh;
            var renderers=new List<Renderer>{renderer};

            if(shape.Interior!=null)
            {
                if(!instance.TryGetComponent<BuildingInterior>(out var layout))layout=instance.AddComponent<BuildingInterior>();
                shape.Interior.Bind(layout);
                if(shape.Interior.Kind!=BuildingInterior.Use.Shop&&shape.Interior.Kind!=BuildingInterior.Use.Workshop)
                {
                    string interiorFolder=root+"/Interiors";
                    if(!AssetDatabase.IsValidFolder(interiorFolder))AssetDatabase.CreateFolder(root,"Interiors");
                    var furniture=shape.Interior.Furniture.ToMesh(key+" furnishings",out var furnitureNames);
                    var furnitureMaterials=Materials(root,furnitureNames);
                    var furnitureMesh=PersistMesh(furniture,interiorFolder+"/"+key+".asset");
                    var existing=instance.transform.Find("Generated furnishings");
                    var child=existing!=null?existing.gameObject:new GameObject("Generated furnishings");
                    child.transform.SetParent(instance.transform,false);
                    if(!child.TryGetComponent<MeshFilter>(out var childFilter))childFilter=child.AddComponent<MeshFilter>();
                    if(!child.TryGetComponent<MeshRenderer>(out var childRenderer))childRenderer=child.AddComponent<MeshRenderer>();
                    if(!child.TryGetComponent<MeshCollider>(out var childCollider))childCollider=child.AddComponent<MeshCollider>();
                    childFilter.sharedMesh=furnitureMesh;childRenderer.sharedMaterials=furnitureMaterials;
                    childCollider.sharedMesh=null;childCollider.sharedMesh=furnitureMesh;
                    GameObjectUtility.SetStaticEditorFlags(child,StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic);
                    renderers.Add(childRenderer);
                }
            }
            if(!instance.TryGetComponent<LODGroup>(out var group))group=instance.AddComponent<LODGroup>();
            group.SetLODs(new[]{new LOD(.012f,renderers.ToArray())});group.RecalculateBounds();
            // Hollow interiors should not act like the former solid occluder.
            var flags=StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic;
            if(shape.Interior==null&&!shape.HasUpperStorey&&!shape.HasWindowPortals)flags|=StaticEditorFlags.OccluderStatic;
            GameObjectUtility.SetStaticEditorFlags(instance,flags);
        }

        static void Save(string folder, string key, Action<WorldShape, Random> design, int seed)
        {
            var shape=new WorldShape(seed);design(shape,new Random(seed));
            var instance=new GameObject(key);
            try
            {
                ApplyShape(folder,key,shape,instance);
                prefabs[key]=PrefabUtility.SaveAsPrefabAsset(instance,folder+"/"+key+".prefab");
            }
            finally{UnityEngine.Object.DestroyImmediate(instance);}
        }
    }
}
