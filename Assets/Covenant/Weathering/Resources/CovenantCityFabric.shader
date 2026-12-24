Shader "Covenant/City Fabric"
{
 Properties
 {
  _Color ("Colour",Color)=(1,1,1,1)
  _MainTex ("Woven fabric",2D)="white"{}
  _Metallic ("Metallic",Range(0,1))=0
  _Glossiness ("Smoothness",Range(0,1))=.15
  [HideInInspector] _FabricWind ("Local wind and strength",Vector)=(0,0,0,0)
  [HideInInspector] _FabricTime ("World climate phase",Float)=0
 }
 SubShader
 {
  Tags{"RenderType"="Opaque" "Queue"="Geometry"}
  Cull Off
  CGPROGRAM
  #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
  #pragma target 3.0
  sampler2D _MainTex;
  fixed4 _Color;
  half _Metallic,_Glossiness;
  float4 _FabricWind;
  float4 _CovenantWind;
  struct Input {float2 uv_MainTex;};
  void vert(inout appdata_full v)
  {
      // The editor marks constrained vertices black. Distant fabric has a bounded wave;
      // nearby cloth leaves this weight at zero so the physics result is not deformed twice.
      float phase=dot(v.vertex.xyz,float3(2.2,.65,1.4))+_CovenantWind.z*1.7;
      float flutter=sin(phase)*.12+sin(phase*2.3+1.7)*.065;
      v.vertex.xyz+=_FabricWind.xyz*(_FabricWind.w*v.color.r*flutter);
  }
  void surf(Input i,inout SurfaceOutputStandard o)
  {
      fixed4 c=tex2D(_MainTex,i.uv_MainTex)*_Color;
      o.Albedo=c.rgb;o.Metallic=_Metallic;o.Smoothness=_Glossiness;o.Alpha=1;
  }
  ENDCG
 }
 Fallback "Diffuse"
}
