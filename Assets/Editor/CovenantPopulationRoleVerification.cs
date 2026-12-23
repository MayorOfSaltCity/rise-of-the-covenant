using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Run via Covenant/World/Verify Character Sheets and Occupations, or -executeMethod CovenantPopulationRoleVerification.Verify.</summary>
public static class CovenantPopulationRoleVerification
{
    static void Require(bool condition,string explanation){if(!condition)throw new InvalidOperationException(explanation);}
    static PopulationCharacterSheet Sheet(string id,string town,PopulationOccupation occupation,PopulationOccupation trade,bool story=false)=>
        new PopulationCharacterSheet(id,story?"CH-test":"",id,"Original biography of "+id,town,"Forge",false,story,occupation,trade);
    [MenuItem("Covenant/World/Verify Character Sheets and Occupations")]
    public static void Verify()
    {
        var smith=Sheet("smith","town",PopulationOccupation.Smith,PopulationOccupation.Smith);
        var successor=Sheet("resident","town",PopulationOccupation.None,PopulationOccupation.Smith);
        var foreign=Sheet("foreign","other",PopulationOccupation.None,PopulationOccupation.Smith);
        var named=Sheet("named","town",PopulationOccupation.None,PopulationOccupation.Smith,true);
        var merchant=Sheet("merchant","town",PopulationOccupation.Merchant,PopulationOccupation.Merchant);
        var retired=Sheet("retired","town",PopulationOccupation.None,PopulationOccupation.None);
        var roster=new PopulationRoster(new[]{smith,successor,foreign,named,merchant,retired});
        var job=roster.JobOf(smith.StableId);string id=job.Id;string workplace=job.Landmark;
        Require(roster.FillVacancies()==0&&roster.JobOf(smith.StableId)==job,"Active or streamed-out worker must not be replaced");
        Require(roster.MarkDead(smith.StableId)&&!roster.MarkDead(smith.StableId),"Death exactly once");
        Require(string.IsNullOrEmpty(job.Occupant)&&roster.JobOf(smith.StableId)==null,"Death releases job");
        Require(!roster.TryAssign(foreign.StableId,id)&&!roster.TryAssign(smith.StableId,id),"Remote/dead residents excluded");
        Require(roster.FillVacancies()==1&&roster.JobOf(successor.StableId)==job&&job.Landmark==workplace,"Same workplace passed to resident");
        Require(successor.StableId=="resident"&&successor.Biography=="Original biography of resident"&&successor.InitialOccupation==PopulationOccupation.None,
            "New occupation must not rewrite identity, biography or origin");
        Require(roster.JobOf(named.StableId)==null,"Story character must not be auto-appointed");
        Require(roster.GrantQualification(merchant.StableId,PopulationOccupation.Smith),"Training is separate from identity");
        roster.Release(successor.StableId);
        Require(roster.TryAssign(merchant.StableId,id)&&roster.OccupationOf(merchant.StableId)==PopulationOccupation.Smith,"Qualified career change");
        Require(roster.Jobs.Any(j=>j.Occupation==PopulationOccupation.Merchant&&string.IsNullOrEmpty(j.Occupant)),"Previous job becomes vacant");
        var restored=new PopulationRoster(new[]{smith,successor,foreign,named,merchant,retired});
        restored.Restore(JsonUtility.FromJson<PopulationRoster.Snapshot>(JsonUtility.ToJson(roster.Capture())));
        Require(restored.IsDead(smith.StableId)&&restored.OccupationOf(merchant.StableId)==PopulationOccupation.Smith&&
            restored.IsQualified(merchant.StableId,PopulationOccupation.Smith)&&restored.History.Count()==roster.History.Count(),"Roster round trip");
        Require(restored.FillVacancies()==0,"Unqualified/foreign/story residents must not fill remaining job");

        var library=PopulationAnimationLibrary.Load();
        Require(library!=null&&library.male!=null&&library.female!=null,"Serialized clip library missing");
        foreach(var set in new[]{library.male,library.female})
        {
            Require(set.Valid&&set.walk.isLooping&&set.run!=null&&set.run.humanMotion,"Humanoid locomotion reference invalid");
            foreach(var field in typeof(PopulationAnimationLibrary.ClipSet).GetFields())
            {
                var clip=field.GetValue(set) as AnimationClip;
                Require(clip!=null&&clip.humanMotion,"Invalid humanoid reference: "+field.Name);
            }
        }
        foreach(var field in typeof(PopulationAnimationLibrary).GetFields().Where(f=>f.FieldType==typeof(AnimationClip)||f.FieldType==typeof(GameObject)))
            Require(field.GetValue(library) is UnityEngine.Object obj&&obj!=null,"Missing shared asset: "+field.Name);

        const string path="Assets/Scenes/GameWorld.unity";
        var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        bool opened=!scene.IsValid()||!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try
        {
            var root=scene.GetRootGameObjects().Single(o=>o.name=="Trivium People");
            var members=root.GetComponentsInChildren<PopulationMember>(true);
            var catalog=new PopulationSheetCatalog();
            var sheets=members.Select(catalog.Resolve).ToArray();
            Require(sheets.Length>=220&&sheets.Select(s=>s.StableId).Distinct().Count()==sheets.Length,"Population identity count");
            var serviceSheets=sheets.Where(s=>s.CanonId!="CH001").ToArray();
            foreach(var town in serviceSheets.Where(s=>PopulationMilitaryPolicy.IsService(PopulationMilitaryPolicy.ServiceRole(s.Settlement))).Select(s=>s.Settlement).Distinct())
            {
                var local=serviceSheets.Where(s=>s.Settlement==town&&s.InitialOccupation!=PopulationOccupation.Bandit).ToArray();
                int serving=local.Count(s=>PopulationMilitaryPolicy.IsService(s.InitialOccupation));
                int civilians=local.Length-serving;
                Require(serving==civilians*PopulationMilitaryPolicy.PersonnelPerCivilian,
                    town+" does not have exactly two active personnel per civilian. Run Add Controlled Settlement Soldiery.");
            }
            var world=scene.GetRootGameObjects().Single(o=>o.name=="Trivium World").transform;
            var actualRoster=new PopulationRoster(serviceSheets);
            var government=new GovernmentSimulation(actualRoster);
            Require(government.Charters.Count()==5,"Expected five living political institutions");
            foreach(var charter in government.Charters)
            {
                var seat=world.Find(charter.Seat);
                Require(seat!=null&&seat.Find(charter.Landmark)!=null,"Missing authored government workplace: "+charter.Seat+"/"+charter.Landmark);
                Require(actualRoster.FindJob(charter.OfficeJob)?.Controlled==true,"Office must be protected government employment: "+charter.OfficeJob);
            }
            Require(government.Holder("C02")=="CH017"&&government.Holder("C04")=="CH044"&&government.Holder("C05")=="CH025",
                "Initial office holders must use canonical NPC identities");
            Require(government.Holder("C01")==null&&government.Holder("C03")==null,"New administrative roles must start vacant");
            Require(government.IssueOrder("C04","CH044","C04 Highland dominion/Celestial capital",MilitaryStandingOrder.ReinforcedPatrol,1,"Local verification")&&
                government.OrderFor("C04 Highland dominion/Celestial capital")==MilitaryStandingOrder.ReinforcedPatrol,"Lawful holder order changes");
            var governmentSnapshot=JsonUtility.FromJson<GovernmentSimulation.Snapshot>(JsonUtility.ToJson(government.Capture()));
            government.Validate(governmentSnapshot);
            Debug.Log("Population government: five canon institutions, actual workplace anchors, authority and Unity JSON verified.");
            var tomas=sheets.Single(s=>s.CanonId=="CH006");
            Require(tomas.InitialOccupation==PopulationOccupation.Clerk&&tomas.Biography=="copyist","Tomas wears smith clothes but is a copyist");
            Require(sheets.Any(s=>s.InitialOccupation==PopulationOccupation.Smith&&s.InitialWorkLandmark!=""),"No existing forge job anchor");
            foreach(var town in sheets.Where(s=>s.InitialOccupation==PopulationOccupation.Smith).Select(s=>s.Settlement).Distinct())
                Require(sheets.Any(s=>s.Settlement==town&&s.InitialOccupation==PopulationOccupation.None&&s.CanAutoTake(PopulationOccupation.Smith)),
                    "No eligible local smith successor in "+town);
        }
        finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
        Debug.Log("Population: identity, occupation transfer, death, qualification, save round-trip, unique sheets, controlled settlement ratio and humanoid library verified.");
    }
}
