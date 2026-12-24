using System.Collections.Generic;
using UnityEngine;
namespace Covenant.Weathering
{
    /// <summary>Any particle material can contribute optical coefficients to the region field.</summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class AtmosphericMediumSource : MonoBehaviour
    {
        internal static readonly List<AtmosphericMediumSource> Active=new List<AtmosphericMediumSource>();
        ParticleSystem system;
        ParticleSystemRenderer particleRenderer;
        ParticleSystem.Particle[] particles;
        void OnEnable(){system=GetComponent<ParticleSystem>();particleRenderer=GetComponent<ParticleSystemRenderer>();if(!Active.Contains(this))Active.Add(this);}
        void OnDisable(){Active.Remove(this);}
        public void Deposit(RegionalAtmosphereField field)
        {
            if(system==null||particleRenderer==null)return;
            var material=particleRenderer.sharedMaterial;
            if(material==null||!material.HasProperty("_MediumExtinction")||!material.HasProperty("_MediumAlbedo"))return;
            float extinction=Mathf.Max(0,material.GetFloat("_MediumExtinction"));
            Color albedo=material.GetColor("_MediumAlbedo");
            if(extinction<=0)return;
            var main=system.main;int capacity=Mathf.Min(main.maxParticles,512);
            if(particles==null||particles.Length<capacity)particles=new ParticleSystem.Particle[capacity];
            int count=system.GetParticles(particles,capacity);
            Transform space=main.simulationSpace==ParticleSystemSimulationSpace.Custom?main.customSimulationSpace:transform;
            for(int i=0;i<count;i++)
            {
                var p=particles[i];Vector3 world=p.position;float radius=p.GetCurrentSize(system)*.5f;
                if(main.simulationSpace!=ParticleSystemSimulationSpace.World&&space!=null)
                {world=space.TransformPoint(world);var scale=space.lossyScale;radius*=Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z));}
                Color32 colour=p.GetCurrentColor(system);
                field.Deposit(world,radius,colour.a/255f,extinction,albedo);
            }
        }
    }
}
