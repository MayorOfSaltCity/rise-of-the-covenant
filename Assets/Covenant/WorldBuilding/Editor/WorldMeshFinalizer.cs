using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Covenant.WorldBuilding
{
    /// <summary>Editor-side polygon CSG for authored convex building stock. Stores the
    /// original material and metre UVs through clipping; does not union transparent surfaces.</summary>
    internal sealed class WorldMeshFinalizer
    {
        const float Epsilon=.0001f, Probe=.0005f;
        struct Point
        {
            public Vector3 P;
            public Vector2 UV;
            public Point(Vector3 p,Vector2 uv){P=p;UV=uv;}
            public static Point Lerp(Point a,Point b,float t)=>new Point(Vector3.LerpUnclamped(a.P,b.P,t),Vector2.LerpUnclamped(a.UV,b.UV,t));
        }
        sealed class Surface
        {
            public string Material;
            public Vector3 Normal;
            public List<Point> Points;
            public Volume Owner;
        }
        sealed class Volume
        {
            public readonly List<Plane> Planes=new List<Plane>();
            public readonly List<Surface> Faces=new List<Surface>();
            public readonly List<Volume> Holes=new List<Volume>();
            public Bounds Bounds;
            public int Order;
        }
        readonly List<Surface> faces=new List<Surface>();
        readonly List<Volume> solids=new List<Volume>(),portals=new List<Volume>();
        public int FaceCount=>faces.Count;
        public bool HasPortals=>portals.Count!=0;
        static bool Wall(string m)=>m=="ashlar"||m=="basalt"||m=="sandstone"||m=="ruinstone"||m=="brick"||m=="cobble"||m=="marble"||m=="plaster"||m=="whitewash"||m=="ochre";
        static bool Opaque(string m)=>Wall(m)||m=="timber"||m=="darktimber"||m=="charred"||m=="slate"||m=="blueslate"||m=="terracotta"||m=="greentile"||m=="thatch"||m=="iron"||m=="bronze"||m=="gilt";
        static Bounds BoundsOf(List<Point> points)
        {
            var b=new Bounds(points[0].P,Vector3.zero);
            foreach(var p in points)b.Encapsulate(p.P);
            b.Expand(Probe*2);return b;
        }
        static Vector3 Normal(List<Point> p)
        {
            Vector3 n=Vector3.zero;
            for(int i=1;i+1<p.Count;i++)n+=Vector3.Cross(p[i].P-p[0].P,p[i+1].P-p[0].P);
            return n.normalized;
        }
        static bool Valid(List<Point> p)=>p.Count>=3&&Normal(p).sqrMagnitude>.5f;
        public void Add(string material,Vector3[] p,Vector2[] uv)
        {
            var points=new List<Point>(p.Length);
            for(int i=0;i<p.Length;i++)points.Add(new Point(p[i],uv[i]));
            if(Valid(points))faces.Add(new Surface{Material=material,Normal=Normal(points),Points=points});
        }
        static Volume MakeVolume(List<Surface> surfaces,int order)
        {
            if(surfaces.Count<4)return null;
            var points=surfaces.SelectMany(f=>f.Points).ToList();
            var v=new Volume{Bounds=BoundsOf(points),Order=order};
            if(v.Bounds.size.x<Probe*3||v.Bounds.size.y<Probe*3||v.Bounds.size.z<Probe*3)return null;
            foreach(var f in surfaces)
            {
                var plane=new Plane(f.Normal,f.Points[0].P);
                if(f.Points.Any(p=>Mathf.Abs(plane.GetDistanceToPoint(p.P))>Probe)||
                   points.Any(p=>plane.GetDistanceToPoint(p.P)>Probe))return null;
                v.Planes.Add(plane);v.Faces.Add(f);
            }
            // A non-zero interior is required; a collapsed primitive is only a surface.
            var center=points.Aggregate(Vector3.zero,(sum,p)=>sum+p.P)/points.Count;
            if(v.Planes.Any(p=>p.GetDistanceToPoint(center)>=-Epsilon))return null;
            return v;
        }
        public void RegisterSolid(int first,string material)
        {
            if(!Opaque(material))return;
            var volume=MakeVolume(faces.GetRange(first,faces.Count-first),solids.Count);
            if(volume==null)return;
            foreach(var f in volume.Faces)f.Owner=volume;
            solids.Add(volume);
        }
        static Surface Planar(string material,Vector3 normal,List<Point> points,Volume owner)
        {
            var tangent=Vector3.Cross(normal,Vector3.up);
            tangent=tangent.sqrMagnitude<.01f?Vector3.right:tangent.normalized;
            var bitangent=Vector3.Cross(tangent,normal);
            return new Surface{Material=material,Normal=normal,Owner=owner,
                Points=points.Select(p=>new Point(p.P,new Vector2(Vector3.Dot(p.P,tangent),Vector3.Dot(p.P,bitangent)))).ToList()};
        }
        public void Portal(Matrix4x4 matrix,float width,float height)
        {
            // Local +Z faces outside. Cut beyond the entire wall thickness, not into
            // furniture or glass. Slight overlap under the frame conceals the jamb seam.
            float x=width/2-.001f, y=.001f, h=height-.001f;
            if(x<=0||h<=y)return;
            Vector3 P(float a,float b,float c)=>matrix.MultiplyPoint3x4(new Vector3(a,b,c));
            var p=new[]{P(-x,y,-1.2f),P(x,y,-1.2f),P(x,y,.45f),P(-x,y,.45f),
                P(-x,h,-1.2f),P(x,h,-1.2f),P(x,h,.45f),P(-x,h,.45f)};
            Vector3 center=p.Aggregate(Vector3.zero,(sum,q)=>sum+q)/8;
            var f=new List<Surface>();
            void Side(int a,int b,int c,int d)
            {
                var points=new[]{p[a],p[b],p[c],p[d]}.Select(q=>new Point(q,Vector2.zero)).ToList();
                var n=Normal(points);
                if(Vector3.Dot(n,points[0].P-center)<0){points.Reverse();n=-n;}
                f.Add(Planar("",n,points,null));
            }
            Side(0,1,2,3);Side(4,5,6,7);Side(0,1,5,4);Side(1,2,6,5);Side(2,3,7,6);Side(3,0,4,7);
            var hole=MakeVolume(f,portals.Count);
            if(hole!=null)portals.Add(hole);
        }

        // Split exactly at the plane; the probe is used only to decide which side
        // of coincident faces is covered, not to move the cut geometry.
        static void Split(List<Point> polygon,Plane plane,float shift,out List<Point> inside,out List<Point> outside)
        {
            inside=new List<Point>();outside=new List<Point>();
            if(polygon.Count==0)return;
            Point a=polygon[polygon.Count-1];float da=plane.GetDistanceToPoint(a.P);
            if(Mathf.Abs(da)<Epsilon)da=0;
            bool ia=da<=0;
            // Coplanar polygons are classified by a directional probe. For crossing
            // polygons the intersection remains on the real plane.
            bool coplanar=polygon.All(p=>Mathf.Abs(plane.GetDistanceToPoint(p.P))<Epsilon);
            if(coplanar){(shift<=0?inside:outside).AddRange(polygon);return;}
            foreach(var b in polygon)
            {
                float db=plane.GetDistanceToPoint(b.P);if(Mathf.Abs(db)<Epsilon)db=0;
                bool ib=db<=0;
                if(ia!=ib)
                {
                    var p=Point.Lerp(a,b,da/(da-db));
                    inside.Add(p);outside.Add(p);
                }
                (ib?inside:outside).Add(b);a=b;da=db;ia=ib;
            }
            Clean(inside);Clean(outside);
        }
        static void Clean(List<Point> p)
        {
            for(int i=p.Count-1;i>=0&&p.Count>1;i--)
                if((p[i].P-p[(i+1)%p.Count].P).sqrMagnitude<Epsilon*Epsilon)p.RemoveAt(i);
        }
        static List<Point> Partition(List<Point> polygon,Volume volume,Vector3 probe,List<List<Point>> outside)
        {
            var remainder=polygon;
            foreach(var plane in volume.Planes)
            {
                Split(remainder,plane,Vector3.Dot(plane.normal,probe),out var inside,out var cut);
                if(outside!=null&&Valid(cut))outside.Add(cut);
                remainder=inside;
                if(!Valid(remainder))return null;
            }
            return remainder;
        }
        static List<List<Point>> Subtract(List<List<Point>> polygons,Volume volume,Vector3 probe)
        {
            var result=new List<List<Point>>();
            foreach(var polygon in polygons)
            {
                if(!BoundsOf(polygon).Intersects(volume.Bounds)){result.Add(polygon);continue;}
                var cut=new List<List<Point>>();
                var inside=Partition(polygon,volume,probe,cut);
                if(inside==null)result.Add(polygon);else result.AddRange(cut);
            }
            return result;
        }
        static bool HasInteriorOverlap(Volume solid,Volume hole)
        {
            if(!solid.Bounds.Intersects(hole.Bounds))return false;
            // Window cutters have a long depth, so at least one face crosses the wall.
            foreach(var f in solid.Faces)
                if(Partition(f.Points,hole,-f.Normal*Probe,null)!=null)return true;
            foreach(var f in hole.Faces)
                if(Partition(f.Points,solid,-f.Normal*Probe,null)!=null)return true;
            return false;
        }
        IEnumerable<Surface> CutSurfaces()
        {
            foreach(var solid in solids)
                if(Wall(solid.Faces[0].Material))
                    foreach(var hole in portals)
                        if(HasInteriorOverlap(solid,hole))solid.Holes.Add(hole);
            foreach(var f in faces)
            {
                var polys=new List<List<Point>>{f.Points};
                if(f.Owner!=null)foreach(var hole in f.Owner.Holes)polys=Subtract(polys,hole,-f.Normal*Probe);
                foreach(var p in polys)yield return new Surface{Material=f.Material,Normal=f.Normal,Owner=f.Owner,Points=p};
            }
            // Generate real head, sill and jamb surfaces with the host wall material.
            // The two depth caps are outside an ordinary wall and clip away.
            foreach(var solid in solids)
                foreach(var hole in solid.Holes)
                    foreach(var side in hole.Faces)
                    {
                        var p=Partition(side.Points,solid,side.Normal*Probe,null);
                        if(p==null)continue;
                        p.Reverse();
                        var polys=new List<List<Point>>{p};
                        foreach(var other in solid.Holes)if(other!=hole)polys=Subtract(polys,other,side.Normal*Probe);
                        foreach(var part in polys)yield return Planar(solid.Faces[0].Material,-side.Normal,part,solid);
                    }
        }
        IEnumerable<Surface> Visible()
        {
            foreach(var f in CutSurfaces())
            {
                if(!Opaque(f.Material)){yield return f;continue;}
                var polys=new List<List<Point>>{f.Points};
                var bounds=BoundsOf(f.Points);
                foreach(var solid in solids)
                {
                    if(solid==f.Owner||!bounds.Intersects(solid.Bounds))continue;
                    // Same-facing, duplicate coplanar faces get one deterministic owner.
                    bool duplicate=f.Owner!=null&&solid.Order>f.Owner.Order&&solid.Planes.Any(p=>
                        Vector3.Dot(p.normal,f.Normal)>.9999f&&Mathf.Abs(p.GetDistanceToPoint(f.Points[0].P))<Epsilon);
                    Vector3 probe=f.Normal*(duplicate?-Probe:Probe);
                    var next=new List<List<Point>>();
                    foreach(var polygon in polys)
                    {
                        if(!BoundsOf(polygon).Intersects(solid.Bounds)){next.Add(polygon);continue;}
                        var outside=new List<List<Point>>();
                        var covered=Partition(polygon,solid,probe,outside);
                        if(covered==null){next.Add(polygon);continue;}
                        next.AddRange(outside);
                        // A wall's negative window volume is air, not an occluder.
                        var remaining=new List<List<Point>>{covered};
                        foreach(var hole in solid.Holes)
                        {
                            var rest=new List<List<Point>>();
                            foreach(var part in remaining)
                            {
                                var notHole=new List<List<Point>>();
                                var opening=Partition(part,hole,probe,notHole);
                                if(opening==null)rest.Add(part);
                                else{next.Add(opening);rest.AddRange(notHole);}
                            }
                            remaining=rest;
                        }
                    }
                    polys=next;if(polys.Count==0)break;
                }
                foreach(var p in polys)yield return new Surface{Material=f.Material,Normal=f.Normal,Owner=f.Owner,Points=p};
            }
        }

        static int Q(float x)=>Mathf.RoundToInt(x/Epsilon);
        static (int,int,int) PositionKey(Vector3 p)=>(Q(p.x),Q(p.y),Q(p.z));
        // Insert the existing endpoints of intersecting surface edges into longer
        // edges (T junctions), before triangulation. Sharp normals and UV seams
        // remain independent vertex attributes at a shared geometric position.
        static List<Point> Stitch(List<Point> polygon,Vector3[][] sorted)
        {
            var result=new List<Point>();
            for(int i=0;i<polygon.Count;i++)
            {
                var a=polygon[i];var b=polygon[(i+1)%polygon.Count];result.Add(a);
                Vector3 delta=b.P-a.P;float len=delta.sqrMagnitude;if(len<Epsilon*Epsilon)continue;
                int axis=Mathf.Abs(delta.x)>=Mathf.Abs(delta.y)?0:1;
                if(Mathf.Abs(delta.z)>Mathf.Abs(delta[axis]))axis=2;
                var points=sorted[axis];
                float low=Mathf.Min(a.P[axis],b.P[axis])-Epsilon,high=Mathf.Max(a.P[axis],b.P[axis])+Epsilon;
                int l=0,r=points.Length;
                while(l<r){int mid=(l+r)/2;if(points[mid][axis]<low)l=mid+1;else r=mid;}
                var cuts=new List<float>();
                for(int j=l;j<points.Length&&points[j][axis]<=high;j++)
                {
                    var p=points[j];float t=Vector3.Dot(p-a.P,delta)/len;
                    if(t<=0||t>=1||(p-a.P).sqrMagnitude<Epsilon*Epsilon||(p-b.P).sqrMagnitude<Epsilon*Epsilon)continue;
                    if((p-(a.P+t*delta)).sqrMagnitude<Epsilon*Epsilon)cuts.Add(t);
                }
                cuts.Sort();float previous=0;
                foreach(float t in cuts)if((t-previous)*Mathf.Sqrt(len)>Epsilon){result.Add(Point.Lerp(a,b,t));previous=t;}
            }
            return result;
        }
        public Mesh Bake(string name,out string[] materials,bool finalise)
        {
            var polygons=finalise?Visible().ToList():faces;
            var positions=new List<Vector3>();var normals=new List<Vector3>();var uvs=new List<Vector2>();
            var groups=new Dictionary<string,List<int>>();
            var welded=new Dictionary<(int,int,int,int,int,int,int,int),int>();
            var canonical=new Dictionary<(int,int,int),Vector3>();
            foreach(var f in polygons)foreach(var p in f.Points)
                if(!canonical.ContainsKey(PositionKey(p.P)))canonical.Add(PositionKey(p.P),p.P);
            var sorted=new Vector3[3][];
            if(finalise)for(int axis=0;axis<3;axis++){int a=axis;sorted[a]=canonical.Values.OrderBy(p=>p[a]).ToArray();}
            int Vertex(Point p,Vector3 n)
            {
                var k=PositionKey(p.P);var key=(k.Item1,k.Item2,k.Item3,Q(n.x),Q(n.y),Q(n.z),Q(p.UV.x),Q(p.UV.y));
                if(finalise&&welded.TryGetValue(key,out int old))return old;
                int index=positions.Count;
                positions.Add(finalise&&canonical.TryGetValue(k,out var exact)?exact:p.P);
                normals.Add(n);uvs.Add(p.UV);if(finalise)welded[key]=index;
                return index;
            }
            foreach(var f in polygons)
            {
                var p=finalise&&Opaque(f.Material)?Stitch(f.Points,sorted):f.Points;
                if(!Valid(p))continue;
                if(!groups.TryGetValue(f.Material,out var tris))groups.Add(f.Material,tris=new List<int>());
                var ids=p.Select(q=>Vertex(q,f.Normal)).ToArray();
                void Triangle(int a,int b,int c)
                {
                    if(a==b||b==c||a==c||Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]).sqrMagnitude<1e-14f)return;
                    tris.Add(a);tris.Add(b);tris.Add(c);
                }
                if(finalise&&p.Count>3&&(p.Count>f.Points.Count||Enumerable.Range(0,p.Count).Any(i=>
                    Vector3.Cross(p[i].P-p[(i+p.Count-1)%p.Count].P,p[(i+1)%p.Count].P-p[i].P).sqrMagnitude<1e-12f)))
                {
                    var center=new Point(p.Aggregate(Vector3.zero,(sum,q)=>sum+q.P)/p.Count,p.Aggregate(Vector2.zero,(sum,q)=>sum+q.UV)/p.Count);
                    int id=Vertex(center,f.Normal);
                    for(int i=0;i<ids.Length;i++)Triangle(id,ids[i],ids[(i+1)%ids.Length]);
                }
                else for(int i=1;i+1<ids.Length;i++)Triangle(ids[0],ids[i],ids[i+1]);
            }
            var mesh=new Mesh{name=name};
            if(positions.Count>65000)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            materials=groups.Keys.ToArray();mesh.SetVertices(positions);mesh.SetUVs(0,uvs);mesh.SetNormals(normals);
            mesh.subMeshCount=materials.Length;
            for(int i=0;i<materials.Length;i++)mesh.SetTriangles(groups[materials[i]],i);
            if(!finalise)mesh.RecalculateNormals();
            mesh.RecalculateTangents();mesh.RecalculateBounds();return mesh;
        }
    }
}
