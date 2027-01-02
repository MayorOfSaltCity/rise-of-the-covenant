Shader "Covenant/Terrain Weather"
{
 SubShader
 {
  Tags { "Queue"="Transparent-20" "RenderType"="Transparent" }
  ZWrite Off
  Offset -1,-1
  CGPROGRAM
  #pragma surface surf Standard alpha:fade fullforwardshadows
  #pragma target 3.0
  #include "UnityCG.cginc"
  struct Input { float3 worldPos; float4 color : COLOR; };
  float _CovenantWetness, _CovenantSnow, _CovenantPuddles, _CovenantRainWetness, _CovenantRainPuddles;

  float hash21(float2 p)
  {
   p=frac(p*float2(.1031,.1030)); p+=dot(p,p.yx+33.33);
   return frac((p.x+p.y)*p.x);
  }
  float noise21(float2 p)
  {
   float2 i=floor(p), f=frac(p); f=f*f*(3-2*f);
   return lerp(lerp(hash21(i),hash21(i+float2(1,0)),f.x),
               lerp(hash21(i+float2(0,1)),hash21(i+1),f.x),f.y);
  }
  void surf(Input i, inout SurfaceOutputStandard o)
  {
   float2 p=i.worldPos.xz;
   float fine=noise21(p*14), patch=noise21(p*.72)*.7+noise21(p*2.7)*.3;
   // The vertex channels come from the terrain slope and local height depression.
   half basin=i.color.r, retention=i.color.g;
   half snow=smoothstep(.025,.19,_CovenantSnow-(1-patch)*.66)*retention;
   // Retain the original snowmelt appearance. Rain pools occupy only sparse flat depressions.
   half rainResponse=saturate(_CovenantRainWetness*2)*(1-snow);
   half meltPuddle=smoothstep(.19,.38,_CovenantPuddles*basin*(.6+patch*1.4))*(1-snow);
   half rainPuddle=saturate(_CovenantRainPuddles)*smoothstep(.31,.63,basin)*
       smoothstep(.66,.82,patch+.10*_CovenantRainPuddles)*(1-snow);
   half puddle=max(meltPuddle,rainPuddle);
   half wet=saturate(_CovenantWetness)*(1-snow);
   half darkAlpha=wet*lerp(.26,.34,rainResponse);
   half waterAlpha=max(meltPuddle*.62,rainPuddle*.56);
   half snowAlpha=snow*.98;
   half alpha=max(darkAlpha,max(waterAlpha,snowAlpha));
   fixed3 dryWeatherColour=lerp(float3(.12,.14,.15),float3(.052,.074,.086),puddle);
   fixed3 rainColour=lerp(float3(.065,.073,.077),float3(.052,.074,.086),puddle);
   fixed3 dark=lerp(dryWeatherColour,rainColour,rainResponse);
   fixed3 ice=lerp(float3(.73,.80,.87),float3(.94,.96,.98),fine);
   o.Albedo=lerp(dark,ice,snow);
   o.Metallic=0;
   o.Smoothness=lerp(lerp(lerp(.36,.53,wet*rainResponse),.94,puddle),.25,snow);
   o.Occlusion=1;
   // Fade before the edge of the streamed heightfield and exclude submerged ground.
   float nearFade=1-smoothstep(70,88,length(p-_WorldSpaceCameraPos.xz));
   float aboveSea=smoothstep(18.4,18.75,i.worldPos.y);
   o.Alpha=alpha*nearFade*aboveSea;
  }
  ENDCG
 }
 FallBack Off
}
