Shader "Covenant/Physical Grass"
{
 Properties { _Color("Tint",Color)=(1,1,1,1) }
 SubShader
 {
  Tags {"Queue"="Geometry" "RenderType"="Opaque"}
  Cull Off
  CGPROGRAM
  #pragma surface surf Standard fullforwardshadows addshadow vertex:windVertex
  #pragma target 3.0
  #pragma multi_compile_instancing
  #include "UnityCG.cginc"
  #include "SurfaceBounce.cginc"
  float4 _CovenantWind;
  fixed4 _Color;
  struct Input {float4 color:COLOR; float3 worldPos;};
  void windVertex(inout appdata_full v)
  {
   float3 at=mul(unity_ObjectToWorld,v.vertex).xyz;
   float phase=dot(at.xz,float2(.39,.63))+_CovenantWind.z*.06;
   float2 wind=_CovenantWind.xy;
   float2 offset=wind*min(.018,.14/max(.001,length(wind)))*sin(phase)*v.texcoord.y*v.texcoord.y;
   v.vertex.xyz+=mul((float3x3)unity_WorldToObject,float3(offset.x,0,offset.y));
  }
  void surf(Input i,inout SurfaceOutputStandard o)
  {
   o.Albedo=i.color.rgb*_Color.rgb;
   o.Metallic=0;o.Smoothness=.11;o.Occlusion=1;o.Alpha=1;
   o.Emission=o.Albedo*CovenantSurfaceBounce(i.worldPos);
  }
  ENDCG
 }
 FallBack "Diffuse"
}
