using System;
using System.Collections.Generic;
using UnityEngine;
namespace Covenant.Quests {
 public sealed class QuestMarker:MonoBehaviour {
 static Mesh geometry; static Material material;
 GameObject marker; string giver; float next;
 public void Configure(string id){giver=id;}
 void Update(){
 if(Time.unscaledTime<next)return;next=Time.unscaledTime+.25f;
 bool available=QuestJournal.Instance!=null&&QuestJournal.Instance.HasOffer(giver);
 if(available&&marker==null){
 marker=new GameObject("Quest availability Q");marker.transform.SetParent(transform,false);marker.transform.localPosition=Vector3.up*2.6f;
 marker.AddComponent<MeshFilter>().sharedMesh=geometry!=null?geometry:geometry=Build();
 if(material==null){var shader=Shader.Find("Standard");material=new Material(shader);material.color=new Color(1,.75f,.12f);material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",new Color(2.5f,1.4f,.12f));}
 marker.AddComponent<MeshRenderer>().sharedMaterial=material;
 }
 if(marker!=null)marker.SetActive(available);
 }
 void LateUpdate(){if(marker!=null&&marker.activeSelf&&Camera.main!=null)marker.transform.rotation=Quaternion.LookRotation(Camera.main.transform.forward,Vector3.up);}
 static Mesh Build(){
 var v=new List<Vector3>();var t=new List<int>();const int n=48;
 float[] outer={.28f,.31f,.31f,.28f},inner={.19f,.16f,.16f,.19f},depth={-.065f,-.04f,.04f,.065f};
 for(int ring=0;ring<4;ring++)for(int side=0;side<2;side++)for(int i=0;i<n;i++){float a=i*Mathf.PI*2/n;float radius=side==0?outer[ring]:inner[ring];v.Add(new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,depth[ring]));}
 void Quad(int a,int b,int c,int d){t.AddRange(new[]{a,b,c,a,c,d});}
 for(int i=0;i<n;i++){int j=(i+1)%n;for(int k=0;k<3;k++){int a=k*2*n,b=a+2*n;Quad(a+i,a+j,b+j,b+i);Quad(a+n+j,a+n+i,b+n+i,b+n+j);}Quad(i,n+i,n+j,j);int z=6*n;Quad(z+j,z+n+j,z+n+i,z+i);}
 // Bevelled rectangular diagonal tail.
 Vector3 center=new Vector3(.205f,-.205f,0);int start=v.Count;
 for(int k=0;k<4;k++){float w=k==0||k==3?.035f:.055f;float h=k==0||k==3?.14f:.16f;foreach(var p in new[]{new Vector2(-w,-h),new Vector2(w,-h),new Vector2(w,h),new Vector2(-w,h)}){var q=Quaternion.Euler(0,0,45)*new Vector3(p.x,p.y,depth[k]);v.Add(center+q);}}
 for(int k=0;k<3;k++)for(int i=0;i<4;i++){int j=(i+1)%4;Quad(start+k*4+i,start+k*4+j,start+(k+1)*4+j,start+(k+1)*4+i);}Quad(start+3,start+2,start+1,start);Quad(start+12,start+13,start+14,start+15);
 var mesh=new Mesh{name="Bevelled Q"};mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
 }
 }
}
