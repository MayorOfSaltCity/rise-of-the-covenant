Shader "Covenant/Ground Wear"
{
 Properties { _Wear ("UV",2D)="white"{} }
 SubShader
 {
  Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
  ZWrite Off
  Offset -1,-1
  CGPROGRAM
  #pragma surface surf Lambert alpha:fade
  #pragma target 3.0
  #include "SurfaceBounce.cginc"
  struct Input { float2 uv_Wear; float4 color : COLOR; float3 worldPos; };
  float _CovenantWetness, _CovenantSnow;
  float hash21(float2 p) { p=frac(p*float2(.1031,.1030)); p+=dot(p,p.yx+33.33); return frac((p.x+p.y)*p.x); }
  float noise21(float2 p)
  {
   float2 i=floor(p),f=frac(p); f=f*f*(3-2*f);
   return lerp(lerp(hash21(i),hash21(i+float2(1,0)),f.x),lerp(hash21(i+float2(0,1)),hash21(i+1),f.x),f.y);
  }
  void surf(Input i,inout SurfaceOutput o)
  {
   float2 uv=i.uv_Wear*2-1;
   float n=noise21(i.worldPos.xz*3.5), detail=noise21(i.worldPos.xz*27);
   float edge=1-smoothstep(.38,.98,length(uv)+(n-.5)*.48);
   float patch=smoothstep(.19,.62,n*.8+detail*.2);
   o.Albedo=i.color.rgb*lerp(.62,1.23,detail)*(1-saturate(_CovenantWetness)*.27);
   o.Emission=o.Albedo*CovenantSurfaceBounce(i.worldPos);
   float snowPatch=noise21(i.worldPos.xz*.72)*.7+noise21(i.worldPos.xz*2.7)*.3;
   float snow=smoothstep(.025,.19,_CovenantSnow-(1-snowPatch)*.66);
   o.Alpha=edge*patch*i.color.a*(1-snow);
  }
  ENDCG
 }
 FallBack Off
}
