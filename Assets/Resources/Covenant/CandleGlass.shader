Shader "Covenant/CandleGlass" {
 Properties {
  _MainTex ("UV", 2D) = "white" {}
  _Color ("Glass tint", Color) = (0.45,0.24,0.08,1)
  _Glow ("Glow", Float) = 1.3
  _CandleTime ("Simulation time", Float) = 0
 }
 SubShader {
  Tags { "RenderType"="Opaque" }
  LOD 200
  CGPROGRAM
  #pragma surface surf Standard fullforwardshadows
  #pragma target 3.0
  fixed4 _Color;
  float _Glow, _CandleTime;
  struct Input { float3 worldPos; float2 uv_MainTex; };
  sampler2D _MainTex;
  void surf(Input IN, inout SurfaceOutputStandard o) {
   float2 uv=IN.uv_MainTex;
   float phase=dot(floor(IN.worldPos.xz*0.25),float2(2.17,3.91));
   float t=_CandleTime+phase;
   float y=saturate(uv.y);
   float sway=sin(t*5.1+y*7)*0.035+sin(t*8.7-y*4)*0.018;
   float x=abs(frac(uv.x)-0.5-sway);
   float core=exp(-x*x/(0.018+0.035*y))*exp(-pow((y-0.27)/0.31,2));
   float halo=exp(-x*x/0.13)*(1-y*0.72);
   float rising=0.88+0.12*sin(y*19-t*5+sin(uv.x*13+t));
   float flicker=0.83+0.10*sin(t*7.3)+0.05*sin(t*13.7)+0.02*sin(t*23.1);
   o.Albedo=_Color.rgb*0.35;
   o.Metallic=0; o.Smoothness=0.63;
   o.Emission=(float3(1.0,0.27,0.045)*halo*0.55+
      float3(1.0,0.76,0.29)*core*1.7)*_Glow*flicker*rising;
   o.Alpha=1;
  }
  ENDCG
 }
 FallBack "Standard"
}
