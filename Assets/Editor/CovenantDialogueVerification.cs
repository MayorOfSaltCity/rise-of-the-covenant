using System;
using System.Linq;
using UnityEditor;
using Covenant.Dialogue;
using Covenant.WorldMemory;
using UnityEngine;

public static class CovenantDialogueVerification
{
    [MenuItem("Covenant/World/Verify Conversation Memory")]
    public static void Verify()
    {
        var world=new WorldMind();var mind=new ConversationMind();
        var episode=Guid.NewGuid();
        mind.RecordDialogueTurn(world,episode,"resident-a","CH001","Hearthspire",10,"CH001","I am seeking a blue lantern.");
        mind.RecordDialogueTurn(world,episode,"resident-a","CH001","Hearthspire",12,"resident-a","I heard you are seeking a blue lantern.");
        mind.MarkEncounter("resident-a","CH001",12);
        // This is a deterministic test fixture, not playable dialogue or a model fallback.
        var loaded=WorldMind.Load(world.Save());
        var restored=new ConversationMind();
        restored.Restore(mind.Capture());
        var known=loaded.Memory.Recall("resident-a","CH001").Single();
        Require(known.Content.Contains("blue lantern")&&known.Content.Contains("Other said:")&&known.Content.Contains("NPC said:"),"Actual turns must survive save/load.");
        Require(loaded.Memory.Recall("resident-b","CH001").Count==0,"A different NPC must not magically know the exchange.");
        Require(!restored.CanInitiate("resident-a","CH001",100)&&restored.CanInitiate("resident-a","CH001",3612),"Encounter cooldown must persist in simulation time.");
        var request=new DialogueRequest("resident-a","CH001","Resident",
            new EnvironmentContext("Hearthspire","","","","Socialise"),
            new PersonalityProfile(.5f,.5f,.5f,.5f,.5f,.5f,.5f,.5f),default(EmotionalState),
            Array.Empty<Relationship>(),Intent.Curiosity,"Do you remember me?",Array.Empty<QuestContext>(),new[]{"CH001"});
        var firstContact=PromptBuilder.Build(new MemoryModel(),request with {Input="Hello."},new ConversationSession());
        Require(firstContact.Allowed.Count==0&&firstContact.Prompt.Context.Contains("Hello.")&&firstContact.Prompt.Context.Contains("resident-a"),
            "A newly loaded world with empty memory must still build a valid greeting prompt.");
        var prepared=PromptBuilder.Build(loaded.Memory,request,new ConversationSession());
        Require(prepared.Prompt.Context.Contains("blue lantern")&&prepared.Prompt.Context.Contains("Do you remember me?"),"Dynamic model must receive current input and past accessible conversation.");
        Debug.Log("COVENANT_CONVERSATION_MEMORY_VERIFIED");
    }
    static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
}
