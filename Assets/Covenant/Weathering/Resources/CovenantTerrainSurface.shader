Shader "Covenant/Terrain Surface"
{
 Properties
 {
  [HideInInspector] _Control ("Control", 2D) = "red" {}
  [HideInInspector] _Splat0 ("Layer 0", 2D) = "white" {}
  [HideInInspector] _Splat1 ("Layer 1", 2D) = "white" {}
  [HideInInspector] _Splat2 ("Layer 2", 2D) = "white" {}
  [HideInInspector] _Splat3 ("Layer 3", 2D) = "white" {}
  [HideInInspector] _Normal0 ("Normal 0", 2D) = "bump" {}
  [HideInInspector] _Normal1 ("Normal 1", 2D) = "bump" {}
  [HideInInspector] _Normal2 ("Normal 2", 2D) = "bump" {}
  [HideInInspector] _Normal3 ("Normal 3", 2D) = "bump" {}
  [HideInInspector] _NormalScale0 ("Normal scale 0", Float) = 1
  [HideInInspector] _NormalScale1 ("Normal scale 1", Float) = 1
  [HideInInspector] _NormalScale2 ("Normal scale 2", Float) = 1
  [HideInInspector] _NormalScale3 ("Normal scale 3", Float) = 1
  [HideInInspector] _Metallic0 ("Metallic 0", Range(0,1)) = 0
  [HideInInspector] _Metallic1 ("Metallic 1", Range(0,1)) = 0
  [HideInInspector] _Metallic2 ("Metallic 2", Range(0,1)) = 0
  [HideInInspector] _Metallic3 ("Metallic 3", Range(0,1)) = 0
  [HideInInspector] _Smoothness0 ("Smoothness 0", Range(0,1)) = 0
  [HideInInspector] _Smoothness1 ("Smoothness 1", Range(0,1)) = 0
  [HideInInspector] _Smoothness2 ("Smoothness 2", Range(0,1)) = 0
  [HideInInspector] _Smoothness3 ("Smoothness 3", Range(0,1)) = 0
  [HideInInspector] _Mask0 ("Mask 0", 2D) = "gray" {}
  [HideInInspector] _Mask1 ("Mask 1", 2D) = "gray" {}
  [HideInInspector] _Mask2 ("Mask 2", 2D) = "gray" {}
  [HideInInspector] _Mask3 ("Mask 3", 2D) = "gray" {}
  _HeightRelief ("Height relief strength", Range(0,0.4)) = 0.12
  [HideInInspector] _MainTex ("Base map", 2D) = "white" {}
  [HideInInspector] _BaseColor ("Base color", Color) = (1,1,1,1)
  [HideInInspector] _TerrainHolesTexture ("Holes", 2D) = "white" {}
  [HideInInspector] _CovenantDepressionMask ("Depressions", 2D) = "black" {}
 }
 SubShader
 {
  Tags { "Queue"="Geometry-100" "RenderType"="Opaque" "TerrainCompatible"="True" }
  LOD 200
  CGPROGRAM
  #pragma surface surf Standard vertex:CovenantTerrainVert finalcolor:CovenantFinalColor finalgbuffer:CovenantFinalGBuffer addshadow fullforwardshadows
  #pragma target 3.0
  #pragma multi_compile_fog
  #pragma multi_compile_local __ _NORMALMAP
  #pragma multi_compile_local __ _ALPHATEST_ON
  #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap forwardadd
  #define TERRAIN_STANDARD_SHADER
  #define TERRAIN_SURFACE_OUTPUT SurfaceOutputStandard
  // Extend Unity terrain input with position and geometric normal.
  #define Input CovenantUnityTerrainInput
  #include "TerrainSplatmapCommon.cginc"
  #undef Input
  struct Input
  {
   float4 tc;
   UNITY_FOG_COORDS(0)
   float3 covenantPosition;
   float3 covenantNormal;
  };
  void CovenantTerrainVert(inout appdata_full v, out Input data)
  {
   CovenantUnityTerrainInput original;
   SplatmapVert(v, original);
   UNITY_INITIALIZE_OUTPUT(Input, data);
   data.tc = original.tc;
   UNITY_TRANSFER_FOG(data, UnityObjectToClipPos(v.vertex));
   data.covenantPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
   data.covenantNormal = UnityObjectToWorldNormal(v.normal);
  }
  CovenantUnityTerrainInput CovenantOriginalInput(Input IN)
  {
   CovenantUnityTerrainInput original;
   UNITY_INITIALIZE_OUTPUT(CovenantUnityTerrainInput, original);
   original.tc = IN.tc;
   #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
    original.fogCoord = IN.fogCoord;
   #endif
   return original;
  }
  void CovenantFinalColor(Input IN, SurfaceOutputStandard o, inout fixed4 color)
  { SplatmapFinalColor(CovenantOriginalInput(IN), o, color); }
  void CovenantFinalGBuffer(Input IN, SurfaceOutputStandard o, inout half4 g0, inout half4 g1, inout half4 g2, inout half4 emission)
  { SplatmapFinalGBuffer(CovenantOriginalInput(IN), o, g0, g1, g2, emission); }
  #include "CovenantTerrainSurfaceWeather.cginc"
  sampler2D _CovenantDepressionMask;
  sampler2D _Mask0, _Mask1, _Mask2, _Mask3;
  half _HeightRelief;
  half _Metallic0,_Metallic1,_Metallic2,_Metallic3;
  half _Smoothness0,_Smoothness1,_Smoothness2,_Smoothness3;
  void surf(Input IN, inout SurfaceOutputStandard o)
  {
   half4 control;
   half weight;
   fixed4 mixed;
   half4 smoothness=half4(_Smoothness0,_Smoothness1,_Smoothness2,_Smoothness3);
   o.Normal = half3(0,0,1);
   SplatmapMix(CovenantOriginalInput(IN),smoothness,control,weight,mixed,o.Normal);
   // Blue channel stores imported micro-height, not terrain elevation.
   // Preserve painted weights and use only the active layer samples.
   half height = 0;
   if (control.r > .001) height += control.r * tex2D(_Mask0, TRANSFORM_TEX(IN.tc.xy, _Splat0)).b;
   if (control.g > .001) height += control.g * tex2D(_Mask1, TRANSFORM_TEX(IN.tc.xy, _Splat1)).b;
   if (control.b > .001) height += control.b * tex2D(_Mask2, TRANSFORM_TEX(IN.tc.xy, _Splat2)).b;
   if (control.a > .001) height += control.a * tex2D(_Mask3, TRANSFORM_TEX(IN.tc.xy, _Splat3)).b;
   o.Albedo=mixed.rgb * (1 - _HeightRelief * saturate(.5 - height) * 2);
   o.Alpha=weight;
   o.Smoothness=mixed.a;
   o.Metallic=dot(control,half4(_Metallic0,_Metallic1,_Metallic2,_Metallic3));
   // Climate globals are shared with the existing weather simulation.
   half basin = tex2D(_CovenantDepressionMask, IN.tc.xy).r;
   half3 weatherColor = o.Albedo;
   half3 weatherNormal = o.Normal;
   half weatherSmoothness = o.Smoothness;
   CovenantApplyTerrainWeather(IN.covenantPosition, normalize(IN.covenantNormal), basin,
       weatherColor, weatherNormal, weatherSmoothness);
   o.Albedo = weatherColor;
   o.Normal = weatherNormal;
   o.Smoothness = weatherSmoothness;
  }
  ENDCG
 }
 Dependency "AddPassShader" = "Hidden/TerrainEngine/Splatmap/Standard-AddPass"
 Dependency "BaseMapShader" = "Hidden/TerrainEngine/Splatmap/Standard-Base"
 Dependency "BaseMapGenShader" = "Hidden/TerrainEngine/Splatmap/Standard-BaseGen"
 FallBack "Nature/Terrain/Standard"
}
