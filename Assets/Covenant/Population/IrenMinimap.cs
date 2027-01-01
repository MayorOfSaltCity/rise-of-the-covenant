using UnityEngine;
using Covenant.Core;
using Covenant.Quests;

public sealed class IrenMinimap : MonoBehaviour
{
    Camera map;
    RenderTexture surface;
    PopulationMember[] residents = System.Array.Empty<PopulationMember>();
    float nextScan;
    const float Range=90f;
    void OnEnable()
    {
        var obj=new GameObject("Iren minimap camera");
        obj.transform.SetParent(transform,false);
        map=obj.AddComponent<Camera>();
        map.orthographic=true;map.orthographicSize=Range;
        map.nearClipPlane=.5f;map.farClipPlane=1500f;
        map.clearFlags=CameraClearFlags.SolidColor;map.backgroundColor=new Color(.12f,.15f,.17f);
        map.allowHDR=false;map.allowMSAA=false;
        surface=new RenderTexture(384,384,24){name="Iren minimap"};
        map.targetTexture=surface;
    }
    void LateUpdate()
    {
        if(map==null)return;
        map.enabled=GameLifecycle.Instance!=null&&GameLifecycle.Instance.Modes.AcceptsMovement;
        if(!map.enabled)return;
        map.transform.SetPositionAndRotation(transform.position+Vector3.up*650f,Quaternion.Euler(90,0,0));
        if(Time.unscaledTime>=nextScan)
        {
            nextScan=Time.unscaledTime+1;
            residents=FindObjectsByType<PopulationMember>(FindObjectsSortMode.None);
        }
    }
    void OnGUI()
    {
        if(map==null||!map.enabled||surface==null||Event.current.type!=EventType.Repaint)return;
        float size=Mathf.Clamp(Screen.height*.26f,120,240);
        Rect rect=new Rect(Screen.width-size-18,18,size,size);
        GUI.Box(new Rect(rect.x-4,rect.y-4,size+8,size+8),"");
        GUI.DrawTexture(rect,surface,ScaleMode.StretchToFill,false);
        var old=GUI.color;
        GUI.color=Color.white;GUI.Label(new Rect(rect.center.x-7,rect.y+2,20,22),"N");
        GUI.color=new Color(1,.8f,.2f);
        foreach(var npc in residents)
        {
            if(npc==null||!npc.IsPresented||QuestJournal.Instance==null||!QuestJournal.Instance.HasOffer(npc.StableId))continue;
            var p=map.WorldToViewportPoint(npc.transform.position);
            if(p.x<0||p.x>1||p.y<0||p.y>1)continue;
            GUI.Label(new Rect(rect.x+p.x*size-6,rect.y+(1-p.y)*size-10,20,22),"Q");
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
        if(map!=null){map.enabled=false;map.targetTexture=null;Destroy(map.gameObject);map=null;}
        if(surface!=null){surface.Release();Destroy(surface);surface=null;}
    }
}
