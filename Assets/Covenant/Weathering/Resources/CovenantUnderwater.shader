Shader "Hidden/Covenant/Underwater"
{
    Properties { _MainTex ("Source", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float _Submersion, _WaterDepth, _Density;
            float4 _WaterColor;
            float3 _Ray00,_Ray10,_Ray01,_Ray11;
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv=i.uv;
                float2 depthUv=uv;
                #if UNITY_UV_STARTS_AT_TOP
                if(_MainTex_TexelSize.y<0) depthUv.y=1-depthUv.y;
                #endif
                float eyeDepth=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,depthUv));
                float3 ray=lerp(lerp(_Ray00,_Ray10,depthUv.x),lerp(_Ray01,_Ray11,depthUv.x),depthUv.y);
                // Looking toward the surface limits the optical path to the water column.
                float waterEyeDepth=ray.y>0.0001?min(eyeDepth,_WaterDepth/ray.y):eyeDepth;
                float distanceInWater=max(0,waterEyeDepth)*length(ray);
                float haze=1-exp(-distanceInWater*_Density);
                float2 ripple=float2(sin(uv.y*64+_Time.y*1.7)+sin(uv.x*35-_Time.y*.8),
                                     cos(uv.x*51-_Time.y*1.2)+sin(uv.y*40+_Time.y));
                float2 warped=clamp(uv+ripple*.0016*_Submersion,abs(_MainTex_TexelSize.xy),1-abs(_MainTex_TexelSize.xy));
                float4 scene=tex2D(_MainTex,warped);
                float3 absorption=exp(-distanceInWater*float3(.19,.055,.028));
                float3 transmitted=scene.rgb*absorption;
                float ambient=lerp(1.0,.48,saturate(_WaterDepth/28));
                float3 underwater=lerp(transmitted,_WaterColor.rgb*ambient,haze);
                return float4(lerp(scene.rgb,underwater,_Submersion),scene.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
