Shader "Hidden/Covenant/Terrain Surface Base"
{
 Properties
 {
  _MainTex ("Base map", 2D) = "white" {}
  _MetallicTex ("Metallic", 2D) = "black" {}
  _Color ("Color", Color) = (1,1,1,1)
  [HideInInspector] _TerrainHolesTexture ("Holes", 2D) = "white" {}
 }
 SubShader
 {
  Tags { "Queue"="Geometry-100" "RenderType"="Opaque" "TerrainCompatible"="True" }
  LOD 150
  CGPROGRAM
  #pragma surface surf Standard vertex:CovenantBaseVert fullforwardshadows addshadow
  #pragma target 3.0
  #pragma multi_compile_local __ _ALPHATEST_ON
  #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap forwardadd
  #define TERRAIN_BASE_PASS
  #define Input CovenantBaseInput
  #include "TerrainSplatmapCommon.cginc"
  #undef Input
  sampler2D _MainTex, _MetallicTex;
  fixed4 _Color;
  float _CovenantWetness, _CovenantRainWetness, _CovenantSnow;
  struct Input
  {
   float2 baseUV;
   float3 positionWS;
   float3 normalWS;
  };
  void CovenantBaseVert(inout appdata_full v, out Input data)
  {
   CovenantBaseInput original;
   SplatmapVert(v, original);
   UNITY_INITIALIZE_OUTPUT(Input, data);
   data.baseUV = original.tc.xy;
   data.positionWS = mul(unity_ObjectToWorld,v.vertex).xyz;
   data.normalWS = UnityObjectToWorldNormal(v.normal);
  }
  void surf(Input IN, inout SurfaceOutputStandard o)
  {
   #ifdef _ALPHATEST_ON
    ClipHoles(IN.baseUV);
   #endif
   fixed4 baseColor = tex2D(_MainTex, IN.baseUV);
   o.Albedo = baseColor.rgb * _Color.rgb;
   o.Smoothness = baseColor.a;
   o.Metallic = tex2D(_MetallicTex, IN.baseUV).r;
   o.Alpha = 1;
   // Keep distant weather inexpensive: no ripple, footprint or micro-height sampling.
   if(IN.positionWS.y >= 18.4)
   {
    half wet = saturate(max(_CovenantWetness,_CovenantRainWetness));
    half flat = smoothstep(.35,.78,normalize(IN.normalWS).y);
    half retention = saturate(smoothstep(.65,.97,normalize(IN.normalWS).y)*.75+.125);
    half threshold = lerp(.72,.06,retention)*.9;
    half snow = smoothstep(threshold,threshold+.18,saturate(_CovenantSnow))*flat;
    o.Albedo *= lerp(1,.58,wet*(1-snow));
    o.Albedo = lerp(o.Albedo,half3(.86,.90,.94),snow);
    o.Smoothness = lerp(lerp(o.Smoothness,.62,wet*(1-snow)),.25,snow);
   }
  }
  ENDCG
 }
 FallBack "Hidden/TerrainEngine/Splatmap/Standard-Base"
}
