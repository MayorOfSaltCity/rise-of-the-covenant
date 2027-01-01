using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Settlement construction follows the DEM. The planner never writes a height sample.</summary>
internal sealed class CovenantContourLayout
{
    internal const float CartGrade = .22f, FootGrade = .55f, StairGrade = .18f;
    internal const float MaxRiser = .18f, MinTread = .30f;
    readonly Func<Vector2,float> ground;
    readonly Func<Vector2,bool> dry;
    internal CovenantContourLayout(Func<Vector2,float> ground, Func<Vector2,bool> dry)
    { this.ground = ground; this.dry = dry; }

    internal bool Edge(Vector2 a, Vector2 b, float grade, Func<Vector2,bool> open = null)
    {
        var length = Vector2.Distance(a,b);
        if (length < .001f) return dry(a) && (open == null || open(a));
        int count = Mathf.Max(1, Mathf.CeilToInt(length / .25f));
        float previous = ground(a);
        for (int i=0; i<=count; i++)
        {
            var p=Vector2.Lerp(a,b,i/(float)count);
            if (!dry(p) || (open!=null && !open(p))) return false;
            if(grade<=CartGrade+.001f)
            {
                var side=Vector2.Perpendicular((b-a).normalized)*1.2f;
                if(!dry(p+side)||!dry(p-side)||Mathf.Abs(ground(p+side)-ground(p-side))>2.4f*.36f)return false;
            }
            float y=ground(p);
            if (i>0 && Mathf.Abs(y-previous) > grade*length/count+.001f) return false;
            previous=y;
        }
        return true;
    }

    // A bounded deterministic A* search. Cost favours contours; only valid grade/water edges exist.
    // A failed search never silently creates a straight route across a cliff or sea.
    internal List<Vector2> Route(Vector2 start, Vector2 finish, bool pedestrian, Func<Vector2,bool> open=null)
    {
        float grade=pedestrian?FootGrade:CartGrade;
        if (Edge(start,finish,grade,open)) return new List<Vector2>{start,finish};
        if (!dry(start)||!dry(finish)) return null;
        float distance=Vector2.Distance(start,finish);
        foreach (float margin in new[]{Mathf.Clamp(distance*.35f,24,100),Mathf.Clamp(distance*.7f,60,220)})
        {
            float step=distance>240?6f:3f;
            float xmin=Mathf.Max(0,Mathf.Min(start.x,finish.x)-margin), zmin=Mathf.Max(0,Mathf.Min(start.y,finish.y)-margin);
            float xmax=Mathf.Min(3072,Mathf.Max(start.x,finish.x)+margin), zmax=Mathf.Min(2048,Mathf.Max(start.y,finish.y)+margin);
            int w=Mathf.CeilToInt((xmax-xmin)/step)+1,h=Mathf.CeilToInt((zmax-zmin)/step)+1;
            int total=w*h, end=total+1, source=total;
            var previous=new int[total+2]; var costs=new float[total+2]; var closed=new bool[total+2];
            for(int i=0;i<costs.Length;i++){costs[i]=float.PositiveInfinity;previous[i]=-1;}
            Vector2 Point(int i)=>i==source?start:i==end?finish:new Vector2(xmin+(i%w)*step,zmin+(i/w)*step);
            bool Legal(Vector2 p)=>p.x>=0&&p.y>=0&&p.x<=3072&&p.y<=2048&&dry(p)&&(open==null||open(p));
            var heap=new Heap();costs[source]=0;heap.Push(source,distance);
            void Visit(int from,int to)
            {
                if(closed[to])return;
                var a=Point(from);var b=Point(to);
                if(!Legal(b)||!Edge(a,b,grade,open))return;
                float length=Vector2.Distance(a,b), slope=Mathf.Abs(ground(a)-ground(b))/Mathf.Max(.01f,length);
                float cost=costs[from]+length*(1+8*slope*slope)+(pedestrian&&slope>StairGrade?length*.35f:0);
                if(cost>=costs[to])return;
                costs[to]=cost;previous[to]=from;heap.Push(to,cost+Vector2.Distance(b,finish));
            }
            while(heap.Count>0)
            {
                int current=heap.Pop();if(closed[current])continue;closed[current]=true;
                if(current==end)break;
                var p=Point(current);
                if(Vector2.Distance(p,finish)<=step*2.2f)Visit(current,end);
                int cx=Mathf.RoundToInt((p.x-xmin)/step), cz=Mathf.RoundToInt((p.y-zmin)/step);
                int reach=current==source?2:1;
                for(int dz=-reach;dz<=reach;dz++)for(int dx=-reach;dx<=reach;dx++)
                {
                    int x=cx+dx,z=cz+dz;if(x<0||x>=w||z<0||z>=h)continue;
                    int next=z*w+x;if(next!=current)Visit(current,next);
                }
            }
            if(previous[end]<0)continue;
            var path=new List<Vector2>();
            for(int p=end;p>=0;p=previous[p])path.Add(Point(p));
            path.Reverse();
            // Remove grid zigzags only when the entire shortcut obeys the same grade and access constraints.
            var result=new List<Vector2>{path[0]};
            for(int i=0;i<path.Count-1;)
            {
                int j=Mathf.Min(path.Count-1,i+12);
                while(j>i+1&&!Edge(path[i],path[j],grade,open))j--;
                result.Add(path[j]);i=j;
            }
            return result;
        }
        return null;
    }
    sealed class Heap
    {
        readonly List<(int id,float priority)> items=new List<(int,float)>();
        public int Count=>items.Count;
        public void Push(int id,float priority)
        {
            int i=items.Count;items.Add((id,priority));
            while(i>0){int p=(i-1)/2;if(items[p].priority<=priority)break;items[i]=items[p];i=p;}
            items[i]=(id,priority);
        }
        public int Pop()
        {
            int id=items[0].id;var tail=items[items.Count-1];items.RemoveAt(items.Count-1);
            if(items.Count==0)return id;
            int i=0;
            while(i*2+1<items.Count)
            {
                int child=i*2+1;if(child+1<items.Count&&items[child+1].priority<items[child].priority)child++;
                if(items[child].priority>=tail.priority)break;
                items[i]=items[child];i=child;
            }
            items[i]=tail;return id;
        }
    }

    internal static Vector2 Rotate(Vector2 p,float yaw)
    { float a=yaw*Mathf.Deg2Rad;return new Vector2(p.x*Mathf.Cos(a)+p.y*Mathf.Sin(a),-p.x*Mathf.Sin(a)+p.y*Mathf.Cos(a)); }
    internal static Vector2 Half(Bounds b)=>new Vector2(Mathf.Max(.5f,b.extents.x),Mathf.Max(.5f,b.extents.z));
    internal static Vector2 Centre(Bounds b)=>new Vector2(b.center.x,b.center.z);
    internal bool Footprint(Vector2 at,float yaw,Bounds bounds,out float low,out float high) =>
        Footprint(at,yaw,bounds,out low,out high,out _);

    internal bool Footprint(Vector2 at,float yaw,Bounds bounds,out float low,out float high,out Vector2 rejected)
    {
        low=float.PositiveInfinity;high=float.NegativeInfinity;rejected=default;
        var half=Half(bounds);var local=Centre(bounds);
        int nx=Mathf.Max(2,Mathf.CeilToInt(half.x*2/.5f)),nz=Mathf.Max(2,Mathf.CeilToInt(half.y*2/.5f));
        for(int iz=0;iz<=nz;iz++)for(int ix=0;ix<=nx;ix++)
        {
            var p=at+Rotate(local+new Vector2(Mathf.Lerp(-half.x,half.x,ix/(float)nx),Mathf.Lerp(-half.y,half.y,iz/(float)nz)),yaw);
            if(!dry(p)){rejected=p;return false;}
            float y=ground(p);low=Mathf.Min(low,y);high=Mathf.Max(high,y);
        }
        return true;
    }

    // Actual prefab dimensions, bounded support depth, no artificial terrain excavation.
    internal bool Plot(Vector2 wanted,float yaw,Bounds bounds,float search,float maxRelief,
        Func<Vector2,float,bool> available,out Vector2 position,out float rotation,out float floor)
    {
        position=wanted;rotation=yaw;floor=0;float best=float.PositiveInfinity;
        int rings=Mathf.CeilToInt(search/4f);
        for(int r=0;r<=rings;r++)
        {
            int count=r==0?1:Mathf.Max(8,Mathf.CeilToInt(r*2*Mathf.PI));
            for(int i=0;i<count;i++)
            {
                float a=2*Mathf.PI*i/count;
                var p=wanted+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r*4;
                foreach(float delta in new[]{0f,-30f,30f,-60f,60f,90f})
                {
                    float heading=yaw+delta;
                    if(available!=null&&!available(p,heading))continue;
                    if(!Footprint(p,heading,bounds,out float low,out float high)||high-low>maxRelief)continue;
                    float score=Vector2.Distance(p,wanted)+4*(high-low)+Mathf.Abs(delta)*.035f;
                    if(score>=best)continue;
                    best=score;position=p;rotation=heading;floor=high+.035f;
                }
            }
            if(best<float.PositiveInfinity&&(r+1)*4>best)break;
        }
        return best<float.PositiveInfinity;
    }

    internal sealed class Geometry
    {
        readonly List<Vector3> vertices=new List<Vector3>();readonly List<int> triangles=new List<int>();
        readonly List<Vector2> uv=new List<Vector2>();
        public int Faces=>triangles.Count/3;
        internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            int n=vertices.Count;vertices.AddRange(new[]{a,b,c,d});
            float width=Vector3.Distance(a,d),length=Vector3.Distance(a,b);
            uv.AddRange(new[]{Vector2.zero,new Vector2(0,length),new Vector2(width,length),new Vector2(width,0)});
            triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
        }
        internal IEnumerable<KeyValuePair<(int,int),Geometry>> Chunks()
        {
            var groups=new Dictionary<(int,int),Geometry>();
            for(int i=0;i<vertices.Count;i+=4)
            {
                var p=vertices[i];var key=(Mathf.FloorToInt(p.x/128),Mathf.FloorToInt(p.z/128));
                if(!groups.TryGetValue(key,out var g))groups[key]=g=new Geometry();
                g.Quad(vertices[i],vertices[i+1],vertices[i+2],vertices[i+3]);
            }
            return groups;
        }
        internal Mesh Mesh(string name)
        {
            var m=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            m.SetVertices(vertices);m.SetUVs(0,uv);m.SetTriangles(triangles,0);
            m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();return m;
        }
    }
    static Vector3 V(Vector2 p,float y)=>new Vector3(p.x,y,p.y);

    // Build horizontal treads, vertical risers and stone side retaining faces. Width is a
    // pedestrian width, not a giant staircase pretending to be a cart road.
    internal bool Flight(Geometry mesh,Vector2 a,Vector2 b,float from,float to,float width)
    {
        float length=Vector2.Distance(a,b),rise=to-from;
        int count=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(rise)/MaxRiser));
        // Reserve a real upper landing and start on the finished street elevation.
        float landing=Mathf.Max(.35f,width*.25f);
        if(length<=landing*2)return false;
        var begin=a;var finish=b;var direction=(b-a).normalized;
        a+=direction*landing;b-=direction*landing;length-=2*landing;
        if(length/count<MinTread||length<.1f)return false;
        var side=Vector2.Perpendicular((b-a).normalized)*width*.5f;
        var centres=new Vector2[count+1];var levels=new float[count+1];
        for(int i=0;i<=count;i++)
        {
            centres[i]=Vector2.Lerp(a,b,i/(float)count);levels[i]=Mathf.Lerp(from,to,i/(float)count);
        }
        // Each tread uses the upper elevation of its interval so the uphill edge is
        // not buried in a rising slope. Check exactly that surface and both landings.
        bool Supported(Vector2 p,Vector2 q,float y)
        {
            foreach(var t in new[]{0f,.5f,1f})
            {
                var sample=Vector2.Lerp(p,q,t);
                foreach(var across in new[]{-1f,0f,1f})
                {
                    float natural=ground(sample+side*across);
                    if(natural>y+.06f||y-natural>1.30f)return false;
                }
            }
            return true;
        }
        if(!Supported(begin,a,from)||!Supported(b,finish,to))return false;
        for(int i=0;i<count;i++)
            if(!Supported(centres[i],centres[i+1],Mathf.Max(levels[i],levels[i+1])))return false;
        for(int i=0;i<count;i++)
        {
            var p=centres[i];var q=centres[i+1];float y=Mathf.Max(levels[i],levels[i+1]);
            var l=p+side;var r=p-side;var l2=q+side;var r2=q-side;
            // Perpendicular points to the left, so the order below faces upward.
            mesh.Quad(V(l,y),V(l2,y),V(r2,y),V(r,y));
            float gl=Mathf.Min(y,ground(l)-.08f),gl2=Mathf.Min(y,ground(l2)-.08f);
            float gr=Mathf.Min(y,ground(r)-.08f),gr2=Mathf.Min(y,ground(r2)-.08f);
            mesh.Quad(V(l2,gl2),V(l2,y),V(l,y),V(l,gl));
            mesh.Quad(V(r,gr),V(r,y),V(r2,y),V(r2,gr2));
            float fromLevel=levels[i],toLevel=levels[i+1];
            if(toLevel>fromLevel)mesh.Quad(V(l,fromLevel),V(l,toLevel),V(r,toLevel),V(r,fromLevel));
            else if(toLevel<fromLevel)mesh.Quad(V(r2,toLevel),V(r2,fromLevel),V(l2,fromLevel),V(l2,toLevel));
        }
        void Landing(Vector2 p,Vector2 q,float y)
        {
            var l=p+side;var r=p-side;var l2=q+side;var r2=q-side;
            mesh.Quad(V(l,y),V(l2,y),V(r2,y),V(r,y));
            float Base(Vector2 point)=>Mathf.Min(y,ground(point)-.08f);
            mesh.Quad(V(l2,Base(l2)),V(l2,y),V(l,y),V(l,Base(l)));
            mesh.Quad(V(r,Base(r)),V(r,y),V(r2,y),V(r2,Base(r2)));
        }
        Landing(begin,a,from);
        Landing(b,finish,to);
        return true;
    }

    // Solid, local masonry support; cut into rock only by the existing prefab's foundation.
    internal void Foundation(Geometry mesh,Vector2 at,float yaw,Bounds bounds,float floor)
    {
        var half=Half(bounds);var centre=Centre(bounds);
        // Eaves can exceed the structural footprint: inset the perimeter slightly.
        half*=.88f;
        var corners=new[]{new Vector2(-half.x,-half.y),new Vector2(-half.x,half.y),new Vector2(half.x,half.y),new Vector2(half.x,-half.y)}
            .Select(p=>at+Rotate(p+centre,yaw)).ToArray();
        for(int j=0;j<4;j++)
        {
            var a=corners[j];var b=corners[(j+1)%4];int n=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)));
            for(int i=0;i<n;i++)
            {
                var p=Vector2.Lerp(a,b,i/(float)n);var q=Vector2.Lerp(a,b,(i+1)/(float)n);
                mesh.Quad(V(q,ground(q)-.12f),V(q,floor),V(p,floor),V(p,ground(p)-.12f));
            }
        }
        mesh.Quad(V(corners[0],floor),V(corners[1],floor),V(corners[2],floor),V(corners[3],floor));
    }
}
