using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class FreeWillController
{
    public enum Intent { Duty, Break, Socialise, Fight, ReturnHome, Survival }
    public enum PreferenceDomain { Activity, Individual, SocialGroup, Behaviour, Environment }
    [Serializable] public sealed class Preference
    {
        public PreferenceDomain Domain;
        public string Subject;
        public int Value;
    }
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
        public Preference[] Preferences;
    }
    [Serializable] public sealed class Snapshot { public Person[] People; public long Hour; }
    readonly PopulationRoster roster;
    readonly Dictionary<string,Person> people=new Dictionary<string,Person>(StringComparer.Ordinal);
    long hour=-1;
    public FreeWillController(PopulationRoster roster)
    {
        this.roster=roster;
        foreach(var s in roster.Sheets)people.Add(s.StableId,new Person{Id=s.StableId,Allegiance=s.Settlement??"",InitialAge=18+(int)(Roll(s.StableId,0,11)*45),Lifespan=70+(int)(Roll(s.StableId,0,12)*25),Loyalty=.65f,Courage=.3f+.6f*Roll(s.StableId,0,1)});
    }
    static float Roll(string id,long time,int salt)
    {
        unchecked {uint h=2166136261;foreach(char c in id)h=(h^c)*16777619;h=(h^(uint)time)*16777619;h=(h^(uint)salt)*16777619;h^=h>>16;h*=2246822519u;h^=h>>13;return (h&0xffffff)/16777216f;}
    }
    public Person Get(string id)=>id!=null&&people.TryGetValue(id,out var p)?p:null;
    static readonly string[] Activities={"hunting","fishing","travel","farming","fighting","trading","socialising"};
    static readonly string[] Behaviours={"honesty","generosity","aggression","loyalty","cruelty"};
    static readonly string[] Environments={"crowds","wilderness","rain","danger"};
    static Preference[] Defaults(string id)
    {
        var list=new List<Preference>();
        void Add(PreferenceDomain domain,string[] subjects)
        {
            for(int i=0;i<subjects.Length;i++)list.Add(new Preference{Domain=domain,Subject=subjects[i],Value=Mathf.RoundToInt((Roll(id,0,100+(int)domain*100+i)-.5f)*120)});
        }
        Add(PreferenceDomain.Activity,Activities);Add(PreferenceDomain.Behaviour,Behaviours);Add(PreferenceDomain.Environment,Environments);
        return list.ToArray();
    }
    public int PreferenceOf(string id,PreferenceDomain domain,string subject)
    {
        var p=Get(id);if(p==null||string.IsNullOrWhiteSpace(subject))return 0;
        p.Preferences??=Defaults(id);
        return p.Preferences.FirstOrDefault(x=>x.Domain==domain&&string.Equals(x.Subject,subject,StringComparison.OrdinalIgnoreCase))?.Value??0;
    }
    // Call only for an experienced or reliably communicated event, never an unaccepted invitation.
    public void LearnPreference(string id,PreferenceDomain domain,string subject,int change)
    {
        var p=Get(id);if(p==null||string.IsNullOrWhiteSpace(subject)||!Enum.IsDefined(typeof(PreferenceDomain),domain))return;
        int previous=PreferenceOf(id,domain,subject);
        var entry=p.Preferences.FirstOrDefault(x=>x.Domain==domain&&string.Equals(x.Subject,subject,StringComparison.OrdinalIgnoreCase));
        if(entry==null){entry=new Preference{Domain=domain,Subject=subject};p.Preferences=p.Preferences.Concat(new[]{entry}).ToArray();}
        entry.Value=(int)Math.Max(-100L,Math.Min(100L,(long)previous+change));
    }
    public float SharedActivityWillingness(string id,string companion,string activity,int trust,float risk)
    {
        return Mathf.Clamp(PreferenceOf(id,PreferenceDomain.Activity,activity)*.004f+
            PreferenceOf(id,PreferenceDomain.Individual,companion)*.003f+
            Mathf.Clamp(trust,-100,100)*.003f-Mathf.Clamp01(risk)*.5f,-1,1);
    }
    // Survival is an autonomous intent and may interrupt ordinary duty, but never an active fight.
    public Func<string,bool> SurvivalInTransit;
    public bool ChooseSurvival(string id,long at)
    {
        var p=Get(id);if(p==null||roster.IsDead(id)||p.Action==Intent.Fight)return false;
        p.Action=Intent.Survival;p.Opponent=null;p.Until=at+1;return true;
    }
    public void ReleaseSurvival(string id,long at){var p=Get(id);if(p!=null&&p.Action==Intent.Survival){p.Action=Intent.Duty;p.Until=at;}}
    public void Influence(string id,float hope,float resentment)
    {
        var p=Get(id);if(p==null)return;p.Hope=Mathf.Clamp01(p.Hope+hope);p.Resentment=Mathf.Clamp01(p.Resentment+resentment);
    }
    public void AdvanceTo(long target,Func<string,string,int> affinity)
    {
        if(hour<0){hour=target-1;foreach(var p in people.Values)p.BirthHour=target-p.InitialAge*8760L;}
        while(hour<target){hour++;var towns=roster.Sheets.GroupBy(s=>s.Settlement??"").ToDictionary(g=>g.Key,g=>g.ToArray());foreach(var s in roster.Sheets)
        {
            var p=people[s.StableId];if(roster.IsDead(p.Id)||hour<p.Next)continue;
            p.Next=hour+1;
            if(p.Lifespan==0){p.InitialAge=18+(int)(Roll(p.Id,0,11)*45);p.Lifespan=70+(int)(Roll(p.Id,0,12)*25);p.BirthHour=hour-p.InitialAge*8760L;}
            if(hour-p.BirthHour>=p.Lifespan*8760L){roster.MarkDead(p.Id);continue;}
            if(roster.IsServing(p.Id)&&hour-p.BirthHour>=65*8760L){roster.EndService(p.Id,PopulationServiceExit.Retired);p.Action=Intent.ReturnHome;p.Until=hour+8;continue;}
            if(SurvivalInTransit?.Invoke(p.Id)==true){p.Action=Intent.Survival;p.Until=hour+1;p.Opponent=null;continue;}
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
            if(choice>.35f+PreferenceOf(p.Id,PreferenceDomain.Activity,"socialising")*.001f)continue;
            var local=towns[s.Settlement??""];
            var other=local[Math.Min(local.Length-1,(int)(Roll(p.Id,hour,5)*local.Length))];
            var q=people[other.StableId];
            if(q==p||roster.IsDead(q.Id)||q.Until>hour||SurvivalInTransit?.Invoke(q.Id)==true)continue;
            if(PreferenceOf(p.Id,PreferenceDomain.Individual,q.Id)<-60||PreferenceOf(q.Id,PreferenceDomain.Individual,p.Id)<-60)continue;
            p.Action=q.Action=Intent.Socialise;p.Until=q.Until=hour+1;
            float trust=affinity==null?0:affinity(p.Id,q.Id)/100f;
            if(trust>=0){float shared=(p.Hope+q.Hope)*.5f;p.Hope=Mathf.Lerp(p.Hope,shared,.2f);q.Hope=Mathf.Lerp(q.Hope,shared,.2f);}
            bool opposition=roster.IsServing(q.Id)&&!roster.IsServing(p.Id)&&p.Hope+p.Resentment+p.Courage>1.8f;
            if((trust<-.2f||opposition)&&Roll(p.Id,hour,6)<.35f)
            {p.Armed=opposition&&roster.IsServing(p.Id);q.Armed=opposition&&roster.IsServing(q.Id);p.Action=q.Action=Intent.Fight;p.Opponent=q.Id;q.Opponent=p.Id;p.Until=q.Until=hour+1;}
        }}
    }
    public Snapshot Capture()=>new Snapshot{Hour=hour,People=people.Values.OrderBy(p=>p.Id,StringComparer.Ordinal).Select(Clone).ToArray()};
    static Person Clone(Person p)=>new Person{Id=p.Id,Opponent=p.Opponent,Allegiance=p.Allegiance,Action=p.Action,Until=p.Until,Next=p.Next,Hope=p.Hope,Resentment=p.Resentment,Loyalty=p.Loyalty,Courage=p.Courage,InitialAge=p.InitialAge,Lifespan=p.Lifespan,BirthHour=p.BirthHour,Victories=p.Victories,Defeats=p.Defeats,Armed=p.Armed,Preferences=(p.Preferences??Defaults(p.Id)).Select(x=>new Preference{Domain=x.Domain,Subject=x.Subject,Value=x.Value}).ToArray()};
    public void Validate(Snapshot s)
    {
        if(s==null||s.People==null||s.People.Length!=people.Count||s.Hour< -1)throw new ArgumentException("Invalid free will snapshot");
        var ids=new HashSet<string>();
        foreach(var p in s.People)if(p?.Preferences!=null&&p.Preferences.Any(x=>x==null||!Enum.IsDefined(typeof(PreferenceDomain),x.Domain)||string.IsNullOrWhiteSpace(x.Subject)||x.Value< -100||x.Value>100))throw new ArgumentException("Invalid preference matrix");
        foreach(var p in s.People)if(p==null||!people.ContainsKey(p.Id)||!ids.Add(p.Id)||!Enum.IsDefined(typeof(Intent),p.Action)||(p.Opponent!=null&&p.Opponent!=""&&p.Opponent!="CH001"&&!people.ContainsKey(p.Opponent)))throw new ArgumentException("Invalid free will person");
    }
    public void Restore(Snapshot s){Validate(s);hour=s.Hour;foreach(var p in s.People)people[p.Id]=Clone(p);}
}
