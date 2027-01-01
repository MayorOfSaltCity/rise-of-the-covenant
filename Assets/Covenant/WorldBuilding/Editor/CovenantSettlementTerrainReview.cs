using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Read-only local checks and previews; does not execute an automated Unity test suite.</summary>
public static class CovenantSettlementTerrainReview
{
    const string Folder="Assets/World/SettlementContours";
    static Terrain[] Terrains()
    {
        var scene=SceneManager.GetActiveScene();
        var root=scene.GetRootGameObjects().Single(g=>g.name=="Trivium World").transform;
        return root.Find("Terrain").GetComponentsInChildren<Terrain>(true);
    }
    static void Require(bool value,string message)
    { if(!value) throw new InvalidOperationException(message); }

    [MenuItem("Covenant/World/Check Settlement Terrain Data")]
    public static void Check()
    {
        var tiles=Terrains();
        Require(tiles.Length==24,"Expected exactly 24 Terrain objects");
        Require(tiles.Select(t=>t.terrainData).Distinct().Count()==24,"TerrainData shared between tiles");
        int fine=0;
        foreach(var t in tiles)
        {
            var data=t.terrainData;
            Require(data!=null,"Missing terrain data: "+t.name);
            int r=data.heightmapResolution;
            Require(r==257||r==1025||r==2049,"Unexpected resolution: "+t.name);
            Require(t.GetComponents<TerrainCollider>().Length==1&&t.GetComponent<TerrainCollider>().terrainData==data,
                "Terrain collider does not match visible terrain: "+t.name);
            if(r>257)
            {
                fine++;
                string key=Mathf.RoundToInt(t.transform.position.x/512)+"_"+Mathf.RoundToInt(t.transform.position.z/512);
                var baseline=AssetDatabase.LoadAssetAtPath<TerrainData>(Folder+"/regional_"+key+".asset");
                Require(baseline!=null,"Missing rebuild baseline: "+t.name);
                var h=data.GetHeights(0,0,r,r);
                for(int z=0;z<r;z++)for(int x=0;x<r;x++)
                {
                    float y=h[z,x]*data.size.y;
                    Require(!float.IsNaN(y)&&!float.IsInfinity(y),"Invalid elevation: "+t.name);
                    float expected=baseline.GetInterpolatedHeight(x/(float)(r-1),z/(float)(r-1));
                    Require(Mathf.Abs(y-expected)<=.36f,"Elevation exceeds the local grading budget at "+new Vector3(t.transform.position.x+x*data.size.x/(r-1),y,t.transform.position.z+z*data.size.z/(r-1))+" on "+t.name);
                }
            }
            foreach(var neighbour in tiles)
            {
                var delta=neighbour.transform.position-t.transform.position;
                bool east=Mathf.Abs(delta.x-512)<.01f&&Mathf.Abs(delta.z)<.01f;
                bool north=Mathf.Abs(delta.z-512)<.01f&&Mathf.Abs(delta.x)<.01f;
                if(!east&&!north) continue;
                int count=Mathf.Max(r,neighbour.terrainData.heightmapResolution);
                for(int i=0;i<count;i++)
                {
                    float u=i/(float)(count-1);
                    float a=data.GetInterpolatedHeight(east?1:u,east?u:1)+t.transform.position.y;
                    float b=neighbour.terrainData.GetInterpolatedHeight(east?0:u,east?u:0)+neighbour.transform.position.y;
                    Require(Mathf.Abs(a-b)<.01f,"Terrain seam: "+t.name+" / "+neighbour.name);
                }
            }
        }
        Require(fine>0,"No high resolution settlement terrain has been generated");
        Debug.Log("Settlement terrain data: "+fine+" fine tiles; collider identities, grading budget and seams checked. Structural and navigation acceptance are separate.");
    }

    [MenuItem("Covenant/World/Export Settlement Elevation Contours")]
    public static void Export()
    {
        var tiles=Terrains();
        var root=tiles[0].transform.parent.parent;
        string folder="Logs/SettlementElevationContours";
        Directory.CreateDirectory(folder);
        foreach(Transform civ in root)
        {
            if(!civ.name.StartsWith("C0",StringComparison.Ordinal))continue;
            foreach(Transform town in civ)
            {
                bool found=false;Bounds bounds=default;
                foreach(var mesh in town.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!CovenantStructureGeometry.TryGetAuthoredMesh(mesh,out var authored))continue;
                    var b=authored.bounds;
                    for(int k=0;k<8;k++)
                    {
                        var point=mesh.transform.TransformPoint(b.center+
                            Vector3.Scale(b.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1)));
                        if(!found){bounds=new Bounds(point,Vector3.zero);found=true;}else bounds.Encapsulate(point);
                    }
                }
                if(!found)continue;
                bounds.Expand(new Vector3(48,0,48));
                const int size=512;
                var elevations=new float[size,size];var regional=new float[size,size];
                for(int z=0;z<size;z++)for(int x=0;x<size;x++)
                {
                    var p=new Vector3(Mathf.Lerp(bounds.min.x,bounds.max.x,x/(float)(size-1)),0,
                        Mathf.Lerp(bounds.min.z,bounds.max.z,z/(float)(size-1)));
                    var tile=tiles.FirstOrDefault(t=>p.x>=t.transform.position.x&&p.x<=t.transform.position.x+512&&
                        p.z>=t.transform.position.z&&p.z<=t.transform.position.z+512);
                    if(tile==null)continue;
                    float u=(p.x-tile.transform.position.x)/512,v=(p.z-tile.transform.position.z)/512;
                    elevations[z,x]=tile.terrainData.GetInterpolatedHeight(u,v)+tile.transform.position.y;
                    string key=Mathf.RoundToInt(tile.transform.position.x/512)+"_"+Mathf.RoundToInt(tile.transform.position.z/512);
                    var source=AssetDatabase.LoadAssetAtPath<TerrainData>(Folder+"/regional_"+key+".asset");
                    regional[z,x]=(source!=null?source:tile.terrainData).GetInterpolatedHeight(u,v)+tile.transform.position.y;
                }
                var image=new Texture2D(size,size,TextureFormat.RGB24,false);
                try
                {
                    for(int z=0;z<size;z++)for(int x=0;x<size;x++)
                    {
                        float y=elevations[z,x];
                        Color color=Color.Lerp(new Color(.12f,.22f,.1f),new Color(.83f,.79f,.63f),Mathf.InverseLerp(18,150,y));
                        bool Contour(float[,] values)=>x>0&&z>0&&
                            (Mathf.FloorToInt(values[z,x])!=Mathf.FloorToInt(values[z,x-1])||
                             Mathf.FloorToInt(values[z,x])!=Mathf.FloorToInt(values[z-1,x]));
                        if(Contour(regional))color=new Color(.25f,.48f,.85f);
                        if(Contour(elevations))color=Color.black;
                        if(Mathf.Abs(elevations[z,x]-regional[z,x])>.005f)color=Color.Lerp(color,new Color(.9f,.5f,.12f),.5f);
                        image.SetPixel(x,z,color);
                    }
                    image.Apply();
                    string name=civ.name+"_"+town.name;
                    foreach(char c in Path.GetInvalidFileNameChars())name=name.Replace(c,'_');
                    File.WriteAllBytes(folder+"/"+name+".png",image.EncodeToPNG());
                }
                finally{UnityEngine.Object.DestroyImmediate(image);}
            }
        }
        File.WriteAllText(folder+"/legend.txt","Black: current 1 m elevation contours. Blue: baseline 1 m contours. Orange: elevation changed by >5 mm. Images sample actual persisted TerrainData; north is up. Infrastructure overlays are not included.");
        Debug.Log("Elevation contour images exported to "+folder);
    }
}
