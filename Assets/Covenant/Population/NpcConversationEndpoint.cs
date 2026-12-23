using UnityEngine;
using Covenant.Characters.Actions;
using Covenant.Combat;

/// <summary>Short voluntary conversation at the NPC's location, not a permanent routine override.</summary>
public sealed class NpcConversationEndpoint:MonoBehaviour,IConversationEndpoint
{
    PopulationStreamer world;
    PopulationMember member;
    CharacterActions interlocutor;
    public bool Talking=>interlocutor!=null;
    public void Configure(PopulationStreamer population,PopulationMember person){world=population;member=person;}
    public bool WillTalk
    {
        get
        {
            if(world==null||member?.Sheet==null||!isActiveAndEnabled||world.Roster.IsDead(member.Sheet.StableId))return false;
            var actor=GetComponent<Combatant>();var person=world.FreeWill.Get(member.Sheet.StableId);
            var activity=GetComponent<PopulationLife>()?.Activity;
            return actor!=null&&actor.Active&&person!=null&&person.Action!=FreeWillController.Intent.Fight&&
                person.Action!=FreeWillController.Intent.ReturnHome&&!world.Industry.IsCarrier(member.Sheet.StableId)&&activity!="Sleep"&&
                world.Roster.OccupationOf(member.Sheet.StableId)!=PopulationOccupation.Bandit&&person.Resentment<.8f;
        }
    }
    public bool TryBegin(CharacterActions actor)
    {
        if(actor==null||Talking||!WillTalk)return false;
        interlocutor=actor;return true;
    }
    public void End(CharacterActions actor){if(interlocutor==actor)interlocutor=null;}
    void Update()
    {
        if(interlocutor==null)return;
        if(!WillTalk||!interlocutor.Condition.Conscious||!PlayerWorldInteraction.InReach(interlocutor.transform,transform,2.5f))
        {var old=interlocutor;interlocutor=null;old.EndConversation();return;}
        var delta=interlocutor.transform.position-transform.position;delta.y=0;
        if(delta.sqrMagnitude>.01f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(delta),360*Time.deltaTime);
    }
    void OnDisable(){if(interlocutor!=null){var old=interlocutor;interlocutor=null;old.EndConversation();}}
}
