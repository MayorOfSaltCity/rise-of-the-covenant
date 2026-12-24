using NUnit.Framework;
using UnityEngine;
using Covenant.Weathering;

public sealed class WorldLightingModelTests
{
    [Test]
    public void RegionalAtmosphereShaderCompilesBothRenderingPasses()
    {
        if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assert.Ignore("Graphics device required to compile the active platform shader variant.");
        var shader=Resources.Load<Shader>("Covenant/SolarDiffusion");
        Assert.NotNull(shader);
        if(!SystemInfo.supports3DTextures||!SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf))
            Assert.Ignore("The regional effect deliberately bypasses unsupported devices.");
        Assert.IsTrue(shader.isSupported);
        var material=new Material(shader);
        try
        {
            int transport=material.FindPass("REGIONAL_TRANSPORT"),composite=material.FindPass("REGIONAL_COMPOSITE");
            Assert.GreaterOrEqual(transport,0);Assert.GreaterOrEqual(composite,0);
            UnityEditor.ShaderUtil.CompilePass(material,transport,true);
            UnityEditor.ShaderUtil.CompilePass(material,composite,true);
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader),"Regional shader has compiler errors.");
            Assert.IsTrue(UnityEditor.ShaderUtil.IsPassCompiled(material,transport));
            Assert.IsTrue(UnityEditor.ShaderUtil.IsPassCompiled(material,composite));
        }
        finally { Object.DestroyImmediate(material); }
    }

    [Test]
    public void ClearMiddayHasSunAndOpposingWorldFill()
    {
        var frame=WorldLightingModel.Evaluate(12*3600,0);
        Assert.Greater(frame.Sun.y,.8f);
        Assert.Greater(frame.KeyEnergy,1.0f);
        Assert.Greater(frame.ReflectedEnergy,0);
        Assert.Less(frame.Key.x*frame.Reflected.x+frame.Key.z*frame.Reflected.z,0);
        Assert.Greater(frame.Sky.grayscale,frame.Ground.grayscale);
    }
    [Test]
    public void MidnightHasMoonAndNonBlackSky_NotDaylight()
    {
        var frame=WorldLightingModel.Evaluate(0,0);
        Assert.Less(frame.Sun.y,0);
        Assert.Greater(frame.Moon.y,.8f);
        Assert.AreEqual(frame.Moon,frame.Key);
        Assert.That(frame.KeyEnergy,Is.InRange(0f,.2f));
        Assert.Greater(frame.Zenith.grayscale,.01f);
        Assert.Greater(frame.Sky.grayscale,frame.Ground.grayscale);
        Assert.Greater(frame.ReflectedEnergy,0);
    }
    [Test]
    public void OvercastFiltersVisibleAndIncidentLight()
    {
        var clear=WorldLightingModel.Evaluate(12*3600,0);
        var overcast=WorldLightingModel.Evaluate(12*3600,1);
        Assert.AreEqual(1,WorldLightingModel.CloudTransmission(.75f,0),.0001);
        Assert.Less(WorldLightingModel.CloudTransmission(.75f,1),.3f);
        Assert.Less(overcast.Transmission,clear.Transmission);
        Assert.Less(overcast.ReflectedEnergy,clear.ReflectedEnergy);
    }
    [Test]
    public void GeometryTransportDecaysRadiallyAndWeightsNormalize()
    {
        Assert.Greater(SurfaceBounceTransport.RadialWeight(1),SurfaceBounceTransport.RadialWeight(5));
        Assert.AreEqual(0,SurfaceBounceTransport.RadialWeight(SurfaceBounceTransport.Radius));
        var w=WorldLightingModel.BounceWeights(new Vector3(1,.5f,1));
        Assert.AreEqual(1,w.x+w.y+w.z+w.w,.00001f);
        Assert.AreEqual(.5f,w.x,.0001f);Assert.AreEqual(.5f,w.y,.0001f);
        Assert.AreEqual(0,w.z);Assert.AreEqual(0,w.w);
    }
    [Test]
    public void SameSimulationTimeAlwaysGivesSameLight()
    {
        var a=WorldLightingModel.Evaluate(144007,.61f);
        var b=WorldLightingModel.Evaluate(144007,.61f);
        Assert.AreEqual(a.Sun,b.Sun);Assert.AreEqual(a.Moon,b.Moon);
        Assert.AreEqual(a.KeyEnergy,b.KeyEnergy);
    }
}
