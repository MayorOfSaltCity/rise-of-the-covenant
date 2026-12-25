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
  float _FabricTime;
  struct Input {float2 uv_MainTex;};
  void vert(inout appdata_full v)
  {
      // The editor marks constrained vertices black. Distant cloth has a full wave;
      // physically solved near cloth receives a small extra flutter.
      float phase=dot(v.vertex.xyz,float3(2.2,.65,1.4))+_FabricTime*2.1;
      float flutter=sin(phase)*.27+sin(phase*2.3+1.7)*.105;
      // Normal billow is visible even when horizontal wind is parallel to the fabric.
      float3 bend=normalize(v.normal)*flutter+_FabricWind.xyz*(flutter*.26);
      v.vertex.xyz+=bend*(_FabricWind.w*v.color.r);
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
