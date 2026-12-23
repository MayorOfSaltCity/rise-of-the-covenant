using System;
using UnityEngine;

namespace Covenant.Weathering
{
    /// <summary>All celestial energy is a function of simulated time and climate, not wall time.</summary>
    public static class WorldLightingModel
    {
        public const float CloudHeight = 600f;
        public const float CloudTile = 4096f;
        public static float Ramp(float lo,float hi,float v) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(lo,hi,v));
        public struct Frame
        {
            public Vector3 Sun, Moon, Key, Reflected;
            public float Daylight, MoonPhase, KeyEnergy, ReflectedEnergy, Clouds, Transmission;
            public Color KeyColor, ReflectedColor, Zenith, Horizon, Sky, Equator, Ground, CloudTint;
        }
        public static float CloudOpacity(float noise,float cover)
        {
            cover=Mathf.Clamp01(cover);
            return cover*Ramp(Mathf.Lerp(.82f,.12f,cover)-.11f,Mathf.Lerp(.82f,.12f,cover)+.11f,noise);
        }
        public static float CloudTransmission(float noise,float cover) => 1-.82f*CloudOpacity(noise,cover);
        static Vector3 Orbit(double turns)
        {
            float a=(float)((turns-Math.Floor(turns))*2*Math.PI);
            return new Vector3(Mathf.Cos(a),Mathf.Sin(a)*.8660254f,Mathf.Sin(a)*.5f).normalized;
        }
        public static Frame Evaluate(double simulatedSeconds,float cloudCover)
        {
            double days=Math.Max(0,simulatedSeconds)/86400d;
            double lunar=days/29.53059d;
            float phase=.5f+.5f*Mathf.Cos((float)((lunar-Math.Floor(lunar))*2*Math.PI));
            Vector3 sun=Orbit(days-.25d),moon=Orbit(days+.25d-lunar);
            float day=Ramp(-.13f,.34f,sun.y);
            float direct=Ramp(0,.32f,sun.y);
            float moonlight=Ramp(0,.35f,moon.y)*(1-Ramp(-.13f,0,sun.y))*phase;
            float cloud=Mathf.Clamp01(cloudCover);
            float transmission=1-.65f*cloud;
            bool isSolar=sun.y>0;
            Vector3 key=isSolar?sun:moon;
            // One broad, world-fixed reflection proxy from the opposing horizon, not camera-relative.
            Vector3 reflected=new Vector3(-key.x,.38f,-key.z).normalized;
            float warm=1-Ramp(.02f,.40f,sun.y);
            Color keyColor=isSolar?Color.Lerp(new Color(1,.95f,.86f),new Color(1,.57f,.30f),warm*.72f):new Color(.65f,.76f,1);
            var zenith=Color.Lerp(new Color(.018f,.033f,.080f),new Color(.20f,.40f,.73f),day);
            var horizon=Color.Lerp(new Color(.065f,.088f,.15f),new Color(.65f,.75f,.84f),day);
            horizon=Color.Lerp(horizon,new Color(.57f,.29f,.13f),warm*Ramp(-.16f,0,sun.y)*.58f);
            return new Frame {
                Sun=sun,Moon=moon,Key=key,Reflected=reflected,Daylight=day,MoonPhase=phase,Clouds=cloud,
                KeyEnergy=isSolar?1.65f*direct:.17f*moonlight,KeyColor=keyColor,
                ReflectedEnergy=Mathf.Lerp(.038f+.035f*moonlight,.31f,day)*Mathf.Lerp(1,.67f,cloud),
                ReflectedColor=Color.Lerp(new Color(.54f,.69f,1),new Color(.71f,.82f,.96f),day),
                Transmission=transmission,Zenith=zenith,Horizon=horizon,
                Sky=Color.Lerp(new Color(.085f,.115f,.19f),new Color(.35f,.43f,.54f),day),
                Equator=Color.Lerp(new Color(.055f,.075f,.125f),new Color(.18f,.21f,.26f),day),
                Ground=Color.Lerp(new Color(.022f,.032f,.060f),new Color(.105f,.095f,.08f),day),
                CloudTint=Color.Lerp(new Color(.065f,.083f,.13f),Color.Lerp(new Color(.76f,.79f,.83f),new Color(.47f,.51f,.58f),cloud),day)
            };
        }
        public static Vector4 BounceWeights(Vector3 source)
        {
            // Channels = east, north, west, south; diagonal directions interpolate.
            Vector4 w=new Vector4(Mathf.Max(0,source.x),Mathf.Max(0,source.z),Mathf.Max(0,-source.x),Mathf.Max(0,-source.z));
            float sum=w.x+w.y+w.z+w.w;
            if(sum<.001f)return Vector4.one*.25f;
            return w/sum;
        }
    }
}
