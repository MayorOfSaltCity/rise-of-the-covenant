using Covenant.Climate;
using Covenant.Performance;
using UnityEngine;

namespace Covenant.Weathering
{
    /// <summary>Wind acts through the fabric normal and tangent. Near cloth solves constraints,
    /// while all other flags and awnings retain a visible, pinned wind-driven deformation.</summary>
    [RequireComponent(typeof(Cloth),typeof(SkinnedMeshRenderer))]
    public sealed class CityFabricWind : MonoBehaviour
    {
        static int activeSolvers;
        static readonly int WindId=Shader.PropertyToID("_CovenantWind"),FabricWindId=Shader.PropertyToID("_FabricWind"),FabricTimeId=Shader.PropertyToID("_FabricTime");
        Cloth cloth;
        SkinnedMeshRenderer skin;
        ClimateDirector climate;
        MaterialPropertyBlock propertyBlock;
        bool counted;
        float next,phase,seed,nextVisual,nextClimateLookup;
        Vector3 localNormal=Vector3.up;
        Vector3 worldWind;
        void Awake()
        {
            cloth=GetComponent<Cloth>();skin=GetComponent<SkinnedMeshRenderer>();
            propertyBlock=new MaterialPropertyBlock();
            if(skin.sharedMesh!=null)
            {
                var ns=skin.sharedMesh.normals;
                Vector3 sum=Vector3.zero;foreach(var n in ns)sum+=n;
                if(sum.sqrMagnitude>.01f)localNormal=sum.normalized;
            }
            seed=transform.position.x*.03f+transform.position.z*.047f;
            next=Time.unscaledTime+Mathf.Repeat(seed,.18f);
            cloth.enabled=false;
        }
        void Update()
        {
            // Presentation phase only; frozen when game simulation is paused, no offline catch-up.
            phase+=Time.deltaTime;
            if(Time.unscaledTime>=next)
            {
                next=Time.unscaledTime+.18f;
                var cam=Camera.main;
                var tier=MobilePerformance.RenderTier;
                int budget=tier==PerformanceTier.Low?2:tier==PerformanceTier.Balanced?4:6;
                float radius=tier==PerformanceTier.Low?12:tier==PerformanceTier.Balanced?20:28;
                float distance=cam!=null?(cam.transform.position-transform.position).sqrMagnitude:float.PositiveInfinity;
                float limit=counted?radius+5:radius;
                bool near=skin!=null&&skin.isVisible&&distance<limit*limit&&
                    (counted?activeSolvers<=budget:activeSolvers<budget);
                if(near!=counted)
                {
                    counted=near;activeSolvers=Mathf.Max(0,activeSolvers+(near?1:-1));cloth.enabled=near;
                }
                if(climate==null&&Time.unscaledTime>=nextClimateLookup){nextClimateLookup=Time.unscaledTime+2;climate=FindFirstObjectByType<ClimateDirector>();}
                var w=Shader.GetGlobalVector(WindId);
                worldWind=new Vector3(w.x,0,w.y);
                if(climate!=null)
                {
                    var weather=climate.Current;
                    float angle=weather.WindDirection*Mathf.Deg2Rad;
                    worldWind=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*Mathf.Clamp(weather.WindSpeed,0,20);
                }
            }

            if(skin==null||!skin.isVisible)return;
            if(!counted&&Time.unscaledTime<nextVisual)return;
            nextVisual=Time.unscaledTime+1f/15f;

            float speed=Mathf.Min(worldWind.magnitude,20);
            if(counted)
            {
            Vector3 normal=transform.TransformDirection(localNormal).normalized;
            float pulse=Mathf.Sin(phase*2.0f+seed)+.45f*Mathf.Sin(phase*3.7f+seed*1.3f);
            // Horizontal wind over fabric generates alternating pressure normal to the surface.
            // No wind means no artificial gust.
            Vector3 eddy=normal*(speed*.60f*pulse);
            Vector3 air=Vector3.ClampMagnitude(worldWind+eddy,22);
            float normalFlow=Vector3.Dot(air,normal);
            Vector3 pressure=normal*(normalFlow*Mathf.Abs(normalFlow)*.46f)+air*.9f;
                cloth.externalAcceleration=Vector3.ClampMagnitude(pressure,22);
                cloth.randomAcceleration=Vector3.one*Mathf.Min(2.4f,speed*.21f);
            }
            // A local normal deformation remains even for distant panels, and a small visual
            // flutter supplements the physically solved cloth without moving its anchors.
            if(skin==null)return;
            if(propertyBlock==null)propertyBlock=new MaterialPropertyBlock();
            skin.GetPropertyBlock(propertyBlock);
            Vector3 tangent=transform.InverseTransformDirection(worldWind.normalized);
            propertyBlock.SetVector(FabricWindId,new Vector4(tangent.x,tangent.y,tangent.z,Mathf.Clamp01(speed/5)*(counted ? .30f : 1)));
            propertyBlock.SetFloat(FabricTimeId,phase+seed);
            skin.SetPropertyBlock(propertyBlock);
        }
        void OnDisable()
        {
            if(counted){activeSolvers=Mathf.Max(0,activeSolvers-1);counted=false;}
            if(cloth!=null)cloth.enabled=false;
        }
    }
}
