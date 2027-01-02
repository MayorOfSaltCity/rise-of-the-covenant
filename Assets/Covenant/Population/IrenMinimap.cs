using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Covenant.Core;
using Covenant.Quests;

/// <summary>One static topographic atlas and live identity markers. No secondary world camera.</summary>
public sealed class IrenMinimap : MonoBehaviour
{
    const float Range=90f;
    const int Resolution=1024;
    Texture2D atlas;
    Rect world;
    bool ready;
    PopulationStreamer population;
    float nextPopulationLookup;
    readonly Color water=new Color(.10f,.23f,.30f);

    readonly struct Tile
    {
        public readonly TerrainData Data;
        public readonly Vector3 Origin,Size;
        public Tile(Terrain terrain){Data=terrain.terrainData;Origin=terrain.transform.position;Size=Data.size;}
    }
    void OnEnable(){StartCoroutine(Bake());}
    IEnumerator Bake()
    {
        var terrains=Terrain.activeTerrains;
        if(terrains.Length==0)yield break;
        bool found=false;Bounds bounds=default;
        var tiles=new List<Tile>(terrains.Length);
        foreach(var terrain in terrains)
        {
            if(terrain==null||terrain.terrainData==null)continue;
            var tile=new Tile(terrain);tiles.Add(tile);
            var b=new Bounds(tile.Origin+tile.Size*.5f,tile.Size);
            if(!found){bounds=b;found=true;}else bounds.Encapsulate(b);
        }
        if(!found)yield break;
        world=new Rect(bounds.min.x,bounds.min.z,bounds.size.x,bounds.size.z);
        var pixels=new Color32[Resolution*Resolution];
        // Cooperative budget. No rebake for actor movement, camera rotation or weather.
        var timer=Stopwatch.StartNew();
        for(int y=0;y<Resolution;y++)
        {
            float z=world.yMin+(y+.5f)/Resolution*world.height;
            for(int x=0;x<Resolution;x++)
            {
                float wx=world.xMin+(x+.5f)/Resolution*world.width;
                Color color=water;
                foreach(var tile in tiles)
                {
                    var origin=tile.Origin;var data=tile.Data;var size=tile.Size;
                    float u=(wx-origin.x)/size.x,v=(z-origin.z)/size.z;
                    if(u<0||v<0||u>1||v>1)continue;
                    float h=data.GetInterpolatedHeight(u,v)+origin.y;
                    if(h>18.4f)
                    {
                        float slope=data.GetInterpolatedNormal(u,v).y;
                        color=Color.Lerp(new Color(.23f,.34f,.22f),new Color(.48f,.43f,.32f),Mathf.InverseLerp(20,200,h));
                        color*=Mathf.Lerp(.55f,1,Mathf.Clamp01(slope));
                        if(Mathf.Repeat(h,10)<.65f)color*=.78f;
                    }
                    break;
                }
                pixels[y*Resolution+x]=color;
                if((x&63)==0&&timer.Elapsed.TotalMilliseconds>=2)
                {yield return null;timer.Restart();}
            }
        }
        // Schematic building footprints from existing bounds. No world rendering or mesh readback.
        var root=GameObject.Find("Trivium World");
        if(root!=null)
        {
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(renderer==null||renderer.GetComponentInParent<BuildingInterior>()==null)continue;
                var b=renderer.bounds;
                int x0=Mathf.Clamp(Mathf.FloorToInt((b.min.x-world.xMin)/world.width*Resolution),0,Resolution-1);
                int x1=Mathf.Clamp(Mathf.CeilToInt((b.max.x-world.xMin)/world.width*Resolution),0,Resolution-1);
                int y0=Mathf.Clamp(Mathf.FloorToInt((b.min.z-world.yMin)/world.height*Resolution),0,Resolution-1);
                int y1=Mathf.Clamp(Mathf.CeilToInt((b.max.z-world.yMin)/world.height*Resolution),0,Resolution-1);
                for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)pixels[y*Resolution+x]=new Color(.49f,.43f,.34f);
                if(timer.Elapsed.TotalMilliseconds>=2){yield return null;timer.Restart();}
            }
        }
        atlas=new Texture2D(Resolution,Resolution,TextureFormat.RGB24,false){name="Static minimap atlas",wrapMode=TextureWrapMode.Clamp};
        atlas.SetPixels32(pixels);atlas.Apply(false,true);ready=true;
    }
    void Update()
    {
        if(population==null&&Time.unscaledTime>=nextPopulationLookup)
        {nextPopulationLookup=Time.unscaledTime+2;population=FindFirstObjectByType<PopulationStreamer>();}
    }
    void OnGUI()
    {
        if(!ready||atlas==null||GameLifecycle.Instance==null||!GameLifecycle.Instance.Modes.AcceptsMovement||Event.current.type!=EventType.Repaint)return;
        float size=Mathf.Clamp(Screen.height*.26f,120,240);
        var rect=new Rect(Screen.width-size-18,18,size,size);
        GUI.Box(new Rect(rect.x-4,rect.y-4,size+8,size+8),"");
        var at=transform.position;
        var crop=new Rect((at.x-Range-world.xMin)/world.width,(at.z-Range-world.yMin)/world.height,Range*2/world.width,Range*2/world.height);
        GUI.DrawTextureWithTexCoords(rect,atlas,crop,false);
        var old=GUI.color;
        GUI.color=Color.white;GUI.Label(new Rect(rect.center.x-7,rect.y+2,20,22),"N");
        if(population!=null)foreach(var npc in population.Residents)
        {
            if(npc==null)continue;
            Vector3 delta=npc.transform.position-at;
            if(Mathf.Abs(delta.x)>Range||Mathf.Abs(delta.z)>Range)continue;
            if(population.Roster==null||population.Roster.IsDead(npc.StableId)||population.Industry.IsAway(npc.StableId))continue;
            bool quest=QuestJournal.Instance!=null&&QuestJournal.Instance.HasOffer(npc.StableId);
            GUI.color=quest?new Color(1,.8f,.2f):new Color(.85f,.85f,.8f);
            GUI.Label(new Rect(rect.center.x+delta.x/(2*Range)*size-5,rect.center.y-delta.z/(2*Range)*size-10,20,22),quest?"Q":"·");
        }
        GUI.color=Color.white;
        var matrix=GUI.matrix;
        GUIUtility.RotateAroundPivot(transform.eulerAngles.y,rect.center);
        GUI.Label(new Rect(rect.center.x-7,rect.center.y-11,22,24),"▲");
        GUI.matrix=matrix;GUI.color=old;
        GUI.Label(new Rect(rect.x,rect.yMax+5,size,22),"180 m");
    }
    void OnDisable()
    {
        StopAllCoroutines();ready=false;
        if(atlas!=null)Destroy(atlas);atlas=null;
    }
}
