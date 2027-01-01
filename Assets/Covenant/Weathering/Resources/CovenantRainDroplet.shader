Shader "Covenant/Rain Droplet"
{
 SubShader
 {
  Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
  // A named screen grab is shared by all droplets, rather than copying the scene per particle.
  GrabPass { "_CovenantRainBackdrop" }
  Cull Off ZWrite Off ZTest LEqual
  Blend SrcAlpha OneMinusSrcAlpha
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   sampler2D _CovenantRainBackdrop;
   float4 _CovenantRainBackdrop_TexelSize;
   struct appdata { float4 vertex:POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; };
   struct v2f { float4 pos:SV_POSITION; float4 grab:TEXCOORD0; float2 uv:TEXCOORD1; fixed4 color:COLOR; };
   v2f vert(appdata v)
   {
    v2f o; o.pos=UnityObjectToClipPos(v.vertex);
    o.grab=ComputeGrabScreenPos(o.pos); o.uv=v.uv; o.color=v.color; return o;
   }
   fixed4 frag(v2f i):SV_Target
   {
    // Rounded lower bulb with a narrow upward taper. No painted streak or emissive core.
    float t=saturate((i.uv.y-.06)/.88);
    float halfWidth=.49*pow(saturate(sin(UNITY_PI*t)),.65)*(1-.65*t);
    float x=i.uv.x-.5;
    float aa=max(fwidth(x)+fwidth(halfWidth),.01);
    float mask=(1-smoothstep(halfWidth-aa,halfWidth+aa,abs(x)))*
       smoothstep(.055,.09,i.uv.y)*(1-smoothstep(.91,.95,i.uv.y));
    clip(mask-.005);
    float2 lens=float2(x/max(halfWidth,.025),(t-.38)*1.7);
    float2 screenUV=i.grab.xy/i.grab.w;
    // Scale distortion with apparent droplet size, capped to a few screen pixels.
    float2 texel=abs(_CovenantRainBackdrop_TexelSize.xy);
    float2 footprint=texel/max(float2(fwidth(i.uv.x),fwidth(i.uv.y)),.001);
    float2 displacement=lens*min(footprint*.28,texel*6.0);
    float3 refracted=tex2D(_CovenantRainBackdrop,saturate(screenUV-displacement*mask)).rgb;
    float rim=smoothstep(.69,1.0,abs(lens.x))*mask;
    float glint=rim*pow(saturate(1-t),2)*saturate(-lens.x)*.12;
    float3 water=lerp(refracted,refracted*.88+i.color.rgb*.12,glint);
    return fixed4(water,mask*i.color.a);
   }
   ENDCG
  }
 }
 FallBack Off
}
