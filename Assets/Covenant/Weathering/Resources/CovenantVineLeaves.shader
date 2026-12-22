Shader "Covenant/Vine Leaves"
{
 Properties { _MainTex("Leaf",2D)="white"{} _Cutoff("Alpha cutoff",Range(0,1))=.42 }
 SubShader
 {
  Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
  Cull Off
  CGPROGRAM
  #pragma surface surf Lambert alphatest:_Cutoff
  #pragma target 3.0
  sampler2D _MainTex;
  struct Input { float2 uv_MainTex; float4 color:COLOR; };
  void surf(Input i,inout SurfaceOutput o)
  {
   fixed4 leaf=tex2D(_MainTex,i.uv_MainTex)*i.color;
   o.Albedo=leaf.rgb; o.Alpha=leaf.a;
  }
  ENDCG
 }
 FallBack Off
}
