using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Covenant.WorldBuilding
{
    /// <summary>Accumulates flat-shaded geometry, one submesh per material, with UVs in metres.</summary>
    public sealed class WorldShape
    {
        readonly WorldMeshFinalizer finalizer = new WorldMeshFinalizer();
        Matrix4x4 matrix = Matrix4x4.identity;
        readonly int timberSeed;
        int timberSerial;
        public const int TimberProfileCount = 16;
        public WorldShape(int timberSeed = 0) { this.timberSeed=timberSeed; }
        internal WorldInteriorDesign Interior { get; set; }
        internal bool HasUpperStorey { get; set; }
        readonly List<WorldFloorMaterials.Surface> floors = new List<WorldFloorMaterials.Surface>();
        internal void FloorSurface(string material, float x, float y, float z, float w, float d)
        {
            if(w<=.001f||d<=.001f)return;
            floors.Add(new WorldFloorMaterials.Surface(material,
                matrix.MultiplyPoint3x4(V(x-w/2,y,z-d/2)), matrix.MultiplyPoint3x4(V(x+w/2,y,z-d/2)),
                matrix.MultiplyPoint3x4(V(x-w/2,y,z+d/2))));
        }
        internal List<WorldFloorMaterials.Surface> FloorSurfaces()
        {
            string ground = Interior != null && Interior.Kind == BuildingInterior.Use.Residence ? WorldFloorMaterials.Boards : WorldFloorMaterials.Stone;
            return floors.Select(f => f.Material == WorldFloorMaterials.Ground ? f.WithMaterial(ground) : f).ToList();
        }

        public void At(Vector3 position, float yaw, Action build)
        {
            var previous = matrix;
            matrix = previous * Matrix4x4.TRS(position, Quaternion.Euler(0, yaw, 0), Vector3.one);
            build();
            matrix = previous;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Winding is corrected so the face points along 'outward'.
        public void Face(string material, Vector3 outward, params Vector3[] points)
        {
            var p = points.Select(q => matrix.MultiplyPoint3x4(q)).ToArray();
            var normal = Vector3.zero;
            for (int i = 0; i < p.Length; i++) normal += Vector3.Cross(p[i], p[(i + 1) % p.Length]);
            if (normal.sqrMagnitude < 1e-8f) return;
            if (Vector3.Dot(normal, matrix.MultiplyVector(outward)) < 0) { Array.Reverse(p); normal = -normal; }
            normal.Normalize();
            var tangent = Vector3.Cross(normal, Vector3.up);
            tangent = tangent.sqrMagnitude < .01f ? Vector3.right : tangent.normalized;
            var bitangent = Vector3.Cross(tangent, normal);
            Add(material, p, p.Select(q => new Vector2(Vector3.Dot(q, tangent), Vector3.Dot(q, bitangent))).ToArray());
        }

        void Add(string material, Vector3[] p, Vector2[] uv) => finalizer.Add(material,p,uv);

        public void WindowPortal(float width,float height) => finalizer.Portal(matrix,width,height);
        internal bool HasWindowPortals => finalizer.HasPortals;

        /// <summary>Eight corners: bottom ring 0-3 then matching top ring 4-7.</summary>
        public void Hexa(string material, params Vector3[] c)
        {
            int first=finalizer.FaceCount;
            var centre = c.Aggregate(Vector3.zero, (a, b) => a + b) / 8;
            void Side(int a, int b, int d, int e) => Face(material, (c[a] + c[b] + c[d] + c[e]) / 4 - centre, c[a], c[b], c[d], c[e]);
            Side(0, 1, 2, 3); Side(4, 5, 6, 7);
            Side(0, 1, 5, 4); Side(1, 2, 6, 5); Side(2, 3, 7, 6); Side(3, 0, 4, 7);
            finalizer.RegisterSolid(first,material);
        }

        /// <summary>Box given by the centre of its base.</summary>
        public void Box(string material, float x, float y, float z, float w, float h, float d)
        {
            // Only elongated stock is timber: preserve floors, counters, doors and wall panels.
            if(IsTimber(material) && w>0 && h>0 && d>0)
            {
                float longest=Mathf.Max(w,Mathf.Max(h,d)), middle=w+h+d-longest-Mathf.Min(w,Mathf.Min(h,d));
                if(longest>=middle*2.3f && middle<=.9f)
                {
                    var center=V(x,y+h/2,z);
                    if(longest==w) RoughTimber(material,center-V(w/2,0,0),center+V(w/2,0,0),Vector3.forward,Vector3.up,d/2,h/2);
                    else if(longest==h) RoughTimber(material,center-V(0,h/2,0),center+V(0,h/2,0),Vector3.right,Vector3.forward,w/2,d/2);
                    else RoughTimber(material,center-V(0,0,d/2),center+V(0,0,d/2),Vector3.right,Vector3.up,w/2,h/2);
                    return;
                }
            }
            Taper(material,x,y,z,w,d,w,d,h);
        }

        static bool IsTimber(string material)=>material=="timber"||material=="darktimber"||material=="charred";

        // Four independent profile attributes give sixteen real cross-section/silhouette patterns.
        // A full cycle guarantees no profile repeats within any consecutive sixteen stock pieces.
        void RoughTimber(string material,Vector3 from,Vector3 to,Vector3 side,Vector3 up,float halfWidth,float halfDepth)
        {
            float length=Vector3.Distance(from,to);
            if(length<.0001f||halfWidth<=0||halfDepth<=0)return;
            Vector3 axis=(to-from)/length;
            int variant=(timberSeed+timberSerial++)&15;
            float hand=(variant&1)==0?1:-1, bow=(variant&2)==0?1:-1;
            float taper=(variant&4)==0?1:-1;
            bool heavyWane=(variant&8)!=0;
            float trim=heavyWane ? .18f : .08f;
            const int rings=5, sides=8;
            var points=new Vector3[rings,sides];
            for(int r=0;r<rings;r++)
            {
                float t=r/(float)(rings-1), interior=Mathf.Sin(t*Mathf.PI);
                // Preserve the end centers, allowing only modest inward taper, edge loss and slight mid-span curvature.
                Vector3 centre=Vector3.Lerp(from,to,t)+side*(halfWidth*.055f*bow*interior)+up*(halfDepth*.035f*hand*interior);
                float w=halfWidth*(1-.065f*(taper>0?t:1-t)*interior);
                float d=halfDepth*(1-.05f*(taper>0?1-t:t)*interior);
                float twist=hand*1.6f*interior;
                var turn=Quaternion.AngleAxis(twist,axis);
                Vector3 a=turn*side,b=turn*up;
                float loss=Mathf.Clamp(trim*(.82f+.18f*Mathf.Sin((r+variant)*1.29f)),.04f,.24f);
                float other=.045f+.02f*Mathf.Abs(Mathf.Sin((variant+1)*.7f+r));
                float left=hand>0?loss:other,right=hand>0?other:loss;
                float low=bow>0?loss:other,high=bow>0?other:loss;
                Vector2[] ring={new Vector2(-1+left,-1),new Vector2(1-right,-1),
                    new Vector2(1,-1+low),new Vector2(1,1-high),new Vector2(1-right,1),
                    new Vector2(-1+left,1),new Vector2(-1,1-high),new Vector2(-1,-1+low)};
                for(int i=0;i<sides;i++)points[r,i]=centre+a*(ring[i].x*w)+b*(ring[i].y*d);
            }
            float phase=(variant*.371f)%1f*2f;
            for(int r=0;r<rings-1;r++)for(int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;
                Vector3 a=points[r,i],b=points[r,j],c=points[r+1,j],d=points[r+1,i];
                Vector3 outward=(a+b+c+d)/4-Vector3.Lerp(from,to,(r+.5f)/(rings-1));
                Vector3 across=Vector3.Cross(axis,outward).normalized;
                TimberFace(material,outward,across,axis,from,phase,a,b,c,d);
            }
            var start=new Vector3[sides];var end=new Vector3[sides];
            for(int i=0;i<sides;i++){start[i]=points[0,i];end[i]=points[rings-1,i];}
            TimberFace(material,-axis,side,up,from,phase,start);
            TimberFace(material,axis,side,up,to,phase,end);
        }

        void TimberFace(string material,Vector3 outward,Vector3 across,Vector3 along,Vector3 origin,float phase,params Vector3[] points)
        {
            var p=points.Select(q=>matrix.MultiplyPoint3x4(q)).ToArray();
            var uv=points.Select(q=>new Vector2(Vector3.Dot(q-origin,across)+phase,Vector3.Dot(q-origin,along)+phase)).ToArray();
            Vector3 normal=Vector3.zero;
            for(int i=0;i<p.Length;i++)normal+=Vector3.Cross(p[i],p[(i+1)%p.Length]);
            if(normal.sqrMagnitude<1e-8f)return;
            if(Vector3.Dot(normal,matrix.MultiplyVector(outward))<0){Array.Reverse(p);Array.Reverse(uv);}
            Add(material,p,uv);
        }

        public void Taper(string material, float x, float y, float z, float w, float d, float topW, float topD, float h)
        {
            float a = w / 2, b = d / 2, c = topW / 2, e = topD / 2;
            Hexa(material,
                V(x - a, y, z - b), V(x + a, y, z - b), V(x + a, y, z + b), V(x - a, y, z + b),
                V(x - c, y + h, z - e), V(x + c, y + h, z - e), V(x + c, y + h, z + e), V(x - c, y + h, z + e));
        }

        // Four tapered wall sections meet at mitred corners; the interior is air.
        public void HollowTaper(string material,float x,float y,float z,float w,float d,float topW,float topD,float h,float thickness)
        {
            Vector3 Corner(int i,float height,float width,float depth)
            {
                return V(x+((i==1||i==2)?1:-1)*width/2,height,z+(i>=2?1:-1)*depth/2);
            }
            for(int i=0;i<4;i++)
            {
                int j=(i+1)%4;
                Hexa(material,Corner(i,y,w,d),Corner(j,y,w,d),Corner(j,y,w-2*thickness,d-2*thickness),Corner(i,y,w-2*thickness,d-2*thickness),
                    Corner(i,y+h,topW,topD),Corner(j,y+h,topW,topD),Corner(j,y+h,topW-2*thickness,topD-2*thickness),Corner(i,y+h,topW-2*thickness,topD-2*thickness));
            }
        }

        public void HollowPrism(string material,float x,float y,float z,float radius,float height,int sides,float thickness)
        {
            Vector3 Corner(int i,float r,float level)
            {
                float a=(i+.5f)*Mathf.PI*2/sides;
                return V(x+Mathf.Sin(a)*r,level,z+Mathf.Cos(a)*r);
            }
            for(int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;
                Hexa(material,Corner(i,radius,y),Corner(j,radius,y),Corner(j,radius-thickness,y),Corner(i,radius-thickness,y),
                    Corner(i,radius,y+height),Corner(j,radius,y+height),Corner(j,radius-thickness,y+height),Corner(i,radius-thickness,y+height));
            }
        }

        /// <summary>A square beam between two points.</summary>
        public void Beam(string material, Vector3 from, Vector3 to, float thickness)
        {
            var axis = (to - from).normalized;
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.forward : Vector3.up).normalized * (thickness / 2);
            var up = Vector3.Cross(side, axis).normalized * (thickness / 2);
            if(IsTimber(material))
            {
                RoughTimber(material,from,to,side.normalized,up.normalized,thickness/2,thickness/2);
                return;
            }
            Hexa(material, from - side - up, from + side - up, from + side + up, from - side + up,
                to - side - up, to + side - up, to + side + up, to - side + up);
        }

        public void Prism(string material, float x, float y, float z, float radius, float topRadius, float height, int sides)
        {
            int first=finalizer.FaceCount;
            var centre = V(x, y + height / 2, z);
            var bottom = new Vector3[sides];
            var top = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i + .5f) * Mathf.PI * 2 / sides;
                var dir = V(Mathf.Sin(a), 0, Mathf.Cos(a));
                bottom[i] = V(x, y, z) + dir * radius;
                top[i] = V(x, y + height, z) + dir * topRadius;
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                var mid = (bottom[i] + bottom[j] + top[i] + top[j]) / 4;
                Face(material, mid - centre, bottom[i], bottom[j], top[j], top[i]);
            }
            Face(material, Vector3.down, bottom);
            if (topRadius > 0) Face(material, Vector3.up, top);
            finalizer.RegisterSolid(first,material);
        }

        public void Dome(string material, float x, float y, float z, float radius, float height, int sides = 20, int rings = 6)
        {
            var centre = V(x, y, z);
            Vector3 Point(int i, int r)
            {
                float a = i * Mathf.PI * 2 / sides, e = r * Mathf.PI / 2 / rings;
                return centre + V(Mathf.Sin(a) * Mathf.Cos(e) * radius, Mathf.Sin(e) * height, Mathf.Cos(a) * Mathf.Cos(e) * radius);
            }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    Vector3 a = Point(i, r), b = Point(i + 1, r), c = Point(i + 1, r + 1), d = Point(i, r + 1);
                    var outward = (a + b + c + d) / 4 - centre;
                    if (r == rings - 1) Face(material, outward, a, b, c);
                    else Face(material, outward, a, b, c, d);
                }
        }

        /// <summary>Pitched roof with its ridge along Z and triangular gable walls.</summary>
        public void Gable(string roof, string wall, float x, float y, float z, float w, float d, float rise, float eave = .5f)
        {
            float half = w / 2, over = half + eave, length = d / 2 + eave, drop = rise * eave / half, t = .18f;
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 low = V(x + side * over, y - drop, z), high = V(x, y + rise, z), back = V(0, 0, length), lift = V(0, t, 0);
                Hexa(roof, low - back, high - back, high + back, low + back,
                    low - back + lift, high - back + lift, high + back + lift, low + back + lift);
            }
            foreach (int end in new[] { -1, 1 })
                Face(wall, V(0, 0, end), V(x - half, y, z + end * d / 2), V(x + half, y, z + end * d / 2), V(x, y + rise, z + end * d / 2));
            Box("darktimber", x, y + rise + .05f, z, .25f, .22f, length * 2);
        }

        public void Hip(string roof, float x, float y, float z, float w, float d, float rise, float eave = .7f)
        {
            float a = w / 2 + eave, b = d / 2 + eave, ridge = Mathf.Max(0, b - a), ridgeX = Mathf.Max(0, a - b);
            Hexa(roof, V(x - a, y, z - b), V(x + a, y, z - b), V(x + a, y, z + b), V(x - a, y, z + b),
                V(x - ridgeX, y + rise, z - ridge), V(x + ridgeX, y + rise, z - ridge),
                V(x + ridgeX, y + rise, z + ridge), V(x - ridgeX, y + rise, z + ridge));
        }

        /// <summary>Walk-through arch spanning X, with a flat top.</summary>
        public void Arch(string material, float x, float y, float z, float span, float spring, float pier, float depth, float crown = 1.2f)
        {
            float r = span / 2, top = y + spring + r + crown, d = depth / 2;
            foreach (int side in new[] { -1, 1 })
                Box(material, x + side * (r + pier / 2), y, z, pier, spring + r + crown, depth);
            const int steps = 12;
            for (int i = 0; i < steps; i++)
            {
                float a0 = Mathf.PI * i / steps, a1 = Mathf.PI * (i + 1) / steps;
                float x0 = x - Mathf.Cos(a0) * r, x1 = x - Mathf.Cos(a1) * r;
                float y0 = y + spring + Mathf.Sin(a0) * r, y1 = y + spring + Mathf.Sin(a1) * r;
                Hexa(material, V(x0, y0, z - d), V(x1, y1, z - d), V(x1, y1, z + d), V(x0, y0, z + d),
                    V(x0, top, z - d), V(x1, top, z - d), V(x1, top, z + d), V(x0, top, z + d));
            }
        }

        /// <summary>Double-sided hanging cloth with 0-1 UVs, facing +Z.</summary>
        public void Banner(string material, float x, float y, float z, float w, float h)
        {
            Vector3 P(float px, float py, float pz) => matrix.MultiplyPoint3x4(V(px, py, pz));
            var uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            float l = x - w / 2, r = x + w / 2;
            Add(material, new[] { P(r, y - h, z + .02f), P(r, y, z + .02f), P(l, y, z + .02f), P(l, y - h, z + .02f) }, uv);
            Add(material, new[] { P(l, y - h, z - .02f), P(l, y, z - .02f), P(r, y, z - .02f), P(r, y - h, z - .02f) }, uv);
            Box("darktimber", x, y, z, w + .4f, .12f, .12f);
        }

        public Mesh ToMesh(string name, out string[] materials,bool finalise=false)
        {
            var mesh = finalizer.Bake(name,out materials,finalise||HasWindowPortals);
            materials = WorldFloorMaterials.Partition(mesh,materials,FloorSurfaces(),out _);
            return mesh;
        }
    }
}
