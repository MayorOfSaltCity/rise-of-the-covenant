Shader "Covenant/Fire"
{
    Properties
    {
        _Noise ("Procedural periodic noise", 2D) = "gray" {}
        _Mode ("0 flame, 1 spark, 2 smoke, 3 hidden proxy", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _Noise;
            float _Mode;
            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                // This material only suppresses the original fire submesh in the near field.
                // It does not write depth or cast a shadow.
                clip(2.5 - _Mode);
                float2 uv = i.uv;
                float phase = i.color.r * 5;
                float t = _Time.y;
                float3 rgb = 0;
                float alpha = 0;

                if (_Mode < .5)
                {
                    // Upward advection and independent fine-scale curl deform each flame tongue.
                    float2 p = float2(uv.x*.85 + phase, uv.y*.76 - t*.72);
                    float coarse = tex2D(_Noise, p).r;
                    float curl = tex2D(_Noise, p*1.7 + float2(.26,-t*.19)).g;
                    float detail = tex2D(_Noise, p*2.4 + float2(.1,t*.11)).g;
                    float y = saturate(uv.y);
                    float center = .5 + (coarse-.5)*.62*y + (curl-.5)*.12;
                    float width = lerp(.46,.075,pow(y,.95));
                    float distanceToCenter = abs(uv.x-center);
                    float shape = 1-smoothstep(width*.32,width,distanceToCenter);
                    float density = smoothstep(.19,.68,coarse*.58+detail*.42);
                    float baseFade = smoothstep(0,.09,y);
                    float tipFade = 1-smoothstep(.78,1,y);
                    float edgeFade = smoothstep(0,.07,uv.x)*(1-smoothstep(.93,1,uv.x));
                    // Body transmittance: hotter, denser roots and cooler, wispy tips.
                    alpha = saturate(shape*density*baseFade*tipFade*edgeFade*i.color.a*.90);
                    float temperature = saturate((1-y)*.68+coarse*.42+shape*.17);
                    rgb = lerp(float3(.68,.035,.002),float3(1.35,.25,.018),smoothstep(.12,.6,temperature));
                    rgb = lerp(rgb,float3(1.9,.86,.17),smoothstep(.62,.89,temperature));
                    rgb = lerp(rgb,float3(2.2,1.55,.7),smoothstep(.87,1,temperature)*.8);
                }
                else if (_Mode < 1.5)
                {
                    float r = length((uv-.5)*2);
                    alpha = pow(saturate(1-r),1.8)*i.color.a;
                    rgb = lerp(float3(1.3,.14,.014),float3(2.1,1.15,.35),saturate(1-r));
                }
                else
                {
                    float2 xy = (uv-.5)*2;
                    float radius = length(xy);
                    float2 p = uv*.75+float2(phase+t*.035,-t*.1);
                    float n = tex2D(_Noise,p).r*.65+tex2D(_Noise,p*2.3).g*.35;
                    float mask = 1-smoothstep(.15,1,radius+(n-.5)*.26);
                    // No hard billboard edges, even when the smoke is strongly turbulent.
                    float border = smoothstep(0,.1,uv.x)*(1-smoothstep(.9,1,uv.x))
                        *smoothstep(0,.1,uv.y)*(1-smoothstep(.9,1,uv.y));
                    alpha = mask*border*smoothstep(.12,.66,n)*i.color.a;
                    rgb = lerp(float3(.13,.11,.10),float3(.35,.31,.27),n);
                    rgb = lerp(rgb,rgb*1.35,saturate(i.color.a*2));
                }
                // Fog emissive particles toward black; smoke toward atmospheric fog colour.
                if (_Mode < 1.5) { UNITY_APPLY_FOG_COLOR(i.fogCoord,rgb,float3(0,0,0)); }
                else { UNITY_APPLY_FOG(i.fogCoord,rgb); }
                return half4(rgb*alpha,alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
