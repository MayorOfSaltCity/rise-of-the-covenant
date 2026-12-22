using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
namespace Covenant.WorldBuilding {
 public static class GeographyBuilder {
 const int Resolution=257, TilesX=6,TilesZ=4;const float TileSize=512,Height=180,Sea=18;
 static float Hill(float x,float z,float cx,float cz,float rx,float rz){float a=(x-cx)/rx,b=(z-cz)/rz;return Mathf.Exp(-(a*a+b*b)*2);}
 public static float Elevation(float x,float z){
 float west=Hill(x,z,.30f,.53f,.48f,.65f),east=Hill(x,z,.88f,.57f,.24f,.60f);
 float land=Mathf.Max(west,east);float coast= Mathf.SmoothStep(0,1,Mathf.InverseLerp(.23f,.56f,land));
 float high=Hill(x,z,.24f,.78f,.20f,.20f)*85+Hill(x,z,.42f,.80f,.22f,.17f)*42+Hill(x,z,.87f,.65f,.13f,.24f)*38;
 float valley=Mathf.Exp(-Mathf.Pow((x-(.32f+.045f*Mathf.Sin(z*7)))/.075f,2));
 float rolling=(Mathf.PerlinNoise(x*8+17,z*8+31)-.5f)*12+(Mathf.PerlinNoise(x*17+7,z*17+9)-.5f)*3;
 return Mathf.Clamp(4+coast*(26+high*(1-.65f*valley)+rolling),0,Height);
 }
 [MenuItem("Covenant/World/Generate Geography")]
 public static void Generate(){
 const string folder="Assets/GeneratedGeography";if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets","GeneratedGeography");
 var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
 var terrains=new Terrain[TilesX,TilesZ];
 for(int z=0;z<TilesZ;z++)for(int x=0;x<TilesX;x++){
 var data=new TerrainData{heightmapResolution=Resolution,size=new Vector3(TileSize,Height,TileSize)};
 var heights=new float[Resolution,Resolution];
 for(int j=0;j<Resolution;j++)for(int i=0;i<Resolution;i++)heights[j,i]=Elevation((x+i/(float)(Resolution-1))/TilesX,(z+j/(float)(Resolution-1))/TilesZ)/Height;
 data.SetHeights(0,0,heights);AssetDatabase.CreateAsset(data,AssetDatabase.GenerateUniqueAssetPath(folder+"/Terrain_"+x+"_"+z+".asset"));
 var obj=Terrain.CreateTerrainGameObject(data);obj.name="Terrain_"+x+"_"+z;obj.transform.position=new Vector3(x*TileSize,0,z*TileSize);terrains[x,z]=obj.GetComponent<Terrain>();terrains[x,z].heightmapPixelError=8;
 }
 for(int z=0;z<TilesZ;z++)for(int x=0;x<TilesX;x++)terrains[x,z].SetNeighbors(x>0?terrains[x-1,z]:null,z+1<TilesZ?terrains[x,z+1]:null,x+1<TilesX?terrains[x+1,z]:null,z>0?terrains[x,z-1]:null);
 var water=GameObject.CreatePrimitive(PrimitiveType.Plane);water.name="Sea level reference";water.transform.position=new Vector3(TilesX*TileSize/2,Sea,TilesZ*TileSize/2);water.transform.localScale=new Vector3(TilesX*TileSize/10,1,TilesZ*TileSize/10);Object.DestroyImmediate(water.GetComponent<Collider>());
 EditorSceneManager.SaveScene(scene,AssetDatabase.GenerateUniqueAssetPath(folder+"/Geography.unity"));AssetDatabase.SaveAssets();
 }
 }
}