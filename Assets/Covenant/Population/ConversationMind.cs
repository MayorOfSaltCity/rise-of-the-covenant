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
    [Serializable] public sealed class Contact { public string Npc, Other; public float Irritation; public double Last, RefusedUntil, LastEscalation, NextInitiation; public int Escalation, Trust; }
    [Serializable] public sealed class Episode { public string Id,Npc,Other,Location,Goal,Outcome,Detail,Receipt; public int Reward,Compression,Recalls; public string[] Facts; public long Day; }
    [Serializable] public sealed class Snapshot { public Contact[] Contacts; public Episode[] Episodes; public long Day=-1; public long NewsHour=-1; public RumorReceipt[] Rumors; }
    [Serializable] public sealed class RumorReceipt { public string Memory, Root, Recipient; public int Hops; }
    readonly List<RumorReceipt> rumors=new();
    readonly List<Contact> contacts=new();
    readonly List<Episode> episodes=new();
    long day=-1,newsHour=-1;
    Contact Get(string npc,string other,double now)
    {
        var c=contacts.FirstOrDefault(x=>x.Npc==npc&&x.Other==other);
        if(c==null){c=new Contact{Npc=npc,Other=other,Last=now};contacts.Add(c);}
        c.Irritation=Mathf.Max(0,c.Irritation-(float)Math.Max(0,now-c.Last)/1800f);c.Last=now;return c;
    }
    public int TrustOf(string npc,string other)=>contacts.FirstOrDefault(c=>c.Npc==npc&&c.Other==other)?.Trust??0;
    public Relationship[] RelationshipsFor(WorldMind world,string npc,string other)
    {
        var relationships=world.RelationshipsOf(npc).ToList();
        int index=relationships.FindIndex(r=>r.Entity==other);
        float trust=TrustOf(npc,other)/100f;
        if(index<0)relationships.Add(new Relationship(other,0,trust));
        else relationships[index]=relationships[index] with {Trust=Mathf.Clamp(relationships[index].Trust+trust,-1,1)};
        return relationships.ToArray();
    }
    public void RecordTrust(WorldMind world,string npc,string other,string location,double now,int change,string reason,string receipt=null)
    {
        if(world==null||!world.IsRegistered(npc)||change==0||(!string.IsNullOrEmpty(receipt)&&episodes.Any(e=>e.Receipt==receipt)))return;
        var contact=Get(npc,other,now);
        var id=Guid.NewGuid();
        var episode=new Episode{Id=id.ToString(),Npc=npc,Other=other,Location=location,Goal="Trust",Outcome=reason,Reward=change,Detail="",Facts=Array.Empty<string>(),Day=(long)(now/86400),Receipt=receipt};
        world.Memory.Add(new Memory(id,other,npc,location,DateTimeOffset.UnixEpoch.AddSeconds(now),Describe(episode)));
        episodes.Add(episode);
        contact.Trust=Mathf.Clamp(contact.Trust+Mathf.Clamp(change,-100,100),-100,100);
    }
    public Decision Assess(NpcIdentity npc,string other,double now,bool working,int turns,bool opening,WorldMind world=null)
    {
        var c=Get(npc.Id,other,now);
        if(now<c.RefusedUntil){c.Irritation=Mathf.Min(10,c.Irritation+1.5f);c.RefusedUntil=Math.Max(c.RefusedUntil,now+900);
            int level=c.Irritation>=6?2:c.Irritation>=3?1:0;
            if(level==0)return Decision.Refuse;
            if(level<=c.Escalation&&now-c.LastEscalation<900)return Decision.Refuse;
            c.Escalation=level;c.LastEscalation=now;
            return level==1?Decision.Warn:npc.Personality.Aggression>.7f?Decision.Fight:Decision.Report;}
        float affinity=world==null?0:RelationshipsFor(world,npc.Id,other).Where(r=>r.Entity==other).Sum(r=>r.Trust*.5f+r.Attachment*.25f);
        if(world!=null)affinity+=world.Infer(npc.Id,other).Sum(f=>f.Kind==FactKind.Aid?.1f*f.Severity:-.15f*f.Severity);
        float desire=Mathf.Clamp01(ConversationDrive.Desire(npc.Personality,npc.Emotion,working?.25f:1f)+Mathf.Clamp(affinity,-.5f,.5f));
        if(opening&&working)c.Irritation+=.5f;
        if(turns>=2+Mathf.RoundToInt(desire*10)||c.Irritation>=2)
        {c.RefusedUntil=now+900;return Decision.Refuse;}
        return Decision.Continue;
    }
    public bool CanInitiate(string npc,string other,double now)
    {
        var contact=contacts.FirstOrDefault(x=>x.Npc==npc&&x.Other==other);
        return contact==null||(now>=contact.RefusedUntil&&now>=contact.NextInitiation);
    }
    public void MarkEncounter(string npc,string other,double now)
    {
        var contact=Get(npc,other,now);
        contact.NextInitiation=Math.Max(contact.NextInitiation,now+3600); // world time, survives save/load
    }
    public void RecordDialogueTurn(WorldMind world,Guid conversation,string npc,string other,string location,double now,string speaker,string line)
    {
        if(world==null||conversation==Guid.Empty||string.IsNullOrWhiteSpace(line))return;
        string id=conversation.ToString(),utterance=(speaker==other?"Other said: ":"NPC said: ")+line.Trim();
        var episode=episodes.FirstOrDefault(x=>x.Id==id);
        if(episode==null)
        {
            var prior=episodes.LastOrDefault(x=>x.Npc==npc&&x.Other==other);
            episode=new Episode{Id=id,Npc=npc,Other=other,Location=location,Goal="Voluntary conversation",Outcome="Spoken statements, not verified facts",Reward=0,Detail=utterance,Facts=Array.Empty<string>(),Day=(long)(now/86400)};
            episodes.Add(episode);
            world.Memory.Add(new Memory(conversation,other,npc,location,DateTimeOffset.UnixEpoch.AddSeconds(now),Describe(episode)));
            if(prior!=null&&Guid.TryParse(prior.Id,out var previous)&&world.Memory.Knows(npc,previous))
                world.Memory.Connect(npc,previous,conversation,"Later conversation with same person");
        }
        else
        {
            if(episode.Npc!=npc||episode.Other!=other)throw new InvalidOperationException("Conversation identity mismatch.");
            episode.Detail+="\n"+utterance;
            world.Memory.CompressConversation(conversation,Describe(episode));
        }
    }
    public void Refused(string npc,string other,double now){var c=Get(npc,other,now);c.RefusedUntil=Math.Max(c.RefusedUntil,now+900);}
    public void Remember(WorldMind world,string npc,string other,string location,double now,string goal,string outcome,int reward,string detail,string[] facts=null)
    {
        if(world==null)return;
        var e=new Episode{Id=Guid.NewGuid().ToString(),Npc=npc,Other=other,Location=location,Goal=goal,Outcome=outcome,Reward=reward,Detail=detail??"",Facts=facts??Array.Empty<string>(),Day=(long)(now/86400)};
        episodes.Add(e);
        var id=Guid.Parse(e.Id);
        world.Memory.Add(new Memory(id,other,npc,location,DateTimeOffset.UnixEpoch.AddSeconds(now),Describe(e)));
        if(reward!=0)world.Describe(npc,new MemoryFact(id,reward>0?FactKind.Aid:FactKind.Threat,other,npc,Mathf.Clamp01(Mathf.Abs(reward)/5f)));
    }
    static string Describe(Episode e)=>"Conversation: "+e.Goal+"; "+e.Outcome+"; "+string.Join("; ",e.Facts??Array.Empty<string>())+"; "+e.Detail;
    public void Advance(double now,WorldMind world)
    {
        long next=(long)(now/86400);if(next<=day||world==null)return;
        foreach(var e in episodes)
        {
            int age=(int)Math.Min(3650,Math.Max(0,next-e.Day));
            if(age<=e.Compression)continue;
            int keep=Math.Max(0,5-(age-e.Recalls*2));
            var sentences=(e.Detail??"").Split(new[]{'.','!','?'},StringSplitOptions.RemoveEmptyEntries);
            if(sentences.Length>keep)e.Detail=string.Join(". ",sentences.OrderByDescending(x=>x.Split(' ').Length).Take(keep));
            e.Compression=age;world.Memory.CompressConversation(Guid.Parse(e.Id),Describe(e));
        }
        day=next;
    }
    public void Reinforce(string npc,string other,WorldMind world)
    {
        foreach(var e in episodes.Where(e=>e.Npc==npc&&e.Other==other).OrderByDescending(e=>Math.Abs(e.Reward)).ThenByDescending(e=>e.Day).Take(3))
            if(world.Memory.Knows(npc,Guid.Parse(e.Id)))e.Recalls=Math.Min(20,e.Recalls+1);
    }
    public void CompleteTrade(WorldMind world,string npc,string other,string location,double now,string good,int price,bool buy)
    {
        Remember(world,npc,other,location,now,"Exchange goods","Completed voluntary trade",1,"",new[]{(buy?"Sold ":"Bought ")+good,"Price "+price+" gold"});
    }
    public void ResolveDisagreement(WorldMind world,NpcIdentity npc,string other,double now,float positive,float negative)
    {
        if(float.IsNaN(positive)||float.IsNaN(negative)||positive<=0||negative<=0||positive>1||negative>1||Mathf.Abs(positive-negative)>.1f||npc.Personality.Aggression>=.65f)return;
        Remember(world,npc.Id,other,npc.HomeSettlement,now,"Discuss differing views","Agreed to disagree",0,"");
        Refused(npc.Id,other,now);
    }
    public void SpreadNews(double now,WorldMind world,PopulationRoster roster,FreeWillController will)
    {
        long hour=(long)(now/3600);
        if(hour<=newsHour)return;
        newsHour=hour;
        foreach(var town in roster.Sheets.Where(s=>!roster.IsDead(s.StableId)).GroupBy(s=>s.Settlement))
        {
            var people=town.OrderBy(s=>s.StableId,StringComparer.Ordinal).ToArray();
            if(people.Length<2)continue;
            for(int i=0;i<people.Length;i++)
            {
                var source=people[i];if(will.Get(source.StableId)?.Action!=FreeWillController.Intent.Socialise)continue;
                var recipient=people[(i+1+(int)(hour%(people.Length-1)))%people.Length];
                var news=world.Memory.KnownNews(source.StableId).FirstOrDefault(m=>
                    !world.Memory.Knows(recipient.StableId,m.Id)&&!HasNews(world,recipient.StableId,m.Id)&&
                    (m.Content.StartsWith("Rumor: ",StringComparison.Ordinal)||world.Infer(source.StableId,m.Subject).Any(f=>f.MemoryId==m.Id&&f.Severity>=.5f)));
                if(news==null)continue;
                var at=DateTimeOffset.UnixEpoch.AddSeconds(now);
                var id=Guid.NewGuid();
                // A retelling is a separate belief, never a modification of the original evidence.
                string detail=news.Content.StartsWith("Rumor: ",StringComparison.Ordinal)?"Unconfirmed reports concerning "+news.Subject:"Reported event concerning "+news.Subject+": "+news.Content;
                world.Memory.Add(new Memory(id,news.Subject,source.StableId,town.Key??"",at,"Rumor: "+detail));
                world.Memory.Connect(source.StableId,news.Id,id,"unverified retelling");
                world.Memory.Share(source.StableId,recipient.StableId,id,at);
                var parent=rumors.FirstOrDefault(x=>x.Memory==news.Id.ToString());
                rumors.Add(new RumorReceipt{Memory=id.ToString(),Root=parent?.Root??news.Id.ToString(),Recipient=recipient.StableId,Hops=(parent?.Hops??0)+1});
            }
        }
    }
    bool HasNews(WorldMind world,string recipient,Guid memory)
    {
        var root=rumors.FirstOrDefault(x=>x.Memory==memory.ToString())?.Root??memory.ToString();
        return world.Memory.Knows(recipient,Guid.Parse(root))||rumors.Any(x=>x.Root==root&&x.Recipient==recipient);
    }
    public void Validate(Snapshot s)
    {
        if(s==null)return;
        if(s.Day< -1||s.NewsHour< -1)throw new ArgumentException("Invalid conversation clock");
        foreach(var receipt in s.Rumors??Array.Empty<RumorReceipt>())if(receipt==null||!Guid.TryParse(receipt.Memory,out _)||!Guid.TryParse(receipt.Root,out _)||string.IsNullOrEmpty(receipt.Recipient)||receipt.Hops<1)throw new ArgumentException("Invalid rumor receipt");
        var keys=new HashSet<(string,string)>();
        foreach(var c in s.Contacts??Array.Empty<Contact>())
            if(c==null||string.IsNullOrEmpty(c.Npc)||string.IsNullOrEmpty(c.Other)||!keys.Add((c.Npc,c.Other))||float.IsNaN(c.Irritation)||float.IsInfinity(c.Irritation)||c.Irritation<0||c.Trust< -100||c.Trust>100||double.IsNaN(c.Last)||double.IsInfinity(c.Last)||double.IsNaN(c.RefusedUntil)||double.IsInfinity(c.RefusedUntil)||double.IsNaN(c.NextInitiation)||double.IsInfinity(c.NextInitiation))throw new ArgumentException("Invalid conversation contact");
        var ids=new HashSet<Guid>();
        foreach(var e in s.Episodes??Array.Empty<Episode>())
            if(e==null||!Guid.TryParse(e.Id,out var id)||!ids.Add(id)||string.IsNullOrEmpty(e.Npc)||string.IsNullOrEmpty(e.Other)||e.Day<0||e.Compression<0||e.Recalls<0)throw new ArgumentException("Invalid conversation episode");
    }
    public Snapshot Capture()=>new Snapshot{Contacts=contacts.ToArray(),Episodes=episodes.ToArray(),Day=day,NewsHour=newsHour,Rumors=rumors.ToArray()};
    public void Restore(Snapshot s){Validate(s);contacts.Clear();episodes.Clear();rumors.Clear();day=-1;newsHour=-1;if(s==null)return;contacts.AddRange(s.Contacts??Array.Empty<Contact>());episodes.AddRange(s.Episodes??Array.Empty<Episode>());day=s.Day;newsHour=s.NewsHour;rumors.AddRange(s.Rumors??Array.Empty<RumorReceipt>());}
}
