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
  #pragma surface surf Standard vertex:SplatmapVert finalcolor:SplatmapFinalColor finalgbuffer:SplatmapFinalGBuffer addshadow fullforwardshadows
  #pragma target 3.0
  #pragma multi_compile_fog
  #pragma multi_compile_local __ _NORMALMAP
  #pragma multi_compile_local __ _ALPHATEST_ON
  #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap forwardadd
  #define TERRAIN_STANDARD_SHADER
  #define TERRAIN_INSTANCED_PERPIXEL_NORMAL
  #include "TerrainSplatmapCommon.cginc"
  #include "CovenantTerrainSurfaceWeather.cginc"
  sampler2D _CovenantDepressionMask;
  half _Metallic0,_Metallic1,_Metallic2,_Metallic3;
  half _Smoothness0,_Smoothness1,_Smoothness2,_Smoothness3;
  void surf(Input IN, inout SurfaceOutputStandard o)
  {
   half4 control;
   half weight;
   fixed4 mixed;
   half4 smoothness=half4(_Smoothness0,_Smoothness1,_Smoothness2,_Smoothness3);
   SplatmapMix(IN,smoothness,control,weight,mixed,o.Normal);
   o.Albedo=mixed.rgb;
   o.Alpha=weight;
   o.Smoothness=mixed.a;
   o.Metallic=dot(control,half4(_Metallic0,_Metallic1,_Metallic2,_Metallic3));
   // World position and geometric slope are reconstructed from terrain UV and derivatives.
   float2 uv=IN.tc.xy;
   float3 local=float3(uv.x/_TerrainHeightmapRecipSize.z,0,uv.y/_TerrainHeightmapRecipSize.w);
   // Native terrain heightmap sampling is supplied by the terrain vertex path;
   // weather coordinates are supplied by a subsequent shared vertex integration.
  }
  ENDCG
 }
 Dependency "AddPassShader" = "Hidden/TerrainEngine/Splatmap/Standard-AddPass"
 Dependency "BaseMapShader" = "Hidden/TerrainEngine/Splatmap/Standard-Base"
 Dependency "BaseMapGenShader" = "Hidden/TerrainEngine/Splatmap/Standard-BaseGen"
 FallBack "Nature/Terrain/Standard"
}
