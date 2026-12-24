Shader "Covenant/VolcanicPlume"
{
 Properties {
    _Noise ("Procedural periodic noise", 2D) = "gray" {}
    _MediumExtinction ("Atmosphere extinction coefficient", Float) = 0
    _MediumAlbedo ("Atmosphere scattering albedo", Color) = (1,1,1,1)
    _Mode ("0 lava 1 flame 2 ash 3 haze", Float) = 2
    _GlowColour ("Atmospheric glow colour and strength", Color) = (1,.2,.04,.15)
    _GlowCentre ("Glow centre in world space", Vector) = (0,0,0,0)
    _GlowRadius ("Glow radius in metres", Float) = 1
    _PlumeTime ("Presentation time", Float) = 0
    _SunDirection ("Sun direction", Vector) = (0,1,0,0)
    _SunColour ("Sun colour", Color) = (.8,.8,.8,1)
    _AmbientColour ("Ambient", Color) = (.2,.2,.2,1)
    [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 5
    [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 10
    [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    _ZWrite ("Depth write", Float) = 0
 }
 SubShader {
    Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
    Blend [_SrcBlend] [_DstBlend]
    Cull [_Cull]
    ZWrite [_ZWrite]
    Pass {
      CGPROGRAM
      #pragma vertex vert
      #pragma fragment frag
      #pragma target 3.0
      #pragma multi_compile_fog
      #include "UnityCG.cginc"
      sampler2D _Noise;
      float _Mode,_PlumeTime;
      float4 _SunDirection,_SunColour,_AmbientColour,_GlowColour,_GlowCentre;
      float _GlowRadius;
      float4 _CraterLights[3],_CraterRadiance[3];
      struct appdata { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; float2 uv:TEXCOORD0; };
      struct v2f { float4 pos:SV_POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; float3 normal:TEXCOORD2; UNITY_FOG_COORDS(3) };
      v2f vert(appdata v) {
         v2f o; o.pos=UnityObjectToClipPos(v.vertex);o.color=v.color;o.uv=v.uv;
         o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.normal=UnityObjectToWorldNormal(v.normal);
         UNITY_TRANSFER_FOG(o,o.pos);return o;
      }
      fixed4 frag(v2f i):SV_Target {
         float t=_PlumeTime;
         float2 uv=i.uv;
         float3 rgb; float a;
         if(_Mode<.5) {
            float burn=tex2D(_Noise,uv*2+float2(t*.055,-t*.035)).r;
            float cracks=tex2D(_Noise,uv*4-float2(t*.04,0)).r;
            float hot=smoothstep(.28,.68,burn*.75+cracks*.25);
            rgb=lerp(float3(.21,.015,.006),float3(1,.24,.015),hot);
            rgb=lerp(rgb,float3(1,.83,.18),smoothstep(.69,.83,hot)*.77);
            a=1;
         } else if(_Mode<1.5) {
            float n=tex2D(_Noise,float2(uv.x*1.8,uv.y*2-t*.8)).r;
            float n2=tex2D(_Noise,float2(uv.x*3+t*.10,uv.y*3-t*1.1)).r;
            float centre=.5+(n2-.5)*uv.y*.42;
            float width=lerp(.4,.025,pow(uv.y,.9));
            float body=1-smoothstep(width*.4,width,abs(uv.x-centre));
            float edge=smoothstep(.21,.53,n);
            a=body*edge*smoothstep(0,.13,uv.y)*(1-smoothstep(.82,1,uv.y))*i.color.a;
            rgb=lerp(float3(1,.76,.12),float3(.77,.065,.005),saturate(uv.y+n*.28));
         } else if(_Mode<2.5) {
            // Mesh depth/parallax is real. Alpha and soft grazing edges hide the sphere silhouette.
            float3 normal=normalize(i.normal);
            float3 view=normalize(_WorldSpaceCameraPos-i.world);
            float facing=saturate(dot(normal,view));
            float2 p=i.world.xz*.12+float2(t*.017,-t*.012);
            float broad=tex2D(_Noise,p).r;
            float detail=tex2D(_Noise,float2(i.world.y*.17,p.x+p.y)*1.9-float2(t*.05,0)).r;
            float density=smoothstep(.12,.52,broad*.65+detail*.35);
            a=i.color.a*density*pow(facing,.62);
            float lambert=saturate(dot(normal,normalize(_SunDirection.xyz)));
            float3 lit=.10+_AmbientColour.rgb*.42+_SunColour.rgb*(.06+.36*lambert);
            // Three bounded incandescent sources tint the lower ash plume; no additional shadows.
            [unroll] for(int k=0;k<3;k++) {
                float3 toLight=_CraterLights[k].xyz-i.world;
                float distanceToLight=length(toLight);
                float falloff=saturate(1-distanceToLight/max(.01,_CraterLights[k].w));
                float wrap=saturate(.4+.6*dot(normal,toLight/max(.01,distanceToLight)));
                lit+=_CraterRadiance[k].rgb*falloff*falloff*(.25+.75*wrap);
            }
            rgb=lerp(float3(.021,.018,.016),float3(.10,.087,.075),density)*lit;
         } else {
            // Analytic projected sphere density: integrate rho=1-(r/R)^2
            // over the visible ray chord, giving (1-b^2/R^2)^(3/2).
            // The function and its derivative reach zero at the radius.
            float3 rayDirection=normalize(i.world-_WorldSpaceCameraPos);
            float3 toCentre=_GlowCentre.xyz-_WorldSpaceCameraPos;
            float along=dot(toCentre,rayDirection);
            float impactSq=max(0,dot(toCentre,toCentre)-along*along);
            float remaining=saturate(1-impactSq/max(.001,_GlowRadius*_GlowRadius));
            float radial=remaining*sqrt(remaining);
            float ripple=lerp(.90,1,tex2D(_Noise,i.world.xz*.012+float2(t*.013,-t*.01)).r);
            rgb=_GlowColour.rgb;a=radial*ripple*_GlowColour.a;
         }
         fixed4 result=fixed4(rgb,a);
         if(_Mode>2.5) { UNITY_APPLY_FOG_COLOR(i.fogCoord,result,fixed4(0,0,0,0)); }
         else { UNITY_APPLY_FOG(i.fogCoord,result); }
         return result;
      }
      ENDCG
    }
 }
 Fallback Off
}
