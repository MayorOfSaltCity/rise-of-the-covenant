using System;
using Covenant.Integration;

public static class ResidentDialogueFallback
{
    public static string Reply(NpcIdentity npc,PopulationMember member,string message,bool initiated,int turn)
    {
        string text=(message??"").Trim().ToLowerInvariant();
        string name=npc.DisplayName, home=npc.HomeSettlement, work=npc.Occupation.ToString();
        string activity=member.GetComponent<PopulationLife>()?.Activity??"";
        if(text.Contains("name")||text.Contains("who are you"))return "I'm "+name+". What should I call you?";
        if(text.Contains("work")||text.Contains("job")||text.Contains("trade"))return "My occupation is "+work+". What sort of work do you do?";
        if(text.Contains("where")||text.Contains("home"))return "I live in "+home+". Are you familiar with this place?";
        if(text.Contains("quest")||text.Contains("help"))return "What kind of help are you offering? I would rather be clear about what you can do.";
        if(text.Contains("bye")||text.Contains("farewell"))return "Until next time.";
        if(initiated||text=="hello."||text=="hello"||text=="")
        {
            if(npc.Personality.Aggression>.65f)return "What brings you here, stranger?";
            return "I'm "+name+". "+(activity=="Socialise"?"Have you met many people here?":"What brings you to "+home+"?");
        }
        switch(turn%4)
        {
            case 0:return "What led you to that conclusion?";
            case 1:return "How does that affect the people here?";
            case 2:return "What would you do about it?";
            default:return "I'd like to understand what you mean. Can you tell me more?";
        }
    }
}
