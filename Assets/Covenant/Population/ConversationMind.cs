using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Covenant.WorldMemory;
using Covenant.Integration;
using Covenant.Dialogue;

public sealed class ConversationMind
{
    public enum Decision { Continue, Refuse, Warn, Report, Fight }
    [Serializable] public sealed class Contact { public string Npc, Other; public float Irritation; public double Last, RefusedUntil; }
    [Serializable] public sealed class Episode { public string Id,Npc,Other,Location,Goal,Outcome,Detail; public int Reward,Compression; public long Day; }
    [Serializable] public sealed class Snapshot { public Contact[] Contacts; public Episode[] Episodes; public long Day=-1; }
    readonly List<Contact> contacts=new();
    readonly List<Episode> episodes=new();
    long day=-1;
    Contact Get(string npc,string other,double now)
    {
        var c=contacts.FirstOrDefault(x=>x.Npc==npc&&x.Other==other);
        if(c==null){c=new Contact{Npc=npc,Other=other,Last=now};contacts.Add(c);}
        c.Irritation=Mathf.Max(0,c.Irritation-(float)Math.Max(0,now-c.Last)/1800f);c.Last=now;return c;
    }
    public Decision Assess(NpcIdentity npc,string other,double now,bool working,int turns,bool opening)
    {
        var c=Get(npc.Id,other,now);
        if(now<c.RefusedUntil){c.Irritation+=1.5f;if(c.Irritation>=6)return npc.Personality.Aggression>.7f?Decision.Fight:Decision.Report;if(c.Irritation>=3)return Decision.Warn;return Decision.Refuse;}
        float desire=ConversationDrive.Desire(npc.Personality,npc.Emotion,working?.25f:1f);
        if(opening&&working)c.Irritation+=.5f;
        if(turns>=2+Mathf.RoundToInt(desire*10)||c.Irritation>=2)
        {c.RefusedUntil=now+900;return Decision.Refuse;}
        return Decision.Continue;
    }
    public void Refused(string npc,string other,double now){var c=Get(npc,other,now);c.RefusedUntil=Math.Max(c.RefusedUntil,now+900);}
    public void Remember(WorldMind world,string npc,string other,string location,double now,string goal,string outcome,int reward,string detail)
    {
        if(reward==0||world==null)return;
        var e=new Episode{Id=Guid.NewGuid().ToString(),Npc=npc,Other=other,Location=location,Goal=goal,Outcome=outcome,Reward=reward,Detail=detail,Day=(long)(now/86400)};
        episodes.Add(e);
        var id=Guid.Parse(e.Id);
        world.Memory.Add(new Memory(id,other,npc,location,DateTimeOffset.UnixEpoch.AddSeconds(now),Describe(e)));
        world.Describe(npc,new MemoryFact(id,reward>0?FactKind.Aid:FactKind.Threat,other,npc,Mathf.Clamp01(Mathf.Abs(reward)/5f)));
    }
    static string Describe(Episode e)=>"Conversation: "+e.Goal+"; "+e.Outcome+"; "+e.Detail;
    public void Advance(double now,WorldMind world)
    {
        long next=(long)(now/86400);if(next<=day||world==null)return;
        foreach(var e in episodes)
        {
            int age=(int)Math.Min(3650,Math.Max(0,next-e.Day));
            if(age<=e.Compression)continue;
            int keep=Math.Max(0,240-age*24);
            if(e.Detail.Length>keep)e.Detail=keep==0?"":e.Detail.Substring(0,keep);
            e.Compression=age;world.Memory.CompressConversation(Guid.Parse(e.Id),Describe(e));
        }
        day=next;
    }
    public Snapshot Capture()=>new Snapshot{Contacts=contacts.ToArray(),Episodes=episodes.ToArray(),Day=day};
    public void Restore(Snapshot s){contacts.Clear();episodes.Clear();day=-1;if(s==null)return;contacts.AddRange(s.Contacts??Array.Empty<Contact>());episodes.AddRange(s.Episodes??Array.Empty<Episode>());day=s.Day;}
}
