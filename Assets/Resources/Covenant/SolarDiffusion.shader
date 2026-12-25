// Upgrade NOTE: replaced '_CameraToWorld' with 'unity_CameraToWorld'

Shader "Hidden/Covenant/SolarDiffusion"
{
 Properties {
   _MainTex ("Scene",2D)="white"{}
   [HideInInspector] _RegionField ("Regional medium",3D)=""{}
   [HideInInspector] _MediumTex ("Integrated medium",2D)="white"{}
 }
 SubShader
 {
  Cull Off ZWrite Off ZTest Always
  CGINCLUDE
  #include "UnityCG.cginc"
  sampler2D _MainTex,_MediumTex;
  UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
  sampler3D _RegionField;
  float4 _MainTex_TexelSize,_MediumTexel;
  float3 _RegionOrigin,_RegionSize,_CameraWorld;
  float4x4 unity_CameraToWorld,_InverseProjection;
  float _MaxSteps;
  float2 DepthUV(float2 uv)
  {
    #if UNITY_UV_STARTS_AT_TOP
    if(_MainTex_TexelSize.y<0)uv.y=1-uv.y;
    #endif
    return uv;
  }
  float EyeDepth(float2 uv){return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,DepthUV(uv)));}
  float4 Transport(v2f_img i):SV_Target
  {
    float2 uv=DepthUV(i.uv);
    float4 ray=mul(_InverseProjection,float4(uv*2-1,1,1));
    float3 viewRay=normalize(ray.xyz/ray.w);
    float3 dir=normalize(mul((float3x3)unity_CameraToWorld,viewRay));
    float sceneDistance=EyeDepth(i.uv)/max(.05,abs(viewRay.z));
    float3 inv=1/(sign(dir+1e-7)*max(abs(dir),1e-5));
    float3 a=(_RegionOrigin-_CameraWorld)*inv;
    float3 b=(_RegionOrigin+_RegionSize-_CameraWorld)*inv;
    float3 lowerHit=min(a,b),upperHit=max(a,b);
    float start=max(0,max(lowerHit.x,max(lowerHit.y,lowerHit.z)));
    float end=min(sceneDistance,min(upperHit.x,min(upperHit.y,upperHit.z)));
    if(end<=start)return float4(0,0,0,1);
    float n=clamp(ceil((end-start)/32),1,_MaxSteps);
    float ds=(end-start)/n;
    float T=1;float3 L=0;
    [loop] for(int k=0;k<24;k++)
    {
      if(k>=n||T<.005)break;
      float3 p=_CameraWorld+dir*(start+(k+.5)*ds);
      float3 q=(p-_RegionOrigin)/_RegionSize;
      // Explicit zero mip avoids implicit derivatives inside non-uniform ray loops.
      float4 medium=tex3Dlod(_RegionField,float4(saturate(q),0));
      // Fade the bounded field's outermost cells continuously, independent of camera distance.
      float3 edge=min(q,1-q)*_RegionSize/32;
      float edgeWeight=smoothstep(0,1,min(edge.x,min(edge.y,edge.z)));
      float segment=exp(-max(0,medium.a)*edgeWeight*ds);
      L+=T*(1-segment)*medium.rgb;
      T*=segment;
    }
    return float4(L,T);
  }
  float4 Composite(v2f_img i):SV_Target
  {
    // Depth-aware four-tap upsample prevents local glow bleeding over foreground silhouettes.
    float2 pixel=i.uv*_MediumTexel.zw-.5;
    float2 basePixel=floor(pixel);
    float2 subpixel=frac(pixel);
    float depth=EyeDepth(i.uv);
    float4 m=0;float total=0;
    [unroll] for(int y=0;y<2;y++) [unroll] for(int x=0;x<2;x++)
    {
      float2 q=(basePixel+float2(x,y)+.5)*_MediumTexel.xy;
      q=clamp(q,_MediumTexel.xy*.5,1-_MediumTexel.xy*.5);
      float other=EyeDepth(q);
      float spatial=(x==0?1-subpixel.x:subpixel.x)*(y==0?1-subpixel.y:subpixel.y);
      float w=spatial*exp(-abs(other-depth)/max(1,depth*.025));
      m+=tex2D(_MediumTex,q)*w;total+=w;
    }
    if(total>1e-5)m/=total;else m=tex2D(_MediumTex,i.uv);
    float4 scene=tex2D(_MainTex,i.uv);
    return float4(scene.rgb*m.a+m.rgb,scene.a);
  }
  ENDCG
  Pass
  {
   Name "REGIONAL_TRANSPORT"
   CGPROGRAM
   #pragma target 3.5
   #pragma vertex vert_img
   #pragma fragment Transport
   ENDCG
  }
  Pass
  {
   Name "REGIONAL_COMPOSITE"
   CGPROGRAM
   #pragma target 3.5
   #pragma vertex vert_img
   #pragma fragment Composite
   ENDCG
  }
 }
 Fallback Off
}
