Shader "Covenant/City Fabric"
{
 Properties
 {
  _Color ("Colour",Color)=(1,1,1,1)
  _MainTex ("Woven fabric",2D)="white"{}
  [Normal] _BumpMap ("Fabric normal",2D)="bump"{}
  _BumpScale ("Normal strength",Range(0,2))=1
  _RoughnessMap ("Fabric roughness (linear)",2D)="white"{}
  [Toggle] _UseRoughnessMap ("Use roughness map",Float)=0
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
  #pragma shader_feature_local _NORMALMAP
  #include "UnityStandardUtils.cginc"
  sampler2D _MainTex;
  sampler2D _BumpMap,_RoughnessMap;
  fixed4 _Color;
  half _Metallic,_Glossiness;
  half _BumpScale,_UseRoughnessMap;
  float4 _FabricWind;
  float _FabricTime;
  struct Input {float2 uv_MainTex;float2 uv_BumpMap;float2 uv_RoughnessMap;};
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
      #ifdef _NORMALMAP
      o.Normal=UnpackScaleNormal(tex2D(_BumpMap,i.uv_BumpMap),_BumpScale);
      #endif
      if(_UseRoughnessMap>.5)o.Smoothness=saturate(1-tex2D(_RoughnessMap,i.uv_RoughnessMap).r);
  }
  ENDCG
 }
 Fallback "Diffuse"
}
