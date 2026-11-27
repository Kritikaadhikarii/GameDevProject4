Shader "Course/Coastal Sky"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.direction = input.positionOS.xyz;
                return o;
            }
            float Noise(float2 p)
            {
                float2 cell = floor(p), blend = frac(p);
                blend = blend * blend * (3.0 - 2.0 * blend);
                float4 corner = float4(dot(cell, float2(127.1,311.7)), 0, 0, 0);
                corner.yzw = corner.x + float3(127.1, 311.7, 438.8);
                corner = frac(sin(corner) * 43758.5453);
                return lerp(lerp(corner.x, corner.y, blend.x), lerp(corner.z, corner.w, blend.x), blend.y);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                float h = saturate(d.y);
                half3 horizon = half3(0.65, 0.81, 0.85);
                half3 zenith = half3(0.16, 0.42, 0.62);
                half3 sky = lerp(horizon, zenith, pow(h, 0.55));
                float sun = saturate(dot(d, normalize(float3(-0.48, 0.31, -0.82))));
                sky += half3(0.26, 0.16, 0.075) * pow(sun, 16);
                if (d.y > 0.02)
                {
                    float2 p = d.xz / (d.y + 0.24) * float2(3.5, 8.5);
                    p += float2(_Time.y * 0.008, 0);
                    float cloud = Noise(p) * 0.60 + Noise(p * 2.08) * 0.27 + Noise(p * 4.13) * 0.13;
                    cloud = smoothstep(0.55, 0.75, cloud) * smoothstep(0.03, 0.17, d.y) * (1 - h * 0.3);
                    sky = lerp(sky, half3(0.93, 0.93, 0.87), cloud * 0.68);
                }
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
