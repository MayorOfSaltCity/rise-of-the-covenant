using System;
using UnityEngine;

public sealed class PopulationAnimationLibrary : ScriptableObject
{
    [Serializable] public sealed class ClipSet
    {
        public AnimationClip idle, idleAlt, walk, run, talk, gather, gatherAlt, mine;
        public AnimationClip hammerStart, hammerLoop, hammerStop, plowStart, plowLoop, plowStop, fishStart, fishLoop, fishStop;
        public bool Valid=>idle!=null&&walk!=null&&idle.humanMotion&&walk.humanMotion;
    }
    public ClipSet male, female;
    public AnimationClip lightAttack,heavyAttack;
    public AnimationClip look, lookAlt, greet, nod, hold, cold;
    public GameObject hammer, pickaxe, plow, rod, basket;
    public ClipSet For(PopulationCharacterSheet sheet)=>sheet.Female?female:male;
    public static PopulationAnimationLibrary Load()=>Resources.Load<PopulationAnimationLibrary>("PopulationAnimationLibrary");
}
