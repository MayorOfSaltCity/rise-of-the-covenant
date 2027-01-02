Shader "Hidden/Covenant/Terrain Surface Base"
{
 Properties
 {
  _MainTex ("Base map", 2D) = "white" {}
  _MetallicTex ("Metallic", 2D) = "black" {}
  _Color ("Color", Color) = (1,1,1,1)
  [HideInInspector] _CovenantDepressionMask ("Depressions", 2D) = "black" {}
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
  sampler2D _CovenantDepressionMask;
  #define COVENANT_DISTANT_TERRAIN
  #include "CovenantTerrainSurfaceWeather.cginc"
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
   // Identical coverage, retention and colour to near terrain, without detail normals.
   half basin = tex2D(_CovenantDepressionMask, IN.baseUV).r;
   o.Normal = half3(0,0,1);
   half3 color = o.Albedo, normal = o.Normal;
   half smoothness = o.Smoothness;
   CovenantApplyTerrainWeather(IN.positionWS, normalize(IN.normalWS), basin, color, normal, smoothness);
   o.Albedo = color; o.Smoothness = smoothness;

  }
  ENDCG
 }
 FallBack "Hidden/TerrainEngine/Splatmap/Standard-Base"
}
