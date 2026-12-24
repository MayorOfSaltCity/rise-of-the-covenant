Shader "Covenant/Building Wear"
{
 Properties
 {
  _Color ("Tint", Color) = (1,1,1,1)
  _MainTex ("Original albedo", 2D) = "white" {}
  _BumpMap ("Original normal", 2D) = "bump" {}
  _BumpScale ("Normal strength", Range(0,2)) = 1
  _Metallic ("Metallic", Range(0,1)) = 0
  _Glossiness ("Smoothness", Range(0,1)) = .1
  [NoScaleOffset] _SurfaceMask ("Roughness / AO / height / local medium", 2D) = "white" {}
  _WallMasonry ("Wall masonry response", Range(0,1)) = 0
  _WallPlaster ("Porous plaster response", Range(0,1)) = 0
  _UseSurfaceMask ("Use packed PBR map", Range(0,1)) = 0
  _MicroStrength ("Micro surface relief", Range(0,1)) = .35
  _Roughness ("Dry roughness", Range(0,1)) = .85
  _Grime ("Grime", Range(0,1)) = .7
  _Moss ("Moss", Range(0,1)) = .6
  _Vines ("Climbing plants", Range(0,1)) = .5
 }
 SubShader
 {
  Tags { "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" }
  LOD 250
  CGPROGRAM
  #pragma surface surf Standard fullforwardshadows addshadow vertex:wearVertex
  #pragma target 3.0
  #pragma multi_compile_instancing
  #include "UnityCG.cginc"
  #include "UnityStandardUtils.cginc"
  #include "SurfaceBounce.cginc"
  sampler2D _MainTex, _BumpMap, _SurfaceMask;
  fixed4 _Color;
  half _Metallic, _Glossiness, _BumpScale, _Grime, _Moss, _Vines;
  half _UseSurfaceMask, _MicroStrength, _Roughness, _WallMasonry, _WallPlaster;
  float _CovenantWetness;

  struct Input { float2 uv_MainTex; float3 worldPos; float3 geometricNormal; float localHeight; };
  void wearVertex(inout appdata_full v, out Input o)
  {
   UNITY_INITIALIZE_OUTPUT(Input,o);
   o.geometricNormal = UnityObjectToWorldNormal(v.normal);
   o.localHeight = v.vertex.y;
  }
  float hash21(float2 p)
  {
   p = frac(p * float2(.1031,.1030));
   p += dot(p,p.yx+33.33);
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
   float3 p=i.worldPos;
   float3 n=normalize(i.geometricNormal);
   float up=saturate(n.y), wall=1-saturate(abs(n.y)*2);
   float2 wallUV=float2(abs(n.x)>abs(n.z)?p.z:p.x,p.y);
   float2 plane=lerp(p.xz,wallUV,wall);
   float moisture=saturate(.36+.48*exp(-abs(p.x-1000)/240)-.25*smoothstep(1180,1420,p.z)*(1-smoothstep(1650,1850,p.x)));
   float broad=noise21(plane*.36), grain=noise21(plane*16);
   float macro=noise21(plane*.095);
   float microFade=1-smoothstep(.012,.045,max(length(ddx(plane)),length(ddy(plane))));
   float baseDamp=(1-smoothstep(.15,1.8,i.localHeight+broad*.7));
   float streak=noise21(float2(wallUV.x*3,wallUV.y*.19));
   float grime=saturate((.25+baseDamp*.6+up*.25+wall*smoothstep(.57,.85,streak)*.6)*_Grime*(.55+broad*.7));
   float moss=smoothstep(.46,.74,broad*.75+grain*.25+baseDamp*.22+up*.12)*_Moss*moisture;
   // Irregular rooted, branching strands with overlapping leaf silhouettes.
   float lane=wallUV.x*.67;
   float laneId=floor(lane);
   float laneSeed=hash21(float2(laneId,floor((abs(n.x)>abs(n.z)?p.x:p.z)*.45)));
   float creeper=abs(frac(lane)-.5+sin(wallUV.y*1.5+laneSeed*6.28)*.19+sin(wallUV.y*.6)*.10);
   float heightLimit=lerp(.9,5.2,laneSeed);
   float active=step(.48,laneSeed)*(1-smoothstep(heightLimit-.5,heightLimit,max(i.localHeight,0)));
   float stem=(1-smoothstep(.025,.055,creeper))*active;
   float2 leafUV=wallUV*float2(8,6);
   float2 leafCell=floor(leafUV);
   float2 q=frac(leafUV)-.5;
   float leaf=1-smoothstep(.19,.44,length(float2(q.x*1.2,q.y*.8)));
   float foliage=leaf*step(.29,hash21(leafCell))* (1-smoothstep(.16,.39,creeper))*active;
   float vine=saturate(max(stem*.72,foliage)*wall*_Vines*moisture*2.4);
   half4 mask=tex2D(_SurfaceMask,i.uv_MainTex);
   half masonry=saturate(_WallMasonry*_UseSurfaceMask);
   // Existing maps without a wall moss channel retain their original response.
   half cushionMoss=saturate(mask.a*masonry);
   moss=lerp(moss,cushionMoss,masonry);
   half plaster=saturate(_WallPlaster*_UseSurfaceMask);
   // Absorption is supplied by the actual plaster texel, rather than global tint.
   half plasterDamp=saturate(mask.a*(moisture*.48+baseDamp*.45+saturate(_CovenantWetness)*.90));
   moss=lerp(moss,moss*plasterDamp*.45,plaster);
   half roughness=lerp(_Roughness,mask.r,_UseSurfaceMask);
   half cavity=lerp(1,mask.g,_UseSurfaceMask);
   half height=lerp(.5,mask.b,_UseSurfaceMask);
   fixed3 color=tex2D(_MainTex,i.uv_MainTex).rgb*_Color.rgb;
   // Macro variation is world anchored rather than repeated per tile; microscopic relief fades in the distance.
   color*=lerp(.85,1.12,macro)*lerp(1,lerp(.85,1.14,grain),_MicroStrength*microFade);
   grime=saturate(grime*(.65+.65*(1-height)+.35*(1-cavity)));
   color=lerp(color,color*float3(.51,.45,.36)+.024,grime);
   // Wall moss colour and raised tuft normals are already baked from the same mask.
   color=lerp(color,lerp(float3(.075,.105,.032),float3(.23,.27,.095),grain),moss*(1-masonry));
   color=lerp(color,lerp(float3(.035,.065,.018),float3(.12,.22,.05),grain),vine);
   o.Albedo=color*lerp(1-saturate(_CovenantWetness)*.20,1-plasterDamp*.38,plaster);
   half3 normal=UnpackScaleNormal(tex2D(_BumpMap,i.uv_MainTex),_BumpScale);
   float2 detailUV=i.uv_MainTex*160;
   float micro=noise21(detailUV);
   float2 gradient=float2(noise21(detailUV+float2(.35,0))-micro,noise21(detailUV+float2(0,.35))-micro);
   normal.xy-=gradient*_MicroStrength*microFade*lerp(.48,.15,plaster);
   o.Normal=normalize(normal);
   o.Metallic=_Metallic*(1-max(moss,vine));
   half wet=saturate(_CovenantWetness)*lerp(.35,.85,cavity);
   half ordinarySmoothness=lerp(1-roughness,.57,wet)*(1-.65*max(moss,vine));
   // Water persists in wall moss and mortar between rain events (regional humidity and sheltered base).
   half retained=saturate(moisture*.65+baseDamp*.24+_CovenantWetness*.85);
   half stoneWet=saturate(_CovenantWetness)*lerp(.63,.22,cavity);
   half stoneSmoothness=lerp(1-roughness,.47,stoneWet);
   half mossSmoothness=lerp(.32,.76,retained);
   half wallSmoothness=lerp(stoneSmoothness,mossSmoothness,cushionMoss)*(1-.55*vine);
   half plasterSmoothness=lerp(1-roughness,.42,plasterDamp*.8)*(1-.4*vine);
   o.Smoothness=lerp(lerp(ordinarySmoothness,wallSmoothness,masonry),plasterSmoothness,plaster);
   o.Occlusion=saturate(cavity*(1-grime*.23));
   o.Emission=o.Albedo*CovenantSurfaceBounce(i.worldPos);
   o.Alpha=1;
  }
  ENDCG
 }
 FallBack "Standard"
}
