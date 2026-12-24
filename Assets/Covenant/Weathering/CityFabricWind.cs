using UnityEngine;

namespace Covenant.Weathering
{
    /// <summary>Only generated cloth panels use this component. Near cloth uses Unity physics;
    /// the same wind deforms distant panels in the material with no cloth solver cost.</summary>
    [RequireComponent(typeof(Cloth),typeof(SkinnedMeshRenderer))]
    public sealed class CityFabricWind : MonoBehaviour
    {
        static int activeSolvers;
        Cloth cloth;
        SkinnedMeshRenderer skin;
        MaterialPropertyBlock propertyBlock;
        bool counted;
        float next;
        void Awake()
        {
            cloth=GetComponent<Cloth>();skin=GetComponent<SkinnedMeshRenderer>();
            propertyBlock=new MaterialPropertyBlock();
            cloth.enabled=false;
        }
        void Update()
        {
            if(Time.unscaledTime<next)return;
            next=Time.unscaledTime+.22f;
            var cam=Camera.main;
            int tier=QualitySettings.GetQualityLevel();
            int budget=tier==0?4:tier==1?8:12;
            float radius=tier==0?18:tier==1?27:40;
            float distance=cam!=null?Vector3.Distance(cam.transform.position,transform.position):float.PositiveInfinity;
            bool near=distance<(counted?radius+5:radius)&&(counted||activeSolvers<budget);
            if(near!=counted)
            {
                counted=near;activeSolvers=Mathf.Max(0,activeSolvers+(near?1:-1));
                cloth.enabled=near;
            }
            var w=Shader.GetGlobalVector("_CovenantWind");
            Vector3 world=new Vector3(w.x,0,w.y);float speed=Mathf.Min(world.magnitude,20);
            Vector3 direction=speed>.01f?world.normalized:Vector3.zero;
            if(counted)
            {
                cloth.externalAcceleration=direction*Mathf.Min(7,speed*.7f);
                cloth.randomAcceleration=Vector3.one*Mathf.Min(1.25f,speed*.12f);
            }
            // Same climate wind and game-clock phase, not device wall time.
            skin.GetPropertyBlock(propertyBlock);
            Vector3 local=transform.InverseTransformDirection(direction);
            propertyBlock.SetVector("_FabricWind",new Vector4(local.x,local.y,local.z,counted?0:Mathf.Clamp01(speed/8)));
            propertyBlock.SetFloat("_FabricTime",w.z);
            skin.SetPropertyBlock(propertyBlock);
        }
        void OnDisable()
        {
            if(counted){activeSolvers=Mathf.Max(0,activeSolvers-1);counted=false;}
            if(cloth!=null)cloth.enabled=false;
        }
    }
}
