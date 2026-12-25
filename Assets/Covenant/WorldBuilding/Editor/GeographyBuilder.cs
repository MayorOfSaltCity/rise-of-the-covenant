using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
namespace Covenant.WorldBuilding {
 public static class GeographyBuilder {
 const int Resolution=257, TilesX=6,TilesZ=4;const float TileSize=512,Height=180,Sea=18;
 static float[,] source;
 public static float Elevation(float x,float z){
 if(source==null)source=global::CovenantTerrainSource.Read();
 float gx=Mathf.Clamp(x*(global::CovenantTerrainSource.Width-1),0,global::CovenantTerrainSource.Width-1),
 gz=Mathf.Clamp(z*(global::CovenantTerrainSource.Length-1),0,global::CovenantTerrainSource.Length-1);
 int i=Mathf.Min((int)gx,global::CovenantTerrainSource.Width-2),j=Mathf.Min((int)gz,global::CovenantTerrainSource.Length-2);
 return Mathf.Lerp(Mathf.Lerp(source[j,i],source[j,i+1],gx-i),Mathf.Lerp(source[j+1,i],source[j+1,i+1],gx-i),gz-j)*Height;
 }
 [MenuItem("Covenant/World/Generate Geography")]
 public static void Generate(){
 source=global::CovenantTerrainSource.Read();
 const string folder="Assets/GeneratedGeography";if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets","GeneratedGeography");
 var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
 var terrains=new Terrain[TilesX,TilesZ];
 for(int z=0;z<TilesZ;z++)for(int x=0;x<TilesX;x++){
 var data=new TerrainData{heightmapResolution=Resolution,size=new Vector3(TileSize,Height,TileSize)};
 var heights=new float[Resolution,Resolution];
 for(int j=0;j<Resolution;j++)for(int i=0;i<Resolution;i++)heights[j,i]=source[z*256+j,x*256+i];
 data.SetHeights(0,0,heights);AssetDatabase.CreateAsset(data,AssetDatabase.GenerateUniqueAssetPath(folder+"/Terrain_"+x+"_"+z+".asset"));
 var obj=Terrain.CreateTerrainGameObject(data);obj.name="Terrain_"+x+"_"+z;obj.transform.position=new Vector3(x*TileSize,0,z*TileSize);terrains[x,z]=obj.GetComponent<Terrain>();terrains[x,z].heightmapPixelError=8;
 }
 for(int z=0;z<TilesZ;z++)for(int x=0;x<TilesX;x++)terrains[x,z].SetNeighbors(x>0?terrains[x-1,z]:null,z+1<TilesZ?terrains[x,z+1]:null,x+1<TilesX?terrains[x+1,z]:null,z>0?terrains[x,z-1]:null);
 var water=GameObject.CreatePrimitive(PrimitiveType.Plane);water.name="Sea level reference";water.transform.position=new Vector3(TilesX*TileSize/2,Sea,TilesZ*TileSize/2);water.transform.localScale=new Vector3(TilesX*TileSize/10,1,TilesZ*TileSize/10);Object.DestroyImmediate(water.GetComponent<Collider>());
 EditorSceneManager.SaveScene(scene,AssetDatabase.GenerateUniqueAssetPath(folder+"/Geography.unity"));AssetDatabase.SaveAssets();
 }
 }
}