Shader "Covenant/FireVolume"
{
    Properties
    {
        _VolumeNoise ("Periodic 3D combustion noise", 3D) = "" {}
        _Phase ("Source phase", Float) = 0
        _Bend ("Local wind", Vector) = (0,0,0,0)
        _Steps ("Integration steps", Float) = 20
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        // Back faces provide one exit point per ray even when the viewer enters the box.
        // Opaque surfaces terminate integration using camera depth, not proxy depth.
        Cull Front
        ZWrite Off
        ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler3D _VolumeNoise;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float _Phase, _Steps;
            float4 _Bend;

            struct appdata { float4 vertex : POSITION; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 localPos : TEXCOORD0;
                float4 screen : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.localPos = v.vertex.xyz;
                o.screen = ComputeScreenPos(o.pos);
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }

            float2 RayBox(float3 origin, float3 direction)
            {
                float3 safeDirection = direction;
                safeDirection.x = abs(direction.x) < .00001 ? .00001 : direction.x;
                safeDirection.y = abs(direction.y) < .00001 ? .00001 : direction.y;
                safeDirection.z = abs(direction.z) < .00001 ? .00001 : direction.z;
                float3 a = (-.5-origin)/safeDirection;
                float3 b = (.5-origin)/safeDirection;
                float3 lo = min(a,b), hi = max(a,b);
                return float2(max(lo.x,max(lo.y,lo.z)),min(hi.x,min(hi.y,hi.z)));
            }

            float4 Combustion(float3 p, float t)
            {
                float3 q = p + .5;
                float h = saturate(q.y);
                float3 offset = float3(_Phase*.173,_Phase*.107,_Phase*.219);
                // Samples are three-dimensional; the flame does not rotate with the camera.
                float3 flow = q*float3(.90,.82,.90)+offset-float3(0,t*.58,0);
                float3 broad = tex3Dlod(_VolumeNoise,float4(flow,0)).rgb;
                float3 curl = tex3Dlod(_VolumeNoise,float4(flow*1.17+float3(.37,-t*.16,.63),0)).rgb;
                float3 fine = tex3Dlod(_VolumeNoise,float4(flow*1.45+float3(.71,-t*.25,.29),0)).rgb;

                // A broad rooted bed divides into moving, irregular tongues as it rises.
                float2 bent = (q.xz-.5)*2;
                bent -= _Bend.xy*h*h;
                bent += (float2(curl.r,broad.r)-.5)*(.09+.58*h);
                float radial = length(bent);
                float envelope = lerp(.86,.065,pow(h,.82));
                float turbulence = (broad.r-.5)*.42+(curl.g-.5)*.25;
                float edge = (envelope-radial)*2.7+turbulence;
                float shape = smoothstep(-.12,.22,edge);
                float gas = broad.g*.44+curl.g*.32+fine.b*.24;
                float filaments = smoothstep(.25,.69,gas+.17*(1-h));
                float tail = 1-smoothstep(.69+.12*broad.r,.99,h);
                float root = smoothstep(0,.045,h);
                float lateral = 1-smoothstep(.82,1,max(abs(p.x),abs(p.z))*2);
                float density = shape*filaments*root*tail*lateral;

                // Cooler burnt-orange outer layers surround small hotter yellow cores.
                float centre = saturate(1-radial/max(envelope,.10));
                float heat = saturate(.56*(1-h)+.27*gas+.19*centre);
                float3 radiance = lerp(float3(.37,.025,.004),float3(1.30,.20,.016),smoothstep(.10,.58,heat));
                radiance = lerp(radiance,float3(1.85,.88,.17),smoothstep(.54,.83,heat));
                radiance = lerp(radiance,float3(2.15,1.60,.71),smoothstep(.80,.98,heat));
                return float4(radiance,density);
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 origin = mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz;
                float3 direction = normalize(i.localPos-origin);
                float2 intersection = RayBox(origin,direction);
                float start = max(0,intersection.x);
                float end = intersection.y;

                // Convert opaque scene eye depth to the same object-space ray parameter.
                // This prevents fire from leaking through a brazier, wall, or character.
                float sceneEye = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
                float3 worldDirection = mul((float3x3)unity_ObjectToWorld,direction);
                float eyePerUnit = max(.00001,-mul((float3x3)UNITY_MATRIX_V,worldDirection).z);
                end = min(end,sceneEye/eyePerUnit);
                clip(end-start-.0001);

                int count = (int)clamp(_Steps,8,32);
                float stride = (end-start)/count;
                float4 integrated = 0;
                // Beer-Lambert front-to-back integration through the turbulent field.
                [loop] for (int stepIndex = 0; stepIndex < 32; stepIndex++)
                {
                    if (stepIndex >= count || integrated.a > .985) break;
                    float distanceAlong = start+(stepIndex+.5)*stride;
                    float4 combustion = Combustion(origin+direction*distanceAlong,_Time.y);
                    float opacity = 1-exp(-combustion.a*stride*6.2);
                    float remaining = 1-integrated.a;
                    integrated.rgb += remaining*combustion.rgb*opacity;
                    integrated.a += remaining*opacity;
                }
                UNITY_APPLY_FOG_COLOR(i.fogCoord,integrated,float4(0,0,0,0));
                return half4(integrated);
            }
            ENDCG
        }
    }
    Fallback Off
}
