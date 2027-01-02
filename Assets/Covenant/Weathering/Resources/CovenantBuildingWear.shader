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
  _RoofSnow ("Exposed roof snow retention", Range(0,1)) = 0
  _WallMasonry ("Wall masonry response", Range(0,1)) = 0
  _ReliefDepth ("Masonry relief (texture UV)", Range(0,.04)) = .010
  _WallTimber ("Timber grain response", Range(0,1)) = 0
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
  half _UseSurfaceMask, _MicroStrength, _Roughness, _WallMasonry, _WallPlaster, _WallTimber;
  float _ReliefDepth;
  float _CovenantWetness, _CovenantSnow, _RoofSnow;
  float _CovenantDetailTier;

  struct Input { float2 uv_MainTex; float3 worldPos; float3 geometricNormal; float localHeight; float3 viewDir; };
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
  // March from the raised stone face into the existing packed metre-scale height field.
  // All three maps use the same hit UV; mortar and bevels therefore move together.
  float2 masonryUV(float2 uv,float3 viewDir,float2 dx,float2 dy,float fade)
  {
   float3 v=normalize(viewDir);
   float relief=_ReliefDepth*fade;
   if(relief<.0001 || v.z<=.05) return uv;
   float2 ray=v.xy/max(.22,v.z)*relief;
   ray*=min(1,.042/max(.0001,length(ray)));
   float layerStep=1.0/lerp(8.0,4.0,saturate(v.z));
   float2 march=ray*layerStep;
   float2 at=uv, previous=uv;
   float layer=0, lastLayer=0;
   float depth=1-tex2Dgrad(_SurfaceMask,at,dx,dy).b;
   float lastDepth=depth;
   [loop] for(int k=0;k<8;k++)
   {
    if(layer>=depth) break;
    previous=at; lastLayer=layer; lastDepth=depth;
    at-=march; layer+=layerStep;
    depth=1-tex2Dgrad(_SurfaceMask,at,dx,dy).b;
   }
   float before=max(0,lastDepth-lastLayer);
   float after=max(0,layer-depth);
   return lerp(previous,at,before/max(.0001,before+after));
  }

  void surf(Input i, inout SurfaceOutputStandard o)
  {
   float3 p=i.worldPos;
   float3 n=normalize(i.geometricNormal);
   float3 eyeDelta=_WorldSpaceCameraPos-p;
   float eyeDistanceSq=dot(eyeDelta,eyeDelta);
   float detailRadius=lerp(18,32,saturate(_CovenantDetailTier-1));
   // Packed maps provide distant relief/AO/roughness without procedural foliage or raymarching.
   UNITY_BRANCH if(_CovenantDetailTier<.5||eyeDistanceSq>detailRadius*detailRadius)
   {
    half4 packed=half4(1,1,1,1);
    UNITY_BRANCH if(_UseSurfaceMask>0) packed=tex2D(_SurfaceMask,i.uv_MainTex);
    half rough=lerp(_Roughness,packed.r,_UseSurfaceMask);
    half cavity=lerp(1,packed.g,_UseSurfaceMask);
    half snow=saturate(_CovenantSnow)*smoothstep(.18,.65,n.y)*_RoofSnow;
    o.Albedo=tex2D(_MainTex,i.uv_MainTex).rgb*_Color.rgb*(1-saturate(_CovenantWetness)*.20);
    o.Albedo=lerp(o.Albedo,half3(.86,.91,.96),snow);
    o.Normal=normalize(lerp(UnpackScaleNormal(tex2D(_BumpMap,i.uv_MainTex),_BumpScale),half3(0,0,1),snow*.65));
    o.Metallic=_Metallic*(1-snow);
    o.Smoothness=lerp(lerp(1-rough,.57,saturate(_CovenantWetness)*.6),.25,snow);
    o.Occlusion=cavity;o.Emission=o.Albedo*CovenantSurfaceBounce(p);o.Alpha=1;
    return;
   }
   float distanceToEye=sqrt(eyeDistanceSq);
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
   float vine=0;
   UNITY_BRANCH if(_Vines>0 && wall>0)
   {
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
    vine=saturate(max(stem*.72,foliage)*wall*_Vines*moisture*2.4);
   }
   half masonry=saturate(_WallMasonry*_UseSurfaceMask);
   half plaster=saturate(_WallPlaster*_UseSurfaceMask);
   float2 uv=i.uv_MainTex;
   float2 dx=ddx(uv), dy=ddy(uv);
   // Retire parallax when one fragment covers several centimetres of the surface.
   float reliefFade=(1-smoothstep(.006,.026,max(length(dx),length(dy))))*wall*(1-smoothstep(7,15,distanceToEye))*saturate(_CovenantDetailTier-1);
   if(masonry>.5||plaster>.5) uv=masonryUV(uv,i.viewDir,dx,dy,reliefFade);
   half4 mask=tex2Dgrad(_SurfaceMask,uv,dx,dy);
   // Existing maps without a wall moss channel retain their original response.
   half cushionMoss=saturate(mask.a*masonry);
   moss=lerp(moss,cushionMoss,masonry);
   // Absorption is supplied by the actual plaster texel, rather than global tint.
   half plasterDamp=saturate(mask.a*(moisture*.48+baseDamp*.45+saturate(_CovenantWetness)*.90));
   moss=lerp(moss,moss*plasterDamp*.45,plaster);
   half roughness=lerp(_Roughness,mask.r,_UseSurfaceMask);
   half cavity=lerp(1,mask.g,_UseSurfaceMask);
   half height=lerp(.5,mask.b,_UseSurfaceMask);
   fixed3 color=tex2Dgrad(_MainTex,uv,dx,dy).rgb*_Color.rgb;
   // Macro variation is world anchored rather than repeated per tile; microscopic relief fades in the distance.
   color*=lerp(.85,1.12,macro)*lerp(1,lerp(.85,1.14,grain),_MicroStrength*microFade);
   // Recessed joints receive softer ambient occlusion; stone faces keep their mineral colour.
   color*=lerp(1,lerp(.74,1,smoothstep(.12,.7,height)),masonry*.65);
   grime=saturate(grime*(.65+.65*(1-height)+.35*(1-cavity)));
   color=lerp(color,color*float3(.51,.45,.36)+.024,grime);
   // Wall moss colour and raised tuft normals are already baked from the same mask.
   color=lerp(color,lerp(float3(.075,.105,.032),float3(.23,.27,.095),grain),moss*(1-masonry));
   color=lerp(color,lerp(float3(.035,.065,.018),float3(.12,.22,.05),grain),vine);
   o.Albedo=color*lerp(1-saturate(_CovenantWetness)*.20,1-plasterDamp*.38,plaster);
   half3 normal=UnpackScaleNormal(tex2Dgrad(_BumpMap,uv,dx,dy),_BumpScale*lerp(1,1.25,masonry));
   float2 detailUV=uv*lerp(float2(160,160),float2(190,24),_WallTimber);
   UNITY_BRANCH if(microFade>.01&&distanceToEye<12&&_CovenantDetailTier>1.5)
   {
    float micro=noise21(detailUV);
    float2 gradient=float2(noise21(detailUV+float2(.35,0))-micro,noise21(detailUV+float2(0,.35))-micro);
    normal.xy-=gradient*_MicroStrength*microFade*lerp(.48,.15,plaster);
   }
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
   o.Occlusion=saturate(cavity*(1-grime*.23)*lerp(1,lerp(.78,1,smoothstep(.15,.75,height)),masonry));
   // Roof tiles and thatch retain snow on their upward-facing exterior slopes.
   // Vertical walls and other material categories do not receive a blanket white tint.
   half roofSnow=smoothstep(.025,.19,_CovenantSnow-(1-broad)*.66)*smoothstep(.18,.65,n.y)*_RoofSnow;
   o.Albedo=lerp(o.Albedo,lerp(float3(.73,.80,.87),float3(.94,.96,.98),grain),roofSnow);
   o.Normal=normalize(lerp(o.Normal,half3(0,0,1),roofSnow*.65));
   o.Smoothness=lerp(o.Smoothness,.25,roofSnow);
   o.Metallic=lerp(o.Metallic,0,roofSnow);
   o.Emission=o.Albedo*CovenantSurfaceBounce(i.worldPos);
   o.Alpha=1;
  }
  ENDCG
 }
 FallBack "Standard"
}
