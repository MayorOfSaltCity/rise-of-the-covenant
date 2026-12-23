using NUnit.Framework;
using UnityEngine;
using Covenant.Construction;

public sealed class ConstructionTests
{
    [Test] public void WorkshopIsStructurallyOrdered()
    {
        var modules=ConstructionPlan.Modules(ConstructionPlan.Workshop);
        Assert.AreEqual(ConstructionPlan.WorkshopModuleCount,modules.Length);
        Assert.AreEqual(PartKind.Foundation,modules[0].Kind);
        Assert.AreEqual(PartKind.Floor,modules[1].Kind);
        Assert.AreEqual(1,System.Array.FindAll(modules,m=>m.Kind==PartKind.DoorWall).Length);
        Assert.Less(System.Array.FindIndex(modules,m=>m.Kind==PartKind.Rafter),System.Array.FindIndex(modules,m=>m.Kind==PartKind.Roof));
    }
    [Test] public void LabourAndMaterialsAreBothRequired()
    {
        var modules=ConstructionPlan.Modules(ConstructionPlan.Workshop);
        var progress=new ConstructionProgress();var stock=new Supplies(0,0,0);
        Assert.AreEqual(0,progress.Contribute(modules,ref stock,100));
        Assert.AreEqual(0,progress.Completed);
        stock=ConstructionPlan.Total(ConstructionPlan.Workshop);
        var initial=stock.Stone;
        Assert.AreEqual(0,progress.Contribute(modules,ref stock,0));
        Assert.AreEqual(initial,stock.Stone);
        Assert.AreEqual(0,progress.Contribute(modules,ref stock,2));
        Assert.AreEqual(initial-modules[0].Cost.Stone,stock.Stone);
        Assert.AreEqual(2,progress.Labor);
        var restored=JsonUtility.FromJson<ConstructionProgress>(JsonUtility.ToJson(progress));
        Assert.AreEqual(1,restored.Contribute(modules,ref stock,4));
        Assert.AreEqual(initial-modules[0].Cost.Stone,stock.Stone);
        Assert.AreEqual(1,restored.Completed);
        restored.Contribute(modules,ref stock,1000);
        Assert.AreEqual(modules.Length,restored.Completed);
        Assert.AreEqual(0,stock.Stone+stock.Timber+stock.Cover);
        Assert.AreEqual(0,restored.Contribute(modules,ref stock,100));
    }
    [Test] public void CorruptProgressIsRejected()
    {
        var modules=ConstructionPlan.Modules(ConstructionPlan.Workshop);
        var progress=new ConstructionProgress{Completed=17};
        Assert.Throws<System.ArgumentException>(()=>progress.Validate(modules,new Supplies(0,0,0)));
    }
}
