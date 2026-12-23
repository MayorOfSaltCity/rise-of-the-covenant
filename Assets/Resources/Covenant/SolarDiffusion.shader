Shader "Hidden/Covenant/SolarDiffusion" {
 Properties { _MainTex ("Scene", 2D) = "white" {} }
 SubShader {
  Cull Off ZWrite Off ZTest Always
  Pass {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
   float4 _MainTex_TexelSize;
   float4 _SolarDirection;
   float4 _Atmosphere;
   float4x4 _InverseProjection;
   fixed4 frag(v2f_img i):SV_Target {
    float2 depthUV=i.uv;
    #if UNITY_UV_STARTS_AT_TOP
    if (_MainTex_TexelSize.y < 0) depthUV.y=1-depthUV.y;
    #endif
    float raw=SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,depthUV);
    float depth=LinearEyeDepth(raw);
    float4 ray=mul(_InverseProjection,float4(depthUV*2-1,1,1));
    float3 dir=normalize(ray.xyz/ray.w);
    float distance=depth/max(0.15,abs(dir.z));
    float cone=pow(saturate(dot(dir,normalize(_SolarDirection.xyz))),8);
    float farAmount=1-exp(-distance*_Atmosphere.y);
    float nearAmount=exp(-distance*0.025);
    float3 c=tex2D(_MainTex,i.uv).rgb;
    float sky=step(0.9999,Linear01Depth(raw));
    float3 cool=c*float3(0.87,0.97,1.09);
    c=lerp(c,cool,farAmount*0.38*_Atmosphere.x*(1-sky));
    c*=1+nearAmount*0.12*_Atmosphere.x*(1-sky);
    c+=float3(1,0.78,0.46)*cone*farAmount*_Atmosphere.x*0.085;
    return float4(c,1);
   }
   ENDCG
  }
 }
}
