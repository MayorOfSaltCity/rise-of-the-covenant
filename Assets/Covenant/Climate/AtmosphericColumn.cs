using UnityEngine;

namespace Covenant.Climate
{
    /// <summary>Game-scale stratified boundary layer derived from the live regional climate.
    /// Pressure is hydrostatic; the inversion is a stability layer, not a solid collider.
    /// Provides a shared airflow field for heat sources and their transported particles.</summary>
    public readonly struct AtmosphericColumn
    {
        public readonly float InversionHeight,PressureScaleHeight,SurfacePressureHpa;
        public readonly Vector2 Wind;
        public AtmosphericColumn(WeatherState weather)
        {
            float day=Mathf.Clamp01(Mathf.Sin((weather.Hour-6)*Mathf.PI/12));
            float cloud=Mathf.Clamp01(weather.CloudCover);
            float wind=Mathf.Clamp(weather.WindSpeed,0,30);
            float warmth=Mathf.InverseLerp(-10,40,weather.Temperature);
            // Game-world mixing depth: convective daylight and mixing deepen the boundary layer.
            InversionHeight=100+38*day*(1-.64f*cloud)+18*warmth+12*Mathf.Clamp01(wind/15);
            PressureScaleHeight=287.05f*Mathf.Clamp(weather.Temperature+273.15f,230,330)/9.81f;
            SurfacePressureHpa=1015-12*cloud-4*Mathf.Clamp01(wind/30);
            float angle=weather.WindDirection*Mathf.Deg2Rad;
            Wind=new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*wind;
        }
        public float PressureAtHeight(float altitude)
            => SurfacePressureHpa*Mathf.Exp(-Mathf.Max(0,altitude)/PressureScaleHeight);

        /// <summary>Shared velocity field: entrainment below, neutral buoyancy near the inversion,
        /// spreading at the top, and a cooler descending outer circulation. No per-particle targets.</summary>
        public Vector3 ThermalAirflow(Vector3 position,Vector3 source,float coreSpeed,float sourceRadius)
        {
            float h=Mathf.Max(0,position.y-source.y);
            float scale=Mathf.Clamp01(h/Mathf.Max(1,InversionHeight));
            float cap=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,1,scale));
            float pressureRatio=PressureAtHeight(position.y)/Mathf.Max(1,PressureAtHeight(source.y));
            // Bent centreline from entrainment of ambient wind during ascent.
            float ascentTime=h/Mathf.Max(2,coreSpeed);
            Vector2 bend=Wind*(Mathf.Min(ascentTime,InversionHeight/Mathf.Max(2,coreSpeed))*.45f);
            Vector3 offset=new Vector3(position.x-source.x-bend.x,0,position.z-source.z-bend.y);
            float r=offset.magnitude;
            Vector3 radial=r>.01f?offset/r:Vector3.zero;
            float width=Mathf.Max(1,sourceRadius+h*.12f);
            float core=Mathf.Exp(-r*r/(width*width));
            float layerRestore=Mathf.Clamp((InversionHeight-h)*.18f,-5,4)*cap;
            // Heat raises the column, then its buoyancy vanishes at the stable layer.
            float rise=Mathf.Max(0,coreSpeed)*Mathf.Sqrt(Mathf.Max(0,pressureRatio))*core*(1-cap);
            float descent=(1-core)*cap*1.45f;
            float vertical=Mathf.Clamp(rise+layerRestore-descent,-5,Mathf.Max(3,coreSpeed));
            float intake=-2.3f*(1-cap)*(1-core);
            float spread=cap*Mathf.Lerp(2.8f,6.8f,Mathf.Sqrt(Mathf.Max(0,core)));
            float radialStrength=(intake+spread)*Mathf.Clamp01(r/5);
            Vector3 lateral=new Vector3(Wind.x,0,Wind.y)*Mathf.Lerp(.18f,.65f,cap)+radial*radialStrength;
            lateral=Vector3.ClampMagnitude(lateral,14);
            return new Vector3(lateral.x,vertical,lateral.z);
        }
    }
}
