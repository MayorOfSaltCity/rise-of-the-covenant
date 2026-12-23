using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class FreeWillController
{
    public enum Intent { Duty, Break, Socialise, Fight, ReturnHome }
    [Serializable] public sealed class Person
    {
        public string Id, Opponent, Allegiance;
        public Intent Action;
        public long Until, Next;
        public float Hope, Resentment, Loyalty, Courage;
        public int InitialAge, Lifespan;
        public long BirthHour;
        public int Victories, Defeats;
        public bool Armed;
    }
    [Serializable] public sealed class Snapshot { public Person[] People; public long Hour; }
    readonly PopulationRoster roster;
    readonly Dictionary<string,Person> people=new Dictionary<string,Person>(StringComparer.Ordinal);
    readonly Dictionary<string,PopulationCharacterSheet[]> towns;
    long hour=-1;
    public FreeWillController(PopulationRoster roster)
    {
        this.roster=roster;
        towns=roster.Sheets.GroupBy(s=>s.Settlement??"").ToDictionary(g=>g.Key,g=>g.ToArray());
        foreach(var s in roster.Sheets)people.Add(s.StableId,new Person{Id=s.StableId,Allegiance=s.Settlement??"",InitialAge=18+(int)(Roll(s.StableId,0,11)*45),Lifespan=70+(int)(Roll(s.StableId,0,12)*25),Loyalty=.65f,Courage=.3f+.6f*Roll(s.StableId,0,1)});
    }
    static float Roll(string id,long time,int salt)
    {
        unchecked {uint h=2166136261;foreach(char c in id)h=(h^c)*16777619;h=(h^(uint)time)*16777619;h=(h^(uint)salt)*16777619;h^=h>>16;h*=2246822519u;h^=h>>13;return (h&0xffffff)/16777216f;}
    }
    public Person Get(string id)=>id!=null&&people.TryGetValue(id,out var p)?p:null;
    public void Influence(string id,float hope,float resentment)
    {
        var p=Get(id);if(p==null)return;p.Hope=Mathf.Clamp01(p.Hope+hope);p.Resentment=Mathf.Clamp01(p.Resentment+resentment);
    }
    public void RespondToPlayerAttack(string id,bool trained)
    {
        var p=Get(id);if(p==null||roster.IsDead(id))return;
        p.Resentment=Mathf.Clamp01(p.Resentment+.12f);
        p.Action=trained||p.Courage>=.48f?Intent.Fight:Intent.ReturnHome;
        p.Opponent=p.Action==Intent.Fight?"CH001":null;p.Armed=trained||roster.OccupationOf(id)==PopulationOccupation.Bandit;
        p.Until=Math.Max(hour+1,p.Until);
    }
    public void AdvanceTo(long target,Func<string,string,int> affinity)
    {
        if(hour<0){hour=target-1;foreach(var p in people.Values)p.BirthHour=target-p.InitialAge*8760L;}
        while(hour<target){hour++;foreach(var s in roster.Sheets)
        {
            var p=people[s.StableId];if(roster.IsDead(p.Id)||hour<p.Next)continue;
            p.Next=hour+1;
            if(p.Lifespan==0){p.InitialAge=18+(int)(Roll(p.Id,0,11)*45);p.Lifespan=70+(int)(Roll(p.Id,0,12)*25);p.BirthHour=hour-p.InitialAge*8760L;}
            if(hour-p.BirthHour>=p.Lifespan*8760L){roster.MarkDead(p.Id);continue;}
            if(roster.IsServing(p.Id)&&hour-p.BirthHour>=65*8760L){roster.EndService(p.Id,PopulationServiceExit.Retired);p.Action=Intent.ReturnHome;p.Until=hour+8;continue;}
            if(p.Action==Intent.Fight&&hour<p.Until&&!roster.IsDead(p.Opponent))continue;
            if(hour<p.Until)continue;
            if(p.Action==Intent.Fight&&p.Opponent!=null){var rival=Get(p.Opponent);if(rival!=null&&rival.Action==Intent.Fight&&rival.Opponent==p.Id&&!roster.IsDead(rival.Id)){var winner=Roll(p.Id,hour,19)+p.Courage>Roll(rival.Id,hour,19)+rival.Courage?p:rival;var loser=winner==p?rival:p;winner.Victories++;loser.Defeats++;loser.Resentment=Mathf.Clamp01(loser.Resentment+.05f);winner.Hope=Mathf.Clamp01(winner.Hope+.03f);rival.Action=Intent.Duty;rival.Opponent=null;}}
            p.Action=Intent.Duty;p.Opponent=null;
            if(roster.IsServing(p.Id))
            {
                if(p.Resentment+p.Hope+p.Courage-p.Loyalty>1.3f&&Roll(p.Id,hour,2)<.2f)
                {if(roster.EndService(p.Id,PopulationServiceExit.Deserted)){p.Allegiance="Resistance:"+s.Settlement;p.Action=Intent.ReturnHome;p.Until=hour+8;}continue;}
                if(Roll(p.Id,hour,3)<.0001f&&roster.EndService(p.Id,PopulationServiceExit.Retired)){p.Action=Intent.ReturnHome;p.Until=hour+8;continue;}
            }
            float choice=Roll(p.Id,hour,4);
            if(choice<.12f){p.Action=Intent.Break;p.Until=hour+1;continue;}
            if(choice>.35f)continue;
            var local=towns[s.Settlement??""];
            var other=local[Math.Min(local.Length-1,(int)(Roll(p.Id,hour,5)*local.Length))];
            var q=people[other.StableId];
            if(q==p||roster.IsDead(q.Id)||q.Until>hour)continue;
            p.Action=q.Action=Intent.Socialise;p.Until=q.Until=hour+1;
            float trust=affinity==null?0:affinity(p.Id,q.Id)/100f;
            if(trust>=0){float shared=(p.Hope+q.Hope)*.5f;p.Hope=Mathf.Lerp(p.Hope,shared,.2f);q.Hope=Mathf.Lerp(q.Hope,shared,.2f);}
            bool opposition=roster.IsServing(q.Id)&&!roster.IsServing(p.Id)&&p.Hope+p.Resentment+p.Courage>1.8f;
            if((trust<-.2f||opposition)&&Roll(p.Id,hour,6)<.35f)
            {p.Armed=opposition&&roster.IsServing(p.Id);q.Armed=opposition&&roster.IsServing(q.Id);p.Action=q.Action=Intent.Fight;p.Opponent=q.Id;q.Opponent=p.Id;p.Until=q.Until=hour+1;}
        }}
    }
    public Snapshot Capture()=>new Snapshot{Hour=hour,People=people.Values.OrderBy(p=>p.Id,StringComparer.Ordinal).Select(Clone).ToArray()};
    static Person Clone(Person p)=>new Person{Id=p.Id,Opponent=p.Opponent,Allegiance=p.Allegiance,Action=p.Action,Until=p.Until,Next=p.Next,Hope=p.Hope,Resentment=p.Resentment,Loyalty=p.Loyalty,Courage=p.Courage,InitialAge=p.InitialAge,Lifespan=p.Lifespan,BirthHour=p.BirthHour,Victories=p.Victories,Defeats=p.Defeats,Armed=p.Armed};
    public void Validate(Snapshot s)
    {
        if(s==null||s.People==null||s.People.Length!=people.Count||s.Hour< -1)throw new ArgumentException("Invalid free will snapshot");
        var ids=new HashSet<string>();
        foreach(var p in s.People)if(p==null||!people.ContainsKey(p.Id)||!ids.Add(p.Id)||!Enum.IsDefined(typeof(Intent),p.Action)||(p.Opponent!=null&&p.Opponent!=""&&!people.ContainsKey(p.Opponent)&&p.Opponent!="CH001"))throw new ArgumentException("Invalid free will person");
    }
    public void Restore(Snapshot s){Validate(s);hour=s.Hour;foreach(var p in s.People)people[p.Id]=Clone(p);}
}
