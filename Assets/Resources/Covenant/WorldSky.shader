Shader "Covenant/Climate Sky"
{
 Properties
 {
  _CloudField("Cloud optics",2D)="gray"{}
  _Zenith("Zenith",Color)=(.2,.4,.73,1)
  _Horizon("Horizon",Color)=(.65,.75,.84,1)
  _CloudTint("Cloud tint",Color)=(.75,.8,.85,1)
  _SunDirection("Sun direction",Vector)=(0,1,0,0)
  _MoonDirection("Moon direction",Vector)=(0,-1,0,0)
  _Daylight("Daylight",Float)=1
  _MoonPhase("Moon illumination",Float)=1
  _CloudParams("Coverage, height, tile",Vector)=(.35,600,4096,0)
  _CloudOffset("Wind displacement",Vector)=(0,0,0,0)
 }
 SubShader
 {
  Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
  Cull Off ZWrite Off
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   sampler2D _CloudField;
   float4 _CloudParams,_CloudOffset,_SunDirection,_MoonDirection;
   half4 _Zenith,_Horizon,_CloudTint;
   float _Daylight,_MoonPhase;
   struct appdata {float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct v2f {float4 pos:SV_POSITION; float3 dir:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO};
   v2f vert(appdata v)
   {
    v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos=UnityObjectToClipPos(v.vertex);
    o.dir=mul((float3x3)unity_ObjectToWorld,v.vertex.xyz);
    return o;
   }
   float Hash(float3 p){p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
   half4 frag(v2f i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 d=normalize(i.dir);
    float h=saturate(d.y);
    half3 sky=lerp(_Horizon.rgb,_Zenith.rgb,pow(h,.55));
    sky*=lerp(.70,1,smoothstep(-.25,0,d.y));
    float sunny=dot(d,_SunDirection.xyz);
    sky+=float3(1,.63,.30)*pow(saturate(sunny),12)*_Daylight*.14;
    sky+=float3(1,.92,.74)*smoothstep(.99965,.99994,sunny)*step(0,_SunDirection.y)*_Daylight*2;
    float moon=dot(d,_MoonDirection.xyz);
    float dark=1-smoothstep(.015,.25,_Daylight);
    sky+=float3(.71,.80,1)*smoothstep(.99955,.99985,moon)*_MoonPhase*dark*step(0,_MoonDirection.y);
    sky+=float3(.20,.29,.50)*pow(saturate(moon),40)*dark*_MoonPhase*.30;
    // Stable star field in world directions, never animated by real time.
    float3 cell=d*420;
    float star=step(.996,Hash(floor(cell)))*(1-smoothstep(.025,.16,length(frac(cell)-.5)));
    sky+=star*dark*smoothstep(.03,.16,d.y)*.8;
    // Shared optical field projected onto a continuous horizontal cloud layer.
    float travel=max(0,_CloudParams.y-_WorldSpaceCameraPos.y)/max(.025,d.y);
    float2 at=(_WorldSpaceCameraPos.xz+d.xz*travel+_CloudOffset.xy)/_CloudParams.z;
    float n=tex2D(_CloudField,at).r;
    float threshold=lerp(.82,.12,_CloudParams.x);
    float opacity=_CloudParams.x*smoothstep(threshold-.11,threshold+.11,n);
    opacity*=smoothstep(.015,.10,d.y);
    half3 cloud=_CloudTint.rgb*lerp(.70,1.07,n);
    return half4(lerp(sky,cloud,opacity),1);
   }
   ENDCG
  }
 }
 FallBack Off
}
