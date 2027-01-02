Shader "Covenant/Rain Droplet"
{
 Properties { _MainTex("Droplet sprite",2D)="white"{} }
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
   sampler2D _MainTex, _CovenantRainBackdrop;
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
    // Sprite supplies a reliable silhouette and a visibly contrasting rim.
    fixed4 sprite=tex2D(_MainTex,i.uv);
    clip(sprite.a-.008);
    float2 lens=(i.uv-float2(.5,.40))*float2(2.2,1.8);
    float2 screenUV=i.grab.xy/max(i.grab.w,.0001);
    float2 texel=max(abs(_CovenantRainBackdrop_TexelSize.xy),1.0/_ScreenParams.xy);
    float2 footprint=texel/max(float2(fwidth(i.uv.x),fwidth(i.uv.y)),.001);
    float2 displacement=lens*min(footprint*.35,texel*6.0);
    float3 refracted=tex2D(_CovenantRainBackdrop,saturate(screenUV-displacement)).rgb;
    // Do not rely on displaced background contrast alone: the translucent sprite is visible
    // on both bright and dark backgrounds, including when the screen grab is flat.
    float3 water=lerp(refracted,sprite.rgb*i.color.rgb,.52);
    return fixed4(water,sprite.a*i.color.a);
   }
   ENDCG
  }
 }
 FallBack Off
}
