using NUnit.Framework;
using Covenant.Weathering;
using Covenant.Climate;
using Covenant.Performance;
using UnityEngine;

public sealed class WorldWearTests
{
    [Test]
    public void HeavyAtmosphereOnlyAtHighTier()
    {
        foreach (var tier in new[] { PerformanceTier.Low, PerformanceTier.Balanced })
        {
            Assert.Zero(WorldWearPolicy.SandBudget(tier));
            Assert.Zero(WorldWearPolicy.DustBudget(tier));
            Assert.Greater(WorldWearPolicy.LitterPerCell(tier),0);
        }
        Assert.Greater(WorldWearPolicy.SandBudget(PerformanceTier.High),0);
        Assert.Greater(WorldWearPolicy.DustBudget(PerformanceTier.High),0);
    }

    [Test]
    public void ForgeAtmosphereScalesWithoutBypassingLowTier()
    {
        Assert.Zero(WorldWearPolicy.ForgeSmokeBudget(PerformanceTier.Low));
        Assert.Zero(WorldWearPolicy.ForgeEmberBudget(PerformanceTier.Low));
        Assert.Greater(WorldWearPolicy.ForgeSmokeBudget(PerformanceTier.Balanced),0);
        Assert.Greater(WorldWearPolicy.ForgeSmokeBudget(PerformanceTier.High),WorldWearPolicy.ForgeSmokeBudget(PerformanceTier.Balanced));
        Assert.Greater(WorldWearPolicy.ForgeEmberBudget(PerformanceTier.High),WorldWearPolicy.ForgeEmberBudget(PerformanceTier.Balanced));
    }

    [Test]
    public void PerformancePressureAndQualityCapWin()
    {
        Assert.AreEqual(PerformanceTier.Low,WorldWearPolicy.EffectiveTier(PerformanceTier.High,PerformanceTier.Low));
        Assert.AreEqual(PerformanceTier.Balanced,WorldWearPolicy.EffectiveTier(PerformanceTier.Balanced,PerformanceTier.High));
    }

    [Test]
    public void RainAndWetnessSuppressAirborneDebris()
    {
        var state = new WeatherState { WindSpeed = 8, Precipitation = Precipitation.Rain };
        Assert.Zero(WorldWearPolicy.AirborneAmount(state,0));
        state.Precipitation=Precipitation.None;
        Assert.Zero(WorldWearPolicy.AirborneAmount(state,1));
        Assert.Greater(WorldWearPolicy.AirborneAmount(state,0),.9f);
    }
    
    [Test]
    public void FixedWorldCellSeedsAndRegionalWear()
    {
        Assert.AreEqual(WorldWearPolicy.CellSeed(-4,8,19),WorldWearPolicy.CellSeed(-4,8,19));
        Assert.AreNotEqual(WorldWearPolicy.CellSeed(-4,8,19),WorldWearPolicy.CellSeed(-3,8,19));
        Assert.Greater(WorldWearPolicy.Moisture(1000,750),WorldWearPolicy.Moisture(300,1500));
        Assert.Greater(WorldWearPolicy.MaterialWear("ruinstone").y,WorldWearPolicy.MaterialWear("charred").y);
        Assert.IsFalse(WorldWearPolicy.EligibleMaterial("sea"));
        Assert.IsFalse(WorldWearPolicy.EligibleMaterial("glass"));
    }

    [Test]
    public void BuildingShaderHasOriginalMaterialChannels()
    {
        var shader = Resources.Load<Shader>("CovenantBuildingWear");
        Assert.NotNull(shader);
        var material = new Material(shader) {name="ashlar"};
        try
        {
            Assert.IsTrue(WorldWearPolicy.Configure(material,shader));
            foreach(string prop in new[]{"_MainTex","_BumpMap","_SurfaceMask","_UseSurfaceMask","_Roughness","_MicroStrength","_Grime","_Moss","_Vines"})
                Assert.IsTrue(material.HasProperty(prop),prop);
        }
        finally { Object.DestroyImmediate(material); }
    }
}
