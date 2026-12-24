using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.AI;
using Covenant.Weathering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class WorldWeatheringSmokeTests
{
    [Test]
    public void RegionalAtmosphereTransportRespondsToDensityAndSampledRadiance()
    {
        var incoming=Vector3.one;
        var transparent=AtmosphereTransport.Integrate(incoming,Vector3.zero,0,100);
        Assert.AreEqual(incoming,transparent);
        var dark=AtmosphereTransport.Integrate(incoming,new Vector3(.05f,.05f,.05f),.04f,100);
        Assert.Less(dark.x,.08f);
        var sampled=AtmosphereTransport.Integrate(incoming,new Vector3(.7f,.2f,.03f),.04f,100);
        Assert.Greater(sampled.x,sampled.y);
        Assert.Greater(sampled.y,sampled.z);
        Assert.Greater(AtmosphereTransport.Kernel(0,10,1),AtmosphereTransport.Kernel(8,10,1));
        Assert.AreEqual(0,AtmosphereTransport.Kernel(20,10,1),.0001f);
    }

    [Test]
    public void MagmaArcReachesRimPlusTwoAndAHalfMetres()
    {
        Vector3 source=new Vector3(0,128,0),target=new Vector3(29.5f,159,0);
        const float g=9.81f;
        Vector3 velocity=VolcanicPlume.BallisticVelocity(source,target,174,g,out float t);
        Vector3 atImpact=source+velocity*t+Vector3.down*(.5f*g*t*t);
        Assert.Less(Vector3.Distance(target,atImpact),.01f);
        float rimTime=27/velocity.x;
        Assert.Greater((source+velocity*rimTime+Vector3.down*(.5f*g*rimTime*rimTime)).y,160);
    }

    [Test]
    public void EruptionBurstsUseSixtyPercentAndVariableThreeToSevenSecondIntervals()
    {
        int lava=0,flame=0;float low=7,high=3;
        for(int i=0;i<50;i++)
        {
            float interval=VolcanicPlume.EruptionInterval(i);
            Assert.That(interval,Is.InRange(3f,7f));low=Mathf.Min(low,interval);high=Mathf.Max(high,interval);
            lava+=VolcanicPlume.EruptionParticleCount(i,9);
            flame+=VolcanicPlume.EruptionParticleCount(i,12);
        }
        Assert.AreEqual(270,lava);Assert.AreEqual(360,flame);
        Assert.Greater(high-low,3);
    }
    [Test]
    public void SmokeEmitsAcrossFullCraterDisc()
    {
        float min=19,max=0;int quadrants=0;
        for(int i=0;i<128;i++)
        {
            var p=VolcanicPlume.SmokeDiscOffset(i);
            min=Mathf.Min(min,p.magnitude);max=Mathf.Max(max,p.magnitude);
            Assert.LessOrEqual(p.magnitude,19.001f);
            quadrants|=1<<((p.x>=0?1:0)+(p.y>=0?2:0));
        }
        Assert.Less(min,5);Assert.Greater(max,18);Assert.AreEqual(15,quadrants);
    }

    [UnityTest]
    public IEnumerator VolcanoUsesThreeBoundedProceduralLayers()
    {
        var go = new GameObject("Volcano prototype test");
        try
        {
            var volcano=go.AddComponent<VolcanicPlume>();
            Assert.IsTrue(volcano.InitializeAt(new Vector3(10,20,30)));
            Assert.IsTrue(volcano.Ready);
            var lights=go.GetComponentsInChildren<Light>();
            Assert.AreEqual(3,lights.Length);
            foreach(var light in lights)
            {
                Assert.AreEqual(LightType.Point,light.type);
                Assert.AreEqual(LightShadows.None,light.shadows);
                Assert.Greater(light.intensity,0);
            }
            foreach(var ps in new[]{volcano.Lava,volcano.Flames,volcano.Smoke,volcano.AshCanopy})
            {
                Assert.NotNull(ps);
                Assert.LessOrEqual(ps.main.maxParticles,224);
                var renderer=ps.GetComponent<ParticleSystemRenderer>();
                Assert.NotNull(renderer.sharedMaterial.GetTexture("_Noise"));
                Assert.AreEqual("Generated periodic volcano noise",renderer.sharedMaterial.GetTexture("_Noise").name);
            }
            Assert.AreEqual(ParticleSystemRenderMode.Mesh,volcano.Lava.GetComponent<ParticleSystemRenderer>().renderMode);
            Assert.GreaterOrEqual(volcano.Lava.main.startSize.constantMin,2.4f);
            Assert.GreaterOrEqual(volcano.Smoke.main.maxParticles,Mathf.CeilToInt(8.5f*volcano.Smoke.main.startLifetime.constantMax));
            Assert.AreEqual(ParticleSystemCullingMode.AlwaysSimulate,volcano.Smoke.main.cullingMode);
            Assert.IsTrue(volcano.Lava.collision.enabled,"Ejecta must collide with world terrain.");
            Assert.AreEqual(0,volcano.Lava.emission.rateOverTime.constant,"Only eruption bursts emit magma.");
            Assert.AreEqual(0,volcano.Flames.emission.rateOverTime.constant,"Only eruption bursts emit flames.");
            Assert.AreEqual(ParticleSystemRenderMode.Billboard,volcano.Flames.GetComponent<ParticleSystemRenderer>().renderMode);
            Assert.AreEqual(ParticleSystemRenderMode.Mesh,volcano.Smoke.GetComponent<ParticleSystemRenderer>().renderMode);
            Assert.IsTrue(volcano.Smoke.sizeOverLifetime.enabled);
            Assert.IsTrue(volcano.Smoke.colorOverLifetime.enabled);
            Assert.IsTrue(volcano.InitializeAt(Vector3.zero),"Repeated initialization should be harmless.");
            Assert.AreEqual(4,go.GetComponentsInChildren<ParticleSystem>().Length);
            Assert.AreEqual(72,volcano.AshCanopy.main.maxParticles);
            Assert.AreEqual(ParticleSystemRenderMode.Mesh,volcano.AshCanopy.GetComponent<ParticleSystemRenderer>().renderMode);
            Assert.NotNull(go.transform.Find("Volcanic plume (procedural)/Outer illuminated atmosphere")?.GetComponent<MeshRenderer>());
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
        finally { Object.Destroy(go); }
    }

    [UnityTest]
    public IEnumerator NpcMotionComponentsCanBeCreatedAtRuntime()
    {
        var active = new GameObject("Active NPC motion regression");
        var streamed = new GameObject("Streamed NPC motion regression");
        try
        {
            // AddComponent must not allocate native navigation objects during construction.
            Assert.NotNull(active.AddComponent<Covenant.Integration.NpcAutonomy>());
            Assert.NotNull(active.AddComponent<Covenant.Combat.CombatNpcMotion>());
            streamed.SetActive(false);
            Assert.NotNull(streamed.AddComponent<Covenant.Integration.NpcAutonomy>());
            Assert.NotNull(streamed.AddComponent<Covenant.Combat.CombatNpcMotion>());
            streamed.SetActive(true);
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.Destroy(active);
            Object.Destroy(streamed);
        }
    }

    [UnityTest]
    public IEnumerator AssembledWorldInstallsWeatheringAndKeepsLowTierCleanOfAirborneDust()
    {
        int previousQuality = QualitySettings.GetQualityLevel();
        GameObject reviewCamera = null;
        var originalMainCameras = new List<Camera>();
        try
        {
            var loading = SceneManager.LoadSceneAsync("GameWorld", LoadSceneMode.Single);
            Assert.NotNull(loading, "GameWorld is not registered in Build Settings.");
            yield return loading;
            GameObject world = GameObject.Find("Trivium World");
            Assert.NotNull(world, "Assembled world root does not exist.");
            Transform hearthspire = world.transform.Find("C01 Ember hearth-clans/Hearthspire (Ember city)");
            Assert.NotNull(hearthspire);
            Transform market = hearthspire.Find("Market arch");
            Assert.NotNull(market, "Hearthspire market arch is missing.");

            // Test the real scene at a known paved location with a stable camera.
            foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (cam.CompareTag("MainCamera")) { originalMainCameras.Add(cam); cam.tag = "Untagged"; }
            reviewCamera = new GameObject("Weathering test camera") { tag = "MainCamera" };
            reviewCamera.AddComponent<Camera>();
            reviewCamera.transform.position = market.position + new Vector3(0, 3, -8);
            reviewCamera.transform.LookAt(market.position + Vector3.up);
            int low = System.Array.IndexOf(QualitySettings.names, "Low");
            Assert.GreaterOrEqual(low, 0, "Low quality tier is missing.");
            QualitySettings.SetQualityLevel(low, true);

            // Ensure the self-install hook and the streamed ground mesh have time to run.
            float deadline = Time.realtimeSinceStartup + 8f;
            MeshFilter ground = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                var child = world.transform.Find("Ground wear (streamed)");
                if (child != null) ground = child.GetComponent<MeshFilter>();
                if (ground != null && ground.sharedMesh != null && ground.sharedMesh.vertexCount > 0) break;
                yield return null;
            }
            Assert.NotNull(world.GetComponent<WorldLivedIn>(), "Weathering did not install on GameWorld.");
            Assert.NotNull(ground, "Terrain wear renderer not created.");
            Assert.NotNull(ground.sharedMesh);
            Assert.Greater(ground.sharedMesh.vertexCount, 0, "No ground wear on the paved market area.");
            var foliage = world.transform.Find("Raised climbing foliage (streamed)");
            Assert.NotNull(foliage, "Raised foliage renderer not installed.");
            foreach (string child in new[]{"Settled leaves","Settled pebbles","Windblown leaves","Airborne sand","Airborne dust","Forge smoke","Forge embers"})
                Assert.NotNull(world.transform.Find(child)?.GetComponent<ParticleSystem>(), child + " system missing.");

            // Low quality retains static wear, but deliberately has no heavy airborne systems.
            yield return new WaitForSecondsRealtime(.7f);
            foreach (string child in new[]{"Airborne sand","Airborne dust","Forge smoke","Forge embers"})
            {
                var ps = world.transform.Find(child).GetComponent<ParticleSystem>();
                Assert.AreEqual(0, ps.particleCount, child + " particles spawned at Low quality.");
                Assert.IsFalse(ps.isPlaying, child + " should be stopped at Low quality.");
            }
            Assert.Greater(ground.sharedMesh.vertexCount, 0);
        }
        finally
        {
            QualitySettings.SetQualityLevel(previousQuality,true);
            if (reviewCamera != null) { reviewCamera.tag = "Untagged"; Object.Destroy(reviewCamera); }
            foreach(Camera camera in originalMainCameras) if(camera != null) camera.tag = "MainCamera";
        }
    }

    [UnityTest]
    public IEnumerator HearthspirePopulationWalksOnNavigableGroundAndLightingHasContrast()
    {
        int previousQuality=QualitySettings.GetQualityLevel();
        GameObject reviewCamera=null;
        var originalMainCameras=new List<Camera>();
        try
        {
            var load=SceneManager.LoadSceneAsync("GameWorld",LoadSceneMode.Single);
            Assert.NotNull(load);yield return load;
            var world=GameObject.Find("Trivium World");
            var people=GameObject.Find("Trivium People");
            Assert.NotNull(world);Assert.NotNull(people,"Authored population missing.");
            var market=world.transform.Find("C01 Ember hearth-clans/Hearthspire (Ember city)/Market arch");
            Assert.NotNull(market);
            foreach(var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
                if(cam.CompareTag("MainCamera")){originalMainCameras.Add(cam);cam.tag="Untagged";}
            reviewCamera=new GameObject("Life test camera"){tag="MainCamera"};
            reviewCamera.AddComponent<Camera>();
            reviewCamera.transform.position=market.position+new Vector3(0,3,-8);
            reviewCamera.transform.LookAt(market.position+Vector3.up);
            int medium=System.Array.IndexOf(QualitySettings.names,"Medium");
            Assert.GreaterOrEqual(medium,0);QualitySettings.SetQualityLevel(medium,true);

            // Population is in Assembly-CSharp (UMA package dependency); this assembly checks the real scene
            // components by their public contract rather than creating fake stand-ins.
            bool Flag(MonoBehaviour component,string property)=>
                component.GetType().GetProperty(property)?.GetValue(component) is bool b && b;
            MonoBehaviour[] ready=System.Array.Empty<MonoBehaviour>();
            float deadline=Time.realtimeSinceStartup+45;
            while(Time.realtimeSinceStartup<deadline)
            {
                ready=people.GetComponentsInChildren<MonoBehaviour>(false)
                    .Where(b=>b!=null && b.GetType().Name=="PopulationLife" && Flag(b,"HasLocomotion") && Flag(b,"HasRoutine")).ToArray();
                if(ready.Length>=3)break;
                yield return null;
            }
            Assert.GreaterOrEqual(ready.Length,3,"Hearthspire inhabitants did not receive locomotion and reachable routines. Check local UMA controller clips and NavMesh.");
            // Runtime-generated UMA residents must have a real, enabled motor on their root.
            // This catches missing-component / Unity fake-null failures during routine setup.
            foreach(var resident in ready)
            {
                var controllers=resident.GetComponents<CharacterController>();
                Assert.AreEqual(1,controllers.Length,resident.name+" must have exactly one CharacterController.");
                Assert.IsTrue(controllers[0].enabled,resident.name+" CharacterController is disabled.");
            }
            Assert.That(ready.Any(n=>NavMesh.SamplePosition(n.transform.position,out _,2,NavMesh.AllAreas)),
                "No active inhabitants on a navigation mesh.");
            var positions=ready.ToDictionary(n=>n,n=>n.transform.position);
            yield return new WaitForSecondsRealtime(6);
            int moving=ready.Count(n=>n!=null && n.gameObject.activeInHierarchy
                && Vector3.Distance(n.transform.position,positions[n])>1.0f);
            Assert.GreaterOrEqual(moving,1,"No resident travelled at least one metre; the world still behaves like a line-up.");

            Assert.NotNull(world.GetComponent<WorldLighting>(),"Runtime lighting did not install.");
            Assert.AreEqual(ColorSpace.Linear,QualitySettings.activeColorSpace,"Linear lighting is required.");
            Assert.NotNull(RenderSettings.sun);
            Assert.IsFalse(RenderSettings.fog,"Do not apply a global distance-based colour wash.");
            Assert.NotNull(reviewCamera.GetComponent<SolarDiffusion>(),"Regional atmosphere was not installed.");
            Assert.NotNull(RenderSettings.skybox,"The gameplay camera must have a climate sky.");
            Assert.AreEqual("Covenant/Climate Sky",RenderSettings.skybox.shader.name);
            Assert.AreEqual(CameraClearFlags.Skybox,reviewCamera.GetComponent<Camera>().clearFlags);
            Assert.AreEqual(1,world.GetComponentsInChildren<Light>(true).Count(l=>l.type==LightType.Directional&&l.name=="Covenant reflected directional fill"));
            Assert.NotNull(world.GetComponent<WorldGrass>(),"Physical grass streaming not installed.");
            Assert.NotNull(world.GetComponent<SurfaceBounceField>(),"Calculated surface bounce not installed.");
            Assert.AreNotEqual(LightShadows.None,RenderSettings.sun.shadows);
            Assert.Greater(RenderSettings.ambientSkyColor.grayscale,RenderSettings.ambientGroundColor.grayscale,
                "Expected differentiated sky and ground fill.");
            Assert.GreaterOrEqual(world.GetComponentsInChildren<Light>(true).Count(l=>l.name.StartsWith("Pooled settlement light")),2);
        }
        finally
        {
            QualitySettings.SetQualityLevel(previousQuality,true);
            if(reviewCamera!=null){reviewCamera.tag="Untagged";Object.Destroy(reviewCamera);}
            foreach(var cam in originalMainCameras)if(cam!=null)cam.tag="MainCamera";
        }
    }
}
